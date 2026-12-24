//
//  Host.cpp
//  84Key — Windows host: hook thread and the C interface of Key84Native.dll.
//
//  The low-level keyboard hook runs on a dedicated native thread with its own
//  message loop. Windows removes a low-level hook, without telling anyone, when
//  its callback is slow, so the callback does only what typing needs: translate
//  the key, ask the engine, hand the edits to SendInput. No file or registry
//  access, no logging, no call into the UI.
//
//  Structure follows the tap callback in platform/macos/Input/InputController.mm
//  (a port of OpenKey, tuyenvm/OpenKey, GPLv3, Copyright (c) 2019 Tuyen Mai):
//  switch hotkey first, then language gating, then the engine.
//

#include "Key84Native.h"

#include <atomic>
#include <cstring>
#include <mutex>
#include <string>
#include <vector>

#include "Engine.h"
#include "ForegroundContext.h"
#include "SendInputSink.h"
#include "Translator.h"

// Engine option globals (EngineGlobals.cpp).
extern int vLanguage, vInputType, vFreeMark, vCodeTable, vSwitchKeyStatus;
extern int vCheckSpelling, vUseModernOrthography, vQuickTelex, vRestoreIfWrongSpelling;
extern int vFixRecommendBrowser, vUseMacro, vUseMacroInEnglishMode, vAutoCapsMacro;
extern int vUseSmartSwitchKey, vUpperCaseFirstChar, vTempOffSpelling, vAllowConsonantZFWJ;
extern int vQuickStartConsonant, vQuickEndConsonant, vRememberCode, vOtherLanguage;
extern int vTempOffOpenKey, vAutoDetectEnglish;
extern int vSendKeyStepByStep, vFixWebContentEditor, vInjectInsideHook, vReinjectAllKeys;

namespace {

using namespace key84;

const UINT WM_KEY84_NEW_SESSION = WM_APP + 1;
const UINT WM_KEY84_REFRESH_FOREGROUND = WM_APP + 2;
const UINT WM_KEY84_RESET = WM_APP + 3;
const UINT WM_KEY84_SEND = WM_APP + 4;
const UINT WM_KEY84_BARRIER = WM_APP + 5;

const UINT kWatchdogPeriodMs = 2000;
// Input the hooks have not seen for this long means the hooks are gone.
const DWORD kHookSilenceMs = 1000;
// A callback slower than this is close enough to LowLevelHooksTimeout that the
// hook may already have been dropped.
const uint32_t kSlowCallbackUs = 200000;

// Modifier bits, in the layout of vSwitchKeyStatus.
enum : int { kModCtrl = 0x100, kModAlt = 0x200, kModWin = 0x400, kModShift = 0x800 };

struct ModifierKey { DWORD vk; int bit; };
const ModifierKey kModifierKeys[] = {
    {VK_LCONTROL, kModCtrl}, {VK_RCONTROL, kModCtrl},
    {VK_LMENU, kModAlt},     {VK_RMENU, kModAlt},
    {VK_LWIN, kModWin},      {VK_RWIN, kModWin},
    {VK_LSHIFT, kModShift},  {VK_RSHIFT, kModShift},
};

struct Host {
    // --- hook thread only ---
    SendInputSink sink;
    Translator translator{sink};
    HHOOK keyboardHook = NULL;
    HHOOK mouseHook = NULL;
    HWINEVENTHOOK foregroundHook = NULL;
    ForegroundInfo foreground;
    bool foregroundExcluded = false;
    bool passwordFocused = false;
    bool hotkeyArmed = false;
    bool reinstallRequested = false;

    // --- shared ---
    HANDLE thread = NULL;
    DWORD threadId = 0;
    HANDLE startedEvent = NULL;
    HANDLE resetEvent = NULL;
    HANDLE barrierEvent = NULL;
    std::atomic<bool> running{false};
    std::atomic<bool> switchKeyCapture{false};
    std::atomic<int> state{0};
    std::atomic<DWORD> lastHookTick{0};
    std::atomic<HWND> notifyWindow{NULL};
    std::atomic<UINT> notifyMessage{0};

    std::atomic<uint32_t> hookReinstalls{0};
    std::atomic<uint64_t> keysSeen{0};
    std::atomic<uint64_t> keysTransformed{0};
    std::atomic<uint64_t> keysRaced{0};
    std::atomic<uint32_t> slowestCallbackUs{0};

    // Guards the fields below and the engine's smart-switch table.
    std::mutex lock;
    std::vector<std::wstring> excludedApps;
    std::wstring foregroundExe;
};

Host g;

LRESULT CALLBACK keyboardProc(int code, WPARAM wParam, LPARAM lParam);
LRESULT CALLBACK mouseProc(int code, WPARAM wParam, LPARAM lParam);

void notify(WPARAM what, LPARAM value) {
    HWND window = g.notifyWindow.load();
    UINT message = g.notifyMessage.load();
    if (window && message)
        PostMessageW(window, message, what, value);
}

std::string narrow(const std::wstring& wide) {
    if (wide.empty())
        return std::string();
    int size = WideCharToMultiByte(CP_UTF8, 0, wide.data(), (int)wide.size(), NULL, 0, NULL, NULL);
    std::string out((size_t)size, '\0');
    WideCharToMultiByte(CP_UTF8, 0, wide.data(), (int)wide.size(), &out[0], size, NULL, NULL);
    // The engine stores the name's length in one byte.
    if (out.size() > 255)
        out.resize(255);
    return out;
}

void publishState() {
    int state = g.running.load() ? KEY84_STATE_RUNNING : 0;
    if (g.foreground.elevated) state |= KEY84_STATE_PAUSED_ELEVATED;
    if (g.foregroundExcluded)  state |= KEY84_STATE_PAUSED_EXCLUDED;
    if (g.passwordFocused)     state |= KEY84_STATE_PAUSED_PASSWORD;
    if (g.state.exchange(state) != state)
        notify(KEY84_NOTIFY_STATE, state);
}

void toggleLanguage() {
    vLanguage = vLanguage ? 0 : 1;
    g.translator.newSession(); // drop any word in progress
    if (vUseSmartSwitchKey && !g.foreground.exe.empty()) {
        std::lock_guard<std::mutex> guard(g.lock);
        setAppInputMethodStatus(narrow(g.foreground.exe), vLanguage);
    }
    notify(KEY84_NOTIFY_LANGUAGE, vLanguage);
}

// The foreground window changed, or the excluded list did.
void refreshForeground(HWND window) {
    ForegroundInfo info = describeForeground(window);
    bool appChanged = (info.exe != g.foreground.exe);
    g.foreground = info;
    g.passwordFocused = false;

    {
        std::lock_guard<std::mutex> guard(g.lock);
        g.foregroundExe = info.exe;
        g.foregroundExcluded = false;
        for (const std::wstring& exe : g.excludedApps) {
            if (exe == info.exe) {
                g.foregroundExcluded = true;
                break;
            }
        }
        // Smart switching: come back to the language last used in this app.
        if (appChanged && vUseSmartSwitchKey && !info.exe.empty()) {
            int remembered = getAppInputMethodStatus(narrow(info.exe), vLanguage);
            if (remembered != -1 && (remembered & 1) != vLanguage) {
                vLanguage = remembered & 1;
                notify(KEY84_NOTIFY_LANGUAGE, vLanguage);
            }
        }
    }

    // Whatever word was in progress belongs to the window we just left.
    g.translator.newSession();
    publishState();
}

// Which modifiers are down, counting the event being handled: inside a
// low-level hook GetAsyncKeyState still describes the moment before it.
int modifiersWith(DWORD eventVk, bool eventDown) {
    int mods = 0;
    for (const ModifierKey& key : kModifierKeys) {
        bool down = (key.vk == eventVk) ? eventDown : (GetAsyncKeyState((int)key.vk) & 0x8000) != 0;
        if (down)
            mods |= key.bit;
    }
    return mods;
}

bool isModifierKey(DWORD vk) {
    switch (vk) {
        case VK_SHIFT: case VK_LSHIFT: case VK_RSHIFT:
        case VK_CONTROL: case VK_LCONTROL: case VK_RCONTROL:
        case VK_MENU: case VK_LMENU: case VK_RMENU:
        case VK_LWIN: case VK_RWIN:
            return true;
        default:
            return false;
    }
}

// Lock keys change no text and must not end the word being typed.
bool isLockKey(DWORD vk) {
    return vk == VK_CAPITAL || vk == VK_NUMLOCK || vk == VK_SCROLL;
}

// Returns true when the key must be swallowed.
bool handleKey(const KBDLLHOOKSTRUCT* event, bool down) {
    DWORD vk = event->vkCode;
    int switchKey = vSwitchKeyStatus;
    bool capturing = g.switchKeyCapture.load();

    if (isModifierKey(vk)) {
        // Modifier-only VI/EN hotkey (e.g. Ctrl+Shift): fires when the exact
        // combination is released without any other key or mouse button having
        // been pressed in between, so it does not clobber Ctrl+Shift+S.
        if (!capturing && GET_SWITCH_KEY(switchKey) == 0xFF) {
            int target = switchKey & 0xF00;
            int mods = modifiersWith(vk, down);
            if (mods == target) {
                g.hotkeyArmed = true;
            } else if (g.hotkeyArmed) {
                g.hotkeyArmed = false;
                if ((mods & target) != target && (mods & ~target) == 0)
                    toggleLanguage();
            }
        }
        return false; // modifier state must stay intact for everyone else
    }

    if (!down)
        return false;

    g.hotkeyArmed = false; // the modifiers were used with another key
    g.keysSeen++;

    if (isLockKey(vk))
        return false;

    int mods = modifiersWith(0, false);

    // VI/EN hotkey with a key. Matched before any gating so it works in both
    // languages; needs an exact modifier match so Ctrl+E does not fire on
    // Ctrl+Shift+E.
    if (switchKey != 0 && !capturing && GET_SWITCH_KEY(switchKey) != 0xFF &&
        (DWORD)GET_SWITCH_KEY(switchKey) == vk && (switchKey & 0xF00) == mods) {
        toggleLanguage();
        return true;
    }

    if (g.foregroundExcluded)
        return false;

    bool password = isPasswordFieldFocused(g.foreground.threadId);
    if (password != g.passwordFocused) {
        g.passwordFocused = password;
        g.translator.newSession();
        publishState();
    }
    if (password)
        return false;

    KeyPress press;
    press.vk = (Uint16)vk;
    press.extended = (event->flags & LLKHF_EXTENDED) != 0;
    press.shift = (mods & kModShift) != 0;
    press.capsLock = (GetKeyState(VK_CAPITAL) & 1) != 0;
    press.otherControl = (mods & (kModCtrl | kModAlt | kModWin)) != 0;

    TargetApp app;
    app.browser = g.foreground.browser;

    // Experiment: one lane. Take every key out of the stream and put back, in
    // order and all as injected events, either its correction or the key
    // itself, so the application never has to merge typed keys with injected
    // ones.
    if (vReinjectAllKeys) {
        g.sink.setDeferring(true);
        bool transformed = g.translator.keyDown(press, app);
        if (transformed) {
            g.keysTransformed++;
        } else {
            g.sink.key(press.vk, press.extended);
            g.sink.flush();
        }
        g.sink.setDeferring(false);
        return true;
    }

    // A correction for an earlier key is still parked (or going out right
    // now), and this key is already ahead of it in the system's input stream:
    // it was typed in the instant between our callback returning and the
    // correction being sent. Letting it through would put it in front of the
    // correction. So send what is parked, take this key out of the stream, and
    // put its result back in behind: the correction, or the key itself.
    bool raced = g.sink.hasPending();
    if (raced) {
        g.keysRaced++;
        g.sink.sendPending();
    }

    // Normally the events are only parked here and sent right after this
    // callback returns (see SendInputSink::setDeferring for why).
    g.sink.setDeferring(!raced && vInjectInsideHook == 0);
    bool consumed = g.translator.keyDown(press, app);
    g.sink.setDeferring(false);

    if (consumed) {
        g.keysTransformed++;
        return true;
    }
    if (raced) {
        g.sink.key(press.vk, press.extended);
        g.sink.flush();
        return true;
    }
    return false;
}

LRESULT CALLBACK keyboardProc(int code, WPARAM wParam, LPARAM lParam) {
    if (code != HC_ACTION)
        return CallNextHookEx(NULL, code, wParam, lParam);

    g.lastHookTick.store(GetTickCount());
    const KBDLLHOOKSTRUCT* event = (const KBDLLHOOKSTRUCT*)lParam;

    // Our own output coming back through the hook.
    if ((event->flags & LLKHF_INJECTED) && event->dwExtraInfo == kInjectedMarker)
        return CallNextHookEx(NULL, code, wParam, lParam);

    LARGE_INTEGER begin, end, frequency;
    QueryPerformanceCounter(&begin);

    bool down = (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN);
    bool swallow = handleKey(event, down);

    QueryPerformanceCounter(&end);
    QueryPerformanceFrequency(&frequency);
    uint32_t elapsedUs = (uint32_t)(((end.QuadPart - begin.QuadPart) * 1000000) / frequency.QuadPart);
    if (elapsedUs > g.slowestCallbackUs.load())
        g.slowestCallbackUs.store(elapsedUs);
    if (elapsedUs > kSlowCallbackUs)
        g.reinstallRequested = true;

    if (swallow)
        return 1;
    return CallNextHookEx(NULL, code, wParam, lParam);
}

LRESULT CALLBACK mouseProc(int code, WPARAM wParam, LPARAM lParam) {
    if (code == HC_ACTION) {
        g.lastHookTick.store(GetTickCount());
        // A click moves the caret: the word in progress is over.
        if (wParam == WM_LBUTTONDOWN || wParam == WM_RBUTTONDOWN || wParam == WM_MBUTTONDOWN) {
            g.hotkeyArmed = false;
            g.translator.newSession();
        }
    }
    return CallNextHookEx(NULL, code, wParam, lParam);
}

void CALLBACK foregroundProc(HWINEVENTHOOK, DWORD, HWND window, LONG idObject, LONG, DWORD, DWORD) {
    if (idObject == OBJID_WINDOW)
        refreshForeground(window);
}

HMODULE ownModule() {
    HMODULE module = NULL;
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                       (LPCWSTR)&keyboardProc, &module);
    return module;
}

bool installHooks() {
    HMODULE module = ownModule();
    g.keyboardHook = SetWindowsHookExW(WH_KEYBOARD_LL, keyboardProc, module, 0);
    g.mouseHook = SetWindowsHookExW(WH_MOUSE_LL, mouseProc, module, 0);
    g.lastHookTick.store(GetTickCount());
    return g.keyboardHook != NULL;
}

void removeHooks() {
    if (g.keyboardHook) { UnhookWindowsHookEx(g.keyboardHook); g.keyboardHook = NULL; }
    if (g.mouseHook)    { UnhookWindowsHookEx(g.mouseHook);    g.mouseHook = NULL; }
}

// Windows drops a low-level hook silently when its callback overruns, and after
// some session transitions. There is no notification, so look for the symptom:
// the system has seen input that neither hook was called for.
void watchdog() {
    bool reinstall = g.reinstallRequested;
    if (!reinstall && !g.foreground.elevated) {
        LASTINPUTINFO last;
        last.cbSize = sizeof last;
        if (GetLastInputInfo(&last)) {
            LONG silence = (LONG)(last.dwTime - g.lastHookTick.load());
            reinstall = silence > (LONG)kHookSilenceMs;
        }
    }
    if (!reinstall)
        return;

    g.reinstallRequested = false;
    removeHooks();
    installHooks();
    // Keys typed while the hook was gone never reached the engine, so its idea
    // of the current word is stale.
    g.translator.newSession();
    g.hookReinstalls++;
}

DWORD WINAPI hookThread(LPVOID) {
    // Force the message queue into existence before anyone posts to it.
    MSG message;
    PeekMessageW(&message, NULL, WM_USER, WM_USER, PM_NOREMOVE);

    g.translator.init();
    g.sink.setWake([] { PostThreadMessageW(GetCurrentThreadId(), WM_KEY84_SEND, 0, 0); });
    bool installed = installHooks();
    if (installed) {
        g.foregroundHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, NULL,
                                           foregroundProc, 0, 0, WINEVENT_OUTOFCONTEXT);
        g.running.store(true);
        refreshForeground(GetForegroundWindow());
    }
    SetEvent(g.startedEvent);
    if (!installed)
        return 1;

    UINT_PTR timer = SetTimer(NULL, 0, kWatchdogPeriodMs, NULL);

    while (GetMessageW(&message, NULL, 0, 0) > 0) {
        if (message.hwnd == NULL) {
            if (message.message == WM_KEY84_NEW_SESSION) {
                onTableCodeChange();
                g.translator.newSession();
                continue;
            }
            if (message.message == WM_KEY84_REFRESH_FOREGROUND) {
                refreshForeground(GetForegroundWindow());
                continue;
            }
            if (message.message == WM_KEY84_SEND) {
                g.sink.sendPending();
                continue;
            }
            if (message.message == WM_KEY84_BARRIER) {
                // Posted messages are handled in order, so every correction
                // parked before this was posted has been sent by now.
                g.sink.sendPending();
                SetEvent(g.barrierEvent);
                continue;
            }
            if (message.message == WM_KEY84_RESET) {
                g.translator.init();
                SetEvent(g.resetEvent);
                continue;
            }
            if (message.message == WM_TIMER) {
                watchdog();
                continue;
            }
        }
        DispatchMessageW(&message);
    }

    KillTimer(NULL, timer);
    if (g.foregroundHook) { UnhookWinEvent(g.foregroundHook); g.foregroundHook = NULL; }
    removeHooks();
    g.running.store(false);
    publishState();
    return 0;
}

struct Option { const char* name; int* value; };

const Option kOptions[] = {
    {"vLanguage", &vLanguage}, {"vInputType", &vInputType}, {"vFreeMark", &vFreeMark},
    {"vCodeTable", &vCodeTable}, {"vSwitchKeyStatus", &vSwitchKeyStatus},
    {"vCheckSpelling", &vCheckSpelling}, {"vUseModernOrthography", &vUseModernOrthography},
    {"vQuickTelex", &vQuickTelex}, {"vRestoreIfWrongSpelling", &vRestoreIfWrongSpelling},
    {"vFixRecommendBrowser", &vFixRecommendBrowser}, {"vUseMacro", &vUseMacro},
    {"vUseMacroInEnglishMode", &vUseMacroInEnglishMode}, {"vAutoCapsMacro", &vAutoCapsMacro},
    {"vUseSmartSwitchKey", &vUseSmartSwitchKey}, {"vUpperCaseFirstChar", &vUpperCaseFirstChar},
    {"vAllowConsonantZFWJ", &vAllowConsonantZFWJ}, {"vQuickStartConsonant", &vQuickStartConsonant},
    {"vQuickEndConsonant", &vQuickEndConsonant}, {"vAutoDetectEnglish", &vAutoDetectEnglish},
    {"vSendKeyStepByStep", &vSendKeyStepByStep}, {"vFixWebContentEditor", &vFixWebContentEditor},
    {"vInjectInsideHook", &vInjectInsideHook}, {"vReinjectAllKeys", &vReinjectAllKeys},
};

int* findOption(const char* name) {
    if (!name)
        return NULL;
    for (const Option& option : kOptions) {
        if (strcmp(option.name, name) == 0)
            return option.value;
    }
    return NULL;
}

bool readWholeFile(const wchar_t* path, std::vector<BYTE>& out) {
    if (!path)
        return false;
    HANDLE file = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING,
                              FILE_ATTRIBUTE_NORMAL, NULL);
    if (file == INVALID_HANDLE_VALUE)
        return false;
    LARGE_INTEGER size;
    bool ok = GetFileSizeEx(file, &size) && size.QuadPart > 0 && size.QuadPart < (64 << 20);
    if (ok) {
        out.resize((size_t)size.QuadPart);
        DWORD read = 0;
        ok = ReadFile(file, out.data(), (DWORD)out.size(), &read, NULL) && read == out.size();
    }
    CloseHandle(file);
    return ok;
}

void postToHookThread(UINT message) {
    if (g.running.load() && g.threadId)
        PostThreadMessageW(g.threadId, message, 0, 0);
}

} // namespace

// ---------------------------------------------------------------------------
// C interface
// ---------------------------------------------------------------------------

extern "C" {

KEY84_API int key84_load_dictionaries(const wchar_t* englishWordsPath, const wchar_t* vietTelexPath) {
    std::vector<BYTE> english, viet;
    if (!readWholeFile(englishWordsPath, english) || !readWholeFile(vietTelexPath, viet))
        return 0;
    initEnglishDict((const Byte*)english.data(), (int)english.size());
    initVietByTelexDict((const Byte*)viet.data(), (int)viet.size());
    return isEnglishDictReady() ? 1 : 0;
}

KEY84_API int key84_start(void) {
    if (g.running.load())
        return 1;
    if (g.thread) { // a previous attempt that failed or has ended
        WaitForSingleObject(g.thread, INFINITE);
        CloseHandle(g.thread);
        g.thread = NULL;
    }
    if (!g.startedEvent)
        g.startedEvent = CreateEventW(NULL, TRUE, FALSE, NULL);
    if (!g.resetEvent)
        g.resetEvent = CreateEventW(NULL, FALSE, FALSE, NULL);
    if (!g.barrierEvent)
        g.barrierEvent = CreateEventW(NULL, FALSE, FALSE, NULL);
    ResetEvent(g.startedEvent);

    g.thread = CreateThread(NULL, 0, hookThread, NULL, 0, &g.threadId);
    if (!g.thread)
        return 0;
    // Typing latency is this thread's latency.
    SetThreadPriority(g.thread, THREAD_PRIORITY_ABOVE_NORMAL);
    WaitForSingleObject(g.startedEvent, INFINITE);
    return g.running.load() ? 1 : 0;
}

KEY84_API void key84_stop(void) {
    if (!g.thread)
        return;
    if (g.running.load())
        PostThreadMessageW(g.threadId, WM_QUIT, 0, 0);
    WaitForSingleObject(g.thread, INFINITE);
    CloseHandle(g.thread);
    g.thread = NULL;
    g.threadId = 0;
}

KEY84_API int key84_is_running(void) {
    return g.running.load() ? 1 : 0;
}

KEY84_API void key84_reset_session(void) {
    if (!g.running.load() || !g.threadId || !g.resetEvent)
        return;
    ResetEvent(g.resetEvent);
    if (PostThreadMessageW(g.threadId, WM_KEY84_RESET, 0, 0))
        WaitForSingleObject(g.resetEvent, 2000);
}

KEY84_API void key84_flush(void) {
    if (!g.running.load() || !g.threadId || !g.barrierEvent)
        return;
    ResetEvent(g.barrierEvent);
    if (PostThreadMessageW(g.threadId, WM_KEY84_BARRIER, 0, 0))
        WaitForSingleObject(g.barrierEvent, 2000);
}

KEY84_API int key84_set_option(const char* name, int value) {
    int* option = findOption(name);
    if (!option)
        return 0;
    if (*option != value) {
        *option = value;
        // An option change invalidates the word in progress; let the hook
        // thread, which owns the engine, drop it.
        postToHookThread(WM_KEY84_NEW_SESSION);
    }
    return 1;
}

KEY84_API int key84_get_option(const char* name) {
    int* option = findOption(name);
    return option ? *option : -1;
}

KEY84_API void key84_set_switch_key_capture(int active) {
    g.switchKeyCapture.store(active != 0);
}

KEY84_API void key84_set_excluded_apps(const wchar_t* exeNames) {
    {
        std::lock_guard<std::mutex> guard(g.lock);
        g.excludedApps = key84::parseExeList(exeNames);
    }
    postToHookThread(WM_KEY84_REFRESH_FOREGROUND);
}

KEY84_API int key84_get_state(void) {
    return g.state.load();
}

KEY84_API void key84_set_notify_window(void* hwnd, unsigned int message) {
    g.notifyMessage.store(message);
    g.notifyWindow.store((HWND)hwnd);
}

KEY84_API int key84_get_foreground_app(wchar_t* buffer, int capacity) {
    if (!buffer || capacity <= 0)
        return 0;
    std::lock_guard<std::mutex> guard(g.lock);
    int length = (int)g.foregroundExe.size();
    if (length > capacity - 1)
        length = capacity - 1;
    memcpy(buffer, g.foregroundExe.data(), (size_t)length * sizeof(wchar_t));
    buffer[length] = L'\0';
    return length;
}

KEY84_API void key84_smart_switch_load(const uint8_t* data, int size) {
    // The engine's reader trusts its input; check the layout before handing
    // over a file that may have been truncated or edited by hand.
    // Layout: u16 count, then per entry: u8 length, name bytes, u8 language.
    bool valid = (data != NULL && size >= 2);
    if (valid) {
        int count = data[0] | (data[1] << 8);
        int cursor = 2;
        for (int i = 0; i < count && valid; i++) {
            if (cursor >= size) { valid = false; break; }
            cursor += 1 + data[cursor] + 1;
            if (cursor > size) valid = false;
        }
    }
    std::lock_guard<std::mutex> guard(g.lock);
    if (valid)
        initSmartSwitchKey((const Byte*)data, size);
    else
        initSmartSwitchKey(NULL, 0);
}

KEY84_API int key84_smart_switch_save(uint8_t* buffer, int capacity) {
    std::lock_guard<std::mutex> guard(g.lock);
    std::vector<Byte> data;
    getSmartSwitchKeySaveData(data);
    if (buffer && capacity >= (int)data.size() && !data.empty())
        memcpy(buffer, data.data(), data.size());
    return (int)data.size();
}

KEY84_API void key84_get_stats(key84_stats* stats) {
    if (!stats || stats->structSize < sizeof(key84_stats))
        return;
    stats->hookReinstalls = g.hookReinstalls.load();
    stats->keysSeen = g.keysSeen.load();
    stats->keysTransformed = g.keysTransformed.load();
    stats->slowestCallbackUs = g.slowestCallbackUs.load();
    stats->keysRaced = (uint32_t)g.keysRaced.load();
}

} // extern "C"

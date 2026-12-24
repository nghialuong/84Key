//
//  hook_test.cpp
//  84Key — Windows host: end-to-end test of Key84Native.dll.
//
//  Opens a window with a plain Win32 EDIT control, starts the real hook, and
//  types the fixture corpus into it as key presses. What the edit control then
//  holds is compared with the expected text. Nothing is modelled: the keyboard
//  hook, the engine, SendInput and the control's own handling of Backspace and
//  Unicode input are all the real thing.
//
//  It needs an interactive desktop on which it can take the foreground. Where
//  that is not available it exits with 77, which CTest reports as "skipped"
//  rather than as a pass.
//
//  Usage: hook_test <core/tests/cases> <core/data>
//

#include <cstdio>
#include <map>
#include <string>
#include <vector>

#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>

#include "Key84Native.h"
#include "fixtures.h"

namespace {

const int kSkipped = 77;
const UINT WM_KEY84_NOTIFY = WM_APP + 84;
// Typed after each case with 84Key's own marker, so the hook ignores it and the
// engine never sees it. Input is delivered in order: once this arrives, every
// key before it has been applied.
const WORD kSentinelKey = VK_F24;

HWND g_window = NULL;
HWND g_edit = NULL;
WNDPROC g_editProc = NULL;
bool g_sentinelSeen = false;
int g_languageNotified = -1;
int g_pass = 0, g_fail = 0;

LRESULT CALLBACK editProc(HWND hwnd, UINT message, WPARAM wParam, LPARAM lParam) {
    if (message == WM_KEYDOWN && wParam == kSentinelKey) {
        g_sentinelSeen = true;
        return 0;
    }
    return CallWindowProcW(g_editProc, hwnd, message, wParam, lParam);
}

LRESULT CALLBACK windowProc(HWND hwnd, UINT message, WPARAM wParam, LPARAM lParam) {
    if (message == WM_KEY84_NOTIFY && wParam == KEY84_NOTIFY_LANGUAGE)
        g_languageNotified = (int)lParam;
    if (message == WM_SETFOCUS && g_edit)
        SetFocus(g_edit);
    return DefWindowProcW(hwnd, message, wParam, lParam);
}

void pump() {
    MSG message;
    while (PeekMessageW(&message, NULL, 0, 0, PM_REMOVE)) {
        TranslateMessage(&message);
        DispatchMessageW(&message);
    }
}

void pumpFor(DWORD milliseconds) {
    DWORD until = GetTickCount() + milliseconds;
    while ((LONG)(until - GetTickCount()) > 0) {
        pump();
        Sleep(1);
    }
}

void pushKey(std::vector<INPUT>& inputs, WORD vk, bool up, ULONG_PTR extraInfo = 0) {
    INPUT input;
    ZeroMemory(&input, sizeof input);
    input.type = INPUT_KEYBOARD;
    input.ki.wVk = vk;
    input.ki.wScan = (WORD)MapVirtualKeyW(vk, MAPVK_VK_TO_VSC);
    input.ki.dwFlags = up ? KEYEVENTF_KEYUP : 0;
    input.ki.dwExtraInfo = extraInfo;
    inputs.push_back(input);
}

// One SendInput call per key event: a key press must go through the hook and
// have its replacement injected before the next one is sent, as with a real
// keyboard.
void send(std::vector<INPUT>& inputs) {
    for (INPUT& input : inputs)
        SendInput(1, &input, sizeof(INPUT));
    inputs.clear();
}

// Wait until everything typed so far has reached the edit control.
bool settle() {
    // First let 84Key send any correction it has parked for after the hook
    // callback; otherwise the sentinel, which the hook ignores, would overtake it.
    key84_flush();
    g_sentinelSeen = false;
    std::vector<INPUT> inputs;
    pushKey(inputs, kSentinelKey, false, KEY84_INJECTED_MARKER);
    pushKey(inputs, kSentinelKey, true, KEY84_INJECTED_MARKER);
    send(inputs);
    DWORD until = GetTickCount() + 3000;
    while (!g_sentinelSeen && (LONG)(until - GetTickCount()) > 0) {
        pump();
        if (!g_sentinelSeen) Sleep(1);
    }
    pump();
    return g_sentinelSeen;
}

struct Stroke { WORD vk; bool shift; };

// ASCII character -> key on the US layout, which is what the fixtures assume.
bool strokeFor(char ch, Stroke& out) {
    static const std::map<char, Stroke> punctuation = {
        {' ', {VK_SPACE, false}},
        {'`', {VK_OEM_3, false}}, {'~', {VK_OEM_3, true}},
        {'-', {VK_OEM_MINUS, false}}, {'_', {VK_OEM_MINUS, true}},
        {'=', {VK_OEM_PLUS, false}}, {'+', {VK_OEM_PLUS, true}},
        {'[', {VK_OEM_4, false}}, {'{', {VK_OEM_4, true}},
        {']', {VK_OEM_6, false}}, {'}', {VK_OEM_6, true}},
        {'\\', {VK_OEM_5, false}}, {'|', {VK_OEM_5, true}},
        {';', {VK_OEM_1, false}}, {':', {VK_OEM_1, true}},
        {'\'', {VK_OEM_7, false}}, {'"', {VK_OEM_7, true}},
        {',', {VK_OEM_COMMA, false}}, {'<', {VK_OEM_COMMA, true}},
        {'.', {VK_OEM_PERIOD, false}}, {'>', {VK_OEM_PERIOD, true}},
        {'/', {VK_OEM_2, false}}, {'?', {VK_OEM_2, true}},
        {'!', {'1', true}}, {'@', {'2', true}}, {'#', {'3', true}}, {'$', {'4', true}},
        {'%', {'5', true}}, {'^', {'6', true}}, {'&', {'7', true}}, {'*', {'8', true}},
        {'(', {'9', true}}, {')', {'0', true}},
    };
    if (ch >= 'a' && ch <= 'z') { out = Stroke{(WORD)(ch - 'a' + 'A'), false}; return true; }
    if (ch >= 'A' && ch <= 'Z') { out = Stroke{(WORD)ch, true}; return true; }
    if (ch >= '0' && ch <= '9') { out = Stroke{(WORD)ch, false}; return true; }
    std::map<char, Stroke>::const_iterator it = punctuation.find(ch);
    if (it == punctuation.end()) return false;
    out = it->second;
    return true;
}

void typeKeys(const std::string& keys) {
    std::vector<INPUT> inputs;
    for (size_t i = 0; i < keys.size(); i++) {
        if (keys.compare(i, 4, "{BS}") == 0) {
            pushKey(inputs, VK_BACK, false);
            pushKey(inputs, VK_BACK, true);
            i += 3;
        } else {
            Stroke stroke;
            if (!strokeFor(keys[i], stroke)) continue;
            if (stroke.shift) pushKey(inputs, VK_LSHIFT, false);
            pushKey(inputs, stroke.vk, false);
            pushKey(inputs, stroke.vk, true);
            if (stroke.shift) pushKey(inputs, VK_LSHIFT, true);
        }
        send(inputs);
    }
}

std::string editText() {
    int length = GetWindowTextLengthW(g_edit);
    std::wstring wide((size_t)length + 1, L'\0');
    length = GetWindowTextW(g_edit, &wide[0], length + 1);
    wide.resize((size_t)length);
    if (wide.empty()) return std::string();
    int size = WideCharToMultiByte(CP_UTF8, 0, wide.data(), (int)wide.size(), NULL, 0, NULL, NULL);
    std::string out((size_t)size, '\0');
    WideCharToMultiByte(CP_UTF8, 0, wide.data(), (int)wide.size(), &out[0], size, NULL, NULL);
    return out;
}

void clearEdit() {
    SetWindowTextW(g_edit, L"");
    key84_reset_session();
}

// Type `keys` into the empty edit control and return its text.
bool typed(const std::string& keys, std::string& result) {
    clearEdit();
    typeKeys(keys);
    bool settled = settle();
    result = fixtures::rstrip(editText());
    return settled;
}

void check(bool ok, const char* what) {
    printf("  [%s] %s\n", ok ? "PASS" : "FAIL", what);
    ok ? g_pass++ : g_fail++;
}

bool takeForeground() {
    for (int attempt = 0; attempt < 5; attempt++) {
        // Windows only lets a process take the foreground right after it has
        // received input; a tap on Alt satisfies that.
        std::vector<INPUT> inputs;
        pushKey(inputs, VK_MENU, false, KEY84_INJECTED_MARKER);
        pushKey(inputs, VK_MENU, true, KEY84_INJECTED_MARKER);
        send(inputs);
        ShowWindow(g_window, SW_SHOWNORMAL);
        BringWindowToTop(g_window);
        SetForegroundWindow(g_window);
        SetFocus(g_edit);
        pumpFor(200);
        if (GetForegroundWindow() == g_window && GetFocus() == g_edit)
            return true;
    }
    return false;
}

void runFixtures(const std::vector<fixtures::Case>& cases, const char* modeName, int stepByStep) {
    key84_set_option("vSendKeyStepByStep", stepByStep);
    int before = g_fail;
    for (const fixtures::Case& c : cases) {
        key84_set_option("vLanguage", 1);
        key84_set_option("vCodeTable", 0);
        key84_set_option("vInputType", c.inputType);
        key84_set_option("vAutoDetectEnglish", c.detectEnglish);
        key84_set_option("vUseModernOrthography", c.modernOrthography);
        key84_set_option("vCheckSpelling", c.checkSpelling);

        std::string got;
        bool settled = typed(c.keys, got);
        if (settled && got == c.expected) {
            g_pass++;
        } else {
            g_fail++;
            printf("  [FAIL] %s [%s]  \"%s\" -> \"%s\"  (expect \"%s\")%s\n",
                   c.where.c_str(), modeName, c.keys.c_str(), got.c_str(), c.expected.c_str(),
                   settled ? "" : "  — input never settled");
        }
    }
    printf("  %-14s %d fixtures, %d failed\n", modeName, (int)cases.size(), g_fail - before);
    key84_set_option("vSendKeyStepByStep", 0);
}

void resetOptions() {
    key84_set_option("vLanguage", 1);
    key84_set_option("vCodeTable", 0);
    key84_set_option("vInputType", 0);
    key84_set_option("vAutoDetectEnglish", 0);
    key84_set_option("vUseModernOrthography", 1);
    key84_set_option("vCheckSpelling", 1);
    key84_set_option("vUseSmartSwitchKey", 0);
}

void runHostChecks() {
    printf("\n== Host behaviour ==\n");
    std::string got;
    resetOptions();

    // Shift held while a correction is injected must not change the result.
    typed("VIEEJT NAM", got);
    check(got == "VI\xE1\xBB\x86T NAM", "typing in capitals with Shift held");

    // A word break that makes the engine restore the word also makes it retype
    // the break key from its key code. Found on a real machine: typing the path
    // C:\Users\name produced C:\Users`name, because the key-code table had the
    // backslash, quote and backquote keys rotated.
    key84_set_option("vAutoDetectEnglish", 1);
    typed("Users\\a", got);
    check(got == "Users\\a", "a backslash that ends a restored word is typed as a backslash");
    typed("Users'a", got);
    check(got == "Users'a", "a quote that ends a restored word is typed as a quote");
    typed("Users`a", got);
    check(got == "Users`a", "a backquote that ends a restored word is typed as a backquote");
    typed("C:\\Users\\nghialuong\\notes.txt", got);
    check(got == "C:\\Users\\nghialuong\\notes.txt", "a Windows path is typed as it is");
    key84_set_option("vAutoDetectEnglish", 0);

    // Modifier-only hotkey: Ctrl+Shift pressed and released, nothing in between.
    key84_set_option("vSwitchKeyStatus", 0x9FF);
    g_languageNotified = -1;
    {
        std::vector<INPUT> inputs;
        pushKey(inputs, VK_LCONTROL, false);
        pushKey(inputs, VK_LSHIFT, false);
        pushKey(inputs, VK_LSHIFT, true);
        pushKey(inputs, VK_LCONTROL, true);
        send(inputs);
        settle();
    }
    check(key84_get_option("vLanguage") == 0, "Ctrl+Shift switches to English");
    check(g_languageNotified == 0, "the switch is reported to the notify window");
    typed("vieejt", got);
    check(got == "vieejt", "English mode types the keys as they are");

    // The same modifiers used as part of a shortcut must not switch.
    {
        std::vector<INPUT> inputs;
        pushKey(inputs, VK_LCONTROL, false);
        pushKey(inputs, VK_LSHIFT, false);
        pushKey(inputs, VK_F23, false);
        pushKey(inputs, VK_F23, true);
        pushKey(inputs, VK_LSHIFT, true);
        pushKey(inputs, VK_LCONTROL, true);
        send(inputs);
        settle();
    }
    check(key84_get_option("vLanguage") == 0, "Ctrl+Shift+<key> does not switch");

    // Hotkey with a key: Ctrl+Alt+F22.
    key84_set_option("vSwitchKeyStatus", 0x300 | VK_F22);
    {
        std::vector<INPUT> inputs;
        pushKey(inputs, VK_LCONTROL, false);
        pushKey(inputs, VK_LMENU, false);
        pushKey(inputs, VK_F22, false);
        pushKey(inputs, VK_F22, true);
        pushKey(inputs, VK_LMENU, true);
        pushKey(inputs, VK_LCONTROL, true);
        send(inputs);
        settle();
    }
    check(key84_get_option("vLanguage") == 1, "Ctrl+Alt+F22 switches back to Vietnamese");

    // While the recorder is capturing, the hotkey is inert.
    key84_set_switch_key_capture(1);
    {
        std::vector<INPUT> inputs;
        pushKey(inputs, VK_LCONTROL, false);
        pushKey(inputs, VK_LMENU, false);
        pushKey(inputs, VK_F22, false);
        pushKey(inputs, VK_F22, true);
        pushKey(inputs, VK_LMENU, true);
        pushKey(inputs, VK_LCONTROL, true);
        send(inputs);
        settle();
    }
    key84_set_switch_key_capture(0);
    check(key84_get_option("vLanguage") == 1, "the hotkey is ignored while a shortcut is being recorded");
    key84_set_option("vSwitchKeyStatus", 0x9FF);

    // Excluded application: this test's own executable.
    wchar_t self[260];
    int length = key84_get_foreground_app(self, 260);
    check(length > 0, "the foreground executable is known");
    key84_set_excluded_apps(self);
    pumpFor(100);
    typed("vieejt", got);
    check(got == "vieejt" && (key84_get_state() & KEY84_STATE_PAUSED_EXCLUDED),
          "an excluded application is left alone and reported as paused");
    key84_set_excluded_apps(L"");
    pumpFor(100);
    typed("vieejt", got);
    check(got == "vi\xE1\xBB\x87t" && !(key84_get_state() & KEY84_STATE_PAUSED_EXCLUDED),
          "typing resumes when the exclusion is removed");

    // Password edit controls are never transformed.
    HWND password = CreateWindowExW(0, L"EDIT", L"", WS_CHILD | WS_VISIBLE | WS_BORDER | ES_PASSWORD,
                                    10, 220, 300, 24, g_window, NULL, GetModuleHandleW(NULL), NULL);
    SetFocus(password);
    pumpFor(50);
    key84_reset_session();
    typeKeys("vieejt");
    pumpFor(200);
    wchar_t secret[32];
    GetWindowTextW(password, secret, 32);
    check(wcscmp(secret, L"vieejt") == 0 && (key84_get_state() & KEY84_STATE_PAUSED_PASSWORD),
          "a password field receives the keys untouched");
    SetFocus(g_edit);
    DestroyWindow(password);
    pumpFor(50);
    typed("vieejt", got);
    check(got == "vi\xE1\xBB\x87t", "typing resumes after leaving the password field");

    key84_stats stats;
    stats.structSize = sizeof stats;
    key84_get_stats(&stats);
    printf("  keys seen %llu, transformed %llu, raced %u, slowest callback %u us, hook reinstalls %u\n",
           (unsigned long long)stats.keysSeen, (unsigned long long)stats.keysTransformed, stats.keysRaced,
           stats.slowestCallbackUs, stats.hookReinstalls);
    check(stats.keysSeen > 0 && stats.keysTransformed > 0, "the hook counted the keys it handled");
    check(stats.hookReinstalls == 0, "the hook was never dropped");
    check(stats.slowestCallbackUs < 100000, "no hook callback came near the system timeout");
}

} // namespace

int main(int argc, char** argv) {
    if (argc < 3) {
        fprintf(stderr, "usage: hook_test <cases dir> <data dir>\n");
        return 2;
    }
    setvbuf(stdout, NULL, _IONBF, 0);
    std::string casesDir = argv[1], dataDir = argv[2];

    int skippedLines = 0;
    std::vector<fixtures::Case> cases = fixtures::load(casesDir, skippedLines);
    if (cases.size() < 50) {
        fprintf(stderr, "only %d fixtures found in %s\n", (int)cases.size(), casesDir.c_str());
        return 2;
    }

    std::wstring wideData(dataDir.begin(), dataDir.end());
    if (!key84_load_dictionaries((wideData + L"\\english_words.dat").c_str(),
                                 (wideData + L"\\viet_telex.dat").c_str())) {
        fprintf(stderr, "cannot load the dictionaries from %s\n", dataDir.c_str());
        return 2;
    }

    WNDCLASSW windowClass;
    ZeroMemory(&windowClass, sizeof windowClass);
    windowClass.lpfnWndProc = windowProc;
    windowClass.hInstance = GetModuleHandleW(NULL);
    windowClass.lpszClassName = L"Key84HookTest";
    windowClass.hCursor = LoadCursorW(NULL, IDC_ARROW);
    RegisterClassW(&windowClass);
    g_window = CreateWindowExW(WS_EX_TOPMOST, L"Key84HookTest", L"84Key hook test",
                               WS_OVERLAPPEDWINDOW, 100, 100, 640, 320,
                               NULL, NULL, windowClass.hInstance, NULL);
    g_edit = CreateWindowExW(0, L"EDIT", L"", WS_CHILD | WS_VISIBLE | WS_BORDER | ES_MULTILINE | ES_AUTOVSCROLL,
                             10, 10, 600, 200, g_window, NULL, windowClass.hInstance, NULL);
    if (!g_window || !g_edit) {
        fprintf(stderr, "cannot create the test window (no desktop?)\n");
        return kSkipped;
    }
    g_editProc = (WNDPROC)SetWindowLongPtrW(g_edit, GWLP_WNDPROC, (LONG_PTR)editProc);

    if (!key84_start()) {
        fprintf(stderr, "key84_start failed: the keyboard hook could not be installed\n");
        return 1;
    }
    key84_set_notify_window(g_window, WM_KEY84_NOTIFY);

    if (!takeForeground() || !settle()) {
        fprintf(stderr, "SKIPPED: this session has no interactive desktop the test can type into\n");
        key84_stop();
        return kSkipped;
    }

    resetOptions();
    printf("== %d fixtures typed into a Win32 EDIT control through the real hook ==\n", (int)cases.size());
    runFixtures(cases, "batch", 0);
    runFixtures(cases, "step-by-step", 1);
    runHostChecks();

    key84_stop();
    check(!key84_is_running(), "the hook stops cleanly");

    printf("\n%d passed, %d failed\n", g_pass, g_fail);
    return g_fail == 0 ? 0 : 1;
}

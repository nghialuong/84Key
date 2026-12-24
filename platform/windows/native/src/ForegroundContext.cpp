//
//  ForegroundContext.cpp
//  84Key — Windows host.
//

#include "ForegroundContext.h"

#include <algorithm>
#include <cwctype>

namespace key84 {

namespace {

// Chromium- and Gecko-based browsers. "browser.exe" is Cốc Cốc.
const wchar_t* const kBrowsers[] = {
    L"chrome.exe", L"msedge.exe", L"brave.exe", L"firefox.exe", L"opera.exe",
    L"vivaldi.exe", L"browser.exe", L"chromium.exe", L"arc.exe",
};

std::wstring toLower(std::wstring s) {
    std::transform(s.begin(), s.end(), s.begin(),
                   [](wchar_t c) { return (wchar_t)std::towlower(c); });
    return s;
}

// The integrity level of a process token (SECURITY_MANDATORY_*_RID), or 0 when
// it cannot be read.
DWORD integrityLevel(HANDLE process) {
    HANDLE token = NULL;
    if (!OpenProcessToken(process, TOKEN_QUERY, &token))
        return 0;
    DWORD level = 0;
    BYTE buffer[128];
    DWORD size = 0;
    if (GetTokenInformation(token, TokenIntegrityLevel, buffer, sizeof buffer, &size)) {
        TOKEN_MANDATORY_LABEL* label = (TOKEN_MANDATORY_LABEL*)buffer;
        DWORD count = *GetSidSubAuthorityCount(label->Label.Sid);
        if (count > 0)
            level = *GetSidSubAuthority(label->Label.Sid, count - 1);
    }
    CloseHandle(token);
    return level;
}

DWORD ownIntegrityLevel() {
    static DWORD level = integrityLevel(GetCurrentProcess());
    return level;
}

} // namespace

ForegroundInfo describeForeground(HWND window) {
    ForegroundInfo info;
    info.window = window;
    if (!window)
        return info;

    DWORD pid = 0;
    info.threadId = GetWindowThreadProcessId(window, &pid);
    if (pid == 0)
        return info;

    HANDLE process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
    if (!process) {
        // A process we may not even query is one whose input we do not get.
        info.elevated = (GetLastError() == ERROR_ACCESS_DENIED);
        return info;
    }

    wchar_t path[MAX_PATH * 2];
    DWORD length = (DWORD)(sizeof path / sizeof path[0]);
    if (QueryFullProcessImageNameW(process, 0, path, &length)) {
        std::wstring full(path, length);
        size_t slash = full.find_last_of(L"\\/");
        info.exe = toLower(slash == std::wstring::npos ? full : full.substr(slash + 1));
    }

    DWORD theirs = integrityLevel(process);
    DWORD ours = ownIntegrityLevel();
    info.elevated = (theirs != 0 && ours != 0 && theirs > ours &&
                     theirs >= SECURITY_MANDATORY_HIGH_RID);
    CloseHandle(process);

    for (const wchar_t* browser : kBrowsers) {
        if (info.exe == browser) {
            info.browser = true;
            break;
        }
    }
    return info;
}

bool isPasswordFieldFocused(DWORD threadId) {
    if (threadId == 0)
        return false;
    GUITHREADINFO gui;
    ZeroMemory(&gui, sizeof gui);
    gui.cbSize = sizeof gui;
    if (!GetGUIThreadInfo(threadId, &gui) || !gui.hwndFocus)
        return false;

    wchar_t className[32];
    if (GetClassNameW(gui.hwndFocus, className, 32) == 0)
        return false;
    if (_wcsicmp(className, L"Edit") != 0)
        return false;
    return (GetWindowLongPtrW(gui.hwndFocus, GWL_STYLE) & ES_PASSWORD) != 0;
}

std::vector<std::wstring> parseExeList(const wchar_t* list) {
    std::vector<std::wstring> out;
    if (!list)
        return out;
    std::wstring all(list), item;
    for (size_t i = 0; i <= all.size(); i++) {
        if (i == all.size() || all[i] == L'|') {
            size_t a = item.find_first_not_of(L" \t");
            size_t b = item.find_last_not_of(L" \t");
            if (a != std::wstring::npos)
                out.push_back(toLower(item.substr(a, b - a + 1)));
            item.clear();
        } else {
            item.push_back(all[i]);
        }
    }
    return out;
}

} // namespace key84

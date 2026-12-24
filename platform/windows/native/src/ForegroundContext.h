//
//  ForegroundContext.h
//  84Key — Windows host: what is known about the window receiving the keys.
//

#ifndef KEY84_FOREGROUND_CONTEXT_H
#define KEY84_FOREGROUND_CONTEXT_H

#include <string>
#include <vector>

#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>

namespace key84 {

struct ForegroundInfo {
    HWND window = NULL;
    DWORD threadId = 0;
    std::wstring exe;        // file name, lower case; empty if it could not be read
    bool elevated = false;   // runs at a higher integrity level than 84Key
    bool browser = false;
};

// Describe the process that owns `window`.
ForegroundInfo describeForeground(HWND window);

// True when the control with keyboard focus in `threadId` is a Win32 password
// edit. Web and UWP password fields are not visible this way; those are a known
// gap, and the reason this is described as best-effort.
bool isPasswordFieldFocused(DWORD threadId);

// Split a '|'-separated list of executable names into lower-case entries.
std::vector<std::wstring> parseExeList(const wchar_t* list);

} // namespace key84

#endif // KEY84_FOREGROUND_CONTEXT_H

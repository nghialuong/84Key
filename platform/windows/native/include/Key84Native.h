//
//  Key84Native.h
//  84Key — Windows host: flat C interface of Key84Native.dll.
//
//  The DLL owns the Vietnamese typing engine, the low-level keyboard hook and
//  the SendInput output path. The application (WPF) only starts and stops it,
//  pushes option values and listens for state changes. No keystroke or typed
//  text ever crosses this interface, and none is logged or stored.
//
//  All functions may be called from any thread unless noted. Strings are
//  NUL-terminated; wide strings are UTF-16.
//

#ifndef KEY84_NATIVE_H
#define KEY84_NATIVE_H

#include <stdint.h>
#include <wchar.h>

#ifdef KEY84_NATIVE_EXPORTS
#define KEY84_API __declspec(dllexport)
#else
#define KEY84_API __declspec(dllimport)
#endif

#ifdef __cplusplus
extern "C" {
#endif

// ---- Lifecycle ------------------------------------------------------------

// Load the English and Vietnamese-by-Telex dictionaries used by automatic
// English detection. Returns 1 when the English dictionary is ready. Call
// before key84_start(); safe to call again to reload.
KEY84_API int key84_load_dictionaries(const wchar_t* englishWordsPath, const wchar_t* vietTelexPath);

// Install the keyboard and mouse hooks on a dedicated thread and begin
// processing keys system-wide. Returns 1 on success, 1 if already running,
// 0 if the hooks could not be installed.
KEY84_API int key84_start(void);

// Remove the hooks and stop the thread. Safe to call when not running.
KEY84_API void key84_stop(void);

KEY84_API int key84_is_running(void);

// Forget everything the engine remembers about what was typed, as if 84Key had
// just started. Returns once the hook thread has done so (or immediately when
// not running).
KEY84_API void key84_reset_session(void);

// Return once every correction 84Key has already decided on has been handed to
// Windows. Corrections are sent just after the keyboard hook returns rather
// than inside it, so "the key was processed" and "its correction is on its way"
// are not the same instant; a caller that types and then reads the result (a
// test) needs this in between.
KEY84_API void key84_flush(void);

// 84Key stamps this value into dwExtraInfo of every key event it injects and
// ignores injected events that carry it. Other software that injects keys does
// not use it, so its input is still typed as Vietnamese.
#define KEY84_INJECTED_MARKER 0x38344B59u  /* "84KY" */

// ---- Options --------------------------------------------------------------

// Set an option by the name of its engine global, e.g. "vInputType",
// "vAutoDetectEnglish", "vSwitchKeyStatus". Returns 0 for an unknown name.
//
// vSwitchKeyStatus encodes the VI/EN hotkey: low byte = virtual-key code, or
// 0xFF for a modifier-only combination; bit 8 Ctrl, bit 9 Alt, bit 10 Win,
// bit 11 Shift; 0 = no hotkey.
KEY84_API int key84_set_option(const char* name, int value);

// Read an option back. Returns -1 for an unknown name.
KEY84_API int key84_get_option(const char* name);

// While non-zero the VI/EN hotkey is not matched, so the Settings shortcut
// recorder can capture a new combination without also toggling the language.
KEY84_API void key84_set_switch_key_capture(int active);

// Executables in which 84Key stays out of the way, as file names separated by
// '|', e.g. L"game.exe|bank.exe". Case-insensitive. NULL or L"" clears the list.
KEY84_API void key84_set_excluded_apps(const wchar_t* exeNames);

// ---- State and notifications ---------------------------------------------

// Bits of key84_get_state().
#define KEY84_STATE_RUNNING           0x01
// The foreground window belongs to an elevated (Administrator) process. Windows
// does not deliver its keys to a non-elevated hook, so 84Key cannot type there.
#define KEY84_STATE_PAUSED_ELEVATED   0x02
// The foreground application is on the excluded list.
#define KEY84_STATE_PAUSED_EXCLUDED   0x04
// The focused control is a password field; keys are passed through untouched.
#define KEY84_STATE_PAUSED_PASSWORD   0x08

KEY84_API int key84_get_state(void);

// wParam of the notification message.
#define KEY84_NOTIFY_LANGUAGE  1   // lParam: 1 Vietnamese, 0 English
#define KEY84_NOTIFY_STATE     2   // lParam: key84_get_state()

// Ask for a window message to be posted when the language is switched by the
// hotkey or by smart switching, and when the state bits change. `hwnd` is an
// HWND; pass NULL to stop. Posted, never sent: the hook thread does not wait
// for the application.
KEY84_API void key84_set_notify_window(void* hwnd, unsigned int message);

// File name of the foreground executable, lower case (e.g. L"chrome.exe").
// Returns the number of characters written, excluding the terminator.
KEY84_API int key84_get_foreground_app(wchar_t* buffer, int capacity);

// ---- Smart switching (remember VI/EN per application) --------------------

// Restore the per-application language table saved by key84_smart_switch_save.
KEY84_API void key84_smart_switch_load(const uint8_t* data, int size);

// Serialise the table. Returns the number of bytes needed; writes them only if
// `capacity` is large enough.
KEY84_API int key84_smart_switch_save(uint8_t* buffer, int capacity);

// ---- Diagnostics ----------------------------------------------------------

typedef struct key84_stats {
    uint32_t structSize;          // set to sizeof(key84_stats) before the call
    uint32_t hookReinstalls;      // times the watchdog had to put the hooks back
    uint64_t keysSeen;            // key-down events that reached the hook
    uint64_t keysTransformed;     // of those, how many 84Key replaced
    uint32_t slowestCallbackUs;   // longest hook callback, microseconds
    uint32_t keysRaced;           // keys typed while a correction was still on its way out
} key84_stats;

KEY84_API void key84_get_stats(key84_stats* stats);

#ifdef __cplusplus
}
#endif

#endif // KEY84_NATIVE_H

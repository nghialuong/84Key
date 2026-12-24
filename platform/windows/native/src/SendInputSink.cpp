//
//  SendInputSink.cpp
//  84Key — Windows host.
//

#include "SendInputSink.h"

namespace key84 {

void SendInputSink::push(WORD vk, WORD scan, DWORD flags) {
    INPUT input;
    ZeroMemory(&input, sizeof input);
    input.type = INPUT_KEYBOARD;
    input.ki.wVk = vk;
    input.ki.wScan = scan;
    input.ki.dwFlags = flags;
    input.ki.dwExtraInfo = kInjectedMarker;
    _queue.push_back(input);
}

void SendInputSink::backspace() {
    WORD scan = (WORD)MapVirtualKeyW(VK_BACK, MAPVK_VK_TO_VSC);
    push(VK_BACK, scan, 0);
    push(VK_BACK, scan, KEYEVENTF_KEYUP);
}

void SendInputSink::text(const Uint16* units, int count) {
    // KEYEVENTF_UNICODE delivers a UTF-16 code unit as VK_PACKET, independent
    // of the keyboard layout and of any modifier the user is holding.
    for (int i = 0; i < count; i++) {
        push(0, units[i], KEYEVENTF_UNICODE);
        push(0, units[i], KEYEVENTF_UNICODE | KEYEVENTF_KEYUP);
    }
}

void SendInputSink::key(Uint16 vk, bool extended) {
    WORD scan = (WORD)MapVirtualKeyW(vk, MAPVK_VK_TO_VSC);
    DWORD flags = extended ? KEYEVENTF_EXTENDEDKEY : 0;
    push(vk, scan, flags);
    push(vk, scan, flags | KEYEVENTF_KEYUP);
}

void SendInputSink::selectLeft(int count, bool shiftHeld) {
    WORD shiftScan = (WORD)MapVirtualKeyW(VK_LSHIFT, MAPVK_VK_TO_VSC);
    WORD leftScan = (WORD)MapVirtualKeyW(VK_LEFT, MAPVK_VK_TO_VSC);
    // If the user is already holding Shift (typing a capital), use theirs:
    // pressing and releasing our own would leave Windows believing Shift is up
    // while their finger is still on it.
    if (!shiftHeld)
        push(VK_LSHIFT, shiftScan, 0);
    for (int i = 0; i < count; i++) {
        // Extended, or with Num Lock on Shift+Left is read as the numeric pad's 4.
        push(VK_LEFT, leftScan, KEYEVENTF_EXTENDEDKEY);
        push(VK_LEFT, leftScan, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP);
    }
    if (!shiftHeld)
        push(VK_LSHIFT, shiftScan, KEYEVENTF_KEYUP);
}

void SendInputSink::flush() {
    if (_queue.empty())
        return;
    SendInput((UINT)_queue.size(), _queue.data(), sizeof(INPUT));
    _queue.clear();
}

void SendInputSink::pause(int milliseconds) {
    flush();
    if (milliseconds <= 0)
        return;
    // Not Sleep(): at the default timer resolution it rounds a 2 ms gap up to
    // about 15 ms, and a correction is a dozen such gaps, all spent inside the
    // hook callback. That is slow enough to see while typing, and close enough
    // to LowLevelHooksTimeout for Windows to drop the hook. The gaps are a few
    // milliseconds, so wait them out against the performance counter, giving up
    // the rest of the time slice on each turn.
    LARGE_INTEGER frequency, start, now;
    QueryPerformanceFrequency(&frequency);
    QueryPerformanceCounter(&start);
    LONGLONG ticks = (frequency.QuadPart * milliseconds) / 1000;
    do {
        SwitchToThread();
        QueryPerformanceCounter(&now);
    } while (now.QuadPart - start.QuadPart < ticks);
}

} // namespace key84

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

void SendInputSink::flush() {
    if (_queue.empty())
        return;
    SendInput((UINT)_queue.size(), _queue.data(), sizeof(INPUT));
    _queue.clear();
}

void SendInputSink::pause(int milliseconds) {
    flush();
    if (milliseconds > 0)
        Sleep((DWORD)milliseconds);
}

} // namespace key84

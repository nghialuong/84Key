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

void SendInputSink::send(std::vector<INPUT>& events) {
    if (!events.empty())
        SendInput((UINT)events.size(), events.data(), sizeof(INPUT));
}

void SendInputSink::wait(int milliseconds) {
    if (milliseconds <= 0)
        return;
    // Not Sleep(): at the default timer resolution it rounds a 2 ms gap up to
    // about 15 ms, and a paced correction is a dozen such gaps. The gaps are a
    // few milliseconds, so wait them out against the performance counter,
    // giving up the rest of the time slice on each turn.
    LARGE_INTEGER frequency, start, now;
    QueryPerformanceFrequency(&frequency);
    QueryPerformanceCounter(&start);
    LONGLONG ticks = (frequency.QuadPart * milliseconds) / 1000;
    do {
        SwitchToThread();
        QueryPerformanceCounter(&now);
    } while (now.QuadPart - start.QuadPart < ticks);
}

void SendInputSink::flush() {
    if (_queue.empty())
        return;
    if (_deferring) {
        Batch batch;
        batch.events.swap(_queue);
        _pending.push_back(std::move(batch));
        if (_wake)
            _wake();
        return;
    }
    send(_queue);
    _queue.clear();
}

void SendInputSink::pause(int milliseconds) {
    if (_deferring) {
        if (!_queue.empty()) {
            flush();
            _pending.back().waitAfterMs = milliseconds;
        } else if (!_pending.empty()) {
            _pending.back().waitAfterMs += milliseconds;
        }
        return;
    }
    flush();
    wait(milliseconds);
}

void SendInputSink::sendPending() {
    while (!_pending.empty()) {
        Batch batch = std::move(_pending.front());
        _pending.pop_front();
        _sending = true;
        send(batch.events);
        _sending = false;
        wait(batch.waitAfterMs);
    }
}

} // namespace key84

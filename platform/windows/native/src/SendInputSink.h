//
//  SendInputSink.h
//  84Key — Windows host: delivers the translator's edits with SendInput.
//

#ifndef KEY84_SEND_INPUT_SINK_H
#define KEY84_SEND_INPUT_SINK_H

#include <deque>
#include <vector>

#include "Key84Native.h"
#include "Translator.h"

namespace key84 {

// Stamped into dwExtraInfo of every event 84Key injects, so the hook can tell
// its own output from the user's typing. An event is ours only if it carries
// this value AND the system marked it as injected; hardware drivers are free to
// put anything in dwExtraInfo.
const ULONG_PTR kInjectedMarker = KEY84_INJECTED_MARKER;

class SendInputSink : public KeySink {
public:
    void backspace() override;
    void text(const Uint16* units, int count) override;
    void key(Uint16 vk, bool extended) override;
    void pause(int milliseconds) override;
    void flush() override;

    // While deferring, flush() and pause() do not call SendInput: they park the
    // events, to be sent by sendPending() once the keyboard hook callback has
    // returned. `wake` is called when something has been parked.
    //
    // Why: some text controls (the Windows 11 Notepad with spell check on)
    // garble a correction injected from inside the hook callback, and take the
    // identical events correctly when they arrive a moment later from outside
    // it. Measured, not theorised: see docs/WINDOWS.md.
    void setDeferring(bool deferring) { _deferring = deferring; }
    void setWake(void (*wake)()) { _wake = wake; }

    // Something is parked, or is being sent right now.
    bool hasPending() const { return !_pending.empty() || _sending; }

    // Send everything parked, in order. Safe to call from inside itself (a key
    // can arrive while SendInput is running): the inner call sends what is
    // left and the outer one finds nothing more to do.
    void sendPending();

private:
    struct Batch {
        std::vector<INPUT> events;
        int waitAfterMs = 0;
    };

    void push(WORD vk, WORD scan, DWORD flags);
    static void send(std::vector<INPUT>& events);
    static void wait(int milliseconds);

    // Everything for one key press goes out in a single SendInput call, which
    // the system inserts into the input stream without interleaving anything
    // else: the application can never see half a correction.
    std::vector<INPUT> _queue;
    std::deque<Batch> _pending;
    bool _deferring = false;
    bool _sending = false;
    void (*_wake)() = nullptr;
};

} // namespace key84

#endif // KEY84_SEND_INPUT_SINK_H

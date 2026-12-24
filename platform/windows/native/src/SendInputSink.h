//
//  SendInputSink.h
//  84Key — Windows host: delivers the translator's edits with SendInput.
//

#ifndef KEY84_SEND_INPUT_SINK_H
#define KEY84_SEND_INPUT_SINK_H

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
    void selectLeft(int count, bool shiftHeld) override;
    void pause(int milliseconds) override;
    void flush() override;

private:
    void push(WORD vk, WORD scan, DWORD flags);

    // Everything for one key press goes out in a single SendInput call, which
    // the system inserts into the input stream without interleaving anything
    // else: the application can never see half a correction.
    std::vector<INPUT> _queue;
};

} // namespace key84

#endif // KEY84_SEND_INPUT_SINK_H

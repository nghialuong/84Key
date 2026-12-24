//
//  Translator.h
//  84Key — Windows host.
//
//  Turns one key press into the edits the focused application must receive.
//  It feeds the key to the engine and translates the engine's vKeyHookState
//  (backspace count + replacement characters, stored right-to-left) into calls
//  on a KeySink.
//
//  This is the Windows counterpart of the keyDown handler and the Send*
//  helpers in platform/macos/Input/InputController.mm, which port the input
//  core of OpenKey (tuyenvm/OpenKey, GPLv3, Copyright (c) 2019 Tuyen Mai).
//
//  The class has no dependency on the Windows API: where the edits go is the
//  sink's business. That is what lets the fixture corpus in core/tests/cases
//  run against this exact code on any platform.
//

#ifndef KEY84_TRANSLATOR_H
#define KEY84_TRANSLATOR_H

#include <vector>

#include "Engine.h"

namespace key84 {

// Receives the edits for one key press, in order. Nothing is expected to reach
// the application before flush().
class KeySink {
public:
    virtual ~KeySink() {}
    // Delete the character before the caret.
    virtual void backspace() = 0;
    // Insert `count` UTF-16 code units.
    virtual void text(const Uint16* units, int count) = 0;
    // Press and release a virtual key that is not a character (Enter, Tab...).
    virtual void key(Uint16 vk, bool extended) = 0;
    // Extend the selection `count` characters to the left of the caret, so that
    // the text sent next replaces them. `shiftHeld`: the user is holding Shift.
    virtual void selectLeft(int count, bool shiftHeld) = 0;
    // Deliver everything queued so far, then wait before queueing more.
    virtual void pause(int milliseconds) = 0;
    // Deliver everything queued so far.
    virtual void flush() = 0;
};

struct KeyPress {
    Uint16 vk = 0;
    bool extended = false;      // LLKHF_EXTENDED: arrows, right-hand modifiers...
    bool shift = false;
    bool capsLock = false;
    bool otherControl = false;  // Ctrl, Alt or Win is held
};

// What the translator needs to know about where the text is going.
struct TargetApp {
    // A web browser: corrections may need the paced path (vFixWebContentEditor).
    bool browser = false;
    // With a combining code table (Unicode Compound), one Backspace in this app
    // already removes the base letter together with its mark.
    bool deletesWholeCluster = false;
    // Replace text by selecting it and typing over the selection, instead of
    // deleting it with Backspace first. For editors that mishandle a delete
    // immediately followed by an insert (see vReplaceBySelection).
    bool replaceBySelection = false;
};

class Translator {
public:
    explicit Translator(KeySink& sink);

    // Initialise the engine. Must be called once before any key is handled.
    void init();

    // Handle a key-down. Returns true when the key was consumed: the caller must
    // then swallow the original event, because the sink has been given whatever
    // should appear instead. Returns false when the key must reach the
    // application untouched.
    bool keyDown(const KeyPress& key, const TargetApp& app);

    // The caret moved for a reason the engine cannot see (mouse click, focus
    // change, language switch): forget the word in progress.
    void newSession();

private:
    void sendBackspace(const TargetApp& app);
    void sendEmptyCharacter();
    void sendCharacterCode(Uint32 data);
    void sendPureCharacter(Uint16 ch);
    void sendNewCharString(const KeyPress& key, bool fromMacro);
    void sendTriggerKey(const KeyPress& key);
    void handleMacro(const KeyPress& key, const TargetApp& app);
    void appendCode(std::vector<Uint16>& out, Uint32 data);
    void insertKeyLength(Uint8 length);

    KeySink& _sink;
    vKeyHookState* _state = nullptr;
    // For the two-unit code tables (VNI-Windows, Unicode Compound): how many
    // code units each character on screen takes, so that deleting one character
    // sends the right number of backspaces.
    std::vector<Uint8> _syncKey;
};

} // namespace key84

#endif // KEY84_TRANSLATOR_H

//
//  Translator.cpp
//  84Key — Windows host.
//
//  Ported from the keyDown handler and Send* helpers of
//  platform/macos/Input/InputController.mm, themselves a port of
//  Sources/OpenKey/macOS/ModernKey/OpenKey.mm (tuyenvm/OpenKey, GPLv3,
//  Copyright (c) 2019 Tuyen Mai). Reused logic keeps its original structure.
//
//  84Key changes for Windows:
//   - Output goes to a KeySink instead of CGEvents, so the whole replacement
//     for one key press can be delivered as a single atomic SendInput batch.
//   - The replacement string is built in one pass; the 16-unit chunking the
//     macOS code needs for CGEventKeyboardSetUnicodeString does not apply.
//   - Key codes in the engine's output are converted to characters rather than
//     replayed as key presses, so a held Shift cannot change what is typed.
//

#include "Translator.h"

// Engine option globals (EngineGlobals.cpp).
extern int vLanguage;
extern int vCodeTable;
extern int vFixRecommendBrowser;
extern int vUseMacro;
extern int vUseMacroInEnglishMode;

// Host-local options (EngineGlobals.cpp).
extern int vSendKeyStepByStep;
extern int vFixWebContentEditor;

namespace key84 {

namespace {

// A character no application renders, typed and then deleted to knock a text
// field out of its autocomplete state before a correction (OpenKey lineage).
const Uint16 kEmptyCharacter = 0x202F;

// Gaps for the paced browser path, same values as the macOS host.
const int kPacedBackspaceGapMs = 3;
const int kPacedSettleMs = 8;
// Gap between events when the user asked for step-by-step sending.
const int kStepGapMs = 2;

bool isLetterKey(Uint16 vk) {
    Uint16 ch = keyCodeToCharacter(vk);
    return ch >= 'a' && ch <= 'z';
}

} // namespace

Translator::Translator(KeySink& sink) : _sink(sink) {}

void Translator::init() {
    _state = (vKeyHookState*)vKeyInit();
    _syncKey.clear();
}

void Translator::newSession() {
    if (!_state)
        return;
    // The engine starts a new word on any mouse event.
    vKeyHandleEvent(vKeyEvent::Mouse, vKeyEventState::MouseDown, 0);
    if (IS_DOUBLE_CODE(vCodeTable))
        _syncKey.clear();
}

void Translator::insertKeyLength(Uint8 length) {
    _syncKey.push_back(length);
}

void Translator::sendBackspace(const TargetApp& app) {
    _sink.backspace();

    if (IS_DOUBLE_CODE(vCodeTable)) { // VNI-Windows or Unicode Compound
        if (!_syncKey.empty() && _syncKey.back() > 1) {
            if (!(vCodeTable == 3 && app.deletesWholeCluster))
                _sink.backspace();
        }
        if (!_syncKey.empty())
            _syncKey.pop_back();
    }
}

void Translator::sendEmptyCharacter() {
    if (IS_DOUBLE_CODE(vCodeTable))
        insertKeyLength(1);
    _sink.text(&kEmptyCharacter, 1);
}

// Decode one entry of the engine's output into UTF-16 code units, keeping the
// code-unit bookkeeping for the two-unit code tables in step.
void Translator::appendCode(std::vector<Uint16>& out, Uint32 data) {
    if (data & PURE_CHARACTER_MASK) {
        out.push_back((Uint16)data);
        if (IS_DOUBLE_CODE(vCodeTable))
            insertKeyLength(1);
        return;
    }

    if (!(data & CHAR_CODE_MASK)) { // a key code, not yet a character
        Uint16 ch = keyCodeToCharacter(data);
        if (ch == 0)
            return;
        if (IS_DOUBLE_CODE(vCodeTable))
            insertKeyLength(1);
        out.push_back(ch);
        return;
    }

    Uint16 ch = (Uint16)data;
    if (vCodeTable == 0) { // Unicode, precomposed
        out.push_back(ch);
    } else if (vCodeTable == 1 || vCodeTable == 2 || vCodeTable == 4) { // TCVN3, VNI-Windows, CP1258
        Uint16 hi = HIBYTE(ch);
        Uint16 lo = LOBYTE(ch);
        out.push_back(lo);
        if (hi > 32) {
            if (vCodeTable == 2)
                insertKeyLength(2);
            out.push_back(hi);
        } else if (vCodeTable == 2) {
            insertKeyLength(1);
        }
    } else if (vCodeTable == 3) { // Unicode Compound: base letter + combining mark
        Uint16 mark = (Uint16)(ch >> 13);
        Uint16 base = (Uint16)(ch & 0x1FFF);
        insertKeyLength(mark > 0 ? 2 : 1);
        out.push_back(base);
        if (mark > 0)
            out.push_back(_unicodeCompoundMark[mark - 1]);
    }
}

void Translator::sendCharacterCode(Uint32 data) {
    std::vector<Uint16> units;
    appendCode(units, data);
    if (!units.empty())
        _sink.text(units.data(), (int)units.size());
}

void Translator::sendPureCharacter(Uint16 ch) {
    _sink.text(&ch, 1);
    if (IS_DOUBLE_CODE(vCodeTable))
        insertKeyLength(1);
}

// Type the key that triggered a restore or a macro: the engine consumed it, so
// the application has not seen it yet.
void Translator::sendTriggerKey(const KeyPress& key) {
    // Caps Lock only capitalises letters; on every other key only Shift counts.
    bool upper = isLetterKey(key.vk) ? (key.shift != key.capsLock) : key.shift;
    Uint16 ch = keyCodeToCharacter((Uint32)key.vk | (upper ? CAPS_MASK : 0));
    if (ch != 0) {
        if (IS_DOUBLE_CODE(vCodeTable))
            insertKeyLength(1);
        _sink.text(&ch, 1);
    } else {
        // Not a character (Tab, Enter, an arrow...): replay the key itself.
        _sink.key(key.vk, key.extended);
    }
}

void Translator::sendNewCharString(const KeyPress& key, bool fromMacro) {
    std::vector<Uint16> units;

    if (fromMacro) {
        for (size_t i = 0; i < _state->macroData.size(); i++)
            appendCode(units, _state->macroData[i]);
    } else {
        // charData is stored right-to-left.
        for (int i = (int)_state->newCharCount - 1; i >= 0; i--)
            appendCode(units, _state->charData[i]);
    }
    if (!units.empty())
        _sink.text(units.data(), (int)units.size());

    if (!fromMacro) {
        Byte code = _state->code;
        if (code == vRestore || code == vRestoreAndStartNewSession)
            sendTriggerKey(key);
        if (code == vRestoreAndStartNewSession)
            startNewSession();
    }
}

void Translator::handleMacro(const KeyPress& key, const TargetApp& app) {
    int backspaces = _state->backspaceCount;

    if (vFixRecommendBrowser) {
        sendEmptyCharacter();
        backspaces++;
    }
    for (int i = 0; i < backspaces; i++)
        sendBackspace(app);

    if (!vSendKeyStepByStep) {
        sendNewCharString(key, true);
    } else {
        for (size_t i = 0; i < _state->macroData.size(); i++) {
            Uint32 data = _state->macroData[i];
            if (data & PURE_CHARACTER_MASK)
                sendPureCharacter((Uint16)data);
            else
                sendCharacterCode(data);
            _sink.pause(kStepGapMs);
        }
    }
    sendTriggerKey(key);
}

bool Translator::keyDown(const KeyPress& key, const TargetApp& app) {
    if (!_state)
        return false;

    // English mode: the engine only runs to expand macros, when asked to.
    if (vLanguage == 0) {
        if (vUseMacro && vUseMacroInEnglishMode) {
            vEnglishMode(vKeyEventState::KeyDown, key.vk, key.shift || key.capsLock, key.otherControl);
            if (_state->code == vReplaceMaro) {
                handleMacro(key, app);
                _sink.flush();
                return true;
            }
        }
        return false;
    }

    vKeyHandleEvent(vKeyEvent::Keyboard,
                    vKeyEventState::KeyDown,
                    key.vk,
                    key.shift ? 1 : (key.capsLock ? 2 : 0),
                    key.otherControl);

    Byte code = _state->code;

    if (code == vDoNothing) {
        // The application handles the key itself; only keep the code-unit
        // bookkeeping for the two-unit code tables in step with it.
        if (IS_DOUBLE_CODE(vCodeTable)) {
            if (_state->extCode == 1) { // word break
                _syncKey.clear();
            } else if (_state->extCode == 2) { // the user pressed Backspace
                if (!_syncKey.empty()) {
                    if (_syncKey.back() > 1 && (vCodeTable == 2 || !app.deletesWholeCluster)) {
                        _sink.backspace();
                        _sink.flush();
                    }
                    _syncKey.pop_back();
                }
            } else if (_state->extCode == 3) { // ordinary key
                insertKeyLength(1);
            }
        }
        return false;
    }

    if (code == vWillProcess || code == vRestore || code == vRestoreAndStartNewSession) {
        int backspaces = _state->backspaceCount;
        bool paced = false;

        if (_state->extCode != 4) {
            if (vFixWebContentEditor && app.browser) {
                // Browsers apply a burst out of order: prefix an empty character
                // to break the autocomplete/composition state, then space the
                // deletes out. See the macOS host for the full story.
                paced = true;
                sendEmptyCharacter();
                backspaces++; // also delete the empty character
            } else if (vFixRecommendBrowser) {
                sendEmptyCharacter();
                backspaces++;
            }
        }

        bool stepped = vSendKeyStepByStep != 0;

        // The letters this correction deletes were typed by the user and are
        // on their way to the application as ordinary key presses. Some text
        // controls insert a typed letter asynchronously but act on Backspace at
        // once, so a Backspace sent right behind a letter overtakes it and
        // deletes the character before it instead. Give such an application a
        // moment to catch up. The wait happens inside the keyboard hook, which
        // holds back the user's next key meanwhile, so nothing new can arrive.
        if (backspaces > 0 && app.settleBeforeCorrectionMs > 0)
            _sink.pause(app.settleBeforeCorrectionMs);

        if (backspaces > 0 && backspaces < MAX_BUFF) {
            for (int i = 0; i < backspaces; i++) {
                sendBackspace(app);
                if (paced)
                    _sink.pause(kPacedBackspaceGapMs);
                else if (stepped)
                    _sink.pause(kStepGapMs);
            }
            if (paced)
                _sink.pause(kPacedSettleMs);
        }

        if (!stepped) {
            sendNewCharString(key, false);
        } else {
            if (_state->newCharCount > 0 && _state->newCharCount <= MAX_BUFF) {
                for (int i = (int)_state->newCharCount - 1; i >= 0; i--) {
                    sendCharacterCode(_state->charData[i]);
                    _sink.pause(kStepGapMs);
                }
            }
            if (code == vRestore || code == vRestoreAndStartNewSession)
                sendTriggerKey(key);
            if (code == vRestoreAndStartNewSession)
                startNewSession();
        }
        // Experiment: let the application finish reacting to the correction
        // before the user's next key reaches it.
        if (app.holdAfterCorrectionMs > 0)
            _sink.pause(app.holdAfterCorrectionMs);
    } else if (code == vReplaceMaro) {
        handleMacro(key, app);
    }

    _sink.flush();
    return true;
}

} // namespace key84

//
//  EngineGlobals.cpp
//  84Key — Windows host.
//
//  Definitions for the engine option globals declared `extern` in
//  core/engine/Engine.h, plus the host-local options the Windows input core
//  reads. The settings layer updates them at runtime through key84_set_option().
//  Defaults mirror platform/macos/Input/EngineGlobals.cpp unless noted.
//

// 0: English, 1: Vietnamese
int vLanguage = 1;
// 0: Telex, 1: VNI, 2: Simple Telex 1, 3: Simple Telex 2
int vInputType = 0;
int vFreeMark = 0;
// 0: Unicode, 1: TCVN3, 2: VNI-Windows, 3: Unicode Compound, 4: CP1258
int vCodeTable = 0;
// VI/EN hotkey. Low byte: virtual-key code, or 0xFF for a modifier-only combo.
// bit 8 Ctrl, bit 9 Alt, bit 10 Win, bit 11 Shift. Default Ctrl+Shift, the
// combination Vietnamese Windows users already know.
int vSwitchKeyStatus = 0x9FF;
int vCheckSpelling = 1;
int vUseModernOrthography = 1;
int vQuickTelex = 0;
int vRestoreIfWrongSpelling = 0;
int vFixRecommendBrowser = 0;
int vUseMacro = 0;
int vUseMacroInEnglishMode = 0;
int vAutoCapsMacro = 0;
int vUseSmartSwitchKey = 1;
int vUpperCaseFirstChar = 0;
int vTempOffSpelling = 0;
int vAllowConsonantZFWJ = 0;
int vQuickStartConsonant = 0;
int vQuickEndConsonant = 0;
int vRememberCode = 0;
int vOtherLanguage = 0;
int vTempOffOpenKey = 0;
// Flagship: automatic English detection defaults ON.
int vAutoDetectEnglish = 1;

// ---------------------------------------------------------------------------
// Host-local options (not declared in core/engine/Engine.h).
// ---------------------------------------------------------------------------

// Send every backspace and character as its own SendInput call with a short
// pause, instead of one atomic batch. Escape hatch for apps that mishandle a
// burst.
int vSendKeyStepByStep = 0;
// Send corrections from inside the keyboard hook callback, as 84Key did before
// 0.1.0-beta.2, instead of right after it returns. Escape hatch in case some
// application turns out to need the old timing. Not shown in Settings.
int vInjectInsideHook = 0;
int vReinjectAllKeys = 0;
// Pace corrections in web browsers (empty-char prefix + spaced backspaces).
// Off by default on Windows: SendInput delivers a batch atomically, so the
// macOS race this works around has not been observed here. Turned on per
// surface only where real-app testing shows it is needed.
int vFixWebContentEditor = 0;

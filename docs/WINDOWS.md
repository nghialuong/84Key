# 84Key on Windows

The Windows version reuses the engine in `core/` unchanged and adds a native
host and a WPF app under `platform/windows/`.

```
platform/windows/
  native/        Key84Native.dll: keyboard hook + SendInput, C interface
    src/Translator.*          engine output -> edits (no Windows dependency)
    src/Host.cpp              hook thread, hotkeys, watchdog, C interface
    src/SendInputSink.*       edits -> one SendInput batch
    src/ForegroundContext.*   which app has the keys: excluded, elevated, password
    include/Key84Native.h     the interface the app P/Invokes
  app/           Key84.exe: WPF (.NET 10) tray app, Settings, first-run welcome,
                 self-update (Velopack)
  app.tests/     unit tests of the app's non-visual parts
  tests/         translator_test (portable), hook_test (real hook, Windows only)
  CMakeLists.txt builds core/ + native/ + tests
```

## How it types

A low-level keyboard hook (`WH_KEYBOARD_LL`) on a dedicated native thread sees
each key before the focused application. The engine decides; when it wants a
correction, 84Key swallows the key and sends the replacement — backspaces and
Unicode characters — as a **single `SendInput` batch**, which Windows does not
interleave with other input.

84Key recognises its own injected events by a marker in `dwExtraInfo` together
with the injected flag. Keys injected by other software (remote-control tools,
the on-screen keyboard) carry no marker and are typed as Vietnamese like any
other key.

The hook callback does no file, registry or UI work and never stores what is
typed. Windows silently removes a slow low-level hook, so a watchdog reinstalls
the hooks when the system has seen input they were not called for; the count is
shown under Settings → Nâng cao.

### Limits you should know about

- **Elevated windows.** Windows does not deliver keys typed into a window
  running as Administrator to a normal-privilege hook. 84Key pauses there, says
  so, and resumes when you switch away. It never runs elevated itself.
- **Password fields.** Win32 password boxes are passed through untouched. Web
  and UWP password fields are not detected.
- **Windows 11 Notepad with spell check on.** Notepad's built-in spell check
  interferes with the corrections 84Key sends: letters go missing or are
  doubled, intermittently, at any typing speed. Measured on Windows 11 24H2
  (2026-12): default sending 0/4 sentences correct, step-by-step 1/4,
  select-and-overwrite 0/5; with Notepad's spell check switched off, 3/3.
  Neither waiting before a correction nor after it helps.

  The cause is in Notepad, not in the keyboard hook: replaying the same edits
  with plain `SendInput` from an ordinary process, with 84Key not running,
  corrupts the text the same way. With spell check on, Notepad applies a typed
  character late (on the order of 100 ms), so a Backspace injected sooner
  deletes the character before it. At 150 ms per key the replay was correct
  7/7; at 50 ms per key, 2/5 as one batch, 3/10 with a 10 ms pause between the
  Backspaces and the text, 0/5 with select-and-overwrite. Sending corrections
  after the hook returns, and re-injecting every key, were both tried in the
  real app and changed nothing. A fix probably needs a Text Services Framework
  input method rather than injected keys. Until then: Notepad ⚙ → Spelling →
  turn **Spell check** off. Notepad's
  **Autocorrect** separately rewrites Vietnamese words it takes for English
  typos ("gõ" becomes "go"), whatever input method typed them.
- **Other Vietnamese input methods.** UniKey, EVKey, OpenKey, or a Vietnamese
  Windows keyboard running at the same time double every diacritic. 84Key
  detects and warns; it does not try to cooperate.

## Installing

Download `84Key-win-x64-Setup.exe` (or `win-arm64` on Windows on Arm) from the
project's Releases page and run it. It installs for the current user only, to
`%LocalAppData%\84Key`, needs no administrator rights, and adds a Start menu
and desktop shortcut. Settings live separately in `%AppData%\84Key` and survive
updates and reinstalls.

**The installer is not code-signed** (see the
[code signing policy](CODE_SIGNING_POLICY.md)). On first run Windows SmartScreen shows
"Windows protected your PC": choose **More info**, then **Run anyway**. Some
antivirus products are suspicious of any program that hooks the keyboard; 84Key
is open source, and what its hook does is in `platform/windows/native/src`.

The installed app looks for updates by itself and offers them in the tray menu
and under Settings → Giới thiệu. The portable zip runs from any folder and does
not update itself.

To remove it: Windows Settings → Apps → Installed apps → 84Key → Uninstall.

## Releasing

1. Tag `win-vX.Y.Z` and push the tag. The **Release (Windows)** workflow builds
   both architectures, runs the tests, packages with Velopack
   (`tools/package_windows.ps1`) and creates a **draft** GitHub release.
2. Install the draft's `Setup.exe` on a clean machine and check it.
3. Publish the draft.
4. Publish the update feed, which is what installed copies read. It is a fixed
   release named `windows-feed`, not "latest", because the repository's latest
   release is often a macOS one:

   ```sh
   gh release download win-vX.Y.Z -p '*.nupkg' -p 'releases.*.json' -D feed
   gh release view windows-feed >/dev/null 2>&1 || \
     gh release create windows-feed --prerelease --title "Windows update feed" \
       --notes "Update feed read by installed copies of 84Key for Windows. Not a download page."
   gh release upload windows-feed feed/* --clobber
   ```

Rehearse an update without publishing anything by pointing an installed copy
at a folder that holds a newer package: set `KEY84_UPDATE_FEED` to that folder.

## Building

Requirements: Visual Studio 2022 Build Tools (C++ workload; add the ARM64
tools for ARM64), CMake 3.15+, .NET 10 SDK.

```powershell
# native host + tests (use -A ARM64 on Windows on Arm)
cmake -S platform/windows -B build/windows-x64 -A x64
cmake --build build/windows-x64 --config Release
ctest --test-dir build/windows-x64 -C Release --output-on-failure

# the app
dotnet test platform/windows/app.tests -c Release
dotnet publish platform/windows/app -c Release -r win-x64 -o out/84Key-win-x64
```

The app project picks up `build/windows-<arch>/Release/Key84Native.dll`; pass
`-p:Key84NativeDll=<path>` to use a DLL built elsewhere.

`translator_test` and the app project also build on macOS and Linux (the app
compiles but cannot run), which is enough to catch most mistakes before a
Windows machine is involved:

```sh
cmake -S platform/windows -B build/windows && cmake --build build/windows --target translator_test
ctest --test-dir build/windows -R translator_test
dotnet build platform/windows/app
```

## Testing

| Test | What it proves | Where it runs |
|---|---|---|
| `engine_test`, `typing_sim_test` | the engine, compiled by MSVC | every platform |
| `translator_test` | the fixture corpus through the Windows output code, in all four sending strategies | every platform |
| `hook_test` | the corpus typed as key presses into a Win32 EDIT control through the real hook; hotkeys, exclusion, password pass-through, hook health | Windows with an interactive desktop; reports **skipped** otherwise |
| `app.tests` | settings store, hotkey rules, the option contract with the DLL | Windows |
| `Key84.exe --render <folder>` | writes a PNG of every page and state, light and dark | Windows with a desktop |

`hook_test` takes over the keyboard for about ten seconds; do not type while it
runs. Set `KEY84_DATA_DIR` to a scratch folder to run the app without touching
your real settings.

## Settings parity with macOS

Every option lives under the name of its engine global on both platforms.

| Option | macOS | Windows | Note |
|---|---|---|---|
| `vLanguage`, `vInputType`, `vCodeTable` | ✓ | ✓ | shared |
| `vFreeMark`, `vCheckSpelling`, `vUseModernOrthography`, `vRestoreIfWrongSpelling` | ✓ | ✓ | shared |
| `vQuickTelex`, `vQuickStartConsonant`, `vQuickEndConsonant`, `vAllowConsonantZFWJ`, `vUpperCaseFirstChar` | ✓ | ✓ | shared |
| `vAutoDetectEnglish` | ✓ | ✓ | shared, default on |
| `vUseSmartSwitchKey` | ✓ | ✓ | shared; keyed by bundle id on macOS, by executable name on Windows |
| `vFixRecommendBrowser` | ✓ | ✓ | shared |
| `vSwitchKeyStatus` | ✓ (⌃⌘Space) | ✓ (Ctrl+Shift) | same encoding, platform default |
| run at sign-in | SMAppService | HKCU Run key | platform-local |
| `vFixSpotlight` | ✓ | — | macOS only: works around Spotlight's text field |
| `vOtherLanguage` | ✓ | — | planned; until then the app warns when the Windows keyboard itself is Vietnamese, but does not step aside for other IMEs (Chinese, Japanese, Korean) |
| `vUseMacro` | switch only | — | no macro editor on either platform; hidden on Windows until there is one |
| `vSendKeyStepByStep` | internal | ✓ | Windows exposes it as a compatibility switch |
| excluded applications | — | ✓ | Windows only |

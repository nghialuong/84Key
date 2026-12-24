# 84Key

![84Key — Bộ gõ tiếng Việt cho macOS & Windows](docs/assets/banner.png)

![License: GPLv3](https://img.shields.io/badge/License-GPLv3-blue.svg)

**Tiếng Việt** · [English](#english)

84Key là bộ gõ tiếng Việt miễn phí, mã nguồn mở dành cho **macOS** và **Windows**.

Tên gọi "84Key" lấy cảm hứng từ mã vùng điện thoại quốc tế +84 của Việt Nam.
84Key sử dụng lại engine gõ tiếng Việt viết bằng C++ của
[OpenKey](https://github.com/tuyenvm/OpenKey) và đóng gói trong một ứng dụng
gọn nhẹ: SwiftUI trên thanh menu của macOS, và một ứng dụng ở khay hệ thống
trên Windows. Cải tiến nổi bật là tự động nhận diện từ tiếng Anh; bản macOS còn
sửa lỗi đặt dấu trong Spotlight.

| Nền tảng | Trạng thái | Tải về |
|---|---|---|
| macOS | Ổn định, đã ký và công chứng bởi Apple | [`84Key.dmg`](https://github.com/nghialuong/84Key/releases/latest) |
| Windows 10/11 (x64, ARM64) | Thử nghiệm (beta), chưa ký số | [Bản "84Key for Windows"](https://github.com/nghialuong/84Key/releases) |
| Linux | Chưa hỗ trợ | — |

## Tính năng

- **Gõ tiếng Việt chính xác** với các kiểu gõ Telex, VNI và Simple Telex, dựa
  trên engine OpenKey đã được kiểm chứng.
- **Tự động nhận diện tiếng Anh** — khi bạn gõ một từ tiếng Anh trong kiểu
  Telex, 84Key nhận ra và bỏ qua việc bỏ dấu, nên những từ như "feed" hay
  "tools" hiển thị đúng mà không phải tắt bộ gõ.
- **Sửa lỗi Spotlight** (macOS) — sửa vị trí dấu trong Spotlight và các ứng dụng
  xử lý sai chữ tổ hợp, nhờ Accessibility API của macOS.
- **Gọn nhẹ, đúng chất từng hệ điều hành** — trên macOS là ứng dụng SwiftUI ở
  thanh menu; trên Windows là biểu tượng V/E ở khay hệ thống với cửa sổ Cài đặt
  kiểu Windows 11, theo giao diện sáng/tối của hệ thống.
- **Đổi Việt/Anh nhanh** bằng phím tắt (mặc định Ctrl + Shift trên Windows) và
  ghi nhớ ngôn ngữ theo từng ứng dụng.
- **Tắt 84Key cho ứng dụng tuỳ chọn** (Windows) — dành cho trò chơi hoặc phần
  mềm không hợp với bộ gõ.
- **Nhiều bảng mã** — Unicode (mặc định), TCVN3, VNI-Windows, Unicode tổ hợp và
  CP1258.
- **Tự động cập nhật** — ứng dụng tự kiểm tra và cài bản mới (Sparkle trên
  macOS, có chữ ký EdDSA; Velopack trên Windows); bạn cũng có thể kiểm tra thủ
  công, và tắt việc tự kiểm tra trên Windows.
- **Không thu thập dữ liệu.**

## Quyền riêng tư

84Key hoạt động **hoàn toàn cục bộ** trên máy của bạn.

- **Không gửi dữ liệu thống kê.** 84Key không thu thập dữ liệu sử dụng.
- **Không kết nối mạng khi gõ.** Những gì bạn gõ không bao giờ được gửi đi đâu.
- **Không tài khoản, không theo dõi.**
- **Kết nối mạng duy nhất** là để kiểm tra bản cập nhật; xem
  [chính sách quyền riêng tư](docs/CODE_SIGNING_POLICY.md#privacy-policy).

Trên macOS, 84Key cần quyền **Trợ năng (Accessibility)** để hoạt động, vì ứng
dụng dùng `CGEvent` tap để đọc và thay thế văn bản khi bạn gõ. Quyền này chỉ
được dùng ngay trên máy để gõ tiếng Việt chính xác và sửa lỗi Spotlight. 84Key
chủ động không can thiệp vào các ô nhập mật khẩu (secure input).

Trên Windows, 84Key dùng một bộ bắt phím cấp thấp (keyboard hook) và không cần
quyền Administrator. Bộ bắt phím không ghi, không lưu và không gửi nội dung bạn
gõ.

## Tải về & cài đặt

### macOS

1. Tải bản `84Key.dmg` mới nhất từ trang
   [Releases](https://github.com/nghialuong/84Key/releases). Bản phát hành đã được
   ký và công chứng (notarized) bởi Apple nên mở ra không bị cảnh báo Gatekeeper.
2. Mở tệp `.dmg`, kéo **84Key** vào thư mục **Applications**, rồi mở ứng dụng.
3. Cấp quyền **Trợ năng** khi được yêu cầu
   (System Settings → Privacy & Security → Accessibility). Phần hướng dẫn sẽ chỉ
   bạn từng bước.
4. **Tắt các bộ gõ tiếng Việt khác** như OpenKey hoặc EVKey khi dùng 84Key. Chạy
   nhiều bộ gõ cùng lúc sẽ gây xung đột phím và sai chữ.

Sau khi cài, 84Key **tự cập nhật** lên bản mới (qua Sparkle); bạn cũng có thể
chọn *Kiểm tra cập nhật…* trong menu để kiểm tra ngay.

> Nâng cao: bạn có thể tự build từ mã nguồn — xem mục **Building** ở phần tiếng
> Anh bên dưới.

### Windows (bản thử nghiệm)

Dành cho Windows 10 và 11, máy x64 hoặc ARM64.

1. Vào trang [Releases](https://github.com/nghialuong/84Key/releases), mở bản
   **"84Key for Windows"** mới nhất và tải `84Key-win-x64-Setup.exe` (máy
   Windows on Arm thì tải `84Key-win-arm64-Setup.exe`).
2. Chạy tệp vừa tải. Bộ cài **chưa được ký số** nên Windows SmartScreen sẽ hiện
   "Windows protected your PC": bấm **More info**, rồi **Run anyway**. 84Key
   cài riêng cho tài khoản của bạn, không cần quyền Administrator.
3. 84Key tự mở và nằm ở khay hệ thống cạnh đồng hồ (biểu tượng **V** / **E**;
   nếu không thấy, bấm mũi tên **^**). Nhấn **Ctrl + Shift** để đổi Việt/Anh.
4. **Tắt các bộ gõ tiếng Việt khác** (UniKey, EVKey, OpenKey) và để bàn phím
   Windows ở English; 84Key sẽ cảnh báo nếu phát hiện xung đột.

Bản đã cài **tự cập nhật** lên bản mới. Các giới hạn đã biết (ví dụ Notepad của
Windows 11 khi bật Spell check, cửa sổ chạy quyền Administrator) và cách build
xem ở [`docs/WINDOWS.md`](docs/WINDOWS.md); chính sách ký số và quyền riêng tư ở
[`docs/CODE_SIGNING_POLICY.md`](docs/CODE_SIGNING_POLICY.md).

### Linux

Chưa hỗ trợ — sẽ có trong tương lai.

> Mã định danh ứng dụng (bundle id): `com.nghialuong.key84`.

## Ghi công

- **[OpenKey](https://github.com/tuyenvm/OpenKey)** của Mai Vũ Tuyên — engine
  gõ tiếng Việt làm nền tảng cho 84Key (giấy phép GPLv3).
- **[google-10000-english](https://github.com/first20hours/google-10000-english)**
  — danh sách từ tiếng Anh dùng cho tính năng nhận diện tiếng Anh (public
  domain / MIT).
- **[Sparkle](https://github.com/sparkle-project/Sparkle)** — framework tự động
  cập nhật trong ứng dụng macOS (giấy phép MIT).
- **[WPF-UI](https://github.com/lepoco/wpfui)** và
  **[Velopack](https://github.com/velopack/velopack)** — giao diện Fluent và bộ
  cài/tự cập nhật của ứng dụng Windows (giấy phép MIT).

## Giấy phép

84Key được phát hành theo giấy phép **GNU General Public License v3.0 (GPLv3)**.
Xem tệp [LICENSE](LICENSE) để biết toàn văn.

Vì 84Key dùng lại engine từ OpenKey (vốn theo GPLv3), 84Key cũng phải giữ giấy
phép GPLv3.

---

# English

![License: GPLv3](https://img.shields.io/badge/License-GPLv3-blue.svg)

A free, open-source Vietnamese input method (bộ gõ tiếng Việt) for **macOS** and **Windows**.

84Key takes its name from Vietnam's +84 international calling code. It reuses
the proven [OpenKey](https://github.com/tuyenvm/OpenKey) C++ typing engine and
wraps it in a small native app: a SwiftUI menu-bar app on macOS and a tray app
on Windows. Its flagship improvement is automatic English-word detection; the
macOS version also fixes diacritic placement in Spotlight.

| Platform | Status | Download |
|---|---|---|
| macOS | Stable, signed and notarized by Apple | [`84Key.dmg`](https://github.com/nghialuong/84Key/releases/latest) |
| Windows 10/11 (x64, ARM64) | Beta, not code-signed yet | ["84Key for Windows" releases](https://github.com/nghialuong/84Key/releases) |
| Linux | Not supported yet | — |

## Features

- **Accurate Vietnamese typing** with Telex, VNI, and Simple Telex input
  methods, backed by the battle-tested OpenKey engine.
- **Smart automatic English detection** — when you type an English word in
  Telex, 84Key recognizes it and skips diacritic transformation, so words like
  "feed" or "tools" come out correctly without fighting the IME.
- **Spotlight fix** (macOS) — corrects diacritic placement inside Spotlight and
  other apps that mishandle composed input, using the macOS Accessibility API.
- **Small and native on each system** — a SwiftUI menu-bar app on macOS; on
  Windows a V/E tray icon with a Windows 11-style Settings window that follows
  the system light/dark theme.
- **Quick Vietnamese/English switching** with a hotkey (Ctrl + Shift by default
  on Windows), remembered per application.
- **Per-application exclusion** (Windows) — for games or software that does not
  get along with an input method.
- **Multiple code tables** — Unicode (default), TCVN3, VNI-Windows, Unicode
  Compound, and CP1258.
- **Automatic updates** — the app checks for and installs new versions (Sparkle
  on macOS, verified with an EdDSA signature; Velopack on Windows); you can also
  check on demand, and turn the automatic check off on Windows.
- **No telemetry, ever** — 84Key does not phone home.

## Privacy

84Key is **100% local**. All keystroke processing happens on your device.

- **No telemetry.** 84Key collects no usage data or analytics.
- **No network calls for typing.** Nothing you type is ever sent anywhere.
- **No accounts, no tracking.**
- **The only network access** is the update check; see the
  [privacy policy](docs/CODE_SIGNING_POLICY.md#privacy-policy).

On macOS, 84Key requires the **Accessibility** permission to function, because
it uses a `CGEvent` tap to read and replace text as you type. This permission is
used solely on-device to deliver correct Vietnamese input and the Spotlight
fix. 84Key intentionally avoids acting in secure-input/password fields.

On Windows, 84Key uses a low-level keyboard hook and needs no administrator
rights. The hook does not log, store or transmit what you type.

## Download & install

### macOS

1. Download the latest `84Key.dmg` from the
   [Releases page](https://github.com/nghialuong/84Key/releases). Releases are
   signed and **notarized** by Apple, so they open with no Gatekeeper warning.
2. Open the `.dmg`, drag **84Key** into your **Applications** folder, then launch
   it. It appears in your menu bar.
3. Grant the **Accessibility** permission when prompted
   (System Settings → Privacy & Security → Accessibility). The onboarding flow
   guides you through this.
4. **Disable other Vietnamese IMEs** such as OpenKey or EVKey while using 84Key.
   Running more than one Vietnamese input method at the same time causes
   conflicting keystrokes and garbled output.

After installing, 84Key **keeps itself up to date** (via Sparkle); you can also
pick *Kiểm tra cập nhật…* from the menu to check immediately.

> Advanced: you can also build from source — see **Building** below.

### Windows (beta)

For Windows 10 and 11, x64 or ARM64.

1. On the [Releases page](https://github.com/nghialuong/84Key/releases), open
   the newest **"84Key for Windows"** release and download
   `84Key-win-x64-Setup.exe` (`84Key-win-arm64-Setup.exe` on Windows on Arm).
2. Run it. The installer is **not code-signed yet**, so Windows SmartScreen
   shows "Windows protected your PC": choose **More info**, then **Run anyway**.
   84Key installs for your account only and needs no administrator rights.
3. 84Key starts and sits in the notification area next to the clock (a **V** /
   **E** icon; if you do not see it, click the **^** arrow). Press
   **Ctrl + Shift** to switch between Vietnamese and English.
4. **Disable other Vietnamese IMEs** (UniKey, EVKey, OpenKey) and keep the
   Windows keyboard on English; 84Key warns you when it detects a conflict.

An installed copy **keeps itself up to date**. Known limitations (for example
the Windows 11 Notepad with spell check on, and windows running as
Administrator) and build instructions are in
[`docs/WINDOWS.md`](docs/WINDOWS.md); the
[code signing policy](docs/CODE_SIGNING_POLICY.md) covers signing and privacy.

### Linux

Not supported yet — planned for the future.

> Bundle identifier: `com.nghialuong.key84`.

## Building

The Windows app has its own guide: [`docs/WINDOWS.md`](docs/WINDOWS.md#building).
For macOS:

Requirements: **macOS** with **Xcode** installed, and **[XcodeGen](https://github.com/yonsm/XcodeGen)**
(`brew install xcodegen`) to generate the Xcode project.

- **C++ engine tests** (platform-independent, also run in CI):

  ```sh
  bash core/tests/run_tests.sh
  ```

- **macOS app:**

  ```sh
  cd platform/macos
  xcodegen generate            # regenerate 84Key.xcodeproj from project.yml
  xcodebuild -scheme 84Key -configuration Debug CODE_SIGNING_ALLOWED=NO build
  ```

- **Regenerate the dictionaries** (English from google-10000-english, Vietnamese
  from rules):

  ```sh
  python3 tools/gen_dict.py
  ```

See [`docs/OVERVIEW.md`](docs/OVERVIEW.md) for a plain-language product and feature
reference, [`docs/BUILD.md`](docs/BUILD.md) for build details,
[`docs/RELEASE.md`](docs/RELEASE.md) for the automated signed-and-notarized DMG release,
[`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) for how the engine and app fit together,
and [`docs/TESTING.md`](docs/TESTING.md) for the test suites (engine harness, keystroke
simulation with drop-in `cases/*.txt` fixtures, and the live end-to-end check).

Notarized distribution requires an Apple Developer account; local development
builds do not. Pushing a `v*` tag publishes a notarized DMG — see
[`docs/RELEASE.md`](docs/RELEASE.md).

## Credits

- **[OpenKey](https://github.com/tuyenvm/OpenKey)** by Mai Vũ Tuyên — the
  Vietnamese typing engine that powers 84Key. Licensed under GPLv3.
- **[google-10000-english](https://github.com/first20hours/google-10000-english)**
  — the English word list used for automatic English detection (public domain /
  MIT).
- **[Sparkle](https://github.com/sparkle-project/Sparkle)** — the in-app
  auto-update framework (MIT).
- **[WPF-UI](https://github.com/lepoco/wpfui)** and
  **[Velopack](https://github.com/velopack/velopack)** — Fluent controls and the
  installer/self-update of the Windows app (MIT).

## License

84Key is licensed under the **GNU General Public License v3.0 (GPLv3)**. See the
[LICENSE](LICENSE) file for the full text.

Because 84Key derives its typing engine from OpenKey, which is GPLv3, 84Key
must remain GPLv3. See [NOTICE](NOTICE) for attribution details.

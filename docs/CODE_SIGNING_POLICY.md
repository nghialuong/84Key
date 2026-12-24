# Code signing policy

This page describes how 84Key's release binaries are produced and signed.

## Current status

- **macOS**: releases are signed with an Apple Developer ID certificate and
  notarized by Apple. See [`RELEASE.md`](RELEASE.md).
- **Windows**: releases are **not code-signed yet**. We are applying to the
  SignPath Foundation's programme for open source projects. Once the project is
  accepted, this will apply:

  > Free code signing provided by [SignPath.io](https://about.signpath.io),
  > certificate by [SignPath Foundation](https://signpath.org).

  Until then Windows SmartScreen warns on first run; see
  [`WINDOWS.md`](WINDOWS.md#installing).

## What is signed

Only binaries built from the source in this repository by its automated build
(GitHub Actions, `.github/workflows/`): the application (`Key84.exe`), the
native host (`Key84Native.dll`) and the installer. Third-party components
(.NET runtime, WPF-UI, Velopack) are shipped as their own maintainers publish
them and are not re-signed as ours.

Every release is built from a tag on the `main` branch. No binary built on a
developer machine is signed or published.

## Team roles

84Key is maintained by one person, who holds every role:

- **Committer and reviewer**: [nghialuong](https://github.com/nghialuong)
- **Approver** (approves each signing request and each release):
  [nghialuong](https://github.com/nghialuong)

Contributions from others arrive as pull requests and are reviewed by the
maintainer before they are merged. Multi-factor authentication is required for
access to the source repository and to the signing service.

## Privacy policy

84Key processes what you type **on your device only**. It does not store,
log or transmit keystrokes or typed text, and it contains no analytics or
telemetry.

The only network access the program makes by itself is the update check:

- **Windows**: an installed copy asks GitHub (`github.com`, this project's
  releases) once a day whether a newer version exists, and downloads it if so.
  This can be turned off under Settings → Giới thiệu → *Tự động kiểm tra cập
  nhật*; with it off, 84Key never goes online unless you press *Kiểm tra cập
  nhật*.
- **macOS**: Sparkle checks this project's update feed in the same way.

Such a request reveals to GitHub what any download does: your IP address and
the fact that the file was requested. Nothing about you or your typing is sent.

## Reporting a problem

If you believe a binary published under this project's name was not built from
this repository, or violates this policy, please report it as described in
[`SECURITY.md`](../SECURITY.md).

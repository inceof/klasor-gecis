<p align="center">
  <img src="docs/images/social-preview.png" alt="Klasör Geçiş: your open folder, one shortcut away" width="100%">
</p>

<h1 align="center">Klasör Geçiş</h1>

<p align="center"><strong>English</strong> · <a href="README.tr.md">Türkçe</a></p>

<p align="center"><strong>Jump to the folder you already have open, straight from Windows Open and Save dialogs.</strong><br>
A small Windows tool that saves you the second trip through the same folder tree.<br>
<em>Klasör Geçiş</em> is Turkish for “folder switch”.</p>

<p align="center">
  <a href="https://github.com/inceof/klasor-gecis/releases/tag/v0.5.4"><img src="https://img.shields.io/badge/Download-v0.5.4%20Preview-008c76?style=for-the-badge" alt="Download v0.5.4 preview"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-4b5563?style=for-the-badge" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/Windows-x64-0078d4?style=for-the-badge" alt="Windows x64">
</p>

<p align="center">
  <a href="#how-it-works">How it works</a> ·
  <a href="#download">Download</a> ·
  <a href="#features">Features</a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="docs/TECHNICAL.md">Technical guide</a>
</p>

## How it works

Your project folder is open in File Explorer. You switch to another app, choose **Save As**, and the dialog opens somewhere else entirely.

Press **Ctrl+G**, or click the folder bar that Klasör Geçiş attaches to the dialog. The dialog goes straight to your Explorer folder, and the file name you typed stays where it is.

<p align="center">
  <img src="docs/images/demo-en.gif" alt="Four steps: a folder is open in File Explorer, Save As opens in Downloads, Ctrl+G is pressed, the dialog shows the Explorer folder" width="100%">
</p>

<p align="center"><em>Illustration, not a screen recording.</em></p>

## Download

**v0.5.4 · Public preview · Windows x64**

| Option | Link |
| --- | --- |
| Installer: per-user setup, no administrator rights required | [Download Setup EXE](https://github.com/inceof/klasor-gecis/releases/download/v0.5.4/KlasorGecis_Setup_0.5.4_x64.exe) |
| Portable: extract all files, then run `KlasorGecis.exe` | [Download Portable ZIP](https://github.com/inceof/klasor-gecis/releases/download/v0.5.4/KlasorGecis-0.5.4-win-x64-portable.zip) |
| Release notes and SHA-256 checksums | [View release](https://github.com/inceof/klasor-gecis/releases/tag/v0.5.4) |

The .NET runtime is included, so there is nothing else to install. The preview files are **not code-signed**; check them against the published [SHA-256 checksums](https://github.com/inceof/klasor-gecis/releases/download/v0.5.4/SHA256SUMS.txt) and keep the included license files. Because they are unsigned, Windows SmartScreen may show a warning when you run them.

## Features

<p align="center">
  <img src="docs/images/menu-en.png" alt="The folder menu with three tabs: Open folders, Favorites and Recent folders" width="100%">
</p>

<p align="center"><em>Illustration, not a screenshot.</em></p>

- **One shortcut.** Press Ctrl+G or click the folder bar attached to standard file dialogs.
- **One menu for your folders.** Pick any folder open in Explorer, a favorite, or a recent folder.
- **Your file name stays.** Switching is designed to keep the file name, the file type and the keyboard focus.
- **Set it up your way.** Change the shortcut, switch automatically when you come back from Explorer, or start with Windows.
- **Private by default.** Folder history is off until you turn it on, stays on your PC and can be cleared in Settings.
- **Six languages.** English, Türkçe, 中文（简体）, हिन्दी, Español, العربية.

## Quick start

1. Start Klasör Geçiş. Its icon appears in the Windows notification area, possibly under the **^** arrow.
2. Open the folder you want in File Explorer.
3. In any app, open a standard **Open**, **Save** or **Save As** dialog.
4. Press **Ctrl+G** or click the folder bar. Use the arrow next to the bar to pick a different folder.

Right-click the notification area icon and choose **Settings** to manage favorites, the language and the shortcut. If another app already uses Ctrl+G, pick a different shortcut there. History and automatic switching are off by default.

## Good to know

- **Where it works.** Standard Windows Open and Save dialogs. Custom file pickers, apps running as administrator, network shares and mixed-DPI monitor setups may behave differently.
- **Preview status.** This is a preview, not a fully validated stable release.
- **Your data.** Preferences and diagnostic logs are stored locally. If you turn history on, it records folder paths, the app you used and the time.

The [technical guide](docs/TECHNICAL.md) covers building, testing, validation limits and local data in detail.

## Contributing

Klasör Geçiş is open source, built with C#, .NET 10 and WinForms.

[Report a bug or suggest a feature](https://github.com/inceof/klasor-gecis/issues) · [Build and test](docs/TECHNICAL.md) · [GitHub Actions](https://github.com/inceof/klasor-gecis/actions)

When you report an issue, include your Windows version, the app you were using and the steps to reproduce it. Remove private paths and confidential information from screenshots and logs.

If Klasör Geçiş saves you time, a star helps other people find it.

**License:** [MIT](LICENSE). Bundled components keep their own [third-party licenses](THIRD-PARTY-NOTICES.md).

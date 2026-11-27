<p align="center">
  <img src="docs/images/social-preview.png" alt="Klasör Geçiş — Your open folder, one shortcut away" width="100%">
</p>

<h1 align="center">Klasör Geçiş</h1>

<p align="center"><strong>Windows folder switching for Open &amp; Save dialogs.</strong><br>
Stop browsing the same folder tree twice. Jump straight to a folder you already have open in File Explorer.</p>

<p align="center">
  <a href="https://github.com/inceof/klasor-gecis/releases/tag/v0.5.0"><img src="https://img.shields.io/badge/Download-v0.5.0%20Preview-008c76?style=for-the-badge" alt="Download v0.5.0 preview"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-4b5563?style=for-the-badge" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/Windows-x64-0078d4?style=for-the-badge" alt="Windows x64">
</p>

<p align="center">
  <a href="#how-it-works">How it works</a> ·
  <a href="#download">Download</a> ·
  <a href="#features">Features</a> ·
  <a href="#türkçe">Türkçe</a> ·
  <a href="docs/TECHNICAL.md">Developer guide</a>
</p>

## How it works

Already working in a project folder? Keep it open in File Explorer, open a standard Windows file dialog in another app, and press **Ctrl+G** or click the folder bar. The dialog navigates to your open folder.

<p align="center">
  <img src="docs/images/demo-en.gif" alt="Illustrated walkthrough: Explorer folder, Save As dialog and Ctrl+G shortcut" width="100%">
</p>

*Illustrated demonstration, not a live screen recording.*

## Download

**v0.5.0 — Public preview · Windows x64**

| Option | Link |
| --- | --- |
| Installer — per-user setup, no administrator rights required | [Download Setup EXE](https://github.com/inceof/klasor-gecis/releases/download/v0.5.0/KlasorGecis_Setup_0.5.0_x64.exe) |
| Portable — extract all files, then run `KlasorGecis.exe` | [Download Portable ZIP](https://github.com/inceof/klasor-gecis/releases/download/v0.5.0/KlasorGecis-0.5.0-win-x64-portable.zip) |
| Release notes and SHA-256 checksums | [View release](https://github.com/inceof/klasor-gecis/releases/tag/v0.5.0) |

The packages include the .NET runtime; no separate .NET installation is needed. The preview binaries are **unsigned**. Verify the published [SHA-256 checksums](https://github.com/inceof/klasor-gecis/releases/download/v0.5.0/SHA256SUMS.txt) and keep the included license files. The current source contains changes not yet included in these downloads.

## Features

- **One shortcut, less browsing.** Use Ctrl+G or click the compact folder bar attached to standard file dialogs.
- **Your folders, in one menu.** Choose an open Explorer folder, a favorite or an optional recent folder.
- **Keep your workflow.** Navigation is designed to preserve the filename, file type and input focus.
- **Make it yours.** Customize the global shortcut, enable automatic switching or start with Windows.
- **Local by design.** Folder history is opt-in, off by default, and can be cleared in Settings.
- **Six languages.** English, Türkçe, 中文（简体）, हिन्दी, Español, العربية.

<details>
<summary>View application settings (actual screenshot)</summary>
<p align="center"><img src="docs/images/settings.png" alt="Klasör Geçiş settings in Turkish" width="640"></p>
</details>

## Quick start

1. Launch Klasör Geçiş; look for its icon in the Windows notification area.
2. Open your destination folder in File Explorer.
3. Open a standard **Open**, **Save**, or **Save As** dialog.
4. Click the folder bar or press **Ctrl+G**. Use the menu to select a different folder.

Open Settings from the tray icon to configure favorites, language and the shortcut. If Ctrl+G is already in use, choose another shortcut. History and automatic switching are off by default.

## Compatibility and privacy

Standard Windows Open/Save dialogs are the target; custom file pickers, elevated applications, network shares and mixed-DPI setups may behave differently. This is a preview, not a fully validated stable release. Preferences and diagnostic logs are stored locally. Optional history records folder paths, application identity and timestamps. See the [technical guide](docs/TECHNICAL.md) for build, testing, validation limits and local data details.

---

## Türkçe

**Açık klasörün. Tek kısayol uzağında.**

Klasör Geçiş, Windows Dosya Gezgini'nde zaten açık olan klasöre başka bir uygulamanın Aç veya Kaydet penceresinden doğrudan geçmenizi sağlar. Projenizi kaydederken aynı klasör yolunu yeniden aramanıza gerek kalmaz.

<p align="center">
  <img src="docs/images/demo-tr.gif" alt="Dosya Gezgini, Farklı Kaydet ve Ctrl+G ile klasör geçişinin temsili gösterimi" width="100%">
</p>

*Temsili kullanım animasyonu; canlı ekran kaydı değildir.*

**İndir — v0.5.0 ön sürüm:**
[Kurulum EXE](https://github.com/inceof/klasor-gecis/releases/download/v0.5.0/KlasorGecis_Setup_0.5.0_x64.exe) ·
[Taşınabilir ZIP](https://github.com/inceof/klasor-gecis/releases/download/v0.5.0/KlasorGecis-0.5.0-win-x64-portable.zip) ·
[Sürüm notları](https://github.com/inceof/klasor-gecis/releases/tag/v0.5.0)

**Nasıl kullanılır?** Programı çalıştırın, hedef klasörü Gezgin'de açın, başka bir uygulamada Aç veya Farklı Kaydet penceresini açıp Ctrl+G'ye basın ya da klasör satırına tıklayın.

- Açık klasörler, favoriler ve isteğe bağlı son klasörler
- Değiştirilebilir kısayol, otomatik geçiş ve Windows ile başlangıç seçenekleri
- Altı dil desteği; geçmiş varsayılan olarak kapalı
- Windows x64; .NET çalışma zamanı pakete dahil

Paketler kod imzalı değildir. [SHA-256 dosyası](https://github.com/inceof/klasor-gecis/releases/download/v0.5.0/SHA256SUMS.txt) ile doğrulayın. ZIP'i tüm dosyalarıyla çıkarın. Güncel kaynak kodda henüz dağıtılmamış değişiklikler vardır. Özel dosya seçiciler ve yönetici yetkili uygulamalar farklı davranabilir.

[Teknik rehber, testler ve gizlilik bilgileri](docs/TECHNICAL.md#türkçe)

---

## Contributing

Klasör Geçiş is an open-source project built with C#, .NET 10 and WinForms.

[Report a bug or suggest a feature](https://github.com/inceof/klasor-gecis/issues) · [Build and test](docs/TECHNICAL.md) · [GitHub Actions](https://github.com/inceof/klasor-gecis/actions)

When reporting an issue, include your Windows version, target app and steps to reproduce. Remove private paths and confidential information from screenshots or logs. Contributions and feedback are welcome.

If Klasör Geçiş saves you time, consider starring the repository.

**License:** [MIT](LICENSE). Bundled components retain their respective [third-party licenses](THIRD-PARTY-NOTICES.md).

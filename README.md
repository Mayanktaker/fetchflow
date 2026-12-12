<!-- © 2026 Mayanktaker Computers & Web Development | https://mayanktaker.com -->

<p align="center">
  <a href="https://mayanktaker.github.io/fetchflow/">
    <img src="docs/fetchflow-logo.png" width="128" height="128" alt="FetchFlow Download Manager Logo" />
  </a>
</p>

<h1 align="center">FetchFlow Download Manager</h1>

<p align="center">
  <b>High-Performance Multi-Stream Download Accelerator & Media Ingestion Engine</b>
  <br />
  <i>Native Wayland &bull; Modern GTK3 CSD &bull; .NET 8 AOT &bull; System Tray &bull; Manifest V3 Browser Integration</i>
</p>

<p align="center">
  <a href="https://github.com/Mayanktaker/fetchflow/releases/latest"><img src="https://img.shields.io/github/v/release/Mayanktaker/fetchflow?color=orange&style=flat-square&logo=github" alt="Latest Release" /></a>
  <a href="https://github.com/Mayanktaker/fetchflow/releases"><img src="https://img.shields.io/github/downloads/Mayanktaker/fetchflow/total?color=blue&style=flat-square" alt="Total Downloads" /></a>
  <a href="https://addons.mozilla.org/en-US/firefox/addon/fetchflow-browser-helper/"><img src="https://img.shields.io/badge/Firefox_Add--on-FetchFlow_Helper-FF7139?style=flat-square&logo=firefox-browser" alt="Firefox Add-on" /></a>
  <img src="https://img.shields.io/badge/Platform-Linux%20%7C%20Wayland%20%7C%20X11%20%7C%20Windows-brightgreen?style=flat-square" alt="Platform" />
  <img src="https://img.shields.io/badge/.NET-8.0%20AOT-512BD4?style=flat-square&logo=dotnet" alt=".NET 8" />
  <img src="https://img.shields.io/badge/UI-GTK3%20CSD%20%7C%20Windows%20WPF-4A90E2?style=flat-square" alt="UI" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL--2.0-blue?style=flat-square" alt="License" /></a>
  <a href="#-support--donate-via-paypal"><img src="https://img.shields.io/badge/Donate-PayPal-00457C?style=flat-square&logo=paypal" alt="Donate via PayPal" /></a>
  <a href="https://mayanktaker.com"><img src="https://img.shields.io/badge/Maintained%20by-Mayanktaker-F97316?style=flat-square" alt="Maintainer" /></a>
</p>

<p align="center">
  <a href="https://mayanktaker.github.io/fetchflow/"><b>🌐 Official Website</b></a> &bull;
  <a href="https://github.com/Mayanktaker/fetchflow/releases"><b>📦 Downloads &amp; Releases</b></a> &bull;
  <a href="https://addons.mozilla.org/en-US/firefox/addon/fetchflow-browser-helper/"><b>🦊 Firefox Add-on</b></a> &bull;
  <a href="#-browser-extensions-manifest-v3"><b>🧩 Browser Extensions</b></a> &bull;
  <a href="#-reviews--feedback"><b>⭐ Reviews &amp; Feedback</b></a> &bull;
  <a href="#-support--donate-via-paypal"><b>☕ Donate</b></a> &bull;
  <a href="https://github.com/Mayanktaker/fetchflow/issues"><b>🐛 Report an Issue</b></a>
</p>

---

## 🖼️ Screenshots

<p align="center">
  <img src="docs/screenshots/fetchflow-main-window.png" width="860" alt="FetchFlow main window with download list" />
  <br />
  <em>Main window — download list with state pills, live counts, and a reporting footer (light theme).</em>
</p>

<p align="center">
  <img src="docs/screenshots/fetchflow-settings.png" width="860" alt="FetchFlow Settings with icon tabs" />
  <br />
  <em>Settings — icon tabs, grouped cards, and changes that apply immediately.</em>
</p>

<p align="center">
  <img src="docs/screenshots/fetchflow-paused-row.png" width="860" alt="Paused download with Paused pill and resume shortcut" />
  <br />
  <em>A paused download — amber Paused pill, frozen speed cleared, resume shortcut at the row end.</em>
</p>

<p align="center">
  <img src="docs/screenshots/fetchflow-finished-actions.png" width="860" alt="Finished download with open, open folder and delete shortcuts" />
  <br />
  <em>A finished download — open, open folder and delete shortcuts beside the date.</em>
</p>

---

## ⚡ Key Capabilities

| Capability | Engineering Detail |
|---|---|
| **Parallel Stream Chunking** | Dynamic multi-socket segmentation (up to 32 parallel connections per file) with real-time chunk re-assembly |
| **Native Wayland Architecture** | Zero XWayland dependency; native surface allocation on KDE Plasma 6, GNOME 46+, Sway, Hyprland, and COSMIC |
| **StatusNotifierItem (SNI) Tray** | Full D-Bus system tray menu with real-time download speed display, remaining ETA, and background persistence |
| **Bandwidth Throttle & Limiter** | Live toolbar and bottom bar speed limiter presets (50 KB/s to 5 MB/s, custom) to prevent network saturation |
| **Audio Notification Chimes** | Customizable download completion chime with one-click toggle in main menu and settings |
| **14 Curated Color Themes** | 7 Dark and 7 Light refined palettes with full JSON palette import and export support |
| **Collapsible Category Badges** | Interactive category sidebar with live download item counter badges and collapsible sections |
| **Integrated Media Grabber** | Built-in `yt-dlp` stream extraction engine supporting video/audio ingestion from 1,000+ streaming sites |
| **Manifest V3 Browser Addons** | High-speed local loopback IPC (port `8597`) with global shortcut (<kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>F</kbd>) and blob capture |
| **Multi-Language Desktop UI** | Fully localized interface with Hindi, Hinglish, English, Spanish, French, German, Russian, Chinese, Arabic, and flag indicators |
| **Android / MTP Sanitizer** | Automatic sanitization of illegal characters (`: ? * " < > \| ( ) [ ] ^ %`) for seamless USB file transfers |

---

## ✨ What's New in 9.1.24.0 — Readable Everywhere

**What's new**
- **A readability pass over every button and label:** all three interfaces (GTK 4, GTK 3, Windows) now hold secondary text — statuses, hints, counts — to the same readability floor, in every colour scheme. Settings links, paused/failed/completed states and selected-row details stay legible instead of fading into the background.
- **Your text size and motion settings are honoured:** the app follows your desktop text-scaling setting (no more fixed small text), and the title pulse stops when reduced motion is on. Windows dialogs now use the standard text sizes too.

**Bug fixes**
- **Selected downloads are readable again in Windows dark mode:** selected-row text was dark ink on a dark tint — near-invisible in every dark scheme. Selection now picks an ink that reads on its tint.
- **Colour schemes apply to the whole list:** picking a scheme in GTK 4 now recolours the list surfaces themselves, not just the accent bits.
- **Keyboard users can reach row actions:** Tab now moves into a download row's pause/open/delete buttons (clicking one no longer leaves them stuck open), the row you Tab to is the selected one, and footer buttons are proper click targets.

---

## ✨ What's New in 9.1.23.0 — Proof, Not Promises

**What's new**
- **Verify a download while it downloads:** the New Download window takes an optional checksum — paste the SHA-256, MD5, SHA-1 or SHA-512 the site publishes and FetchFlow checks the finished file against it. A mismatch marks the download failed with the reason instead of quietly handing you a file that looks fine.
- **`--checksum` on the command line:** `fetchflow --url <link> --checksum <hash>` does the same for scripted downloads.
- **Test Capture in the Chrome extension too:** the popup's one-click self-test (start a real download, watch FetchFlow take it over) now exists in Chrome as it already did in Firefox.

**Bug fixes**
- **The update banner stops crying wolf:** the app compared releases against a version string that never changed, so every start claimed a newer version existed. It now compares against the version you actually installed.
- **One close button per window:** the Media Grabber, License and Download Complete windows no longer show a second "Close" button next to the titlebar's ✕.
- **The Firefox right-click menu works again:** the extension asked for the wrong permission name for its context menus, so "Download with FetchFlow" could go missing. It also stops re-creating its menu entries on every wake.

---

## ✨ What's New in 9.1.22.0 — Downloads That Arrive Whole

**Bug fixes**
- **Large downloads no longer save a broken file:** a transfer could reach 100% while the last stretch was still missing, which is why a freshly downloaded RPM kept refusing to install. FetchFlow now finishes the file at its real size, and if a download ever ends short it tells you instead of handing over a damaged file.
- **The New Download window finally shows the file size:** it used to sit at "---" for anything you typed or pasted, because only the browser ever passed a size along. The window now asks the server itself, so you see how big a download is before you start it.

---

## ✨ What's New in 9.1.21.0 — Your Desktop's Colour

**What's new**
- **FetchFlow wears your KDE accent:** progress bars, checkboxes, switches and selected rows now use the accent colour from System Settings, so the window matches the rest of Plasma.
- **Switch it off if you like:** Settings → Appearance → "Use the desktop's accent colour (KDE Plasma)" restores your colour scheme untouched.

**Bug fixes**
- List backgrounds go neutral while matching the desktop, so a blue accent never sits on a colour-tinted card.

---

## ✨ What's New in 9.1.20.0 — Downloads Finish in a Blink

**What's new**
- **Downloads finish almost instantly:** the last step used to copy the whole file a second time; it is now a rename, so a 4 GB download no longer sits at 100% for minutes.
- **Half the temporary disk:** every download now uses a single temporary file instead of one file per chunk, so a large transfer no longer needs roughly twice its size in free space.
- **Fedora 44 and 45 download properly:** those releases ship OpenSSL 4, which .NET cannot use on its own; the RPM now brings the 3.x library it needs, so HTTPS downloads no longer abort.

**Bug fixes**
- A resumed download whose temporary data went missing is now reported instead of continuing and writing empty space into your file.
- Progress saved during a pause can no longer claim bytes the disk has not written yet.

---

## ✨ What's New in 9.1.19.0 — Notifications That Do Something

**What's new**
- **Interactive completion banners:** every finished download now raises a desktop notification with Open and Open Folder buttons, even when the completion window is turned off.
- **Notification duration setting:** choose how long banners stay on screen (5s, 10s, 15s or 30s) under Settings → Notifications.
- **One banner per site, not fifty:** video detections are coalesced into a single updating notification.

**Bug fixes**
- Downloads finishing silently in the background now tell you they are done.

---

## ✨ What's New in 9.1.18.0 — Sharper Modern Interface

**What's new**
- **About now opens the project on GitHub:** the website link in the About window points straight at the repository, so releases, source and issues are one click away on every desktop and on Windows.
- **Checkboxes and Select All follow your colour scheme:** tick marks used to stay the same blue whatever accent you picked; they now match the rest of the interface.
- **The finished list reads calmer:** completed downloads sit on a quieter background in both light and dark mode, matching the classic interface.

**Bug fixes**
- Small buttons and badges no longer shift by a pixel between states, and every text size on the modern Linux interface comes from the same scale.
- The waiting state pill now has its own styling instead of borrowing the default look.

---

## ✨ What's New in 9.1.17.0 — GNOME-Native Redesign

**What's new**
- **Redesigned main window:** view headline with live counts, a calm sidebar with right-aligned counts, roomier cards, and state pills (Downloading / Paused / Queued / Failed) with hover shortcuts on every row.
- **A footer that reports:** live "N active · speed" summary that opens the progress window, mirrored in the window subtitle with a pulsing dot while transfers run.
- **Search that teaches itself:** debounced filtering, accent-underlined matches, `site:` / `folder:` scopes, and a helpful empty-result page with Clear search.
- **Settings, GNOME-style:** icon tabs across the top, grouped cards, and immediate apply — no Save button.
- **Your colour scheme everywhere:** the accent now reaches switches, buttons, progress bars and sidebar selection; icons stay legible on dark themes.
- **About pages that work:** clean Credits, a Legal page with the real license text, and a Help → License viewer with Copy.

**Bug fixes**
- Fixed selecting several downloads collapsing on progress updates, the Browser Monitoring switch doing nothing, and saving settings quitting the app.
- Fixed the footer repeating transfer state and long paths pushing columns out of the window.

---

## ✨ What's New in 9.1.16.0 — Torrent Files & Steadier Downloads

**What's new**
- **`.torrent` files are now saved by FetchFlow:** click a torrent link and FetchFlow picks it up like any other download, filing it under Documents with the rest of your documents. It saves the torrent file itself — opening it is up to your torrent client.
- **Extension pages name themselves:** the connection-error, monitoring-disabled and register pages showed a bare extension address in the tab; they now say what they are.

**Bug fixes**
- Failures while finishing a download (closing a connection, saving a file) are now written to the log instead of being silently dropped.
- File names suggested by a website are cleaned more consistently before they reach your disk.
- Two internal startup paths could rarely hand a half-initialised object to a download running in the background; both are now properly published.

---

## ✨ What's New in 9.1.15.18 — Reimagined Download List

**What's new**
- **Drag any column to size it your way:** the downloads list header is a real column header — pull the edge between the selection tick, file name and size, and the headings move with the columns. A divider marks the grab point.
- **A list that breathes:** taller GTK4-style header, more air between downloads, roomier rows — on Linux and Windows alike.
- **Cohesive, modern surfaces:** buttons, menus, popovers and cards now share one look — matching borders in a row, flat GTK4-style corners, and hovers you can actually see.
- **Themes that stick:** your theme and color scheme now persist across restarts, with Charcoal Blue (dark) and Classic Blue (light) as the new defaults.

**Bug fixes**
- Fixed selecting multiple downloads with the tick box (ticks now accumulate, untick, and work on every row).
- Fixed the list header bar disappearing on light themes and columns no longer being resizable.
- Fixed selected rows turning header-coloured when FetchFlow is unfocused, and the tick box becoming invisible with them.
- Fixed the Color Scheme dropdown opening empty, and theme/palette choices silently resetting on every launch.
- Fixed the FetchFlow icon missing from the GNOME dock and taskbar.

---

## ✨ What's New in 9.1.15.17 — Maintenance

**What's new**
- **Cleaner upgrade on Windows:** if an older version left a startup shortcut behind, FetchFlow now clears it on first launch so the app no longer starts twice at login.

**Bug fixes**
- Fixed the download page on the website occasionally lagging one release behind.

---

## ✨ What's New in 9.1.15.16 — Autostart & System Tray Fixes

**What's new**
- **Real icon in the system tray:** FetchFlow now shows its own orange download icon on GNOME, KDE, and Wayland panels instead of a generic three-dot placeholder. The icon installs itself, so it also appears correctly on installs made before this fix.
- **Launch at login that actually works:** FetchFlow reliably starts in the background when you sign in, and automatically repoints itself to the current install location after an update or reinstall.

**Bug fixes**
- Fixed the "Start FetchFlow when I sign in" option not switching launch-at-login off when unticked.
- Fixed the system tray showing three dots instead of the FetchFlow icon.
- Fixed launch-at-login silently failing after a reinstall while Settings still showed it as switched on.

---

## ✨ What's New in 9.1.15.15 — Modernized Windows UI & Parity

**What's new (Windows & Cross-Platform)**
- **Integrated CSD Header Bar**: Sleek client-side decorated title bar with real-time Sun/Moon theme toggle button directly in the window caption.
- **Dynamic Category View Subtitle**: Window title bar dynamically reflects your active download view (e.g. `· All Unfinished`, `· All Finished`, `· Videos`).
- **Elevated Card-Style Download Rows**: Modern rounded cards with 6px border radius, alternating surface tints, smooth 120ms hover animations, and 1px accent active selection borders.
- **Capsule Pill Search Input**: Full-capsule search bar with integrated quick search button matching modern design systems.
- **Softened Dark Scheme Contrast**: Replaced pitch-black borders and surfaces with comfortable, refined `#2A3F3A` borders and `#131C1A` dark background for improved readability.
- **Windows Package Manager (Winget) Manifests**: Added support for automated Windows package installation via Winget (`winget install Mayanktaker.FetchFlow`).
- **Complete Visual Parity**: All controls, dialogs, buttons, and layouts now share an identical modern design language across both Linux and Windows.

**Bug fixes**
- Fixed maximize window boundary overflow under the Windows taskbar.
- Fixed selection highlight borders in download lists to track active color schemes smoothly.
- Fixed window close button behavior to consistently minimize to system tray.

---

## ⚖️ Why FetchFlow? (Comparison)

| Feature / Metric | FetchFlow v9 | Internet Download Manager (IDM) | Free Download Manager (FDM) | Wget / cURL |
|---|:---:|:---:|:---:|:---:|
| **Platform Support** | Linux (Wayland/X11), Windows | Windows Only | Windows, macOS, Linux | Cross-Platform (CLI) |
| **Native Wayland CSD** | **✓ Full Native** | ✗ No (Windows Only) | ✗ Partial (XWayland) | ✗ CLI Only |
| **Stream Acceleration** | **✓ Up to 32 Sockets** | ✓ Yes | ✓ Yes | ✗ Single-stream |
| **Video Sniffing & yt-dlp** | **✓ Built-in (1000+ Sites)** | ✓ Proprietary | ✗ Limited | ✗ No |
| **Browser Extensions** | **✓ Manifest V3** | ✓ MV3 | ✓ MV3 | ✗ No |
| **License & Cost** | **✓ 100% Free & FOSS (GPL-2.0)** | ✗ Commercial ($24.95) | ✗ Proprietary Core | ✓ Open Source |
| **Resource Footprint** | **✓ ~35 MB RAM (AOT Binary)** | ~40 MB RAM | ~120 MB RAM (Electron/Qt) | ~10 MB RAM |

---

## 📦 Installation & Packaging

FetchFlow distributes self-contained binaries for **Windows 11 / 10** and **Linux** with zero runtime prerequisites.

### Universal Installer (Recommended — CachyOS / Manjaro / Arch / Fedora / Debian / openSUSE)
```bash
curl -fsSL https://github.com/Mayanktaker/fetchflow/releases/latest/download/install-fetchflow.sh | bash
# Options: bash install-fetchflow.sh --version 9.1.24.0 --yes --check --uninstall
```
The script auto-detects your distro, installs system deps (`gtk4` + `libadwaita`, or `gtk3` on older systems, plus `ffmpeg`, `xdg-desktop-portal`), then installs the native package (`.pkg.tar.zst` on Arch-family, `.rpm` on Fedora, `.deb` on Debian/Ubuntu) with a portable `/opt/fetchflow` tarball fallback.

### Which version will I get? (picked automatically)
You don't need to choose — the installer checks your system and installs the right one:

- **Modern desktops** (GNOME, KDE Plasma, Ubuntu 24.04+, Fedora, Sway/Hyprland/COSMIC) → the **GTK 4** app (`fetchflow`). Needs GTK 4 + libadwaita, installed automatically if missing.
- **Older / GTK 3–only desktops** (Xfce, MATE, older Cinnamon) → the **GTK 3** app, with an extra `fetchflow-gtk3` launcher. Same features, classic look.
- **KDE Plasma** → the GTK 4 app. It respects your Breeze theme and the system tray works out of the box.
- **Arch / CachyOS / Manjaro** → detected on your machine; the right dependencies are installed for you (`yay -S fetchflow-bin` works too).
- **Windows 10/11** → a separate native app (no GTK involved) — see the Windows section below.
- **Want to force it?** Run the installer with `--gtk4` or `--gtk3`.

### CachyOS / Manjaro / Arch / EndeavourOS / Garuda
```bash
# Via AUR helper (simplest on Arch-family):
yay -S fetchflow-bin
# or: paru -S fetchflow-bin

# Via universal installer (handles deps + fallback automatically):
curl -fsSL https://github.com/Mayanktaker/fetchflow/releases/latest/download/install-fetchflow.sh | bash

# Or manually with the prebuilt package (download first:
# direct-URL pacman needs a .sig we don't publish yet):
sudo pacman -S --needed yt-dlp
curl -fsSL https://github.com/Mayanktaker/fetchflow/releases/latest/download/fetchflow-9.1.24.0-1-x86_64.pkg.tar.zst -o /tmp/fetchflow.pkg.tar.zst
sudo pacman -U /tmp/fetchflow.pkg.tar.zst
```
Package signatures (`.sig`) ship once signing is configured — see [docs/signing.md](docs/signing.md).

### Windows 11 / 10 (64-bit)
- **Windows Package Manager (Winget):**
  ```powershell
  winget install Mayanktaker.FetchFlow
  ```
- **Standalone Setup Wizard:** Download [`fetchflow-windows-x64-setup.exe`](https://github.com/Mayanktaker/fetchflow/releases/latest) from Releases for complete desktop integration, start menu shortcuts, and auto-start persistence.
- **Portable ZIP:** Download [`fetchflow-windows-x64-portable-9.1.24.0.zip`](https://github.com/Mayanktaker/fetchflow/releases/latest), extract to any folder, and run `fetchflow.exe` with zero installation required.

### Fedora / RHEL / CentOS / openSUSE (RPM)
```bash
sudo dnf install https://github.com/Mayanktaker/fetchflow/releases/latest/download/fetchflow-9.1.24.0-1.x86_64.rpm
```

### Debian / Ubuntu / Linux Mint / Pop!_OS (DEB)
```bash
sudo apt install ./fetchflow_9.1.24.0_amd64.deb
```

### Arch Linux / Manjaro / EndeavourOS (legacy manual PKGBUILD)
```bash
# Or build via PKGBUILD:
cd app/XDM/XDM.Linux.Installer && makepkg -si
```

### Universal Portable Tarball
```bash
tar -xzf fetchflow-linux-x64-9.1.24.0.tar.gz -C /opt/
/opt/fetchflow/fetchflow
```

### Flatpak
```bash
flatpak-builder --user --install --force-clean build-dir com.mayanktaker.fetchflow.yml
```

---

## 🧩 Browser Extensions (Manifest V3)

FetchFlow includes native Manifest V3 browser extensions with zero cloud telemetry:

| Browser Family | Supported Browsers | Package | Features |
|---|---|---|---|
| **Chromium** | Google Chrome, Brave, Microsoft Edge, Opera, Vivaldi | `fetchflow-chrome-extension-9.1.24.0.zip` | One-click takeover, context-menu download, in-page blob media capture, video bar, <kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>F</kbd> shortcut |
| **Gecko** | Mozilla Firefox, Floorp, LibreWolf, Waterfox | [Firefox Add-ons (AMO)](https://addons.mozilla.org/en-US/firefox/addon/fetchflow-browser-helper/) · [Direct XPI](https://github.com/Mayanktaker/fetchflow/releases/latest/download/fetchflow-firefox-extension-9.1.24.0.xpi) | Background streaming listener, seamless takeover, media sniffing, <kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>F</kbd> shortcut |


### Installation
- **Firefox:** Install directly with 1 click from **[Firefox Add-ons (AMO)](https://addons.mozilla.org/en-US/firefox/addon/fetchflow-browser-helper/)**, or download the standalone [.xpi release](https://github.com/Mayanktaker/fetchflow/releases/latest/download/fetchflow-firefox-extension-9.1.24.0.xpi).
- **Chrome / Chromium:** Open `chrome://extensions` &rarr; Toggle *Developer mode* &rarr; Click *Load unpacked* &rarr; Select `app/XDM/chrome-extension`.

---

## 🏗️ Architecture Overview

```
Browser Extension (Chrome / Firefox MV3)
    │  POST /download, /media, /tab-update, /vid, /link, /blob-upload, /sync, /args
    │  HTTP + WebSocket loopback on 127.0.0.1:8597..8603
    ▼
XDM.Core/BrowserMonitoring/IpcHttpMessageProcessor.cs   (on XDM.Core/HttpServer/NanoServer.cs)
    ├── ApplicationCore.cs              start/stop/resume, queues, scheduler, DB rows
    ├── VideoUrlHelper.cs / YDLWrapper/  yt-dlp format extraction
    ├── MediaParser/                     HLS (.m3u8), DASH (.mpd), YouTube
    └── Downloader/
          Progressive/SingleHttp   one URL -> parallel range pieces
          Progressive/DualHttp     separate audio + video -> FFmpeg mux
          Adaptive/Hls, Adaptive/Dash   segmented streams -> FFmpeg assembly
            ▼
Frontends (each imports XDM.Core.projitems as shared source)
    ├── XDM.Gtk4.UI   primary Linux shell (GirCore GTK4 + libadwaita)
    ├── XDM.Gtk.UI    GTK 3 compatibility shell (GtkSharp + Glade XML)
    └── XDM.Wpf.UI    Windows shell (.NET Framework 4.7.2)
            ▼
Storage: downloads.db (SQLite) + queues.db (binary) + <id>.state (resume)
         under ~/.fetchflow-app-data/
```

---

## ⌨️ Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| <kbd>Ctrl</kbd> + <kbd>N</kbd> | Open New Download Dialog |
| <kbd>Ctrl</kbd> + <kbd>V</kbd> | Open Video Downloader (Media Grabber) |
| <kbd>Ctrl</kbd> + <kbd>B</kbd> | Open Batch Download Dialog |
| <kbd>Ctrl</kbd> + <kbd>Q</kbd> | Exit FetchFlow Completely |
| <kbd>Delete</kbd> | Delete Selected Download Entry |
| <kbd>Shift</kbd> + <kbd>Delete</kbd> | Delete Download and Delete File from Disk |
| <kbd>F5</kbd> | Refresh Download List & Active Speeds |
| <kbd>Ctrl</kbd> + <kbd>,</kbd> | Open Settings & Preferences |
| <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>F</kbd> | Open Browser Extension Media & Download Panel |

---

## 🔧 Building from Source

### Prerequisites
- .NET SDK 8.0 (`net8.0`)
- GTK3 development libraries (`gtk3`, `glib2`, `cairo`, `pango`)
- Packaging tools: `tar`, `zip` (optional: `dpkg-deb`, `makepkg`)

> **Note on `rpmbuild`:** `build_all.sh` requires it, because every release ships an `.rpm`.
> It is **not packaged for Arch/Manjaro** and is not in the AUR, so a local full release build
> is not possible on Arch-family systems. Either push a `v*` tag and let GitHub Actions cut the
> release, or run `build_all.sh` on Fedora (`dnf install rpm-build`). For a local Arch-family
> install of just the Arch package, use `./scripts/rebuild-install.sh`.

### Build Everything (Binaries + Packages + Extensions)
```bash
bash build_all.sh
```

All compiled packages land in `fetchflow-release/`.

### Quick Dev Loop (Arch-family: Manjaro / CachyOS / Arch)
Build and install straight from source — runs the test suite, publishes the binary, builds the
Arch package, installs it with `pacman`, then repairs the launch-at-login entry:
```bash
./scripts/rebuild-install.sh               # build + install (asks for your sudo password)
./scripts/rebuild-install.sh --no-install  # build only, no sudo
```
This is a development loop only — for a full release matrix use `build_all.sh`.

### Run Automated Tests
```bash
dotnet test app/XDM/XDM.Tests/XDM.Tests.csproj
```

### Lint Shell Scripts
```bash
shellcheck -S warning scripts/*.sh build_all.sh xdm-updater.sh app/XDM/XDM.Linux.Installer/make-arch-pkg app/XDM/XDM.Linux.Installer/make-deb-pkg app/XDM/XDM.Linux.Installer/make-rpm-pkg
```
Runs automatically on every push via `.github/workflows/lint.yml`.

---

## 📁 System Configuration & Diagnostic Paths

| File / Folder | Standard Location | Flatpak / Sandbox Location |
|---|---|---|
| **Database & Metadata** | `~/.fetchflow-app-data/downloads.db` | `$XDG_CONFIG_HOME/fetchflow/downloads.db` |
| **Queues Configuration** | `~/.fetchflow-app-data/queues.db` | `$XDG_CONFIG_HOME/fetchflow/queues.db` |
| **Crash & Diagnostic Log** | `~/.fetchflow-app-data/crash.log` (5 MB auto-rotated) | `$XDG_CONFIG_HOME/fetchflow/crash.log` |
| **Installation Directory** | `/opt/fetchflow/` | `/app/bin/` |

### 🛟 Single-Instance Self-Recovery

FetchFlow allows only one running instance. If a previous instance ever becomes unresponsive (its internal message port stops answering), the next launch detects this within a couple of seconds and automatically takes over as the primary instance — the app always starts instead of silently exiting. The IPC listener is also supervised and rebinds itself if it ever stops unexpectedly, keeping browser-extension connectivity alive.

---

## ⭐ Reviews & Feedback

Your feedback powers FetchFlow's continuous refinement! If FetchFlow has accelerated your downloads or simplified media ingestion:

- **Leave a Review on Firefox Add-ons (AMO):** If you use the Firefox integration, please take 30 seconds to rate us and share your feedback on the **[FetchFlow AMO Review Page](https://addons.mozilla.org/en-US/firefox/addon/fetchflow-browser-helper/reviews/)**. It helps other users discover high-performance, telemetry-free downloading.
- **Star & Share the Repository:** A ⭐ on GitHub helps boost visibility across the open-source community.
- **Feature Requests & Bug Reports:** Have an idea for improvement, new video platform support, or UI enhancements? Open a discussion or ticket on **[GitHub Issues](https://github.com/Mayanktaker/fetchflow/issues)**.

---

## ☕ Support & Donate via PayPal

FetchFlow is **100% free, open-source, zero-telemetry, and ad-free software**. We build and maintain high-performance native desktop clients and browser integrations entirely independently.

If FetchFlow brings value to your daily workflow, consider supporting ongoing development, hosting, and test hardware:

<p align="center">
  <a href="https://www.paypal.com/donate/?business=mayanktaker_hell%40yahoo.co.in&currency_code=USD" target="_blank" rel="noopener">
    <img src="https://www.paypalobjects.com/en_US/i/btn/btn_donateCC_LG.gif" alt="Donate with PayPal" />
  </a>
</p>

<p align="center">
  <b>PayPal Account:</b> <code>mayanktaker_hell@yahoo.co.in</code>
  <br />
  <a href="https://www.paypal.com/donate/?business=mayanktaker_hell%40yahoo.co.in&currency_code=USD"><b>Click here to donate via PayPal &rarr;</b></a>
</p>

---

## 📜 Credits & License

- **Developer & Maintainer:** [Mayanktaker Computers & Web Development](https://mayanktaker.com)
- **Open-Source Heritage:** Built upon the original XDM foundation by [Subhra Sankha Sarkar](https://github.com/subhra74/xdm).
- **License:** [GNU General Public License v2.0 (GPL-2.0)](LICENSE)

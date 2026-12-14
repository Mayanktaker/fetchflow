# Changelog

All notable user-facing changes to FetchFlow are documented here.
For end users: what looks different, what's smoother, what no longer crashes.

---

## Unreleased

### Bug fixes

- **Lower memory use in a long session:** video capture no longer keeps every clip it has ever seen in memory, the temporary file each video lookup writes is deleted straight after use instead of accumulating in the system temp folder (which is RAM on many Linux systems), and the debug log caps itself at 5 MB instead of growing past 60 MB
- **A stuck video lookup no longer hangs the app:** lookups are stopped after two minutes instead of holding a thread and a helper process indefinitely, and only two run at a time, so switching quickly between video tabs cannot pile them up
- **Closed download windows are released:** cancelling a download or having one fail no longer leaves its progress window alive in the background; finished downloads also free their large working buffers instead of growing memory over time
- **Smoother list with many downloads:** selecting, filtering and repainting the download list no longer redoes full-list work per row, so a batch of active downloads stays responsive

---

## v9.1.24.0 (2026-12-12)

### What's new

- **Readable everywhere:** a full accessibility pass over all three interfaces (GTK 4, GTK 3, Windows) — secondary text that was too faint to read comfortably (download statuses, hints, sidebar counts, settings links) now clears the same readability floor in every colour scheme and on every surface, including hovered and selected rows
- **Your desktop text size applies:** the app follows your system text-scaling setting instead of fixed small text, and Windows dialogs now use the standard shared text sizes. The title pulse also stops when reduced motion is on
- **Keyboard-friendly downloads list:** Tab reaches each row's pause/open/delete actions, Tab-in lands on the selected download, clicking an action no longer leaves the buttons stuck open, and footer buttons are full-size click targets

### Bug fixes

- **Windows dark mode: selected downloads are readable again:** selected-row text was dark ink on a dark tint (near-invisible in every dark scheme). Selection now derives a readable ink from its tint, and Windows buttons show a proper keyboard focus ring in both themes
- **Colour schemes recolour the whole GTK 4 list:** picking a scheme now updates the list surfaces themselves, not just accents — no more half-old colours after a scheme change
- **Extension installer messages readable:** success/failure lines in the browser-setup window use theme colours that clear the readability floor (were washed-out blue/brown)

---

## v9.1.23.0 (2026-11-26)

### What's new

- **Verify a download while it downloads:** the New Download window takes an optional checksum — paste the SHA-256, MD5, SHA-1 or SHA-512 the site publishes and FetchFlow checks the finished file against it. A mismatch marks the download failed with the reason instead of quietly handing you a file that looks fine
- **`--checksum` on the command line:** `fetchflow --url <link> --checksum <hash>` does the same for scripted downloads
- **Test Capture reaches the Chrome extension:** the popup's end-to-end self-test — start a real download, watch FetchFlow take it over — is now in Chrome as well as Firefox

### Bug fixes

- **The update banner stops crying wolf:** the update check compared releases against a version string that never changed, so every start announced a newer version. It now compares against the version you actually installed
- **One close button per window:** the Media Grabber, License and Download Complete windows no longer carry a second "Close" button beside the titlebar's ✕
- **The Firefox right-click menu works again:** the extension requested the wrong permission name for its menus, so "Download with FetchFlow" could fail to appear. Menu entries are also created once per install instead of on every background wake
- **Quieter, leaner extension packages:** both extensions drop their unused permissions and dead pages, and the AMO validator now reports zero errors and zero warnings

---

## v9.1.22.0 (2026-11-06)

### Bug fixes

- **Large downloads no longer save broken files:** a transfer could reach 100% and still be a few kilobytes short, which is why a freshly downloaded RPM kept refusing to install. FetchFlow now finishes the file at its true size, and if a transfer ever ends short it tells you instead of handing over a damaged file
- **The New Download window finally tells you the file size:** it used to show "File size: ---" for anything you typed or pasted, because only the browser ever passed a size along. The window now asks the server itself, so you see how big the download is before you start it

---

## v9.1.21.0 (2026-11-05)

### What's new

- **FetchFlow wears your KDE accent:** on Plasma the progress bars, checkboxes, switches and selected rows now use the accent colour you picked in System Settings, instead of a blue or rose of FetchFlow's own, so the window finally matches everything around it
- **A switch for it:** Settings → Appearance has "Use the desktop's accent colour (KDE Plasma)". Turn it off and your own colour scheme comes back exactly as it was

### Bug fixes

- **No more clashing backgrounds under a desktop accent:** while the app matches your desktop, its list surfaces go neutral, so a blue accent never lands on a colour-tinted card

---

## v9.1.20.0 (2026-11-05)

### What's new

- **Downloads finish in a blink:** the last step of a download used to copy the entire file a second time, which could leave a large transfer sitting at 100% for minutes. It is now a rename, so the file is ready the moment the progress bar hits the end
- **Half the temporary disk:** every download now writes into a single temporary file instead of one file per chunk, so a large transfer no longer needs roughly twice its size in free space
- **Fedora 44 and 45 download properly:** those releases ship a newer OpenSSL that the runtime behind FetchFlow cannot use on its own; the RPM package now brings the library it needs, so HTTPS downloads no longer abort

### Bug fixes

- **No more empty holes in a resumed file:** if the temporary data for a paused download has gone missing or is shorter than the saved progress, FetchFlow now says so instead of resuming and leaving blank space inside your file
- **Saved progress matches the disk:** pausing a download can no longer record bytes that had not reached the disk yet, which used to make a resumed file shorter than it claimed to be

---

## v9.1.19.0 (2026-10-29)

### What's new

- **Interactive download complete notifications:** every finished download (including queued, background, and batch transfers) now triggers a desktop notification banner with quick "Open" and "Open Folder" action buttons, plus clicking the banner opens the downloaded file directly, even when the download complete popup dialog is disabled in Settings
- **Configurable notification duration:** you can now choose how long desktop notifications remain on screen (5s, 10s, 15s, or 30s) under Settings → Notifications
- **Download completion audio for all transfers:** the completion chime now plays whenever any download finishes (including queued and background downloads), even when the download complete popup window is disabled
- **Smart video detection notifications:** visiting media-heavy websites no longer floods your desktop with dozens of notification banners. Video detections are now coalesced into a single notification that updates in-place with the detected item count, clicking the banner or its "Media Grabber" action opens Media Grabber directly, a "Dismiss" action closes the active alert, and the batching delay (1s–5s) and notification toggle can be configured in Settings under Notifications

### Bug fixes

- **Missing download complete notifications:** fixed downloads finishing silently without any desktop alert when the download complete modal window was turned off or when downloads completed non-interactively in the background
- **Video detection notification spam:** fixed multiple stacked desktop notification popups when loading websites containing dozens or hundreds of media items

---

## v9.1.18.0 (2026-10-27)

### What's new

- **About now opens the project on GitHub:** the website link in the About window points straight at the repository, so releases, source and issues are one click away on every desktop and on Windows
- **Keyboard shortcuts for the whole app:** flip the theme (Ctrl+T), open batch download (Ctrl+B) or the scheduler (Ctrl+Shift+Q), import/export (Ctrl+I), settings (Ctrl+,) and About (F1); act on the selection with open (Ctrl+O), copy link (Ctrl+C), restart (Ctrl+R) or save-as (Ctrl+S); Alt+Enter shows properties and Ctrl+Shift+V grabs video. Ctrl+F, Ctrl+N and Ctrl+Q keep working as before
- **Empty lists explain themselves:** Active and Complete now show a friendly note with an Add download button when there is nothing to show, and say plainly when a search matched nothing, with a Clear search button to get back to the full list
- **See what's selected:** the bottom bar counts your selection ("N selected") so multi-select actions are never a guess, and hides again once nothing is selected
- **A footer that tells the truth when idle:** it now says Idle when nothing is downloading — and says plainly when that's because Browser Monitoring is off — and counts queued downloads alongside the running ones and the live speed
- **The theme follows your system live:** with Follow System on, switching your desktop between light and dark repaints FetchFlow immediately instead of waiting for a restart
- **The completion sound plays again:** with "Play sound when download finishes" turned on in Settings, a chime now rings as each download finishes on the modern Linux interface
- **Saved logins, overwrite and palette tools in Settings:** the modern Linux interface now manages saved site credentials (add, edit and delete), offers "overwrite existing files" and "auto-select folder by category" switches, and can export all colour schemes to a JSON file or validate a palette file — all under the new Credentials tab and the Appearance card
- **Checkboxes and Select All follow your colour scheme:** tick marks used to stay the same blue whatever accent you picked; they now match the rest of the interface
- **The finished list reads calmer:** completed downloads sit on a quieter background in both light and dark mode, matching the classic interface

### Bug fixes

- **Select All now acts on the list you are looking at:** the toolbar button no longer selects rows in the hidden Active or Complete list
- **The right link gets copied:** Ctrl+C copies the address of the download in the view you are looking at, even if rows in the other list are still highlighted
- **The selection count keeps up when you switch views:** the "N selected" line and the Select All label refresh as soon as you move between Active, Complete and a category
- **The tray shows what's downloading:** the menu's status line reports active and queued transfers with the live speed
- **"File ready" notification in the modern interface:** finishing a download now raises the same desktop notification the classic interface always showed
- **Small buttons and badges no longer shift by a pixel between states,** and every text size on the modern Linux interface comes from the same scale
- **The waiting state pill now has its own styling** instead of borrowing the default look

---
## v9.1.17.0 (2026-10-23)

### What's new

- **A redesigned main window:** the view name and item count sit in a headline above the list, Active and Complete live in a calm sidebar with live counts, and each download is a roomier card with a thin progress bar
- **Rows that explain themselves:** every transfer shows a state pill — Downloading, Paused, Queued or Failed — and hovering a row reveals its shortcut (pause, resume, open file, or open folder on finished downloads)
- **A footer that reports:** it opens with "N active · speed" (or Idle when quiet) and clicking it opens the progress window; the window subtitle and a small pulsing dot mirror the live state while transfers run
- **Search that teaches itself:** results filter as you type, the match is underlined in your accent colour, `site:` and `folder:` narrow the search, and an empty result explains itself with a Clear search button
- **Settings, GNOME-style:** pages are tabs with icons across the top, options sit in grouped cards, and every change applies immediately — there is no Save button anymore
- **Your colour scheme everywhere:** the accent now reaches switches, buttons, checkboxes, progress bars and the sidebar selection on the modern Linux interface, and icons stay readable on dark themes
- **About pages that work:** Credits no longer shows a stray bracket, Legal shows the real license text, and the full license is also readable under Help → License with a Copy button

### Bug fixes

- Saving settings no longer closes the app, including when changing the theme
- Selecting several downloads no longer collapses as soon as progress updates
- The Browser Monitoring switch in the bottom bar works again
- The sidebar counts sit beside each view instead of being glued to its name, and stay readable on the selected row
- The footer no longer repeats a transfer's state twice, and long folder paths no longer push Size and Progress out of the window

---
## v9.1.16.0 (2026-10-05)

### What's new

- **Next-generation Linux desktop interface (GTK 4):** A brand new modern interface built for modern Linux desktops with smooth scaling, crisp native controls, and modern dark and light themes that match your system appearance.
- **Classic desktop compatibility mode:** Older Linux desktops continue to run smoothly via a dedicated GTK 3 compatibility launcher (`FetchFlow (GTK 3)`).
- **Redesigned dialogs:** Settings, queues & scheduling, batch downloading, file checksum verification, video stream grabbing, and download properties now feature clean, unified layouts with full keyboard navigation and accessible shortcuts.
- **FetchFlow now saves `.torrent` files:** if you click a torrent link, FetchFlow picks it up like any other download and files it under Documents with the rest of your documents. It saves the torrent file itself — opening it is up to your torrent client
- **Extension pages now name themselves:** the connection-error, monitoring-disabled and register pages used to show a bare extension address in the tab. They now say what they are, so you can tell at a glance which one you are looking at

### Bug fixes

- **Fewer silent failures while finishing a download:** if something went wrong while closing a connection or saving a file, FetchFlow now writes it to its log instead of quietly forgetting it. If a download ever appeared to stall for no reason, this is the place to look
- **Safer handling of settings that arrive from the browser:** the value a website can suggest for a file name is cleaned more consistently before it reaches your disk
- **Settings and downloads start up more reliably under heavy threading:** two internal startup paths could in rare cases hand back a half-initialised object to a download running in the background

---
## v9.1.15.18 (2026-09-29)

### What's new

- **Your theme and color scheme now remember themselves:** both used to reset to the default every time you opened FetchFlow
- **The color scheme list no longer opens empty:** it shows the scheme that is actually in use
- **New defaults:** Charcoal Blue for dark mode and Classic Blue for light mode, so following your system picks a classic blue either way
- **Drag any column to make it wider:** the downloads header is now a real column header — pull the edge between selection, file name and size to fit your screen, and the headings move with the columns
- **A header you can actually read:** the strip above the list is taller and roomier, the sort arrow sits on the column you're sorting by, and the other columns keep a small hint that they can be sorted too
- **Select-all in the header:** the tick box in the header now shows whether nothing, some or everything is selected, and clicking it fills or clears the list in one go
- **More air between downloads:** list items are spaced further apart so each download is easier to scan and click
- **Softer, more modern surfaces on Linux:** buttons, menus, popovers, search boxes and cards drop the old hard-edge gradients in favour of flat surfaces with rounder corners, matching the look of current GNOME and other modern Linux desktops
- **Roomier rows on Windows too:** the Windows download list now uses the same roomier spacing and a clearly visible column divider you can drag
- **Buttons that all match:** the Add / Edit / Delete / Defaults row in Settings and the queue buttons no longer look like plain text next to Cancel and Save — every button in a row now has the same border and lights up the same way on hover
- **Hover you can actually see:** borderless buttons (the small Copy, Default and Browse links) now show a clearly visible highlight when you point at them, instead of barely reacting

### Bug fixes

- Fixed the download list header on Linux looking clipped and misaligned against the file names and sizes
- **The column header bar is visible again on light themes** — it had gone transparent and blended into the background
- **Columns can be resized again** on every theme, light and dark
- **You can now see where to drag a column:** a divider sits between the download list headings and lights up when you point at it
- **Selecting several downloads works again:** the tick box now responds on click, and it is a larger, clearer box so it is easy to hit and easy to see. Row hover highlighting is fixed too
- **The header's select-all tick is now big enough to read and hit**
- **Softer unfocused rows:** when FetchFlow loses focus, selected downloads no longer turn the same colour as the header — they fade to a light tint instead
- **Correct icon in the GNOME dock and taskbar:** the window now carries the same app ID as its launcher entry, so the shell shows the FetchFlow icon instead of a generic one

---
## v9.1.15.17 (2026-09-28)

### What's new

- **Cleaner upgrade on Windows:** if an older version left a startup shortcut behind, FetchFlow now clears it on first launch so the app no longer starts twice at login

### Bug fixes

- Fixed the download page on the website occasionally lagging one release behind

---

## v9.1.15.16 (2026-09-28)

### What's new

- **Correct icon in the Linux system tray:** FetchFlow now shows its own orange download icon on GNOME, KDE, and Wayland panels instead of a generic three-dot placeholder
- **Launch at login now actually works:** FetchFlow reliably starts in the background when you sign in, and repoints itself to the current install location after an update or reinstall
- **Consistent start-at-login on Windows:** the installer and the in-app setting now use the same mechanism, so choosing it during setup and toggling it in Settings always agree

### Bug fixes

- Fixed the "Start FetchFlow when I sign in" option not switching launch-at-login off when unticked
- Fixed the system tray showing three dots instead of the FetchFlow icon
- Fixed launch-at-login silently failing after a reinstall while Settings still showed it as switched on
- Fixed FetchFlow starting twice at login on Windows when the installer option and the in-app setting were both used
- Fixed Settings showing start-at-login as off on Windows even though an earlier install had turned it on


## v9.1.15.15 (2026-09-27)

### What's new

- **More robust one-line Linux installer:** piping the installer via `curl | bash` now works reliably on all distros

### Bug fixes

- Fixed the app failing to start on Arch, CachyOS, and Manjaro with an application-bundle error (packaging no longer strips the binary)

---

## v9.1.15.14 (2026-09-27)

### What's new

- **One-line Linux installer:** a single command now detects your distro (Arch, CachyOS, Manjaro, Fedora, Debian, openSUSE) and installs the correct native package automatically
- **Arch, CachyOS & Manjaro support:** brand-new native system package plus AUR availability (`yay -S fetchflow-bin`) — no more manual tarball setup

### Bug fixes

- Fixed installation failing on Arch-based distros with a "conflicting files" error
- Fixed missing license info in the Debian package

---

## v9.1.15.13 (2026-09-17)

### What's new

- **Refined Windows Desktop Experience:**
  - Modern integrated title bar featuring an instant Sun/Moon theme toggle button
  - Dynamic category subtitle in the window title showing your active view (All Unfinished, Videos, Music, etc.)
  - Card-style download list with elegant rounded corners and smooth animated hover and selection transitions
  - Modern capsule pill search bar for intuitive searching and filtering
  - Rounded action buttons, toolbar cards, and status bar matching the Linux desktop interface
  - Softened, comfortable dark mode colors with improved contrast and eye comfort
- **Windows Package Manager (Winget) Support:**
  - Official Winget installation manifests for seamless one-line setup and package management
- **Visual Parity:**
  - Complete aesthetic and fluidity alignment between Linux and Windows editions

### Bug fixes

- Fixed window border clipping when maximizing on Windows
- Fixed download row selection highlight borders to smoothly follow the active color theme
- Fixed window close button behavior to consistently minimize to tray

---

## v9.1.15.12 (2026-09-17)

### What's new

- **Windows UI enhancements:**
  - Modern About dialog with high-resolution FetchFlow branding and quick links
  - "Verify Checksum" button directly inside the download completion window
  - 10-second auto-close countdown timer on completion window that pauses when hovering
  - Dynamic file-type icons in the download complete dialog
  - Streamlined main menu with single Import / Export access matching Linux
- Automated user-facing release notes for all published releases

### Bug fixes

- Fixed missing "Schedule" option in the in-progress downloads menu on Windows
- Fixed "New Queue" label in the video download window to correctly show "File:"
- Fixed unlocalized title in the download progress window on Windows
- Fixed settings window navigation when opened from specific menu shortcuts

---

## v9.1.15.11 (2026-09-16)

### What's new

- **Windows (WPF) reaches full parity with Linux (GTK)**
  - 14 color schemes (7 dark + 7 light) with live switching and Follow System
  - Checksum and Import/Export dialogs now on Windows
  - GTK-parity menu icons and Remix geometry icon library
  - Card-row download list styling matching Linux
- Official FetchFlow branding across exe, installer, tray icon, and shortcuts
- Windows setup installer and portable ZIP now built automatically by CI
- First-ever Windows artifacts included in GitHub releases

### Bug fixes

- Fixed invisible checkboxes and missing progress digits in download lists
- Fixed browser extension blob hijack issue
- Fixed Application alias for markup compile on Windows

---

## v9.1.15.4 (2026-09-14)

### What's new

- MP3 conversion with bitrate selector for audio/video downloads
- Audio bitrate badges in the video download window
- Tab refresh button in the browser extension
- Firefox AMO store link added to the app and website

### Bug fixes

- Filtered MHTML storyboard sheets from media detection
- Fixed YouTube audio extraction pipeline

---

## v9.1.15.3 (2026-09-07)

### What's new

- Multi-signal tab matching for YouTube and consolidated resolution detection
- Firefox AMO store link in README and website

---

## v9.1.15.2 (2026-09-05)

### Bug fixes

- Extension stability and media detection improvements

---

*Older releases: see [GitHub Releases](https://github.com/Mayanktaker/fetchflow/releases) for the full history.*

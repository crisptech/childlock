# Changelog

All notable changes to ChildLock are listed here. Versions follow [Semantic Versioning](https://semver.org/).

## 0.7.0 - 2026-12-31

- New look for every ChildLock window: rounded tiles in the style of the Locked badge, in dark and light.
- New: Settings starts with what people change most (unlock word, hotkey, what to lock, countdown, start at sign-in), without scrolling. Everything else is behind **More options**.
- New: a left click on the padlock opens a small panel with **Lock now**, **Keyboard**, **Mouse**, **Cleaning**, **Pause hotkey**, Settings and Exit. A right click still opens the full menu.
- Changed: every change in Settings counts right away, so Save and Cancel are gone. A new unlock word counts when you finish it; Esc keeps the old one, and a half-typed word is never used.
- Changed: the unlock word shows as dots in Settings until you click the eye.
- Changed: the lock hotkey and auto-lock now also work while Settings is open. The hotkey only pauses while you record a new one.
- Changed: a hotkey that another app uses, or a word that can't be typed while locked, is refused right where you enter it.
- Changed: turning on **Run as administrator** asks before ChildLock restarts.
- Changed: numbers say what they mean ("Off", "2 minutes") and have plus and minus buttons. You can still type them.
- Changed: the countdown badge has a ring that empties, and a keyboard-only or mouse-only lock shows a keyboard or a mouse.
- Changed: Settings says so when the lock hotkey doesn't work, because another app took it or because it is paused, and that a mouse-only lock ends with the hotkey instead of the word.
- Fixed: with **Ask for the word** on, pointing at the padlock still showed the unlock word. It is now left out.
- Faster: Settings opens in about half the time (447 instead of 942 ms, including starting ChildLock).

## 0.6.0 - 2026-12-25

- New: an installer, `ChildLock-Setup.exe`. It always uses `C:\Program Files\ChildLock`, where no other program can swap the exe that starts with admin rights, and adds ChildLock to the Start menu and to **Settings > Apps**. The portable `ChildLock.exe` is still there and works as before.
- New: `--quit` closes the running ChildLock, for updates and scripts. It is refused while ChildLock is locked or counting down, and a program without admin rights can't use it on a copy that has them.
- New: `--uninstall --quiet` cleans up without questions and keeps your settings.
- New: the release notes list the SHA-256 of each file, and the README explains the Windows warning about unsigned downloads.
- Fixed: in dark mode, ChildLock could crash at start while certain other .NET apps were open, which could leave it missing after sign-in. With a second copy open, 0.5.0 failed 5 of 5 starts; now 0 of 5.

## 0.5.0 - 2026-12-24

- New: ChildLock can tell you when a newer version is out. **Check for updates** in the tray menu asks GitHub right away; the setting of the same name does it once a day and shows a notice once per version. The setting is off by default, and with it off ChildLock makes no connections at all (watched for 42 seconds after start: 0, against 1 with it on). It never downloads or installs anything itself.
- Fixed: changing the display scale, or docking a laptop, while Settings was open cut off its right side and left it at the wrong size. Settings and the unlock word prompt now keep their layout, and Settings stays within the screen. They look a little soft until ChildLock restarts.
- Fixed: after a scale change, a copy that was already running showed the badge at the old size (178x70 instead of 267x105 pixels when going from 100 to 150%).
- Fixed: the corners of the Settings cards were squared off at scales above 100%.
- Checked: Settings, the prompt and the badge at 125, 150 and 175%.
- New: Settings, the prompt, the badge and cleaning mode grow with the Windows text size (up to 225%), and Windows contrast themes replace ChildLock's own colors.
- New: screen readers get the description and unit of every setting, and are told about warnings and errors.
- New: **Way out on the badge** (off by default) adds "Ctrl+Alt+Del unlocks" for people who don't know ChildLock.
- Changed: a left click on the padlock opens the menu too. It used to do nothing.
- Changed: a click anywhere on a row in Settings flips its switch, not just on the switch itself.
- Changed: in cleaning mode, pressing a key brings back the note on how to finish. It used to stay almost invisible after 4 seconds.
- Changed: **Lock only** no longer lists "Keyboard and mouse". If your default locks only one of them, **Lock keyboard and mouse** has its own menu item.
- Changed: "Protect Settings" is now called "Ask for the word", since it also covers pausing and exiting.
- Changed: the option list, the uninstall questions and other messages follow the dark theme. Uninstall now suggests keeping your settings instead of deleting them.
- Fixed: the error about the unlock word stayed in Settings after you corrected it.
- Fixed: tabbing through Settings could leave a row's description cut off.
- Changed: a copy started with `--settings` shows simple notifications without buttons, so it never touches the Start menu entry of your normal copy.
- Changed: the README now recommends `C:\Program Files\ChildLock` as the place for the exe.

Numbers (0.4.0 to 0.5.0, same PC, measured alternately): exe 445,417 to 465,897 bytes (+5%), start time unchanged within the noise of three comparisons, private memory 12.7 to 12.8 MB (about 16.5 MB once an update check has run). All 232 tests pass, 11 of them against the real exe with 0 key, mouse, touch or pen events leaking while locked.

## 0.4.0 - 2026-12-24

- New: touchscreens and pens are blocked whenever the mouse is locked. Apps read those directly, so taps used to get past the lock: in the test, 0.3.0 let 1 of 1 finger taps and 1 of 1 pen taps through, and 0.4.0 lets none through. Tested with touch and pen input synthesized by Windows, not yet on a real touchscreen.
- New: `--help` (also `-h` and `/?`) lists the command-line options.
- Changed: a mistyped option, a missing value or an unknown theme is now reported, and ChildLock doesn't start. It used to ignore them, so `--setings x.json` quietly ran with your normal settings.
- Changed: the sign-in task, the Start menu entry and the notification registration carry the Crisp Tech name. An existing install is moved over the first time 0.4.0 runs with admin rights; without them, the old sign-in task keeps working. Exit an older ChildLock before starting this one; it tells you if you forget.
- Changed: Pure Tech is now Crisp Tech. The license, author details and about text name Crisp Tech, and links point to github.com/crisptech, where the project now lives (old links still forward). The tray library submodule (puretech-tray-dotnet) is fetched from its new address.

- Fixed: more of the code that runs on a key press is compiled ahead of the first lock. In 6 runs each, the slowest input callback went from a median of 0.65 ms to 0.16 ms.

Numbers (0.3.0 to 0.4.0, same PC, measured alternately): exe 421,353 to 445,417 bytes (+6%), start 280 to 253 ms, private memory 12.1 MB for both, no measurable CPU when idle. All 190 tests pass, 11 of them against the real exe with 0 key, mouse, touch or pen events leaking while locked.

## 0.3.0 - 2026-11-15

New look:

- Settings is rebuilt in the Windows 11 style: a header, one rounded card per group, on/off switches, and a Save button in the accent color. It follows light and dark, fits small laptop screens (the cards scroll), and the mouse wheel scrolls the page instead of changing a number box you happen to point at.
- New icon: a white padlock on a rounded tile, blue when ready, red when locked and grey when paused, with an open shackle when unlocked. It is drawn for each size, so it stays clear in the tray, where the old glyph washed out at 16 px.
- The badge has smooth corners, a thin light edge that keeps it readable on dark video, and a soft shadow. It fades in, and fades out when you unlock.
- Cleaning mode shows a padlock inside a ring that empties as the time runs out.
- The unlock word prompt matches the new look.

Fixed:

- Keys still held when ChildLock unlocks no longer reach the app that has focus. After holding the hotkey to unlock, or while the last letter of the word was still down, 0.2.0 let those keys through as soon as it unlocked; now they are swallowed until you let go. In the test that holds the hotkey, 4 key events leaked before and 0 do now.
- **Cancel** and Esc now close Settings. In 0.2.0 only Save or the X did.
- The first keys of a lock no longer stall for a millisecond or more. The slowest input callback went from 0.6 to 1.6 ms down to 0.26 to 0.38 ms, and the average from about 25 to about 10 microseconds.
- A copy started with `--settings` keeps its toast icon beside that settings file instead of in your real ChildLock folder.

Numbers (0.2.0 to 0.3.0, same PC, measured back to back): exe 392,681 to 421,353 bytes (+7%), start unchanged (276 to 300 ms against 271 to 286 ms), private memory 11.3 to 12.1 MB, still no measurable CPU when idle. All 152 tests pass, 9 of them against the real exe with 0 key or mouse events leaking while locked.

## 0.2.0 - 2026-10-31

New:

- Lock only the keyboard or only the mouse, from the tray (**Lock only**) or as the default for the hotkey and auto-lock. A mouse-only lock ends when you press the hotkey again.
- Hold the lock hotkey for 3 seconds (2 to 10, or off) to unlock without typing. A hotkey still held from locking never counts, and any other key starts the hold over.
- Cleaning mode: every screen goes black with a note that fades away, the keyboard and mouse are locked, and it ends by itself after 60 seconds (0 to 600, or never) by fading the screens back in.
- The badge shows on every monitor and follows monitor changes. It can be hidden (the countdown always shows), and can show a dot for each correct character of the unlock word.
- The unlock word can be a phrase: any length up to 64, letters, digits and spaces. Settings warns about short, common or sequential words instead of refusing them.
- Optional: ask for the unlock word before Settings, pausing the hotkey or exiting.
- Optional: hide the unlock word from the tray tooltip.
- The tray icon, menu and notifications now use PureTech.Tray: native menus that follow Windows dark mode, toasts with buttons such as **Open Settings**, and an icon that comes back after Explorer restarts or starts late at sign-in. ChildLock adds a Start menu shortcut so its toasts show under its own name.
- Declining the admin prompt no longer stops ChildLock: it runs without admin rights, stops asking, and explains what that means. **Run as administrator** in Settings turns it back on and restarts ChildLock elevated.
- Start at sign-in works without admin rights too (per-user startup entry), and switches to the elevated task once ChildLock runs as admin.
- `--uninstall` removes the sign-in entry, the Start menu shortcut and toast registration, and optionally your settings. `--no-elevate` skips the admin prompt once.
- Settings are grouped into Locking, Unlocking, Badge and sound, Cleaning mode and Startup.
- GitHub Actions builds and unit-tests every push on Windows, and publishes `ChildLock.exe` to a release for each version tag.

Fixed:

- Keys still held down when ChildLock unlocks (the last letter of the word, or the hotkey) no longer auto-repeat into the app that has focus.
- Auto-repeat of a key held down when the lock started (such as the `L` of Ctrl+Alt+L with no countdown) no longer counts as typing the unlock word.
- Exiting during a countdown no longer runs leftover work against the closed badge and tray icon.
- The badge moves to the right place after a resolution or monitor change.
- Starting a lock closes an open Settings window instead of leaving it clickable during a keyboard-only lock.
- A failed input hook is reported as such in the diagnostics log instead of as an exit.
- Small resource leaks in the badge and the Settings window, and the diagnostics log can no longer throw when its file is locked.

## 0.1.0 - 2026-10-29

- First release of ChildLock: lock the keyboard and mouse with a hotkey (default Ctrl+Alt+L), the tray menu, or automatically after a set idle time.
- Blocks every key (including Win, Alt+Tab, Alt+F4, media and volume keys) and all mouse and touchpad movement, clicks and scrolling. In testing, 0 of 166 synthesized key and mouse events got through while locked.
- Unlock by typing a secret word (default `unlock`, not case-sensitive). 1,000,000 random key presses never unlocked it.
- Countdown before locking (default 3 seconds, 0 to 10), cancelled with Esc or the hotkey.
- Small click-through "Locked" badge in the top-right corner; the screen otherwise stays as it is and the PC stays awake while locked.
- Ctrl+Alt+Del or Windows locking always unlocks ChildLock, so you can never get stuck.
- Runs with admin rights so input to admin windows is blocked too; optional start at sign-in through Task Scheduler with no admin prompt.
- Settings window that follows the Windows light or dark theme; running ChildLock again opens it.
- Optional lock and unlock chime, pause hotkey, and a reminder of the unlock word in the tray tooltip.
- One 254 KB exe, about 11 MB of private memory, no measurable CPU when idle, and about 6 microseconds per input event while locked.

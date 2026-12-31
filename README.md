<p align="center">
  <img src="docs/images/banner.png" alt="ChildLock: let them mash the keys, nothing happens" width="100%">
</p>

<p align="center">
  <a href="https://github.com/crisptech/childlock/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/crisptech/childlock?color=0067c0"></a>
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0067c0">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512bd4">
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-2ea043"></a>
  <a href="https://github.com/crisptech/childlock/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/crisptech/childlock/actions/workflows/ci.yml/badge.svg"></a>
</p>

<p align="center">
  <b><a href="https://github.com/crisptech/childlock/releases/latest">Download ChildLock.exe</a></b> (about 490 KB, no installer)
</p>

# ChildLock

Lock your keyboard and mouse with one shortcut, so a kid (or a cat) can bang on the keys and grab the mouse without anything happening. Whatever is on screen keeps playing. Type a secret word to unlock.

Made for:

- letting a kid watch a video without pausing, closing or "fixing" it
- stepping away for a minute without your open work getting wrecked
- wiping the keyboard and mouse without triggering anything

## Features

- **Locks everything:** every key, including Win, Alt+Tab, Alt+F4, Ctrl+Esc, media keys and volume keys, plus the whole mouse or touchpad (movement, clicks and scrolling), touchscreen and pen. The cursor stays frozen.
- **Or just half of it:** lock only the keyboard (let them click around a game) or only the mouse (so a video can't be paused by a stray click while you type).
- **Unlock with a secret word or phrase:** just type it while locked (default `unlock`, but pick your own). Spaces are allowed, so `purple giraffe` works. Random key mashing won't hit a decent word: in a test of 1,000,000 random key presses `unlock` never unlocked.
- **Or hold the hotkey:** hold the lock hotkey (Ctrl+Alt+L) for 3 seconds to unlock, without typing anything.
- **Cleaning mode:** every screen goes black so smudges and dust show up, and the keyboard and mouse are locked while you wipe them. A ring around the padlock shows the time left: it ends by itself after a minute, or when you unlock.
- **Screen stays as it is:** a small "Locked" badge appears in the top-right corner of every monitor and clicks pass straight through it (or hide it completely). The PC is kept awake while locked, so a video doesn't get cut off by sleep or the screensaver.
- **Countdown before locking:** 3 seconds by default (0 to 10), so you can step back or start the video. Press Esc or the hotkey again to cancel.
- **Three ways to lock:** a hotkey (default **Ctrl+Alt+L**), a click on the padlock near the clock, or automatically after a set number of idle minutes (off by default).
- **Always a way out:** pressing Ctrl+Alt+Del, or Windows locking (Win+L), unlocks ChildLock too.
- **Keep older kids out of Settings:** optionally ask for the unlock word before Settings, pausing or exiting.
- **Small and light:** one exe of about 490 KB, no installer, and no measurable CPU when idle.
- **Follows your Windows light or dark theme**, in every window and the tray menu.
- **Follows your accessibility settings:** contrast themes, the Windows text size (up to 225%, picked up when ChildLock starts), and screen readers.
- **Offline unless you ask:** it can tell you when a newer version is out, but only if you turn that on. See [Going online](#going-online).

## Requirements

- Windows 10 or 11 (64-bit)
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (Windows offers to install it the first time if it's missing)

## Install

1. Get it from the [latest release](https://github.com/crisptech/childlock/releases/latest), in one of two ways:
   - **Installer:** download and run `ChildLock-Setup.exe`. It puts ChildLock in `C:\Program Files\ChildLock` and adds it to the Start menu and to **Settings > Apps**.
   - **Portable:** download `ChildLock.exe` and put it in a folder of its own. `C:\Program Files\ChildLock` is the safest place: ChildLock normally runs with admin rights, and there no other program can swap the exe without your OK. (In a folder you make directly under `C:\`, any signed-in user can change files.)
2. Start ChildLock and click **Yes** at the Windows admin prompt. With admin rights ChildLock can also block input aimed at admin windows such as Task Manager; without them, Windows would let keys through to those windows. If you click **No**, ChildLock still runs (and stops asking); you can turn admin rights back on in Settings.
3. A padlock appears in the notification area. On Windows 11 new icons start hidden behind the **^** arrow; drag it onto the taskbar to keep it visible.
4. Optional: open **Settings** and turn on **Start at sign-in**. With admin rights this creates a Task Scheduler task, so it starts with admin rights at sign-in without asking every time. Without admin rights it uses the normal per-user startup entry instead.

ChildLock shows its notifications as Windows toasts, some with buttons such as **Open Settings**. For Windows to show them under ChildLock's name, the portable version adds a "ChildLock" shortcut to your Start menu the first time it shows one. `ChildLock.exe --uninstall` removes it again.

### If Windows warns about the download

The files aren't signed with a paid certificate, so Windows may say that it protected your PC or that the publisher is unknown. To check that you have the real file, compare its SHA-256 with the one in the release notes:

```powershell
Get-FileHash .\ChildLock-Setup.exe
```

If they match, choose **More info**, then **Run anyway**. If they don't, delete the file.

### Updating

Run the new `ChildLock-Setup.exe`; it closes the running copy (unless it is locked), and your settings stay. For the portable version, exit ChildLock and replace `ChildLock.exe`. If you used the portable version in `C:\Program Files\ChildLock`, the installer simply takes over from there.

## Using it

<p>
  <img src="docs/images/badge-countdown.png" alt="Countdown badge" height="70">
  <img src="docs/images/badge-locked.png" alt="Locked badge" height="54">
  <img src="docs/images/badge-dots.png" alt="Locked badge with typing dots" height="66">
  <img src="docs/images/badge-keyboard.png" alt="Keyboard locked badge" height="54">
  <img src="docs/images/badge-mouse.png" alt="Mouse locked badge" height="54">
  <img src="docs/images/badge-holding.png" alt="Badge while holding the hotkey to unlock" height="54">
</p>

The badge counts down with a ring that empties, then shows what's locked, and fades away when you unlock. The dots, one for each correct character of the unlock word, are optional. The badge with the green bar shows while you hold the hotkey to unlock.

| To | Do this |
|---|---|
| Lock | Press **Ctrl+Alt+L**, or click the padlock near the clock and choose **Lock now** |
| Lock only the keyboard or only the mouse | Click the padlock and choose **Keyboard** or **Mouse**, or make it the default in Settings |
| Clean the screen and keyboard | Click the padlock and choose **Cleaning** |
| Cancel the countdown | Press **Esc**, or press the hotkey again |
| Unlock | Type the unlock word (default `unlock`), or hold the lock hotkey for 3 seconds. Nothing shows while you type unless you turn on typing dots, so there's nothing for a kid to react to |
| Unlock a mouse-only lock | Press the lock hotkey again (the keyboard still works, so typing the word would also type it into your app) |
| Change settings | Click the padlock and choose **Settings**, or run `ChildLock.exe` again |
| Turn the hotkey off for a while | Click the padlock and turn on **Pause hotkey** (for example while gaming). **Lock now** still works |
| Quit | Click the padlock and choose **Exit** |

Hover over the padlock to see the current hotkey and unlock word, in case you forget it. You can hide the word from the tooltip in Settings.

### The padlock near the clock

<p>
  <img src="docs/images/panel-light.png" alt="The panel a left click opens, light" width="39%">
  <img src="docs/images/panel-dark.png" alt="The panel a left click opens, dark" width="39%">
</p>

A **left click** opens a small panel:

- **Lock now:** start the countdown and lock (the keyboard and mouse, unless you picked another default)
- **Keyboard**, **Mouse:** lock only that one. If your default is already one of them, **Both** takes its place
- **Cleaning:** black out every screen and lock everything while you wipe them
- **Pause hotkey:** ignore the hotkey, and auto-lock if you use it, until you turn it off again (resets when ChildLock restarts)
- **Settings** and **Exit**
- **Get ChildLock** with a version number shows up when a newer version was found, and opens the download page

It closes when you click somewhere else or press Esc.

A **right click** opens a plain Windows menu with the same choices, plus **Check for updates**, which asks GitHub now whether a newer version is out. If your default locks only the keyboard or only the mouse, that menu also has **Lock keyboard and mouse**. While locked, it only shows that ChildLock is locked; nothing in it can be clicked.

### Cleaning mode

<p>
  <img src="docs/images/cleaning.png" alt="Cleaning mode: a black screen with a padlock in a ring, how to finish, and the time left" width="70%">
</p>

Every screen goes black and everything is locked. The note dims to a faint grey after a few seconds so it doesn't hide smudges, and comes back when you press a key. The ring empties as the time runs out.

### Settings

<p>
  <img src="docs/images/settings-light.png" alt="Settings window, light" width="49%">
  <img src="docs/images/settings-dark.png" alt="Settings window, dark" width="49%">
</p>

The first page has what most people change. The rest is behind **More options**.

| Setting | Default | Notes |
|---|---|---|
| **First page** | | |
| Unlock word | `unlock` | Shown as dots until you click the eye; the pencil changes it. Up to 64 letters, digits and spaces, not case-sensitive. Number-pad digits count too. Short, common or sequential words (`abc`, `1234`, `password`) are allowed, but Settings warns you that they are easy to hit or guess |
| Lock with | Ctrl+Alt+L | Click the keys and press new ones. Must include Ctrl, Alt or Win. If another app already uses the combination, ChildLock tells you and keeps the old one. If one takes your keys later, Settings says that they don't work |
| Both, Keyboard, Mouse | Both | What the hotkey, **Lock now** and auto-lock lock. A mouse-only lock ends when you press the hotkey again; the word doesn't work there |
| Countdown | 3 seconds | Off to 10 seconds. Off locks at once |
| Start at sign-in | Off | Adds or removes the sign-in entry. If you move the exe, ChildLock updates it the next time it runs |
| **Unlocking** | | |
| Hold to unlock | 3 seconds | Hold the lock hotkey this long to unlock (2 to 10 seconds, or off). Only the exact hotkey counts, and pressing any other key while holding starts over |
| Typing dots | Off | Small dots on the badge while you type the word, so you can see it's being picked up |
| Word in the tray tooltip | On | Point at the padlock to see the word. Turn off if an older kid could read it. Never shown while **Ask for the word** is on |
| Ask for the word | Off | Ask for the unlock word before opening Settings, pausing the hotkey or exiting. Stops someone who doesn't know the word from turning ChildLock off from the tray |
| **While locked** | | |
| Badge | On | The countdown badge always shows, so you can still cancel |
| Way out on the badge | Off | Adds "Ctrl+Alt+Del unlocks" to the badge, for a babysitter or anyone else who doesn't know ChildLock. Older kids can read it too |
| Sound | Off | A short chime when locking and unlocking |
| **Automatic** | | |
| Auto-lock | Off | Lock after 1 to 240 minutes with no keyboard or mouse input. Goes through the countdown like any other lock |
| Cleaning mode ends | 1 minute | After 1 second to 10 minutes. Off keeps the screens black until you unlock. The screens fade back in over the last few seconds |
| **Windows** | | |
| Run as administrator | On | Ask for admin rights at start, so admin windows are locked too. Declining the prompt turns this off. Turning it on restarts ChildLock, after asking you |
| Check for updates | Off | Ask GitHub shortly after start and then once a day whether a newer version is out, and show a notice once per version |

Every change counts right away; there is no Save button. A new unlock word counts when you press Enter or the check mark, click somewhere else, or close the window, and Esc keeps the old one. If a lock starts while you are still typing it, the old word stays.

The plus and minus buttons jump between common numbers. For any other number, click it and type, or use the arrow keys.

Settings are saved in `%APPDATA%\ChildLock\settings.json`. The unlock word is stored there as plain text; it's a kid-proofing word, not a password.

## Going online

ChildLock makes no connections at all, with one exception that is yours to use: checking for updates. It happens only when you choose **Check for updates** in the menu a right click on the padlock opens, or if you turn on the setting of that name.

A check is one request to GitHub for the version number of the latest release. It carries nothing but the app's name and version; as with any web request, GitHub sees your IP address. ChildLock never downloads or installs anything by itself: the notice only opens the download page in your browser. Nothing shows up while you are locked.

## What it can't block

- **Ctrl+Alt+Del.** Windows reserves this combination and no app can block it. ChildLock treats it as your way out: when the Ctrl+Alt+Del screen appears, ChildLock unlocks. A kid pressing those three exact keys together is unlikely, but possible.
- **Win+L and Windows locking.** If Windows locks, ChildLock unlocks itself. You still need your Windows password or PIN to get back in.
- **The power and sleep buttons.** Those are handled by Windows power settings, not by apps. To stop a kid turning the PC off, set the power button to "Do nothing" in Control Panel > Power Options > Choose what the power buttons do.
- **Touchpad gestures (3 and 4 finger swipes).** Normal touchpad movement, taps and scrolling are blocked. Multi-finger gestures are handled inside Windows and have not been verified yet.
- **Exclusive full-screen games.** Input is still blocked, but the badge may not show on top.
- **Some touchscreen gestures.** Taps and drags from a finger or a pen are blocked whenever the mouse is locked. That is tested with input synthesized by Windows, not yet on a real touchscreen. Swipes from the screen edges belong to Windows and may still open its panels. A keyboard-only lock leaves touch working, like the mouse.
- **Ending ChildLock from Task Manager.** Someone at an unlocked PC can always end it there. The word prompt only protects ChildLock's own panel and menu.
- **Without admin rights**, input aimed at admin windows (Task Manager, an installer, an admin command prompt) still gets through.

If ChildLock ever crashes, Windows removes its input hooks, so the keyboard and mouse always come back.

## Command-line options

None are needed for normal use.

| Option | What it does |
|---|---|
| `--settings <path>` | Use a different settings file. Each settings file gets its own instance |
| `--diag` | Write a diagnostics log (`diag.log`, next to the settings file) with lock events and input-hook timing |
| `--theme light\|dark\|system` | Use this theme for ChildLock's windows and menu instead of following Windows |
| `--no-elevate` | Don't ask for admin rights this time |
| `--quit` | Close the running ChildLock, without asking for the unlock word. Refused while it is locked or counting down. The exit code is 0 if it closed or wasn't running, otherwise 1. If ChildLock runs with admin rights, this needs them too |
| `--help` | Show the list of options (also `-h` and `/?`) |
| `--uninstall` | Remove the sign-in entry, the Start menu shortcut and toast registration, and optionally your settings. Exit ChildLock first. With `--quiet` it asks nothing and keeps your settings |

If an option is mistyped or misses its value, ChildLock says what is wrong and doesn't start.

## Uninstall

If you used the installer, remove ChildLock in **Settings > Apps**. Your settings stay in `%APPDATA%\ChildLock`; delete that folder if you don't want them.

For the portable version:

1. Exit ChildLock (click the padlock, **Exit**).
2. Run `ChildLock.exe --uninstall`. It removes the sign-in entry, the Start menu shortcut ChildLock made for its notifications and its cached icon, and asks whether to delete your settings too. (If the sign-in task was created with admin rights, removing it needs them as well; ChildLock tells you.)
3. Delete `ChildLock.exe`.

## Building from source

Needs the .NET 10 SDK. The tray icon comes from [PureTech.Tray](https://github.com/crisptech/puretech-tray-dotnet), included as a git submodule, so clone recursively:

```powershell
git clone --recursive https://github.com/crisptech/childlock
cd childlock
dotnet build ChildLock.slnx
dotnet test ChildLock.slnx
dotnet publish src/ChildLock -c Release -o publish
```

In an existing clone, run `git submodule update --init` first.

Debug builds run as the normal user, so development needs no admin prompt. Release builds ask for admin rights at start. Override either way with `-p:ChildLockElevate=true` or `false`.

Every push is built and unit-tested on Windows by GitHub Actions. Pushing a tag such as `v0.7.0` (matching `<Version>` in `Directory.Build.props`) publishes `ChildLock.exe` and `ChildLock-Setup.exe` as a GitHub release with the matching CHANGELOG section as its notes.

The installer is built with [Inno Setup](https://jrsoftware.org/isinfo.php) 6 from `installer/ChildLock.iss`, after the publish step above. GitHub Actions also installs, updates and uninstalls it on a throwaway machine (`installer/test-install.ps1`, which refuses to run anywhere else).

The pictures in this README come from the app's own drawing code: `ChildLock.exe --export-shots <folder>` writes the badge, cleaning screen and icon images, and `--preview settings` (or `prompt`, `message` or `panel`) opens just that window with default settings.

The test suite also opens the real Settings window and panel and uses them the way a screen reader does. That locks nothing, but the windows show up on your screen for about a minute.

It includes integration tests that start the real `ChildLock.exe` and lock this PC's keyboard and mouse for a few seconds at a time, using synthesized input. They prove that nothing leaks through while locked. Skip them with:

```powershell
dotnet test ChildLock.slnx --filter Category!=Integration
```

## License

MIT, see [LICENSE](LICENSE). Made by Crisp Tech.

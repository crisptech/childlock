# ChildLock privacy policy

Last updated: January 1, 2027. This covers the ChildLock app for Windows by Crisp Tech, version 0.6.0 and later.

**In short:** ChildLock collects nothing and sends nothing about you. Your settings stay on your PC.

## What it keeps on your PC

- **Your settings**, in `%APPDATA%\ChildLock\settings.json`. This includes your lock shortcut and your unlock word. The word is stored as plain text, because it is there to stop small kids and is not a password. Please don't use a real password for it.
- **Its icon**, in `%LOCALAPPDATA%\ChildLock`.
- **A start entry** in Windows, only if you turn on **Start at sign-in**.
- **A diagnostic log**, `diag.log`, next to the settings, only if you start ChildLock with the `--diag` option. It records things like when a lock starts and ends and which shortcut is set. It never records what you type.

To remove all of it, turn off **Start at sign-in**, exit or uninstall ChildLock, and delete both `ChildLock` folders.

## What it does with your typing

While the PC is locked, ChildLock compares the keys being pressed with your unlock word, in memory. It does not save them or send them anywhere.

## What goes online

Only the update check. It runs when you choose **Check for updates**, or once a day if you turn that setting on. It is off by default. It asks GitHub for the version number of the latest release and sends only the app's name and version. As with any web request, GitHub sees your IP address, and [GitHub's privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement) applies to that.

There are no accounts, ads, analytics or trackers, and Crisp Tech receives no data from the app.

## Questions

[Open an issue](https://github.com/crisptech/childlock/issues). Changes to this policy are made in this file, and its history shows every version.

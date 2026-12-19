# Security

## Reporting a problem

Please don't open a public issue for a security problem. Use **Report a vulnerability** on the repository's [Security tab](https://github.com/AmineAbisourour/ctrl-squared/security) instead. It reaches the maintainer privately.

Include the version (shown in the control panel), your Windows version, and the steps to reproduce it. This is a spare-time project, so there is no guaranteed response time.

Only the latest release gets fixes.

## What the program can do on your PC

Ctrl² is not signed, and it uses Windows features that deserve a careful look:

- **A keyboard hook** watches for the double tap and for holding the talk key. Keys are compared in memory. They are never stored or sent.
- **UI Automation** reads the Claude app's window to find and press its call buttons.
- **The Windows sound mixer** is used for the silent mute, which applies to the Claude app only.
- **Claude's local session records** are read to list your sessions. They are never changed.

The program makes no network requests of its own, doesn't ask for administrator rights, and keeps no speech, session titles or keys in its log. Anything that contradicts this is a security problem worth reporting.

## Checking a download

Each release lists the SHA-256 of its `CtrlSquared.exe`. Compare it with:

```powershell
Get-FileHash .\CtrlSquared.exe
```

Or build the program yourself with `build.ps1`, which only needs what comes with Windows.

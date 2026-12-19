<div align="center">

<img src="docs/images/icon.png" width="96" alt="The Ctrl² icon: a gray key with a C and a small 2">

# Ctrl²

**Tap Ctrl twice to talk to Claude, from any Windows program.**

[![Build](https://github.com/AmineAbisourour/ctrl-squared/actions/workflows/build.yml/badge.svg)](https://github.com/AmineAbisourour/ctrl-squared/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/AmineAbisourour/ctrl-squared)](https://github.com/AmineAbisourour/ctrl-squared/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

[Website](https://amineabisourour.github.io/ctrl-squared/) · [Download](https://github.com/AmineAbisourour/ctrl-squared/releases/latest) · [Changelog](CHANGELOG.md)

<img src="docs/images/social.png" width="720" alt="Two Left Ctrl keys above the call bar, which says: Listening to you">

</div>

Ctrl² (say "Ctrl squared") is a small Windows helper that starts a voice call with Claude without leaving the screen you're on. A slim bar on top of your work shows the state of the call.

> [!NOTE]
> This is an unofficial tool. It is not made, supported or endorsed by Anthropic. Claude is a trademark of Anthropic. Ctrl² works by pressing buttons in the Claude app for you, so check that this fits the terms you use Claude under.

## For the impatient

I'm fairly sure the Claude app will do this by itself one day. Maybe in a few months, maybe next Tuesday. Ctrl² is for those of us who can't wait that long.

When that day comes, this project will retire happily, having lived a short but meaningful life.

**Dear Anthropic:** please don't sue me. I'm one person with a Ctrl key, and I only did this because I like talking to Claude too much. If something here bothers you, [open an issue](https://github.com/AmineAbisourour/ctrl-squared/issues) and we'll sort it out. If you'd rather just build it in, even better. I'll be the first to uninstall this.

## What it does

| Keys | Action |
|---|---|
| Double-tap **Left Ctrl** | Call your latest Claude Code session, or a new one if none was used in the last day |
| Hold **Shift** and double-tap **Left Ctrl** | Choose a session from a searchable list |
| **Ctrl+M** during a call | Mute or unmute |
| Hold **Left Ctrl** during a call | Talk, if you turned on "Push to talk". Otherwise the microphone is always open |
| Double-tap **Left Ctrl** during a call | Hang up |

Drag the bar wherever you like. Click the icon near the clock to open the control panel, where you can change the keys, how mute works, and the bar's position and transparency.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/panel-dark.png">
  <img src="docs/images/panel-light.png" width="400" alt="The control panel, with settings for shortcuts, calls and the system">
</picture>

## Requirements

- Windows 10 or 11, 64-bit
- The Claude desktop app from the Microsoft Store package, signed in, with voice calls available in Claude Code sessions
- Claude set to English, because Ctrl² finds Claude's buttons by their names

It has only been used on one Windows 11 PC so far. [Reports from other PCs](https://github.com/AmineAbisourour/ctrl-squared/issues) are very welcome.

**On a Mac?** There is no finished Mac version yet, but [mac/README.md](mac/README.md) shows step by step how to build one with Claude Code.

## Install

1. Download `CtrlSquared.exe` from the [latest release](https://github.com/AmineAbisourour/ctrl-squared/releases/latest).
2. Open it. Windows may warn about it, because it isn't signed. You can [check the download](SECURITY.md#checking-a-download) first, or build it yourself.
3. Double-tap **Left Ctrl** and start talking.

To keep it, turn on "Start with Windows" or "Show in Start menu" in the control panel. Ctrl² then keeps a permanent copy of itself, so you can delete the file you downloaded.

### Build it yourself

Nothing to install: it uses the C# compiler that comes with Windows.

```powershell
git clone https://github.com/AmineAbisourour/ctrl-squared.git
cd ctrl-squared
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Then open `CtrlSquared.exe`.

## How it works

- A keyboard hook spots the double tap. Keys are only compared in memory, never stored or sent.
- Windows UI Automation presses Claude's own "Talk to Claude", microphone and "End call" buttons.
- Mute works in one of two ways, chosen in the panel. Ctrl² can close Claude's microphone in the Windows sound mixer, which is silent and instant; other programs still hear you, and Claude may say you are muted by the computer. Or it can press Claude's own button, with its sounds. Push to talk uses the same choice.
- When Claude's dictation starts while the silent mute is on, the microphone opens until it ends. A call that is going on can hear it too.
- A second, hidden copy of the program waits in the background once the silent mute has been used. If Ctrl² disappears, it opens the microphone again.
- The session list comes from the Claude app's local records, read only. Cloud sessions are not listed.

[ARCHITECTURE.md](ARCHITECTURE.md) has the details, including how the Claude app behaves.

## Limits

- While a program running as administrator is in front, such as Task Manager, the double tap and holding to talk don't work, because Windows hides key presses from normal programs there. Ctrl+M and the buttons on the bar do.
- If Windows itself stops both copies at once while you are muted, Claude can stay muted. Opening Ctrl² again fixes it.
- A Claude update that renames its buttons, or changes its session records or links, can break it.
- Dictation inside Claude's own message box may be mistaken for a call. Dictation in other programs is not.

## Uninstall

Turn off "Start with Windows" and "Show in Start menu", quit Ctrl² from the control panel, then delete what it leaves:

- Settings: `HKEY_CURRENT_USER\Software\CtrlSquared`
- The folder `%LOCALAPPDATA%\Programs\CtrlSquared`, with a copy of the program and a log of when calls start and end. The log holds no speech, titles or keys

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Please report security problems [privately](SECURITY.md).

## License

[MIT](LICENSE)

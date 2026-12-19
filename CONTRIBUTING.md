# Contributing

Bug reports, test results from other PCs and pull requests are all welcome. For a larger change, open an issue first so we can agree on the approach.

## Reporting a bug

Open an issue with the bug form. The most useful details are the Ctrl² version, the Claude app version, and which program was in front. The log at `%LOCALAPPDATA%\Programs\CtrlSquared\log.txt` holds call times and states, but no speech, session titles or keys.

A Claude app update can rename a button and break things. If everything stopped working at once, say so, and mention when Claude last updated.

## Building

You need Windows 10 or 11, 64-bit. The compiler is already part of Windows.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

While working on it:

| Command | What it does |
|---|---|
| `.\tools\restart.ps1` | Builds and starts the new version. A call that is on continues |
| `.\tools\check.ps1` | Shows what the program sees of Claude right now. Presses nothing |
| `.\tools\check.ps1 -Pictures <folder>` | Draws the control panel and the call bar to image files |

[ARCHITECTURE.md](ARCHITECTURE.md) explains the code and how the Claude app behaves. Read it before changing how calls, mute or focus work.

## Guidelines

- **Only what comes with Windows:** C# 5 and .NET Framework 4, with no packages. That rules out newer syntax such as `$"..."` and `?.`.
- **Privacy:** never store or send keys, speech or session titles.
- **Never take the user away** from the program they are in.
- **Never leave the microphone muted** after a call, a crash or a quit.
- Keep the look calm: grays, crisp edges, no blur or shadow.

## Pull requests

There are no automated tests of live calls, so please describe what you tried by hand and on which Windows and Claude versions. Add a line to `CHANGELOG.md` under "Unreleased" if people will notice the change.

For a Mac version, start with [mac/README.md](mac/README.md).

By contributing, you agree that your work is shared under the [MIT license](LICENSE), and that you follow the [code of conduct](CODE_OF_CONDUCT.md).

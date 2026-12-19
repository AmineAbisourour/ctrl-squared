# How Ctrl² works

The Claude app has no official way for another program to start a voice call. Ctrl² presses the app's own buttons through Windows UI Automation, and draws a small call bar on top of your work.

## The code

| File | Contents |
|---|---|
| `src/CtrlSquared.cs` | Keys (`DoubleTap`, `HoldKey`), pressing Claude's buttons (`ClaudeApp`), keeping focus (`FocusGuard`), the call bar (`Popup`), `SafetyNet`, `AdminWindow`, start-up |
| `src/Mic.cs` | Whether Claude is recording, speaking or taking dictation, and the silent mute |
| `src/Sessions.cs` | Claude's session records, and the session list |
| `src/Panel.cs`, `src/Controls.cs` | The control panel, its colors and its controls |
| `src/Settings.cs` | Saved settings, start with Windows, Start menu, moving over from the old name |
| `src/Version.cs` | The version number, in one place |
| `build.ps1` | Draws the icon and compiles the program |
| `tools/` | Scripts for working on it: restart, check, pictures |
| `docs/` | The website |
| `mac/` | A guide for building a Mac version |

People see the name Ctrl². Files, settings and the process are called CtrlSquared, because special characters cause trouble in file names.

## How the Claude app behaves

Observed with Claude desktop 19.39161 on Windows 11. A Claude update can change any of this, so check here first when something breaks.

### Buttons and calls

- **Buttons are found by their English names:** "Talk to Claude", "End call", "Turn off microphone", "Turn on microphone".
- **Claude's controls freeze while its window is fully covered.** Windows then reports old buttons, to any program. `ClaudeApp.Nudge()` asks Claude to scroll a button into view where it already is, which makes it catch up. `Refresh()` does that and waits, for decisions that need the current state.
- **Is a call on?** `ClaudeApp.CallLive()` goes by whether Claude is recording, not by its buttons, because of that freeze. Claude keeps the microphone for a few seconds after a call ends.
- **Claude tries to come to the front** several times while a call starts. `FocusGuard` asks Windows to refuse that, and gives focus back if it happens anyway. It stands down when the user clicks or switches to Claude.

### Mute

- **Two microphone buttons.** The one in the message box changes its name when muted. The one on Claude's call bar keeps its name and is shown as pressed in. `ClaudeApp.IsMuted` reads both.
- **Claude can be slow.** One mute took about 8 seconds to confirm, others under half a second. The bar says "Muting..." until then. Pressing again too early undoes the first press.
- **The silent mute** closes Claude in the Windows sound mixer. Other programs still hear the user. Windows ties all of Claude's recordings to one mute, so dictation would go silent too. `Mic.Dictating()` spots dictation, which records in the main Claude process while calls record in its audio service, and the microphone opens for as long as it lasts. The call probably hears what is dictated.
- **Safety net.** Windows remembers the silent mute, so it must never be left on. It is cleared when a call ends, on quit and on start, and a second copy of the program (`--safety-net`) clears it if the first one disappears. Two copies running is normal.

### Sessions

- `claude://claude.ai/epitaxy/<sessionId>` opens a session, and `claude://code/new` a new one. The page address is checked before the voice button is pressed.
- Sessions come from `%APPDATA%\Claude\claude-code-sessions\**\local_*.json`, read only. Cloud sessions are not listed.

### Windows

- **Administrator windows**, such as Task Manager, hide key presses from normal programs while they are in front. The double tap and holding to talk do nothing there. Registered hotkeys like Ctrl+M still work. The bar says so, with an info icon. A full fix needs a signed, installed program.
- **Start the program through Explorer**, as `tools/restart.ps1` does. Started from inside the Claude app, Windows keeps its settings private to Claude, and it closes with the terminal it came from.

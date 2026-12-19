# Building the Mac version

This is the technical guide, written for the Claude Code session that does the building. If you are the person at the Mac, start with [README.md](README.md).

This guide is for building a Mac version of Ctrl² on a Mac, with Claude Code. The Windows version in the folder above works and is in use. Use it as the reference for behavior and design, not for code: almost all of it is Windows-only.

**Nothing about macOS here has been tested.** Points marked "check" are expectations, so confirm them on the Mac before building on them.

## Start here

You need:

- A Mac with the Claude desktop app, signed in, with voice calls working in Claude Code sessions
- Claude set to English, because buttons are found by name
- Apple's command line tools (`xcode-select --install`), or Xcode

Open this repository in Claude Code on the Mac and say:

> Read mac/GUIDE.md, README.md and ARCHITECTURE.md, then do the quick checks in the guide and tell me the results before you build anything.

Keep all Mac code in `mac/`. Leave the Windows files as they are.

## What it must do

| Keys | Action |
|---|---|
| Double-tap **Left Control** | Call the latest Claude Code session, or a new one if none was used in the last day |
| Hold **Shift** and double-tap **Left Control** | Open the session list |
| A mute key during a call | Mute or unmute with Claude's own control |
| Double-tap **Left Control** during a call | Hang up |

- The user stays in the program they were in. Claude must not end up in front.
- It works when Claude's window is closed or Claude isn't running. If it opened Claude only for the call, it closes that window again afterwards, unless the user has started using it.
- A menu bar icon opens a settings window.

On Windows the mute key is Control+M. Agree on the Mac key with the person using it: Control+M acts as Return in Terminal, so taking it over during calls may get in the way.

## Quick checks, before building

Write tiny throwaway programs for these. If 1 or 2 fails, stop and rethink the plan.

1. **Press Claude's button from the background.** With another app in front, use the Accessibility API to find the button named `Talk to Claude` in Claude's window and press it. Claude is an Electron app, which may hide its contents until the attribute `AXManualAccessibility` is set to true on it (check). A call should start, and Claude should stay behind.
2. **Read the sessions.** Look for `claude-code-sessions` under `~/Library/Application Support/Claude/` (check). On Windows each session is a `local_*.json` file. Fields used: `sessionId`, `title`, `originCwd` or `cwd`, `lastActivityAt` and `lastFocusedAt` (milliseconds), `isArchived`. Read only, and don't print other people's session contents.
3. **Open a session without coming forward.** Open `claude://claude.ai/epitaxy/<sessionId>` through `NSWorkspace` with `activates` set to false. For a new session, use `claude://code/new`.
4. **Know which session is showing.** On Windows, the web page element in Claude's window reports its address, which contains the session id. Check for the same on the Mac.
5. **Know whether Claude is using the microphone.** Recent macOS versions report audio use per process through Core Audio (check which version is needed).
6. **Press Claude's microphone button** and read whether it is muted. See below.

Starting a call turns the microphone on. Tell the person before each test that does.

## Button names

| Purpose | Name in Claude |
|---|---|
| Start a call | `Talk to Claude` |
| End a call | `End call` |
| Claude's own mute | `Turn off microphone`, `Turn on microphone` (see Mute) |

## Mute

On Windows the user chooses between a silent mute, which closes Claude's microphone in the system mixer, and Claude's own button with its sounds. macOS has no mixer per app as far as we know, so start with Claude's own button. If you find a silent way, let Claude's dictation through, and make sure a crash can never leave the microphone closed.

Claude shows this button in two forms, and they report mute differently:

| Where | Unmuted | Muted |
|---|---|---|
| Message box, in the session the call belongs to | `Turn off microphone` | `Turn on microphone` |
| Call bar, in any other session | `Turn off microphone`, not pressed in | Still `Turn off microphone`, but pressed in, and the status says "You're muted" |

- Show "Muting..." until Claude confirms, and "You're muted" only then. Claude once took about 8 seconds.
- Don't press again while waiting, or the second press undoes the first.
- **Test it by speaking:** mute, ask "what's two plus two?", wait five seconds, unmute. There must be no answer. On Windows, speech once got through while the button in the message box read as muted. The cause was never found, so this test matters.

**Push to talk** is optional and off by default: the microphone stays closed until a key is held (Left Control, adjustable), opens after 150 ms, and closes 250 ms after letting go. The bar says "Hold Left Control to talk" while it is closed. Don't use Claude's button for this, because of its sounds and delay.

## Lessons from Windows

| What went wrong | What fixed it |
|---|---|
| Claude jumped to the front a moment after the call started, after a one-time check had passed | Keep watching for several seconds, longer when Claude has to open, and give focus back each time |
| Guarding focus got in the way when the user wanted Claude | Stand down if Claude comes forward right after a click or an app-switching key |
| The pop-up stuck on "Opening Claude", or said "Call ended" during a call | Claude's buttons can be missing for a while. A call is on if `End call` is there, **or** if Claude is recording and isn't offering an enabled `Talk to Claude` |
| Claude's buttons were out of date while its window was fully covered by another | Asking it to scroll a button into view, where it already was, made it update. Check whether the Mac does this too |
| The pop-up lagged behind the mute key | React on the key press itself with "Muting...", and do slow work in the background |
| The call could start in the wrong session | Wait until the page address contains the chosen session id, then press the button |
| Restarting the helper lost the pop-up | On start, look for a call that is already on |
| An automated test pressed the shortcut while the user did, which hung up the call | Never send the shortcut during someone's real call |

A double tap means two clean taps: each held under 300 ms, at most 400 ms apart by default, with no other key or click in between. Shift must be held through both taps.

## Design

The pop-up is modelled on the call bar that Claude shows inside its own window when you look at another session during a call. Open Claude on the Mac and compare. The design calls for crisp edges and **no blur**, so don't use the usual frosted Mac look.

| Part | Value |
|---|---|
| Bar | 40 points high, as wide as its contents, corners 12 points, fill RGB 48, 48, 48 |
| Outline | 1 point, white at 10% opacity |
| From left to right | Sound wave icon, status, session name with an arrow, microphone, white square with "End call" |
| Status | "Claude is speaking" while Claude's sound output is active, otherwise "Listening to you", or "You're muted" |
| Muted | Microphone crossed out in blue, RGB 106, 171, 241, on a square of RGB 44, 62, 84. The wave icon stays white |
| Session name | Click it to open that session in Claude. Cut off at 220 points |
| Pointing at a button | White at 12% opacity behind it, corners 8 points |
| Text | Regular system font, about 14 points, RGB 240, 240, 240 |
| Transparency | Adjustable from 0 to 80%, 15% by default. The text stays solid |
| Position | Bottom or top center, 24 points from the edge, or wherever the user drags it. Save the place relative to the screen, and never let it leave the screen |

If the keys can't work in the window in front, say what does work instead of the usual text, and replace the wave with a circled i that explains it when pointed at. On Windows this happens with administrator programs. On a Mac, password fields may do something similar.

**It only appears outside Claude.** Hide it while Claude is the front app, because Claude shows its own controls there, and bring it back in any other app. The shortcuts keep working while it is hidden.
The pop-up must never take focus. A non-activating `NSPanel` should do this.

The session list uses the same colors, outline and corners: 440 points wide, a search line on top, six rows of 48 points. "New session" comes first, but the latest session starts highlighted. Type to search, arrows to move, Return to call, Escape to cancel. It does take focus, and gives it back when it closes.

Pop-up texts: "Opening Claude...", "Connecting to Claude...", "Listening to you", "Claude is speaking", "Muting...", "You're muted", "Call ended".

## Settings window

Follow the Windows panel: calm grays that follow the system's light or dark setting, one setting per row with the name on the left and the control on the right, shortcuts drawn as small keys, switches in blue, and one strong button. The icon is a gray key with a C and a small 2.

Shortcut key or key combination, time between taps, when to start a new session (after a day, after a week, only if there are none), mute key, pop-up position, pop-up transparency, shortcut on or off, start at login.

## Permissions and sharing

- macOS will ask for Accessibility, and possibly Input Monitoring. The person grants these themselves in System Settings. Explain why each one is needed.
- Rebuilding an unsigned app can make macOS forget those permissions (check). Signing every build with the same local certificate should avoid that.
- Building it for yourself needs no paid account. Sharing it without security warnings needs an Apple Developer account, about $99 a year.
- Compare keys in memory only. Never store or send them, and keep speech, session titles and keys out of any log.

## Done when

- [ ] A call starts from another app, and that app stays in front
- [ ] The same works with Claude's window closed, and with Claude not running
- [ ] The list opens a different session, and a new one
- [ ] The pop-up stays correct for a whole call
- [ ] The spoken mute test passes, and the microphone works again after the call
- [ ] Hanging up works by double tap and by button
- [ ] `mac/README.md` is updated for the finished app: how to build, run and remove it

# Ctrl² on a Mac

There is no finished Mac app to download yet. These steps let Claude Code build one for you on your own Mac, using the working Windows version as the model. You don't need to write any code, but you do need to try things out and tell Claude what you see.

When it works, you double-tap **Left Control** in any app and talk to Claude, with a small call bar on top of whatever you're doing.

## 1. Check what you need

- A Mac with the **Claude desktop app**, signed in to your own account
- **Claude set to English**
- **Voice calls working:** open a Claude Code session in the app and look for the "Talk to Claude" button in the message box. Click it and say something. If that doesn't work, stop here, because the shortcut presses that same button
- A **GitHub account**, if you want to share what you build

## 2. Install Apple's developer tools

Open **Terminal** and run:

```bash
xcode-select --install
```

A window opens. Click Install and wait until it's done. It's free, and you don't need a paid Apple developer account.

## 3. Get the code

The simplest way is [GitHub Desktop](https://desktop.github.com): sign in, choose **File > Clone Repository**, and pick `ctrl-squared`.

If you use Git in Terminal:

```bash
git clone https://github.com/AmineAbisourour/ctrl-squared.git
```

## 4. Let Claude check your Mac first

Open the cloned folder as a Claude Code session in the Claude app, and paste this:

> Read README.md, ARCHITECTURE.md and mac/GUIDE.md. I'm on a Mac and want to build the Mac version. First do only the quick checks in mac/GUIDE.md, and tell me the results in plain language before you build anything. Warn me before anything turns on my microphone or starts a call.

Some checks are questions for you, such as "did Claude come to the front?". macOS may also ask for permissions. Grant them only if Claude has told you what they are for.

## 5. Build it

If the checks look good, paste this:

> Build the Mac version in the mac folder, following mac/GUIDE.md. Work on a new branch. Go step by step, and let me try each part before you go on.

Try it in this order: start a call from another app, mute, hang up, then start a call with Claude's window closed.

If a check fails, don't push on. Open an issue with the result, since it may change the plan.

## 6. Test mute before you trust it

1. Mute with the shortcut, and wait until the bar says "You're muted".
2. Ask "what's two plus two?" out loud and wait five seconds.
3. Unmute. If Claude answered, mute doesn't work yet. Tell your Claude session.

## If something goes wrong

- **The shortcut does nothing:** open System Settings > Privacy & Security > Accessibility, and check that the app is listed and switched on. After a rebuild you may need to switch it off and on again.
- **Anything else:** describe to your Claude session what you did, what you saw and which app you were in.

## Sharing your work

When it works, fork the repository on GitHub, ask Claude to push your branch to your fork, and open a pull request. Please leave the Windows files as they are. [CONTRIBUTING.md](../CONTRIBUTING.md) has the details.

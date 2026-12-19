# Ctrl²

@HANDOFF.md

Read [ARCHITECTURE.md](ARCHITECTURE.md) for the code and how Claude's app behaves, and [CONTRIBUTING.md](CONTRIBUTING.md) for building and the guidelines. `HANDOFF.md` is the owner's local working note: where the work stands, what was decided, and how to test without disturbing a live call. It is not in the repository, so skip it if it's missing.

## Rules

- Build and start with `.\tools\restart.ps1`. Look at the live state with `.\tools\check.ps1`. Both are safe during a call.
- Never simulate the double tap, end a call or leave the microphone muted while the owner is on one.
- Commit, push, release or post anything only when the owner says so.
- When the owner asks to investigate first, change nothing until they have agreed on a fix.
- Keep the code to what comes with Windows: C# 5 and .NET Framework 4, no packages.

## Keep HANDOFF.md up to date

If it exists, update it in the same turn as any change worth knowing about: code changes, test results, decisions by the owner, commits and pushes, or a new problem. Don't wait until the end of a session, because the conversation can be compacted or closed at any time.

- Put new findings about the code or Claude's app in ARCHITECTURE.md instead.
- Describe the present. Replace what is out of date instead of adding a history.
- Mark something as working only if it was tested, and say who tested it.
- Change the "Last updated" line.
- Keep it short, and free of personal data, session contents and secrets. It stays on the owner's PC, so anything other people need belongs in ARCHITECTURE.md or CONTRIBUTING.md.

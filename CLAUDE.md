# Sharko Idle Buddy
Windows desktop buddy Sharko, a thick-ink cartoon plush monster on the taskbar that talks like a genius and can be fed, petted and thrown (WPF, not Roblox).

Type: desktop (pack: `~/.claude/skills/task/types/desktop/TYPE.md`. Its "Standard checks" go in every spec's Done when.)

## Stack
- C# 5 WPF compiled by Windows PowerShell 5.1 Add-Type

## Commands
- Run: `desktop\run.cmd`
- Test: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/quiet.ps1 powershell -NoProfile -ExecutionPolicy Bypass -File desktop/tests/logic.tests.ps1`
- Build: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/quiet.ps1 powershell -NoProfile -ExecutionPolicy Bypass -File desktop/tests/logic.tests.ps1`
- Refresh map: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/map.ps1` (also runs automatically at session start)

## Where things are
Full file/symbol map: docs/MAP.md (generated, read it instead of exploring).
Key entry points:
- desktop/sharko.ps1 - compiles every desktop/*.cs with Add-Type and starts the app
- desktop/run.cmd - starts it with -STA
- desktop/Sharko.cs - the brain and state machine (774 lines: split candidate)
- desktop/SharkoArt.cs - art traced from the reference picture
- desktop/tests/logic.tests.ps1 - 12 headless logic checks

## Invariants (never break these)
- C# 5 only (Windows PowerShell 5.1 Add-Type): no $"", =>, ?. or nameof.
- Keep the inFrame guard in the Rendering handler (re-entry).

## Context files
- docs/STATE.md - where we are and the next step. Read first.
- docs/DECISIONS.md - why things are the way they are. Read only when a past choice is unclear.
- docs/tasks/ - task specs. Work from the one I name.
- docs/plans/ - plans written in plan mode (/plan), saved here by .claude/settings.json.
- Brain knowledge for this type: `python C:/Users/Gebruiker/.claude/skills/brain/scripts/brain.py knowledge desktop`

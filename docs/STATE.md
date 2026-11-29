# State - 2026-11-17
## Now
- 2026-11-29: v1.1.0 = update check. desktop/UpdateCheck.cs asks GitHub releases/latest in the background (start + every 6 h), Sharko announces a newer tag in his bubble and shows right-click -> Update to vX... (opens the releases page, never downloads). Version lives in Program.cs AssemblyVersion. Tested live: pretend 0.9.0 -> found v1.0.0 + menu item; real 1.1.0 -> quiet. 19 tests pass. Released as v1.1.0 (Latest) on GitHub; logged-out download OK and a pretend-1.0.0 Sharko detected it live.
- 2026-11-29: shareable build. tools/build-exe.ps1 = icon rendered from SharkoArt + Windows-built-in csc.exe -> dist/SharkoIdleBuddy.exe (entry desktop/Program.cs, crash log %TEMP%\sharko-crash.log). Repo made PUBLIC; release v1.0.0 has the exe (https://github.com/Reshhh1/sharko-idle-buddy/releases/tag/v1.0.0). Exe verified live (greeting, boop) + logged-out download HTTP 200.
- 2026-11-18: upgraded by /project to the desktop pack (WPF stack); desktop/tests/logic.tests.ps1 green; CLAUDE.md, tools/, .claude/ rules and settings added, code untouched.
- Goal: Sharko desktop buddy on top of the Windows taskbar. Now in a thick-ink cartoon style (ref: docs/reference/sharko-cartoon-style.png), insanely smart, feedable, pettable, throwable.
- Modules in desktop/ (all *.cs compiled together by sharko.ps1):
  Ink.cs (wobbly ink lines + line boil), SharkoArt.cs (Pose + side-view art), Physics.cs (Ball, ThrowTracker, ScreenMouse, Grabber),
  SpeechBubble.cs (pixel-text typing bubble), Food.cs (Fish/Cookie/Donut/Pizza windows), SmartTalk.cs (all lines + live stats), Sharko.cs (brain/state machine).
- Art is TRACED from the reference: point lists measured on a 2x crop live in SharkoArt.cs (BodyRef, MouthRef, PlateRef, SpotRef); SharkoArt.S = size knob (0.22). Bubble font = Lucida Console 12 px, snapped + 1 px pixel-bold, 2x.
- Done + verified live (screenshots + SHARKO_LOG trace): walk, greeting bubble, glasses while lecturing, petting (hearts), boop, pick up, throw (spin, bounces, dizzy, physics lecture), Feed > Cookie (drop, chase, chomp, line).
- Tests: desktop/tests/logic.tests.ps1 = 12 headless checks (ball physics, throw velocity, talk lines), all pass.
- Fixed: re-entrancy (bubble resize fired a nested frame -> ~30 lines at once); petting no longer triggered by the cursor jumping onto him.
- Verify art by rendering SharkoArt at reference scale and blending it over docs/reference/sharko-cartoon-style.png (scratch script approach; not in repo).
- Not tested: Fish/Donut/Pizza art on screen (only Cookie), dragging/throwing a snack by hand, taskbar on side/top, multi-monitor, display scaling other than 100% (pixel text will be uneven at 125%/150%).
## Next
- "Playtest Sharko by hand (throw a snack, all 4 foods, long idle), then tune chattiness/physics if anything feels off"
## Watch out
- Test the update flow without publishing: set env SHARKO_PRETEND_VERSION=0.9.0 before starting Sharko.
- tools/build-exe.ps1 refuses to build while SharkoIdleBuddy.exe is running (Windows locks it).
- New release: bump the version in desktop/Program.cs, run tools/build-exe.ps1, then `gh release create vX.Y.Z dist/SharkoIdleBuddy.exe`. The exe is unsigned, so friends see a SmartScreen warning (More info -> Run anyway).
- This is a Windows desktop app (WPF), NOT Roblox.
- C# 5 only (Windows PowerShell 5.1 Add-Type): no $"", no =>, no ?., no nameof.
- Needs STA mode (-STA in run.cmd), or WPF throws on startup.
- Floor = SystemParameters.WorkArea.Bottom: assumes the taskbar is at the bottom of the primary screen.
- Debugging: launch sharko.ps1 with stderr to desktop/err.log, and set env SHARKO_LOG=<file> for a mode/say/spawn trace.
- Anything that resizes a window inside CompositionTarget.Rendering can re-enter the frame handler; keep the inFrame guard.

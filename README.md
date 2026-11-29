# Sharko Idle Buddy

A tiny genius plush monster that lives on top of your Windows taskbar. He waddles around, naps,
trips over nothing, and drops (mostly useless) facts and tips in a pixel-text speech bubble.

## Download and run
1. Go to **[Releases](../../releases/latest)** and download `SharkoIdleBuddy.exe`.
2. Double-click it. No installer, nothing else to download (needs Windows 10 or 11).
3. Windows may say *"Windows protected your PC"* because the app isn't signed.
   Click **More info** -> **Run anyway**.

## Updates
Sharko checks GitHub when he starts (and every 6 hours). When a newer version is out he tells you in his
speech bubble; right-click him -> **Update to vX.Y.Z...** opens the download page. Download the new .exe,
quit the old Sharko (right-click -> **Bye Sharko**) and start the new one. (Version 1.0.0 doesn't have this
check yet, so get 1.1.0 or newer by hand once.)

## Things you can do to him
- **Click** him: boop.
- **Rub** your mouse back and forth over him: petting (hearts!).
- **Drag** him and let go fast: throw him. He bounces, spins, gets dizzy, then lectures you about the physics.
- **Right-click** -> **Feed**: drop a fish, cookie, donut or pizza. He chases it down and eats it.
- **Right-click** -> **Say something smart**, **Take a nap**, or **Bye Sharko** to quit.

## For developers
- Run from source: `desktop\run.cmd` (compiles `desktop\*.cs` with Windows PowerShell 5.1, nothing to install).
- Build the .exe: `powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-exe.ps1` -> `dist\SharkoIdleBuddy.exe`.
- Tests: `powershell -NoProfile -ExecutionPolicy Bypass -File desktop\tests\logic.tests.ps1`.

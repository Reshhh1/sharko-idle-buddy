@echo off
rem Starts Sharko with no console window. Right-click Sharko -> "Bye Sharko" to quit.
start "" powershell.exe -NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File "%~dp0sharko.ps1"

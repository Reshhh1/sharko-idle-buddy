# Loader for the Sharko desktop buddy. Needs Windows PowerShell 5.1 in STA mode (run.cmd does that).
# WPF ships with Windows, so nothing to install. Every .cs file in this folder is compiled together,
# so adding a new module = dropping a new .cs file next to the others.
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$sources = Get-ChildItem -Path $PSScriptRoot -Filter *.cs | ForEach-Object { $_.FullName }
Add-Type -ReferencedAssemblies PresentationFramework, PresentationCore, WindowsBase, System.Xaml -Path $sources

$app = New-Object System.Windows.Application
$win = New-Object Sharko.BuddyWindow
$win.Show()
[void]$app.Run()

# Headless checks for Sharko's pure logic (no windows opened).
# Run:  powershell -NoProfile -STA -File desktop\tests\logic.tests.ps1
# Prints PASS/FAIL per check and exits 1 if anything failed.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$src = Get-ChildItem -Path (Join-Path $PSScriptRoot '..') -Filter *.cs | ForEach-Object { $_.FullName }
Add-Type -ReferencedAssemblies PresentationFramework, PresentationCore, WindowsBase, System.Xaml -Path $src

$script:fails = 0
function Check($name, $ok) {
    if ($ok) { Write-Output "PASS  $name" } else { Write-Output "FAIL  $name"; $script:fails++ }
}

# --- Ball: dropped from 400 px above the floor, it bounces and comes to rest ON the floor.
$b = New-Object Sharko.Ball
$b.MinX = 0; $b.MaxX = 1000; $b.MinY = -500; $b.MaxY = 400
$b.X = 500; $b.Y = 0
$sawBounce = $false
for ($i = 0; $i -lt 600; $i++) { $b.Step(1/60); if ($b.LastHit -eq 'floor') { $sawBounce = $true } }
Check 'ball lands exactly on the floor' ([math]::Abs($b.Y - 400) -lt 0.01)
Check 'ball bounced at least once' ($sawBounce -and $b.Bounces -ge 1)
Check 'ball ends up resting' $b.Resting

# --- Ball: thrown right into a wall, it comes back the other way and never leaves the box.
$b = New-Object Sharko.Ball
$b.MinX = 0; $b.MaxX = 1000; $b.MinY = -500; $b.MaxY = 400
$b.X = 900; $b.Y = 400; $b.VX = 3000
$minX = 9999; $maxX = -9999; $hitWall = $false
for ($i = 0; $i -lt 30; $i++) { $b.Step(1/60); $minX = [math]::Min($minX, $b.X); $maxX = [math]::Max($maxX, $b.X); if ($b.LastHit -eq 'wall') { $hitWall = $true } }
Check 'ball hits the wall' $hitWall
Check 'ball reverses after the wall' ($b.VX -lt 0)
Check 'ball stays inside the screen box' ($minX -ge 0 -and $maxX -le 1000)

# --- ThrowTracker: steady drag of 600 px/s to the right and 300 px/s up.
$t = New-Object Sharko.ThrowTracker
for ($i = 0; $i -le 10; $i++) { $s = $i * 0.016; $t.Add($s, 600 * $s, -300 * $s) }
$v = $t.Velocity(0.16)
Check "throw velocity ~ (600,-300), got ($([math]::Round($v.X)),$([math]::Round($v.Y)))" ([math]::Abs($v.X - 600) -lt 5 -and [math]::Abs($v.Y + 300) -lt 5)
Check 'drag that stopped long ago = soft drop (0 speed)' ($t.Velocity(5.0).Length -eq 0)

# --- SmartTalk: every situation returns a short, ASCII-only line.
$stats = New-Object Sharko.Stats
$r = New-Object Sharko.ThrowReport
$r.ApexDip = 320; $r.AirTime = 1.2; $r.MaxSpeedDip = 2500; $r.Bounces = 3; $r.Restitution = 0.55; $r.ThrowNumber = 2
$lines = @()
for ($i = 0; $i -lt 60; $i++) { $lines += [Sharko.SmartTalk]::Fact($stats); $lines += [Sharko.SmartTalk]::Thrown($r) }
foreach ($k in [enum]::GetValues([Sharko.FoodKind])) { $lines += [Sharko.SmartTalk]::Fed($k, 0.5) }
$lines += [Sharko.SmartTalk]::Greeting(), [Sharko.SmartTalk]::Booped(), [Sharko.SmartTalk]::PickedUp(),
          [Sharko.SmartTalk]::Dizzy(), [Sharko.SmartTalk]::Petted(2), [Sharko.SmartTalk]::Petted(9),
          [Sharko.SmartTalk]::Hungry(), [Sharko.SmartTalk]::Woke(), [Sharko.SmartTalk]::Chase(),
          [Sharko.SmartTalk]::UpdateAvailable('v10.20.300'), [Sharko.SmartTalk]::UpdateAvailable('v10.20.300')
$empty = @($lines | Where-Object { [string]::IsNullOrWhiteSpace($_) })
$long = @($lines | Where-Object { $_.Length -gt 120 })
$nonAscii = @($lines | Where-Object { $_ -match '[^\x20-\x7E]' })
Check "talk lines never empty ($($lines.Count) lines)" ($empty.Count -eq 0)
Check 'talk lines fit the bubble (<= 120 chars)' ($long.Count -eq 0)
if ($long.Count) { $long | Select-Object -Unique | ForEach-Object { Write-Output "      too long ($($_.Length)): $_" } }
Check 'talk lines are ASCII only (pixel font safe)' ($nonAscii.Count -eq 0)

# --- Bag: no line repeats until the whole bag has been used.
$bag = New-Object Sharko.Bag -ArgumentList (New-Object System.Random 1), ([string[]]@('a', 'b', 'c', 'd'))
$firstFour = @(1..4 | ForEach-Object { $bag.Next() })
Check 'shuffle bag gives every line once per round' (($firstFour | Sort-Object -Unique).Count -eq 4)

# --- UpdateCheck: release tags turn into comparable versions.
$pt = { param($t) [Sharko.UpdateCheck]::ParseTag($t) }
Check 'tag v1.2.0 parses to 1.2.0' ((& $pt 'v1.2.0') -eq (New-Object Version 1, 2, 0))
Check 'tag 1.2 parses to 1.2.0' ((& $pt '1.2') -eq (New-Object Version 1, 2, 0))
Check 'tag v2.0.1-beta parses to 2.0.1' ((& $pt 'v2.0.1-beta') -eq (New-Object Version 2, 0, 1))
Check 'garbage / empty tags give null' (($null -eq (& $pt 'latest')) -and ($null -eq (& $pt '')) -and ($null -eq (& $pt $null)))
Check 'v1.10.0 is newer than v1.9.0 (numbers, not text)' ((& $pt 'v1.10.0') -gt (& $pt 'v1.9.0'))
$u = New-Object Sharko.UpdateCheck -ArgumentList 'owner/repo', (New-Object Version 1, 1, 0)
Check 'no reply yet = no update' (-not $u.IsNewer)
Check 'releases page is built from the repo name' ($u.ReleasesPage -eq 'https://github.com/owner/repo/releases/latest')

if ($script:fails) { Write-Output "$script:fails check(s) FAILED"; exit 1 } else { Write-Output 'ALL PASSED' }

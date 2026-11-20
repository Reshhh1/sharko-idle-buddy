<#
  quiet.ps1 - runs a command and prints only what matters, so test/build output
  doesn't flood the context window.
    success -> one OK line + the result-count lines (tests 72 / pass 72 / fail 0, "5 passed"...),
               or the last 3 lines when the output has no counts
    failure -> error-looking lines with their log line numbers + the tail
  The full output is always saved to .lean/last-run.log.
  The exit code of the command is passed through.

  Usage:
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/quiet.ps1 <command> [args...]
  Example:
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/quiet.ps1 npm test
#>
$ErrorActionPreference = "Continue"
if ($args.Count -eq 0) { Write-Output "usage: quiet.ps1 <command> [args...]"; exit 2 }

$MaxShown  = 60   # max error lines printed
$TailLines = 8    # tail lines printed on failure (passing-test lines are skipped)
$PassThru  = 40   # outputs this short are printed in full

# one argument = a whole command line ("npm test -- --ci"); several = quote the ones with spaces
if ($args.Count -eq 1) { $cmdLine = "$($args[0])" }
else { $cmdLine = ($args | ForEach-Object { if ("$_" -match '\s') { '"' + $_ + '"' } else { "$_" } }) -join ' ' }
$logDir = Join-Path (Get-Location).Path ".lean"
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$log = Join-Path $logDir "last-run.log"

$onWindows = ($PSVersionTable.PSVersion.Major -le 5) -or ($IsWindows -eq $true)
$t0 = Get-Date
if ($onWindows) { $raw = & cmd.exe /d /c "$cmdLine 2>&1" } else { $raw = & bash -c "$cmdLine 2>&1" }
$code = $LASTEXITCODE
if ($code -eq $null) { $code = 0 }
$secs = [math]::Round(((Get-Date) - $t0).TotalSeconds, 1)

# strip ANSI colour codes (pure noise for a model)
$esc = [char]27
$lines = @(@($raw) | ForEach-Object { ("$_" -replace "$esc\[[0-9;?]*[A-Za-z]", '').TrimEnd() })
[System.IO.File]::WriteAllLines($log, [string[]]$lines, (New-Object System.Text.UTF8Encoding($false)))
$total = $lines.Count

if ($total -le $PassThru) {
  Write-Output ("[{0}] exit {1}, {2}s, {3} lines (full output):" -f $(if ($code -eq 0) { "OK" } else { "FAIL" }), $code, $secs, $total)
  $lines | ForEach-Object { Write-Output $_ }
  exit $code
}

if ($code -eq 0) {
  # Summary = the result-count lines ("tests 72", "pass 72", "fail 0", "5 passed", "0 problems"...). Runners print
  # them in different spots (node puts skipped/todo/duration after them), so look for them instead of trusting
  # the last lines. 1st pattern: a line that is just "[symbol] keyword number" (node's info symbol arrives here as
  # up to 3 garbled characters, so the symbol may be 1-6 of them); 2nd: "number keyword" anywhere in a line.
  $countPattern = '(?i)^\s*(\S{1,6}\s+)?(tests?|pass(ed|es)?|fail(ed|ures?)?|errors?|warnings?|problems?)\s*:?\s*\d+\s*$|\b\d+\s+(passed|passing|failed|failing|errors?|warnings?|problems?)\b'
  $summary = @($lines | Where-Object { $_ -match $countPattern } | Select-Object -Last 6)
  # No counts at all (a build, a formatter): the last 3 lines, as before.
  if ($summary.Count -eq 0) { $summary = @($lines | Where-Object { $_.Trim() -ne "" } | Select-Object -Last 3) }
  Write-Output ("[OK] exit 0, {0}s, {1} lines hidden. Summary:" -f $secs, $total)
  $summary | ForEach-Object { Write-Output "  $_" }
  exit 0
}

# ---- failure: pick the lines that look like errors, plus 2 lines of context each ----
$errPattern  = '(?i)(\berror\b|\berrors\b|\bfail|\bexception\b|traceback|\bassert|expected|\bpanic|\bfatal\b|cannot |undefined|not found|denied|\bTS\d{4}\b|\bE\d{3,}\b|^\s*at\s.+:\d+)'
$noise       = '(?i)(\b0\s+(failed|failing|errors?|failures?)\b|\bfailures?:\s*0\b|\berrors?:\s*0\b)'
$pick = New-Object System.Collections.Generic.SortedSet[int]
for ($i = 0; $i -lt $total; $i++) {
  if ($lines[$i] -match $errPattern -and $lines[$i] -notmatch $noise) {
    for ($j = $i; $j -le [math]::Min($i + 2, $total - 1); $j++) { [void]$pick.Add($j) }
  }
}

Write-Output ("[FAIL] exit {0}, {1}s, {2} lines. Full log: .lean/last-run.log (L = line number in that log)" -f $code, $secs, $total)
$seen = New-Object System.Collections.Generic.HashSet[string]
$shown = 0; $dupes = 0; $last = -2
foreach ($i in $pick) {
  if ($shown -ge $MaxShown) { break }
  $txt = $lines[$i]
  if ($txt.Trim() -eq "") { continue }
  if (-not $seen.Add($txt)) { $dupes++; continue }
  if ($i -gt $last + 1 -and $shown -gt 0) { Write-Output "  ..." }
  Write-Output ("L{0}: {1}" -f ($i + 1), $txt)
  $shown++; $last = $i
}
if ($pick.Count -gt 0 -and $shown -ge $MaxShown) { Write-Output "  (more error lines in the log)" }
if ($dupes -gt 0) { Write-Output "  ($dupes repeated lines skipped)" }

$tailOut = @()
$startTail = [math]::Max(0, $total - $TailLines)
for ($i = $startTail; $i -lt $total; $i++) {
  if ($pick.Contains($i) -or $lines[$i].Trim() -eq "" -or $lines[$i] -match '(?i)^\s*(pass(ed)?|ok|\[ok\])\b') { continue }
  $tailOut += ("L{0}: {1}" -f ($i + 1), $lines[$i])
}
if ($tailOut.Count -gt 0) { Write-Output "--- tail ---"; $tailOut | ForEach-Object { Write-Output $_ } }
exit $code

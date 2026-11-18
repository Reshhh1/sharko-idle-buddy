<#
  map.ps1 - writes docs/MAP.md: every file grouped by folder, with line counts and
  top-level symbols, so Claude reads one small file instead of exploring the tree.
  Costs zero model tokens to build. Runs on Windows PowerShell 5.1 and PowerShell 7.

  Usage:
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/map.ps1 [-Out docs/MAP.md] [-MaxLines 400] [-Quiet] [-PrintFile docs/STATE.md]

  -PrintFile prints that file after building the map. Used by the SessionStart hook: whatever a
  SessionStart hook prints is added to Claude's context, so every new session (also after /clear)
  starts knowing the project state without you typing anything.

  Two special cases, so the numbers show the project's own code:
  - tools/map.ps1 and tools/quiet.ps1 are the kit's tools (the same in every project): listed, not counted.
  - .html/.htm files with inline <script> blocks: those lines count as code, their top-level
    functions/classes/consts are listed, and a file over -MaxLines gets the !! flag (single-file web tools
    keep all their logic there).
#>
param(
  [string]$Out = "docs/MAP.md",
  [int]$MaxLines = 400,
  [int]$MaxSymbols = 12,
  [int]$MaxFileKB = 1024,
  [switch]$Quiet,
  [string]$PrintFile = ""
)
$ErrorActionPreference = "Continue"
$root = (Get-Location).Path

# ---------- 1. file list ----------
$files = @()
$useGit = $false
try {
  $inside = & git rev-parse --is-inside-work-tree 2>$null
  if ($LASTEXITCODE -eq 0 -and "$inside".Trim() -eq "true") { $useGit = $true }
} catch { $useGit = $false }

if ($useGit) {
  $files = @(& git -c core.quotepath=off ls-files --cached --others --exclude-standard 2>$null)
} else {
  $skip = '(^|/)(node_modules|\.git|\.claude|dist|build|out|\.next|coverage|\.godot|Library|Temp|obj|bin|\.lean|__pycache__|\.venv|venv|Packages|ServerPackages|DevPackages|build-runs|work|preview|refs)(/|$)'
  $files = @(Get-ChildItem -LiteralPath $root -Recurse -File -Force -ErrorAction SilentlyContinue |
    ForEach-Object { ($_.FullName.Substring($root.Length).TrimStart('\', '/')) -replace '\\', '/' } |
    Where-Object { $_ -notmatch $skip })
}
$outNorm = ($Out -replace '\\', '/').TrimStart('.', '/')
$files = @($files | Where-Object { $_ -and ($_ -ne $outNorm) -and ($_ -notmatch '(^|/)\.lean/') } | Sort-Object)

# ---------- 2. rules ----------
# extension group -> regex whose first capture group is the symbol name
$symbolRules = [ordered]@{
  'ts|tsx|js|jsx|mjs|cjs' = '^\s*export\s+(?:default\s+)?(?:declare\s+)?(?:abstract\s+)?(?:async\s+)?(?:function\*?|class|const|let|var|interface|type|enum)\s+([A-Za-z_$][\w$]*)'
  'py'                    = '^(?:async\s+)?(?:def|class)\s+([A-Za-z_]\w*)'
  'lua|luau'              = '^\s*(?:local\s+)?function\s+([A-Za-z_][\w\.:]*)'
  'gd'                    = '^(?:static\s+)?(?:func|class_name|signal)\s+([A-Za-z_]\w*)'
  'cs'                    = '^\s*(?:public|internal)\s+(?:(?:static|sealed|abstract|partial)\s+)*(?:class|interface|struct|enum|record)\s+([A-Za-z_]\w*)'
  'go'                    = '^(?:func\s+(?:\([^)]*\)\s*)?|type\s+)([A-Za-z_]\w*)'
  'rs'                    = '^\s*pub(?:\([^)]*\))?\s+(?:async\s+)?(?:fn|struct|enum|trait|mod|type)\s+([A-Za-z_]\w*)'
  'ps1|psm1'              = '^\s*function\s+([A-Za-z_][\w-]*)'
  'java|kt'               = '^\s*(?:public\s+|internal\s+)?(?:(?:abstract|data|open|final|static)\s+)*(?:class|interface|enum|object|fun)\s+([A-Za-z_]\w*)'
}
$textExt = '^(md|txt|json|jsonc|yaml|yml|toml|ini|cfg|xml|html|htm|css|scss|sass|less|sql|sh|bat|cmd|tscn|tres|godot|csv|svg|env\.example|gitignore)$'

function Get-Rule([string]$ext) {
  foreach ($k in $symbolRules.Keys) { if ($ext -match "^($k)$") { return $symbolRules[$k] } }
  return $null
}

# The kit's own tools: listed but not counted (they would make a small project look big).
$kitTools = @('tools/map.ps1', 'tools/quiet.ps1')

# Inline JavaScript in .html: a top-level function, class or const/let/var (groups 2-4 hold the name).
$jsTopRule = '^(\s*)(?:export\s+)?(?:async\s+)?(?:function\*?\s+([A-Za-z_$][\w$]*)|class\s+([A-Za-z_$][\w$]*)|(?:const|let|var)\s+([A-Za-z_$][\w$]*))'

function Get-InlineScript([string[]]$lines) {
  # The lines inside <script> blocks that have no src= (code written in the page itself), in order.
  $code = New-Object System.Collections.ArrayList
  $inside = $false
  foreach ($ln in $lines) {
    if (-not $inside) {
      if ($ln -match '<script\b(?![^>]*\bsrc\s*=)[^>]*>' -and $ln -notmatch '</script>') { $inside = $true }
      continue
    }
    if ($ln -match '</script>') { $inside = $false; continue }
    [void]$code.Add($ln)
  }
  return ,$code
}

function Get-JsTopSymbols($code) {
  # Names declared at the block's own indent (the shallowest one), so nested helpers don't flood the list.
  $indents = @($code | Where-Object { $_.Trim() } | ForEach-Object { ($_ -replace '^(\s*).*$', '$1').Length })
  if ($indents.Count -eq 0) { return @() }
  $base = ($indents | Measure-Object -Minimum).Minimum
  $found = New-Object System.Collections.ArrayList
  foreach ($ln in $code) {
    $m = [regex]::Match($ln, $jsTopRule)
    if ($m.Success -and $m.Groups[1].Value.Length -eq $base) {
      $s = @($m.Groups[2].Value, $m.Groups[3].Value, $m.Groups[4].Value) | Where-Object { $_ } | Select-Object -First 1
      if ($s -and -not $found.Contains($s)) { [void]$found.Add($s) }
    }
  }
  return ,$found
}

# ---------- 3. scan ----------
$groups = [ordered]@{}
$stats = @{ files = 0; code = 0; codeLines = 0; big = 0 }

foreach ($rel in $files) {
  $full = Join-Path $root $rel
  if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }
  $stats.files++
  $dir = Split-Path $rel -Parent
  if (-not $dir) { $dir = "(root)" } else { $dir = $dir -replace '\\', '/' }
  if (-not $groups.Contains($dir)) { $groups[$dir] = @{ entries = New-Object System.Collections.ArrayList; other = @{} } }
  $name = Split-Path $rel -Leaf
  $ext = ""
  if ($name.Contains(".")) { $ext = $name.Substring($name.LastIndexOf(".") + 1).ToLower() }
  $rule = Get-Rule $ext
  $isText = ($rule -ne $null) -or ($ext -match $textExt)

  if ($kitTools -contains $rel) {
    [void]$groups[$dir].entries.Add(('- `{0}` (kit tool, not counted)' -f $name))
    continue
  }

  if (-not $isText) {
    $key = if ($ext) { ".$ext" } else { "(no ext)" }
    if ($groups[$dir].other.ContainsKey($key)) { $groups[$dir].other[$key]++ } else { $groups[$dir].other[$key] = 1 }
    continue
  }

  $size = (New-Object System.IO.FileInfo($full)).Length
  if ($size -gt ($MaxFileKB * 1KB)) {
    [void]$groups[$dir].entries.Add(('- `{0}` ({1} KB, too large to scan - read only by line range)' -f $name, [math]::Round($size / 1KB)))
    continue
  }
  $lines = @()
  try { $lines = [System.IO.File]::ReadAllLines($full) } catch { continue }
  $n = $lines.Count
  $flag = ""
  $syms = ""
  if ($rule -ne $null) {
    $stats.code++
    $stats.codeLines += $n
    if ($n -gt $MaxLines) { $flag = " !!"; $stats.big++ }
    $found = New-Object System.Collections.ArrayList
    foreach ($ln in $lines) {
      $m = [regex]::Match($ln, $rule)
      if ($m.Success) {
        $s = $m.Groups[1].Value
        if (-not $found.Contains($s)) { [void]$found.Add($s) }
      }
    }
    if ($found.Count -gt 0) {
      $shown = @($found | Select-Object -First $MaxSymbols)
      $syms = ": " + ($shown -join ", ")
      if ($found.Count -gt $MaxSymbols) { $syms += " +$($found.Count - $MaxSymbols) more" }
    }
  }
  elseif ($ext -match '^html?$') {
    $js = Get-InlineScript $lines
    if ($js.Count -gt 0) {
      $stats.code++
      $stats.codeLines += $js.Count
      if ($n -gt $MaxLines) { $flag = " !!"; $stats.big++ }
      $found = Get-JsTopSymbols $js
      $syms = " [inline JS: $($js.Count) lines]"
      if ($found.Count -gt 0) {
        $shown = @($found | Select-Object -First $MaxSymbols)
        $syms += ": " + ($shown -join ", ")
        if ($found.Count -gt $MaxSymbols) { $syms += " +$($found.Count - $MaxSymbols) more" }
      }
    }
  }
  [void]$groups[$dir].entries.Add(('- `{0}` ({1}){2}{3}' -f $name, $n, $flag, $syms))
}

# ---------- 4. write ----------
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine("# Project map")
[void]$sb.AppendLine(("Generated {0} by tools/map.ps1 - do not edit. {1} files, {2} code files, {3} code lines." -f (Get-Date -Format "yyyy-MM-dd HH:mm"), $stats.files, $stats.code, $stats.codeLines))
[void]$sb.AppendLine(('Format: `file` (lines): top-level symbols. !! = over {0} lines (split candidate).' -f $MaxLines))
foreach ($dir in $groups.Keys) {
  [void]$sb.AppendLine("")
  [void]$sb.AppendLine("## $dir")
  foreach ($e in $groups[$dir].entries) { [void]$sb.AppendLine($e) }
  $other = $groups[$dir].other
  if ($other.Count -gt 0) {
    $parts = @($other.Keys | Sort-Object | ForEach-Object { "$($other[$_]) $_" })
    [void]$sb.AppendLine("- other files: " + ($parts -join ", "))
  }
}

$outFull = Join-Path $root $Out
$outDir = Split-Path $outFull -Parent
if ($outDir -and -not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }
[System.IO.File]::WriteAllText($outFull, $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))

if (-not $Quiet) {
  Write-Output ("MAP: {0} ({1} files, {2} code lines, {3} files over {4} lines)" -f $Out, $stats.files, $stats.codeLines, $stats.big, $MaxLines)
}

if ($PrintFile) {
  $pf = Join-Path $root $PrintFile
  if (Test-Path -LiteralPath $pf -PathType Leaf) {
    Write-Output "Project state (auto-loaded from $PrintFile; code map: $Out):"
    Write-Output ([System.IO.File]::ReadAllText($pf).TrimEnd())
  }
}

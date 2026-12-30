[CmdletBinding()]
param(
    [switch]$Strict,
    [switch]$SkipBuild,
    [string[]]$Paths
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$scriptsRoot = Join-Path $repoRoot 'Assets\_Project\Scripts'

$errors = [System.Collections.Generic.List[string]]::new()
$warnings = [System.Collections.Generic.List[string]]::new()

function Add-Issue {
    param([string]$Level, [string]$Rule, [string]$File, [int]$Line, [string]$Message)
    $rel = $File.Replace($repoRoot + '\', '').Replace('\', '/')
    $entry = "[$Level][$Rule] ${rel}:${Line} - $Message"
    if ($Level -eq 'ERR') { $errors.Add($entry) } else { $warnings.Add($entry) }
}

# 1. Assembly DAG validation (prevents cross-layer imports like Dune's main/renderer rule)
$allowedRefs = @{
    'ScrapCircuit.Core'      = @()
    'ScrapCircuit.Combat'    = @('ScrapCircuit.Core')
    'ScrapCircuit.Circuit'   = @('ScrapCircuit.Core', 'ScrapCircuit.Combat', 'Unity.InputSystem')
    'ScrapCircuit.Enemies'   = @('ScrapCircuit.Core', 'ScrapCircuit.Combat', 'Unity.AI.Navigation')
    'ScrapCircuit.Arena'     = @('ScrapCircuit.Core', 'ScrapCircuit.Enemies', 'Unity.AI.Navigation', 'Unity.InputSystem')
    'ScrapCircuit.Character' = @('ScrapCircuit.Core', 'ScrapCircuit.Combat', 'ScrapCircuit.Circuit', 'Unity.InputSystem', 'Unity.Cinemachine')
    'ScrapCircuit.UI'        = @('ScrapCircuit.Core', 'ScrapCircuit.Circuit', 'ScrapCircuit.Arena', 'Unity.InputSystem')
}

$asmdefs = Get-ChildItem -Path $scriptsRoot -Recurse -Filter *.asmdef -ErrorAction SilentlyContinue
foreach ($asm in $asmdefs) {
    $json = Get-Content -Raw $asm.FullName | ConvertFrom-Json
    $name = $json.name
    if ($allowedRefs.ContainsKey($name)) {
        $allowed = $allowedRefs[$name]
        foreach ($r in @($json.references)) {
            if ($allowed -notcontains $r) {
                Add-Issue 'ERR' 'ASMDEF_DAG' $asm.FullName 1 "Disallowed reference '$r' in '$name'. Allowed: $($allowed -join ', ')"
            }
        }
    }
}

# 2. Gather target C# files
if ($Paths -and $Paths.Count -gt 0) {
    $csFiles = @()
    foreach ($p in $Paths) {
        $full = if ([System.IO.Path]::IsPathRooted($p)) { $p } else { Join-Path $repoRoot $p }
        if (Test-Path $full -PathType Leaf) {
            if ($full -like '*.cs') { $csFiles += Get-Item $full }
        }
        elseif (Test-Path $full -PathType Container) {
            $csFiles += Get-ChildItem -Path $full -Recurse -Filter *.cs
        }
    }
}
else {
    $csFiles = Get-ChildItem -Path $scriptsRoot -Recurse -Filter *.cs -ErrorAction SilentlyContinue
}

# 3. Deterministic C# anti-pattern ("weed") & token-hygiene checks
$hotLoopRegex = 'void\s+(Update|FixedUpdate|LateUpdate)\s*\('
$bannedStringTimers = '\b(Invoke|InvokeRepeating|CancelInvoke|SendMessage|BroadcastMessage)\s*\(\s*"'
$bannedStringCoroutine = '\bStartCoroutine\s*\(\s*"'
$bannedFindInLoop = '\b(GameObject\.Find\w*|FindObjectOfType|FindObjectsOfType|FindFirstObjectByType|FindAnyObjectByType|Camera\.main)\b'
$commentedCodeRegex = '^\s*//\s*((var|int|float|bool|string|if|else|for|foreach|while|return|private|public|protected)\b\s*[\(\{a-zA-Z_]|transform\.|gameObject\.|_?[a-zA-Z0-9_]+\s*=|_?[a-zA-Z0-9_]+\([^)]*\)\s*;)'

foreach ($file in $csFiles) {
    $lines = Get-Content -Path $file.FullName
    $lineCount = $lines.Count

    if ($lineCount -gt 450) {
        Add-Issue 'WARN' 'FILE_SIZE' $file.FullName $lineCount "File has $lineCount lines (>450). Split to keep context/token cost low."
    }

    $inHotLoop = $false
    $braceDepth = 0
    $hotLoopDepth = -1
    $inEditorIf = $false
    $commentLines = 0
    $isEditorFile = $file.FullName -match '\\Editor\\'

    for ($i = 0; $i -lt $lineCount; $i++) {
        $line = $lines[$i]
        $ln = $i + 1
        $trimmed = $line.Trim()

        if ($trimmed -match '^#if\s+UNITY_EDITOR') { $inEditorIf = $true }
        elseif ($trimmed -match '^#endif') { $inEditorIf = $false }

        if ($trimmed -match '^(//|/\*|\*)') {
            $commentLines++
            if ($trimmed -notmatch '^///' -and $line -cmatch $commentedCodeRegex) {
                Add-Issue 'ERR' 'COMMENTED_CODE' $file.FullName $ln "Remove commented-out code; use git history instead."
            }
            continue
        }

        if (-not $isEditorFile -and -not $inEditorIf -and $line -match '\busing\s+UnityEditor\b') {
            Add-Issue 'ERR' 'EDITOR_IN_RUNTIME' $file.FullName $ln "UnityEditor namespace used in runtime script without #if UNITY_EDITOR."
        }

        if ($line -match $bannedStringTimers) {
            Add-Issue 'ERR' 'STRING_TIMER' $file.FullName $ln "Avoid string-based Invoke/SendMessage; use typed timers, events, or direct references."
        }

        if ($line -match $bannedStringCoroutine) {
            Add-Issue 'ERR' 'STRING_COROUTINE' $file.FullName $ln "Avoid string-based StartCoroutine; pass IEnumerator method directly."
        }

        if ($line -match '\bDebug\.Log\s*\(') {
            Add-Issue 'WARN' 'DEBUG_LOG' $file.FullName $ln "Avoid leftover Debug.Log in runtime code (use LogWarning/LogError or remove)."
        }

        if (-not $inHotLoop -and $line -match $hotLoopRegex) {
            $inHotLoop = $true
            $hotLoopDepth = $braceDepth
        }

        $opens = ([regex]::Matches($line, '\{')).Count
        $closes = ([regex]::Matches($line, '\}')).Count

        if ($inHotLoop -and $line -match $bannedFindInLoop) {
            $prevContext = if ($i -ge 2) { "$($lines[$i-2]) $($lines[$i-1])" } elseif ($i -ge 1) { $lines[$i-1] } else { '' }
            $isLazyCameraCache = ($line -match '=\s*Camera\.main\s*;') -and ($prevContext -match '==\s*null')
            if (-not $isLazyCameraCache) {
                Add-Issue 'ERR' 'HOTLOOP_FIND' $file.FullName $ln "Cache references in Awake/Start; do not call Find*/Camera.main inside Update/FixedUpdate/LateUpdate."
            }
        }

        $braceDepth += ($opens - $closes)
        if ($inHotLoop -and $opens -eq 0 -and $closes -gt 0 -and $braceDepth -le $hotLoopDepth) {
            $inHotLoop = $false
            $hotLoopDepth = -1
        }
    }

    if ($lineCount -ge 40) {
        $ratio = [math]::Round(($commentLines / [double]$lineCount) * 100, 1)
        if ($ratio -gt 20.0) {
            Add-Issue 'WARN' 'COMMENT_BLOAT' $file.FullName 1 "Comment ratio is ${ratio}% (>20%). Prefer self-documenting names over prose comments."
        }
    }
}

# 4. Fast dotnet build on standalone runtime assemblies (Core & Combat compile in ~2s without Unity Editor)
if (-not $SkipBuild) {
    foreach ($proj in @('ScrapCircuit.Core.csproj', 'ScrapCircuit.Combat.csproj')) {
        $projPath = Join-Path $repoRoot $proj
        if (Test-Path $projPath) {
            $out = & dotnet build $projPath --no-restore -v:q -nologo 2>&1
            if ($LASTEXITCODE -ne 0) {
                $errLines = $out | Where-Object { $_ -match 'error\s+[A-Z]+\d+' } | Select-Object -First 10
                if (-not $errLines) { $errLines = $out | Select-Object -First 10 }
                $errors.Add("[ERR][BUILD] $proj failed:`n$($errLines -join "`n")")
            }
        }
    }
}

foreach ($e in $errors) { Write-Output $e }
foreach ($w in $warnings) { Write-Output $w }

if ($errors.Count -eq 0 -and (-not $Strict -or $warnings.Count -eq 0)) {
    Write-Output "OK: $($csFiles.Count) scripts checked, 0 errors, $($warnings.Count) warnings."
    exit 0
}

Write-Output "FAIL: $($errors.Count) errors, $($warnings.Count) warnings."
exit 1

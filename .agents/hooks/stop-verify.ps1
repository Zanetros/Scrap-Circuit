$ErrorActionPreference = 'SilentlyContinue'

$raw = [Console]::In.ReadToEnd()
if (-not $raw) {
    Write-Output '{}'
    exit 0
}

try {
    $payload = $raw | ConvertFrom-Json
}
catch {
    Write-Output '{}'
    exit 0
}

if ($payload.continuationActive -eq $true -or $payload.terminationReason -ne 'NO_TOOL_CALL') {
    Write-Output '{}'
    exit 0
}

$repoRoot = if ($payload.cwd) { $payload.cwd } else { (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) }
$checkScript = Join-Path $repoRoot 'Tools\check.ps1'
if (-not (Test-Path $checkScript)) {
    Write-Output '{}'
    exit 0
}

$changed = @(& git -C $repoRoot status --porcelain -- Assets/_Project/Scripts 2>$null |
    ForEach-Object { $_.Substring(3).Trim() } |
    Where-Object { $_ -match '\.(cs|asmdef)$' })

if ($changed.Count -eq 0) {
    Write-Output '{}'
    exit 0
}

$output = & powershell -NoProfile -ExecutionPolicy Bypass -File $checkScript -SkipBuild 2>&1
if ($LASTEXITCODE -eq 0) {
    Write-Output '{}'
    exit 0
}

$summary = ($output | Select-Object -First 15) -join "`n"
$result = @{
    decision = 'continue'
    reason   = "Scrap Circuit deterministic checks failed on modified scripts. Fix these errors before finishing:`n$summary"
} | ConvertTo-Json -Compress

Write-Output $result
exit 0

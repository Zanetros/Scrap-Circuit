[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('map', 'api', 'graph', 'check', 'help')]
    [string]$Command = 'help',

    [Parameter(Position = 1)]
    [string]$Target = '',

    [switch]$Strict,
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$scriptsRoot = Join-Path $repoRoot 'Assets\_Project\Scripts'

switch ($Command) {
    'check' {
        $checkParams = @{}
        if ($Strict) { $checkParams['Strict'] = $true }
        if ($SkipBuild) { $checkParams['SkipBuild'] = $true }
        if ($Target) { $checkParams['Paths'] = @($Target) }
        & (Join-Path $PSScriptRoot 'check.ps1') @checkParams
        exit $LASTEXITCODE
    }

    'graph' {
        $asmdefs = Get-ChildItem -Path $scriptsRoot -Recurse -Filter *.asmdef | Sort-Object Name
        foreach ($asm in $asmdefs) {
            $j = Get-Content -Raw $asm.FullName | ConvertFrom-Json
            $refs = if ($j.references -and $j.references.Count -gt 0) { $j.references -join ', ' } else { '(none)' }
            Write-Output "$($j.name) -> $refs"
        }
    }

    'map' {
        Write-Output '# SCRAP CIRCUIT RESOURCE MAP'
        Write-Output '## Assemblies & Scripts'
        $asmdefs = Get-ChildItem -Path $scriptsRoot -Recurse -Filter *.asmdef | Sort-Object DirectoryName
        foreach ($asm in $asmdefs) {
            $j = Get-Content -Raw $asm.FullName | ConvertFrom-Json
            $dir = $asm.DirectoryName
            $refs = if ($j.references -and $j.references.Count -gt 0) { ($j.references -join ', ') } else { 'none' }
            $files = Get-ChildItem -Path $dir -Recurse -Filter *.cs | Sort-Object Name
            $fileList = ($files | ForEach-Object {
                $n = (Get-Content $_.FullName).Count
                "$($_.BaseName)($n)"
            }) -join ', '
            Write-Output "- $($j.name) [refs: $refs]: $fileList"
        }

        Write-Output '## Scenes'
        Get-ChildItem -Path (Join-Path $repoRoot 'Assets\_Project\Scenes') -Recurse -Filter *.unity -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Output "- $($_.FullName.Replace($repoRoot + '\', '').Replace('\', '/'))" }

        Write-Output '## Prefabs'
        Get-ChildItem -Path (Join-Path $repoRoot 'Assets\_Project\Prefabs') -Recurse -Filter *.prefab -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Output "- $($_.FullName.Replace($repoRoot + '\', '').Replace('\', '/'))" }

        Write-Output '## Data Assets'
        Get-ChildItem -Path (Join-Path $repoRoot 'Assets\_Project\Data') -Recurse -Filter *.asset -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Output "- $($_.FullName.Replace($repoRoot + '\', '').Replace('\', '/'))" }

        Write-Output '## UI Assets'
        Get-ChildItem -Path (Join-Path $repoRoot 'Assets\_Project\UI') -Recurse -Include *.uxml,*.uss -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Output "- $($_.FullName.Replace($repoRoot + '\', '').Replace('\', '/'))" }
    }

    'api' {
        $csFiles = Get-ChildItem -Path $scriptsRoot -Recurse -Filter *.cs | Sort-Object FullName
        if ($Target) {
            $csFiles = $csFiles | Where-Object { $_.FullName -like "*$Target*" }
        }
        foreach ($f in $csFiles) {
            $rel = $f.FullName.Replace($repoRoot + '\', '').Replace('\', '/')
            $lines = Get-Content $f.FullName
            $sigs = [System.Collections.Generic.List[string]]::new()
            for ($i = 0; $i -lt $lines.Count; $i++) {
                $t = $lines[$i].Trim()
                if ($t -match '^public\s+(sealed\s+|abstract\s+|static\s+|partial\s+)?(class|struct|interface|enum)\s+') {
                    $sigs.Add("  L$($i+1): $t")
                }
                elseif ($t -match '^public\s+(event|override|virtual|static|async|readonly)?\s*[\w<>\[\],\?\.]+\s+\w+') {
                    if ($t -notmatch '^public\s+(sealed\s+|abstract\s+|static\s+|partial\s+)?(class|struct|interface|enum)\s+') {
                        $sigs.Add("  L$($i+1): $($t -replace '\s*\{.*$', '')")
                    }
                }
            }
            if ($sigs.Count -gt 0) {
                Write-Output "$rel ($($lines.Count)L)"
                foreach ($s in $sigs) { Write-Output $s }
            }
        }
    }

    default {
        Write-Output 'Usage: .\Tools\sc.ps1 <map|api [filter]|graph|check [-Strict] [-SkipBuild]>'
    }
}

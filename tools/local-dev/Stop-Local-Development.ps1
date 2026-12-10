[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$projectRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$statePath = Join-Path $projectRoot 'artifacts\local-dev\processes.json'

if (-not (Test-Path -LiteralPath $statePath -PathType Leaf)) {
    Write-Host 'Calisan bir yerel gelistirme oturumu kaydi bulunamadi.' -ForegroundColor Yellow
    exit 0
}

$parsedEntries = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
$entries = @($parsedEntries)
foreach ($componentName in @('Admin', 'Simulator', 'Agent', 'Server')) {
    $entry = $entries | Where-Object { $_.Name -eq $componentName } | Select-Object -First 1
    if (-not $entry) {
        continue
    }

    $process = Get-Process -Id ([int]$entry.Id) -ErrorAction SilentlyContinue
    if (-not $process) {
        continue
    }

    $actualPath = $null
    try { $actualPath = $process.Path } catch { }
    if (-not $actualPath -or
        -not [System.IO.Path]::GetFullPath($actualPath).Equals(
            [System.IO.Path]::GetFullPath([string]$entry.Path),
            [StringComparison]::OrdinalIgnoreCase)) {
        Write-Warning "PID $($entry.Id) yolu kayitla eslesmedigi icin dokunulmadi."
        continue
    }

    if ($process.MainWindowHandle -ne 0) {
        $null = $process.CloseMainWindow()
        $process.WaitForExit(3000) | Out-Null
    }
    if (-not $process.HasExited) {
        Stop-Process -Id $process.Id -Force
    }
    Write-Host "$($entry.Name) durduruldu."
}

Remove-Item -LiteralPath $statePath -Force
Write-Host 'Yerel gelistirme ortami kapatildi.' -ForegroundColor Green

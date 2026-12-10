[CmdletBinding()]
param(
    [string]$InstallDirectory = "$env:ProgramFiles\PC Health Agent",
    [string]$ServerBaseUrl = "http://127.0.0.1:5080",
    [ValidateRange(5, 3600)]
    [int]$CollectionIntervalSeconds = 5
)

$ErrorActionPreference = "Stop"
$serviceName = "PCHealthAgent"
$sourceDirectory = $PSScriptRoot
$sourceExe = Join-Path $sourceDirectory "BilgisayarSaglikKontrol.Agent.exe"
$installedExe = Join-Path $InstallDirectory "BilgisayarSaglikKontrol.Agent.exe"
$settingsDirectory = Join-Path $env:ProgramData "PCHealthAgent"
$settingsFile = Join-Path $settingsDirectory "appsettings.json"

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Bu kurulum betiği yönetici olarak çalıştırılmalıdır."
}

if (-not (Test-Path -LiteralPath $sourceExe -PathType Leaf)) {
    throw "Agent uygulaması kurulum klasöründe bulunamadı: $sourceExe"
}

$existingService = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($null -ne $existingService) {
    if ($existingService.Status -ne "Stopped") {
        Stop-Service -Name $serviceName -Force
        $existingService.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(30))
    }

    & sc.exe delete $serviceName | Out-Null

    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        if ($null -eq (Get-Service -Name $serviceName -ErrorAction SilentlyContinue)) {
            break
        }

        Start-Sleep -Milliseconds 250
    }

    if ($null -ne (Get-Service -Name $serviceName -ErrorAction SilentlyContinue)) {
        throw "Eski Agent servisi zamanında kaldırılamadı."
    }
}

$installedProcesses = @(
    Get-Process -Name "BilgisayarSaglikKontrol.Agent" -ErrorAction SilentlyContinue |
        Where-Object {
            try { $_.Path -eq $installedExe } catch { $false }
        }
)
if ($installedProcesses.Count -gt 0) {
    $installedProcesses | Stop-Process -Force
    Start-Sleep -Seconds 1
}

New-Item -ItemType Directory -Path $InstallDirectory -Force | Out-Null
Get-ChildItem -LiteralPath $sourceDirectory -File |
    Where-Object Name -NotIn @("Install-Agent.ps1", "Uninstall-Agent.ps1", "appsettings.json") |
    Copy-Item -Destination $InstallDirectory -Force

New-Item -ItemType Directory -Path $settingsDirectory -Force | Out-Null
@{
    Agent = @{ CollectionIntervalSeconds = $CollectionIntervalSeconds }
    Server = @{ BaseUrl = $ServerBaseUrl; RequestTimeoutSeconds = 10 }
} | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath $settingsFile -Encoding utf8

New-Service `
    -Name $serviceName `
    -BinaryPathName ('"{0}"' -f $installedExe) `
    -DisplayName "PC Health Agent" `
    -Description "Bilgisayar sağlık telemetrisini yerel PC Health Server'a gönderir." `
    -StartupType Automatic | Out-Null

& sc.exe config $serviceName start= delayed-auto obj= "NT AUTHORITY\LocalService" password= "" | Out-Null
& sc.exe failure $serviceName reset= 86400 actions= restart/5000/restart/15000/restart/30000 | Out-Null
& sc.exe failureflag $serviceName 1 | Out-Null
Start-Service -Name $serviceName

Write-Host "PC Health Agent kuruldu ve çalışıyor."
Write-Host "Ayar: $settingsFile"
Write-Host "Servis: $serviceName"

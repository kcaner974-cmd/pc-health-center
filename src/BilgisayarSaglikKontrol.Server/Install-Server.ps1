[CmdletBinding()]
param(
    [string]$InstallDirectory = "$env:ProgramFiles\PC Health Server",
    [string]$ListenUrl = "http://0.0.0.0:5080",
    [ValidateRange(30, 3600)]
    [int]$OfflineAfterSeconds = 90
)

$ErrorActionPreference = "Stop"
$serviceName = "PCHealthServer"
$sourceDirectory = $PSScriptRoot
$sourceExe = Join-Path $sourceDirectory "BilgisayarSaglikKontrol.Server.exe"
$installedExe = Join-Path $InstallDirectory "BilgisayarSaglikKontrol.Server.exe"
$settingsDirectory = Join-Path $env:ProgramData "PCHealthServer"
$settingsFile = Join-Path $settingsDirectory "appsettings.json"

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Bu kurulum betiği yönetici olarak çalıştırılmalıdır."
}

if (-not (Test-Path -LiteralPath $sourceExe -PathType Leaf)) {
    throw "Server uygulaması kurulum klasöründe bulunamadı: $sourceExe"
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
        throw "Eski Server servisi zamanında kaldırılamadı."
    }
}

$installedProcesses = @(
    Get-Process -Name "BilgisayarSaglikKontrol.Server" -ErrorAction SilentlyContinue |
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
    Where-Object Name -NotIn @("Install-Server.ps1", "Uninstall-Server.ps1", "appsettings.json") |
    Copy-Item -Destination $InstallDirectory -Force

New-Item -ItemType Directory -Path $settingsDirectory -Force | Out-Null
@{
    Urls = $ListenUrl
    EndpointStatus = @{ OfflineAfterSeconds = $OfflineAfterSeconds }
    Logging = @{ LogLevel = @{ Default = "Information"; "Microsoft.AspNetCore" = "Warning" } }
    AllowedHosts = "*"
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $settingsFile -Encoding utf8

New-Service `
    -Name $serviceName `
    -BinaryPathName ('"{0}"' -f $installedExe) `
    -DisplayName "PC Health Server" `
    -Description "PC Health Agent telemetrisini yerel ağda kabul eder." `
    -StartupType Automatic | Out-Null

& sc.exe config $serviceName start= delayed-auto obj= "NT AUTHORITY\NetworkService" password= "" | Out-Null
& sc.exe failure $serviceName reset= 86400 actions= restart/5000/restart/15000/restart/30000 | Out-Null
& sc.exe failureflag $serviceName 1 | Out-Null
Start-Service -Name $serviceName

Write-Host "PC Health Server kuruldu ve çalışıyor."
Write-Host "Ayar: $settingsFile"
Write-Host "Servis: $serviceName"
Write-Host "Not: Bu betik Windows Güvenlik Duvarı ayarını değiştirmez."

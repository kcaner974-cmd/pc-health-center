[CmdletBinding()]
param(
    [switch]$RemoveConfiguration
)

$ErrorActionPreference = "Stop"
$serviceName = "PCHealthServer"
$settingsDirectory = Join-Path $env:ProgramData "PCHealthServer"

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Bu kaldırma betiği yönetici olarak çalıştırılmalıdır."
}

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($null -ne $service) {
    if ($service.Status -ne "Stopped") {
        Stop-Service -Name $serviceName -Force
        $service.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(30))
    }

    & sc.exe delete $serviceName | Out-Null
    Write-Host "PC Health Server servisi kaldırıldı."
}
else {
    Write-Host "PC Health Server servisi zaten kurulu değil."
}

if ($RemoveConfiguration -and (Test-Path -LiteralPath $settingsDirectory)) {
    Remove-Item -LiteralPath $settingsDirectory -Recurse -Force
    Write-Host "Server ayarları kaldırıldı: $settingsDirectory"
}

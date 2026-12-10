[CmdletBinding()]
param(
    [switch]$SkipBuild,
    [switch]$WithSimulatedClients
)

$ErrorActionPreference = 'Stop'
$projectRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$solutionPath = Join-Path $projectRoot 'BilgisayarSaglikKontrol.sln'
$stateDirectory = Join-Path $projectRoot 'artifacts\local-dev'
$statePath = Join-Path $stateDirectory 'processes.json'
$serverUrl = 'http://127.0.0.1:5080'

function Start-ChildProcess {
    param(
        [Parameter(Mandatory)] [string]$Name,
        [Parameter(Mandatory)] [string]$FilePath,
        [Parameter(Mandatory)] [hashtable]$EnvironmentVariables,
        [string]$Arguments = ''
    )

    $previousValues = @{}
    try {
        $resolvedFilePath = if (Test-Path -LiteralPath $FilePath -PathType Leaf) {
            (Resolve-Path -LiteralPath $FilePath).Path
        }
        else {
            (Get-Command $FilePath -CommandType Application -ErrorAction Stop).Source
        }
        $workingDirectory = Split-Path -Parent $resolvedFilePath

        foreach ($key in $EnvironmentVariables.Keys) {
            $previousValues[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
            [Environment]::SetEnvironmentVariable($key, [string]$EnvironmentVariables[$key], 'Process')
        }

        $startParameters = @{
            FilePath = $resolvedFilePath
            WorkingDirectory = $workingDirectory
            PassThru = $true
        }
        if ($Arguments) {
            $startParameters.ArgumentList = $Arguments
        }
        $process = Start-Process @startParameters
        return [pscustomobject]@{
            Name = $Name
            Id = $process.Id
            Path = $resolvedFilePath
            StartedUtc = [DateTimeOffset]::UtcNow
        }
    }
    finally {
        foreach ($key in $EnvironmentVariables.Keys) {
            [Environment]::SetEnvironmentVariable($key, $previousValues[$key], 'Process')
        }
    }
}

if (Test-Path -LiteralPath $statePath) {
    throw "Yerel gelistirme oturumu kaydi zaten var. Once Stop-Local-Development.cmd calistirin: $statePath"
}

$listener = Get-NetTCPConnection -LocalPort 5080 -State Listen -ErrorAction SilentlyContinue
if ($listener) {
    throw '5080 portu baska bir surec tarafindan kullaniliyor. O sureci kapatip tekrar deneyin.'
}

if (-not $SkipBuild) {
    & dotnet build $solutionPath -c Debug --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Debug build basarisiz oldu (exit code: $LASTEXITCODE)."
    }
}

$serverExe = Join-Path $projectRoot 'src\BilgisayarSaglikKontrol.Server\bin\Debug\net10.0\BilgisayarSaglikKontrol.Server.exe'
$agentExe = Join-Path $projectRoot 'src\BilgisayarSaglikKontrol.Agent\bin\Debug\net10.0-windows\BilgisayarSaglikKontrol.Agent.exe'
$adminExe = Join-Path $projectRoot 'src\BilgisayarSaglikKontrol.Admin.Wpf\bin\Debug\net10.0-windows\BilgisayarSaglikKontrol.Admin.Wpf.exe'
$simulatorProject = Join-Path $projectRoot 'src\BilgisayarSaglikKontrol.TelemetrySimulator\BilgisayarSaglikKontrol.TelemetrySimulator.csproj'
$simulatorExe = Join-Path $projectRoot 'src\BilgisayarSaglikKontrol.TelemetrySimulator\bin\Debug\net10.0\BilgisayarSaglikKontrol.TelemetrySimulator.exe'

if ($WithSimulatedClients -and -not (Test-Path -LiteralPath $simulatorExe -PathType Leaf)) {
    & dotnet build $simulatorProject -c Debug --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Telemetry simulator build basarisiz oldu (exit code: $LASTEXITCODE)."
    }
}

foreach ($executable in @($serverExe, $agentExe, $adminExe)) {
    if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
        throw "Calistirilabilir dosya bulunamadi: $executable"
    }
}

New-Item -ItemType Directory -Path $stateDirectory -Force | Out-Null
$started = [System.Collections.Generic.List[object]]::new()

try {
    $started.Add((Start-ChildProcess -Name 'Server' -FilePath $serverExe -EnvironmentVariables @{
        ASPNETCORE_URLS = $serverUrl
        ASPNETCORE_ENVIRONMENT = 'Development'
    }))

    $serverReady = $false
    foreach ($attempt in 1..30) {
        try {
            Invoke-RestMethod -Uri "$serverUrl/api/endpoints" -TimeoutSec 1 | Out-Null
            $serverReady = $true
            break
        }
        catch {
            Start-Sleep -Milliseconds 250
        }
    }
    if (-not $serverReady) {
        throw "Yerel Server 7,5 saniye icinde hazir olmadi: $serverUrl"
    }

    $started.Add((Start-ChildProcess -Name 'Agent' -FilePath $agentExe -EnvironmentVariables @{
        Agent__CollectionIntervalSeconds = '5'
        Server__BaseUrl = $serverUrl
    }))
    $started.Add((Start-ChildProcess -Name 'Admin' -FilePath $adminExe -EnvironmentVariables @{
        PCHEALTH_SERVER_BASEURL = $serverUrl
        PCHEALTH_REFRESH_INTERVAL_SECONDS = '1'
    }))
    if ($WithSimulatedClients) {
        $started.Add((Start-ChildProcess -Name 'Simulator' -FilePath $simulatorExe -EnvironmentVariables @{
            PCHEALTH_SIMULATOR_BASEURL = $serverUrl
            PCHEALTH_SIMULATOR_INTERVAL_SECONDS = '5'
        }))
    }

    $started | ConvertTo-Json | Set-Content -LiteralPath $statePath -Encoding UTF8
    Write-Host ''
    Write-Host 'Yerel gelistirme ortami hazir.' -ForegroundColor Green
    Write-Host "Server: $serverUrl"
    Write-Host 'Agent: gercek yerel bilgisayar telemetrisi (5 saniye)'
    Write-Host 'Admin: yerel Server verisi (1 saniye yenileme)'
    if ($WithSimulatedClients) {
        Write-Host 'Simulator: CLIENT01 ve CLIENT02 test telemetrisi (5 saniye)'
    }
    Write-Host 'Kapatmak icin Stop-Local-Development.cmd dosyasini calistirin.'
}
catch {
    foreach ($entry in $started) {
        $process = Get-Process -Id $entry.Id -ErrorAction SilentlyContinue
        if ($process) {
            Stop-Process -Id $entry.Id -Force -ErrorAction SilentlyContinue
        }
    }
    throw
}

[CmdletBinding()]
param(
    [ValidatePattern('^https?://')]
    [string]$ServerBaseUrl = 'http://127.0.0.1:5080',
    [ValidateRange(1, 300)]
    [int]$CollectionIntervalSeconds = 5
)

$ErrorActionPreference = 'Continue'
$telemetryUri = ([Uri]$ServerBaseUrl).GetLeftPart([UriPartial]::Authority) + '/api/telemetry'
$bytesPerGb = 1GB
$tick = 0

function New-Snapshot {
    param(
        [Parameter(Mandatory)] [string]$ComputerName,
        [Parameter(Mandatory)] [int]$HealthScore,
        [Parameter(Mandatory)] [string]$HealthStatus,
        [Parameter(Mandatory)] [double]$CpuUsagePercent,
        [Parameter(Mandatory)] [double]$MemoryUsagePercent,
        [Parameter(Mandatory)] [double]$SystemDiskUsagePercent,
        [Parameter(Mandatory)] [string]$IpAddress,
        [Parameter(Mandatory)] [string]$ProcessorModel,
        [Parameter(Mandatory)] [int]$MemoryGb,
        [Parameter(Mandatory)] [int]$DiskGb,
        [Parameter(Mandatory)] [int]$ActiveIssueCount,
        [Parameter(Mandatory)] [int]$WarningIssueCount
    )

    $memoryUsedBytes = [uint64]($MemoryGb * $bytesPerGb * $MemoryUsagePercent / 100)
    $diskUsedBytes = [int64]($DiskGb * $bytesPerGb * $SystemDiskUsagePercent / 100)
    [pscustomobject]@{
        computerName = $ComputerName
        loggedOnUser = "CANERLAB\\simulated.user"
        domainName = 'canerlab.local'
        localIpAddress = $IpAddress
        operatingSystem = 'Windows 11 Pro (simulated)'
        manufacturer = 'Microsoft Corporation'
        model = 'Virtual Machine (simulated)'
        timestampUtc = [DateTimeOffset]::UtcNow.ToString('O')
        healthScore = $HealthScore
        healthStatus = $HealthStatus
        cpuUsagePercent = [Math]::Round($CpuUsagePercent, 1)
        memoryUsagePercent = [Math]::Round($MemoryUsagePercent, 1)
        systemDiskUsagePercent = [Math]::Round($SystemDiskUsagePercent, 1)
        internetAvailable = $true
        activeIssueCount = $ActiveIssueCount
        criticalIssueCount = 0
        warningIssueCount = $WarningIssueCount
        processorModel = $ProcessorModel
        physicalCoreCount = 4
        logicalProcessorCount = 8
        memoryTotalBytes = [uint64]($MemoryGb * $bytesPerGb)
        memoryUsedBytes = $memoryUsedBytes
        memoryAvailableBytes = [uint64]($MemoryGb * $bytesPerGb - $memoryUsedBytes)
        systemDiskTotalBytes = [int64]($DiskGb * $bytesPerGb)
        systemDiskUsedBytes = $diskUsedBytes
        systemDiskFreeBytes = [int64]($DiskGb * $bytesPerGb - $diskUsedBytes)
        uptime = '3.04:00:00'
        lastBootTimeUtc = [DateTimeOffset]::UtcNow.AddDays(-3.04).ToString('O')
        dnsServers = @('10.10.10.10')
        defaultGateway = '10.10.10.1'
        dnsAvailable = $true
        gatewayAvailable = $true
        gatewayPingMilliseconds = 1.2
        internetCheckTarget = 'http://www.msftconnecttest.com/connecttest.txt'
    }
}

Write-Host "Telemetry simulator basladi: $telemetryUri" -ForegroundColor Cyan
Write-Host 'CLIENT01 = normal, CLIENT02 = dikkat durumu. Durdurmak icin Ctrl+C veya Stop-Local-Development kullanin.'

while ($true) {
    $tick++
    $snapshots = @(
        (New-Snapshot -ComputerName 'CLIENT01' -HealthScore 91 -HealthStatus 'İyi' `
            -CpuUsagePercent (26 + ($tick % 8)) -MemoryUsagePercent (54 + ($tick % 6)) `
            -SystemDiskUsagePercent 48 -IpAddress '10.10.10.101' `
            -ProcessorModel 'Intel(R) Core(TM) i5-10500 CPU' -MemoryGb 16 -DiskGb 256 `
            -ActiveIssueCount 0 -WarningIssueCount 0)
        (New-Snapshot -ComputerName 'CLIENT02' -HealthScore 67 -HealthStatus 'Dikkat' `
            -CpuUsagePercent (83 + ($tick % 8)) -MemoryUsagePercent (76 + ($tick % 5)) `
            -SystemDiskUsagePercent 88 -IpAddress '10.10.10.102' `
            -ProcessorModel 'Intel(R) Core(TM) i5-8500 CPU' -MemoryGb 8 -DiskGb 128 `
            -ActiveIssueCount 2 -WarningIssueCount 2)
    )

    foreach ($snapshot in $snapshots) {
        try {
            $body = $snapshot | ConvertTo-Json -Depth 4 -Compress
            Invoke-RestMethod -Uri $telemetryUri -Method Post -ContentType 'application/json' -Body $body -TimeoutSec 3 | Out-Null
        }
        catch {
            Write-Warning "$($snapshot.computerName) telemetrisi gonderilemedi: $($_.Exception.Message)"
        }
    }

    Write-Host "$(Get-Date -Format 'HH:mm:ss') | CLIENT01 ve CLIENT02 guncellendi"
    Start-Sleep -Seconds $CollectionIntervalSeconds
}

Set-StrictMode -Version Latest

$script:RepositoryRoot = Split-Path -Parent $PSScriptRoot
$script:LogDirectory = Join-Path $script:RepositoryRoot '.logs'
$script:HeartbeatSeconds = 30
$script:StallSeconds = 60
$script:ExcerptLines = 60

function Format-Duration([TimeSpan]$Duration) {
    '{0}:{1:00}' -f [int][math]::Floor($Duration.TotalMinutes), $Duration.Seconds
}

function Format-Size([long]$Bytes) {
    if ($Bytes -ge 1MB) { return '{0:0.0} MB' -f ($Bytes / 1MB) }
    if ($Bytes -ge 1KB) { return '{0:0} KB' -f ($Bytes / 1KB) }
    "$Bytes B"
}

function Get-RelativeLogPath([string]$Path) {
    [IO.Path]::GetRelativePath($script:RepositoryRoot, $Path) -replace '\\', '/'
}

function Get-FileLength([string]$Path) {
    if (Test-Path $Path) { return (Get-Item $Path).Length }
    0
}

function New-Step([Parameter(Mandatory)][hashtable]$Spec) {
    $step = [ordered]@{
        Name           = $null
        Command        = $null
        TimeoutMinutes = 10
        ExcerptFrom    = $null
        ExcerptExclude = $null
        SummaryPattern = $null
        SkipReason     = $null
    }
    foreach ($key in $Spec.Keys) {
        if (-not $step.Contains($key)) { throw "Unknown step setting '$key'" }
        $step[$key] = $Spec[$key]
    }
    if (-not $step.Name -or -not $step.Command) { throw 'A step needs a Name and a Command' }
    [PSCustomObject]$step
}

function Start-LoggedProcess([string]$Command, [string]$LogPath) {
    $commandLine = "($Command) < nul > `"$LogPath`" 2>&1"
    $process = Start-Process -FilePath $env:ComSpec -ArgumentList "/d /s /c `"$commandLine`"" `
        -WorkingDirectory $script:RepositoryRoot -NoNewWindow -PassThru
    $null = $process.Handle
    $process
}

function Get-LogLines([string]$LogPath, [string]$Exclude) {
    if (-not (Test-Path $LogPath)) { return @() }
    $lines = @(Get-Content $LogPath)
    if ($Exclude) { $lines = @($lines | Where-Object { $_ -notmatch $Exclude }) }
    $lines
}

function Get-FailureExcerpt($Step, [string]$LogPath) {
    $lines = Get-LogLines $LogPath $Step.ExcerptExclude
    if ($Step.ExcerptFrom) {
        for ($i = 0; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -match $Step.ExcerptFrom) {
                return @($lines | Select-Object -Skip $i -First $script:ExcerptLines)
            }
        }
    }
    @($lines | Select-Object -Last $script:ExcerptLines)
}

function Write-Excerpt([string[]]$Lines) {
    foreach ($line in $Lines) { Write-Host "      $line" }
}

function Write-Summary($Step, [string]$LogPath) {
    if (-not $Step.SummaryPattern) { return }
    $matched = @(Get-LogLines $LogPath $null | Where-Object { $_ -match $Step.SummaryPattern })
    Write-Excerpt ($matched | Select-Object -Last 10)
}

function Write-Heartbeat($Step, [TimeSpan]$Elapsed, [long]$Size, [double]$QuietSeconds) {
    $message = "      still running $($Step.Name) ($(Format-Duration $Elapsed), log $(Format-Size $Size)"
    if ($QuietSeconds -ge $script:StallSeconds) {
        $message += ", no new output for $(Format-Duration ([TimeSpan]::FromSeconds($QuietSeconds)))"
    }
    Write-Host "$message)"
}

function Wait-StepProcess($Step, $Process, [string]$LogPath) {
    $timeout = [TimeSpan]::FromMinutes($Step.TimeoutMinutes)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $nextHeartbeat = $script:HeartbeatSeconds
    $lastSize = 0
    $lastGrowth = 0.0

    while (-not $Process.WaitForExit(1000)) {
        $elapsed = $clock.Elapsed
        $size = Get-FileLength $LogPath
        if ($size -ne $lastSize) {
            $lastSize = $size
            $lastGrowth = $elapsed.TotalSeconds
        }
        $quiet = $elapsed.TotalSeconds - $lastGrowth
        if ($elapsed -ge $timeout) {
            $Process.Kill($true)
            $Process.WaitForExit()
            return [PSCustomObject]@{ TimedOut = $true; Elapsed = $elapsed; QuietSeconds = $quiet; ExitCode = $null }
        }
        if ($elapsed.TotalSeconds -ge $nextHeartbeat) {
            Write-Heartbeat $Step $elapsed $size $quiet
            $nextHeartbeat += $script:HeartbeatSeconds
        }
    }
    $Process.WaitForExit()
    [PSCustomObject]@{ TimedOut = $false; Elapsed = $clock.Elapsed; QuietSeconds = 0; ExitCode = $Process.ExitCode }
}

function Invoke-Step($Step, [string]$Prefix) {
    if ($Step.SkipReason) {
        Write-Host "$Prefix Skipped $($Step.Name) ($($Step.SkipReason))"
        return $true
    }

    $logPath = Join-Path $script:LogDirectory "$($Step.Name).log"
    $relativeLog = Get-RelativeLogPath $logPath
    Write-Host "$Prefix Running $($Step.Name)... (log: $relativeLog)"

    $result = Wait-StepProcess $Step (Start-LoggedProcess $Step.Command $logPath) $logPath
    $duration = Format-Duration $result.Elapsed

    if ($result.TimedOut) {
        $quiet = Format-Duration ([TimeSpan]::FromSeconds($result.QuietSeconds))
        Write-Host "$Prefix TIMEOUT $($Step.Name) after $duration (limit $($Step.TimeoutMinutes) min, no new output for $quiet). Killed its process tree."
        Write-Host "      command: $($Step.Command)"
        Write-Excerpt (Get-LogLines $logPath $Step.ExcerptExclude | Select-Object -Last 20)
        Write-Host "      full log: $relativeLog"
        return $false
    }

    if ($result.ExitCode -ne 0) {
        Write-Host "$Prefix FAILED $($Step.Name) in $duration (exit code $($result.ExitCode))"
        Write-Excerpt (Get-FailureExcerpt $Step $logPath)
        Write-Summary $Step $logPath
        Write-Host "      full log: $relativeLog"
        return $false
    }

    Write-Host "$Prefix Finished $($Step.Name) in $duration"
    Write-Summary $Step $logPath
    $true
}

function Invoke-Steps {
    param(
        [Parameter(Mandatory)][string]$Title,
        [Parameter(Mandatory)][object[]]$Steps
    )
    New-Item -ItemType Directory -Force -Path $script:LogDirectory | Out-Null
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $total = $Steps.Count

    for ($i = 0; $i -lt $total; $i++) {
        $step = $Steps[$i]
        $prefix = if ($total -gt 1) { "[$($i + 1)/$total]" } else { '>' }
        if (-not (Invoke-Step $step $prefix)) {
            Write-Host "$Title FAILED at $($step.Name) after $(Format-Duration $clock.Elapsed)"
            return $false
        }
    }

    if ($total -gt 1) { Write-Host "$Title succeeded in $(Format-Duration $clock.Elapsed)" }
    $true
}

Export-ModuleMember -Function New-Step, Invoke-Steps

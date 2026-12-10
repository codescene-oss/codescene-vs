param(
    [Parameter(Mandatory, Position = 0)][string]$Task,
    [string]$Test = $env:TEST,
    [string]$BenchArgs = $env:BENCH_ARGS
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'step-runner.psm1') -Force

$RepositoryRoot = Split-Path -Parent $PSScriptRoot
Set-Location $RepositoryRoot

$Solution = 'Codescene.VSExtension.VS2022/Codescene.VSExtension.sln'
$CliSettings = 'Codescene.VSExtension.VS2022/Codescene.VSExtension.Core/Application/Cli/CliSettingsProvider.cs'
$CodeSceneCli = Join-Path $env:USERPROFILE 'AppData\Local\Programs\CodeScene\cs.exe'
$Pwsh = 'pwsh.exe -NoProfile -ExecutionPolicy Bypass -File'
$DotnetTest = "dotnet.exe test $Solution -c Release --no-build --logger trx --blame-hang-timeout 5m --blame-hang-dump-type none"
$TestSummary = '^\s*(Passed|Failed)!\s+-'
$TestFailureStart = '^\s*Failed\s+\S'
$TestNoise = '^\s+\S+ [\w.<>`]+\(.*\)|^\s*--- |^\s*Stack Trace:|^\s*$'
$BuildNoise = "SourceItems item:|csc\.exe\s+|BuildResponseFile = '"

function Test-Stale([string]$Target, [string[]]$Sources) {
    if (-not (Test-Path $Target)) { return $true }
    $targetTime = (Get-Item $Target).LastWriteTimeUtc
    foreach ($source in $Sources) {
        if ((Test-Path $source) -and (Get-Item $source).LastWriteTimeUtc -gt $targetTime) { return $true }
    }
    $false
}

function Get-ChangedCsFiles {
    $status = git status --short --porcelain | ForEach-Object { $_.Substring(3) -replace '^.* -> ', '' }
    $diff = git diff --name-only main...HEAD
    @(@($status) + @($diff) | Where-Object { $_ -and $_ -match '\.cs$' } | Select-Object -Unique)
}

function Get-AssetSteps {
    $steps = @()
    if (Test-Stale 'cs-cwf.zip' @('cwf.version')) {
        $steps += New-Step @{ Name = 'download-cwf'; Command = "$Pwsh .github/cwf.ps1 && copy /b cs-cwf.zip +,, > nul"; TimeoutMinutes = 5 }
    }
    if (Test-Stale 'cs-ide.zip' @($CliSettings)) {
        $steps += New-Step @{ Name = 'download-cs-ide'; Command = "$Pwsh .github/cli.ps1 && copy /b cs-ide.zip +,, > nul"; TimeoutMinutes = 5 }
    }
    if (Test-Stale 'cs-agent.zip' @($CliSettings)) {
        $steps += New-Step @{ Name = 'download-cs-agent'; Command = "$Pwsh .github/cs-agent.ps1 && copy /b cs-agent.zip +,, > nul"; TimeoutMinutes = 5 }
    }
    if ($steps -or (Test-Stale '.copy-assets' @('cs-cwf.zip', 'cs-ide.zip', 'cs-agent.zip'))) {
        $steps += New-Step @{ Name = 'copy-assets'; Command = "$Pwsh .github/copy-assets.ps1 && type nul > .copy-assets"; TimeoutMinutes = 2 }
    }
    $steps
}

function Get-QuitVsStep {
    New-Step @{ Name = 'quit-vs'; Command = "$Pwsh .github/quit-vs.ps1"; TimeoutMinutes = 1 }
}

function Get-RestoreStep {
    New-Step @{ Name = 'restore'; Command = "dotnet.exe restore $Solution"; TimeoutMinutes = 10; ExcerptFrom = ': error ' }
}

function Get-BuildSteps {
    @(Get-QuitVsStep) + @(Get-AssetSteps) + @(
        (New-Step @{ Name = 'clean-exp'; Command = "$Pwsh .github/clean-exp.ps1"; TimeoutMinutes = 2 }),
        (Get-RestoreStep),
        (New-Step @{
                Name           = 'build'
                Command        = "MSBuild.exe $Solution -p:Configuration=Release -v:minimal -nologo -nodeReuse:false"
                TimeoutMinutes = 20
                ExcerptFrom    = ': error '
                ExcerptExclude = $BuildNoise
            })
    )
}

function Get-TestStep([string]$Name, [string]$Filter, [int]$TimeoutMinutes = 20) {
    $command = $DotnetTest
    if ($Filter) { $command += " --filter `"$Filter`"" }
    New-Step @{ Name = $Name; Command = $command; TimeoutMinutes = $TimeoutMinutes; ExcerptFrom = $TestFailureStart; ExcerptExclude = $TestNoise; SummaryPattern = $TestSummary }
}

function Get-TestMineStep {
    $names = @(Get-ChangedCsFiles | Where-Object { $_ -match 'Tests\.cs$' } |
        ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_) })
    if (-not $names) {
        return New-Step @{ Name = 'test-mine'; Command = 'rem'; SkipReason = 'no changed *Tests.cs files' }
    }
    $filter = ($names | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'
    Get-TestStep 'test-mine' $filter 10
}

function Get-Test1Step {
    if (-not $Test) {
        Write-Host 'Set TEST to a test name, e.g. make test1 TEST=IdeServerClientTests'
        exit 1
    }
    Get-TestStep 'test1' "FullyQualifiedName~$Test" 10
}

function Get-InstallCliStep {
    New-Step @{ Name = 'install-cli'; Command = "$Pwsh .github/install-cli.ps1"; TimeoutMinutes = 5 }
}

function Get-DeltaSteps {
    $steps = @()
    if (-not (Test-Path $CodeSceneCli)) { $steps += Get-InstallCliStep }
    $steps + @(New-Step @{ Name = 'delta'; Command = "`"$CodeSceneCli`" delta main --error-on-warnings"; TimeoutMinutes = 5 })
}

function Get-MineCheckSteps {
    @(
        (New-Step @{ Name = 'class-size-mine'; Command = "$Pwsh .github/check-class-size-mine.ps1"; TimeoutMinutes = 1 }),
        (New-Step @{ Name = 'no-regions-mine'; Command = "$Pwsh .github/check-no-regions-mine.ps1"; TimeoutMinutes = 1 })
    )
}

function Get-BenchmarkSteps {
    $project = 'Codescene.VSExtension.VS2022/Codescene.VSExtension.Core.Benchmarks/Codescene.VSExtension.Core.Benchmarks.csproj'
    $assets = @(Get-AssetSteps | Where-Object { $_.Name -eq 'download-cs-ide' })
    @(Get-RestoreStep) + $assets + @(
        (New-Step @{ Name = 'benchmark-build'; Command = "dotnet.exe build $project -c Release"; TimeoutMinutes = 10; ExcerptFrom = ': error ' }),
        (New-Step @{ Name = 'benchmark'; Command = "dotnet.exe run --project $project -c Release -- $BenchArgs"; TimeoutMinutes = 60; SummaryPattern = '^\s*\|' })
    )
}

function Get-TaskSteps([string]$Name) {
    switch ($Name) {
        'build' { return Get-BuildSteps }
        'test' { return @(Get-BuildSteps) + @(Get-TestStep 'test' $null) }
        'test1' { return @(Get-BuildSteps) + @(Get-Test1Step) }
        'test-mine' { return @(Get-BuildSteps) + @(Get-TestMineStep) }
        'coverage-mine' {
            return @(Get-BuildSteps) + @(New-Step @{ Name = 'coverage-mine'; Command = "$Pwsh .github/coverage-mine.ps1"; TimeoutMinutes = 30; SummaryPattern = '^\d+%$' })
        }
        'iter' { return @(Get-BuildSteps) + @(Get-MineCheckSteps) + @(Get-DeltaSteps) + @(Get-TestMineStep) }
        'format' { return @(New-Step @{ Name = 'format'; Command = "$Pwsh .github/format-mine.ps1"; TimeoutMinutes = 10 }) }
        'format-all' { return @(New-Step @{ Name = 'format-all'; Command = "dotnet.exe format $Solution"; TimeoutMinutes = 15 }) }
        'format-check' { return @(New-Step @{ Name = 'format-check'; Command = "dotnet.exe format $Solution --verify-no-changes"; TimeoutMinutes = 15 }) }
        'class-size-mine' { return @(Get-MineCheckSteps)[0] }
        'no-regions-mine' { return @(Get-MineCheckSteps)[1] }
        'delta' { return Get-DeltaSteps }
        'install-cli' { return Get-InstallCliStep }
        'restore' { return Get-RestoreStep }
        'copy-assets' { return Get-AssetSteps }
        'quit-vs' { return Get-QuitVsStep }
        'clean' { return New-Step @{ Name = 'clean-exp'; Command = "$Pwsh .github/clean-exp.ps1"; TimeoutMinutes = 2 } }
        'updatecwf' { return New-Step @{ Name = 'updatecwf'; Command = "$Pwsh .github/cwf.ps1 -Local"; TimeoutMinutes = 20 } }
        'benchmark' { return Get-BenchmarkSteps }
        default { throw "Unknown task '$Name'" }
    }
}

$steps = @(Get-TaskSteps $Task)
if (-not $steps) {
    Write-Host "$Task is up to date"
    exit 0
}

if (Invoke-Steps -Title $Task -Steps $steps) { exit 0 }
exit 1

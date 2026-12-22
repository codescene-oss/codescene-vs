function Select-MissingAsset {
    param(
        [AllowNull()][AllowEmptyCollection()]
        [string[]]$ExistingNames,
        [AllowNull()][AllowEmptyCollection()]
        [string[]]$Paths
    )

    $attached = @($ExistingNames | Where-Object { $null -ne $_ })
    foreach ($path in @($Paths | Where-Object { $null -ne $_ })) {
        if ($attached -cnotcontains [IO.Path]::GetFileName($path)) { $path }
    }
}

$script:ReleaseAssetPattern = 'Codescene.VSExtension.VS2022-*.vsix'

function Get-VersionedVsixName {
    param(
        [Parameter(Mandatory)]
        [string]$Version
    )

    return "Codescene.VSExtension.VS2022-$Version.vsix"
}

function Copy-VsixAsVersioned {
    param(
        [Parameter(Mandatory)]
        [string]$Path,
        [Parameter(Mandatory)]
        [string]$Version,
        [Parameter(Mandatory)]
        [string]$Directory
    )

    New-Item -ItemType Directory -Path $Directory -Force | Out-Null
    $destination = Join-Path $Directory (Get-VersionedVsixName -Version $Version)
    Copy-Item -LiteralPath $Path -Destination $destination -Force
    return $destination
}

function Get-AssetDownloadArguments {
    param(
        [Parameter(Mandatory)]
        [string]$Tag,
        [Parameter(Mandatory)]
        [string]$Directory
    )

    return @('release', 'download', $Tag, '--pattern', $script:ReleaseAssetPattern, '--dir', $Directory, '--clobber')
}

function Get-ReleaseAssetName {
    param(
        [Parameter(Mandatory)]
        [string]$Tag
    )

    $result = Invoke-NativeChecked -FilePath 'gh' -ArgumentList @('release', 'view', $Tag, '--json', 'assets')
    $assets = @(Get-OptionalProperty ($result.Output | ConvertFrom-Json) 'assets')
    return @($assets | Where-Object { $null -ne $_ } | ForEach-Object { $_.name })
}

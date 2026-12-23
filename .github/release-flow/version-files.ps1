function Get-ReleasePaths {
    param(
        [Parameter(Mandatory)]
        [string]$RepositoryPath
    )

    $solution = Join-Path $RepositoryPath 'Codescene.VSExtension.sln'
    $directory = Join-Path $RepositoryPath 'Codescene.VSExtension'
    if (-not (Test-Path -LiteralPath $solution -PathType Leaf)) {
        $legacyRoot = Join-Path $RepositoryPath 'Codescene.VSExtension.VS2022'
        $solution = Join-Path $legacyRoot 'Codescene.VSExtension.sln'
        $directory = Join-Path $legacyRoot 'Codescene.VSExtension.VS2022'
        if (-not (Test-Path -LiteralPath $solution -PathType Leaf)) {
            throw "Cannot find Codescene.VSExtension.sln in either release layout under $RepositoryPath."
        }
    }

    return [pscustomobject]@{
        Solution         = $solution
        ProjectDirectory = $directory
        Manifest         = Join-Path $directory 'source.extension.vsixmanifest'
        Source           = Join-Path $directory 'source.extension.cs'
        PublishManifest  = Join-Path $directory 'publishManifest.json'
    }
}

function Get-IdentityVersion([xml]$Document, [string]$Origin) {
    $node = $Document.SelectSingleNode("//*[local-name()='Identity']/@Version")
    if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.Value)) {
        throw "No Identity version found in $Origin."
    }
    return $node.Value
}

function Get-ReleaseVersion {
    param(
        [Parameter(Mandatory)]
        [string]$RepositoryPath
    )

    $manifest = (Get-ReleasePaths -RepositoryPath $RepositoryPath).Manifest
    $document = New-Object System.Xml.XmlDocument
    $document.Load($manifest)
    return Get-IdentityVersion $document $manifest
}

function Edit-VersionText {
    param(
        [string]$Path,
        [string]$Pattern,
        [string]$Version
    )

    $encoding = New-Object System.Text.UTF8Encoding($false)
    $text = $encoding.GetString([IO.File]::ReadAllBytes($Path))
    $regex = New-Object System.Text.RegularExpressions.Regex($Pattern, [System.Text.RegularExpressions.RegexOptions]::CultureInvariant)
    $count = $regex.Matches($text).Count
    if ($count -ne 1) {
        throw "Version file ${Path}: expected exactly one version, found $count."
    }
    $updated = $regex.Replace($text, [System.Text.RegularExpressions.MatchEvaluator] { param($match) $match.Groups[1].Value + $Version + $match.Groups[2].Value })
    [IO.File]::WriteAllBytes($Path, $encoding.GetBytes($updated))
}

function Set-ReleaseVersion {
    param(
        [Parameter(Mandatory)]
        [string]$RepositoryPath,
        [Parameter(Mandatory)]
        [string]$Version
    )

    Get-VersionComponents $Version | Out-Null
    $paths = Get-ReleasePaths -RepositoryPath $RepositoryPath
    Edit-VersionText -Path $paths.Manifest -Pattern '(<Identity\b[^>]*?\sVersion=")[^"]*(")' -Version $Version
    Edit-VersionText -Path $paths.Source -Pattern '(public const string Version = ")[^"]*(";)' -Version $Version
}

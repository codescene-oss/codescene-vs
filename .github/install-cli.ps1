$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

Set-ExecutionPolicy RemoteSigned -Scope CurrentUser -Force
$installer = Join-Path ([IO.Path]::GetTempPath()) 'install-cs-tool.ps1'
Invoke-WebRequest -Uri 'https://downloads.codescene.io/enterprise/cli/install-cs-tool.ps1' -OutFile $installer
try {
    & $installer
} finally {
    Remove-Item $installer -ErrorAction SilentlyContinue
}

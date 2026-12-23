$vsixDir = "Codescene.VSExtension"
$webDir = "$vsixDir/ToolWindows/WebComponent"

New-Item -ItemType Directory -Force -Path $webDir | Out-Null

Copy-Item cs-cwf/index.css $webDir -Force
Copy-Item cs-cwf/index.js  $webDir -Force

Copy-Item "./cs-ide/cs-ide.exe" $vsixDir -Force

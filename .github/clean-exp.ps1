Get-ChildItem "$env:LOCALAPPDATA\Microsoft\VisualStudio" -Filter '*Exp' -Directory -ErrorAction SilentlyContinue |
    ForEach-Object { Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }
exit 0

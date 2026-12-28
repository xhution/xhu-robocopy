# Bygger dist\XHU-Robocopy.exe med kompilatorn som följer med Windows. Inget behöver installeras.
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path dist -Force | Out-Null
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /out:dist\XHU-Robocopy.exe `
    /win32icon:assets\xhu.ico /win32manifest:src\app.manifest `
    /resource:assets\xhu.ico,xhu.ico /resource:assets\logo.png,logo.png `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
if ($LASTEXITCODE -ne 0) { throw 'Bygget misslyckades.' }
Get-Item dist\XHU-Robocopy.exe

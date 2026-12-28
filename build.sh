#!/bin/sh
# Bygger dist/XHU-Robocopy.exe på Linux. Kräver mono-mcs och binutils-mingw-w64-x86-64.
set -e
cd "$(dirname "$0")"
mkdir -p dist
x86_64-w64-mingw32-windres --preprocessor=cat -O res src/app.rc dist/app.res
# Byggs mot .NET Framework 4.7:s API (mono-devel), så att bara metoder som finns i Windows används.
API=/usr/lib/mono/4.7-api
mcs -nostdlib -lib:$API -r:$API/mscorlib.dll -target:winexe -platform:anycpu -optimize+ -langversion:5 -codepage:utf8 -out:dist/XHU-Robocopy.exe \
  -win32res:dist/app.res -resource:assets/xhu.ico,xhu.ico -resource:assets/logo.png,logo.png \
  -r:System.dll,System.Drawing.dll,System.Windows.Forms.dll src/*.cs
rm dist/app.res
ls -l dist/XHU-Robocopy.exe

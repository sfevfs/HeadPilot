param([string]$Compiler, [switch]$NativeOnly, [switch]$ManagedOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$framework='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
if (!$ManagedOnly) {
    if (!$Compiler) {$Compiler=(Resolve-Path (Join-Path $root '..\..\work\pm-build\llvm-mingw-20261117-ucrt-x86_64\bin\clang++.exe')).Path}
    & $Compiler -std=c++20 -O2 -Wall -Wextra -Werror -static -shared -s -I $PSScriptRoot (Join-Path $PSScriptRoot 'bridge.cpp') (Join-Path $PSScriptRoot 'podmotion\tracker.cpp') -o (Join-Path $root 'HeadPilot.Sensor.dll') -lbthprops -lws2_32 -ladvapi32
    if ($LASTEXITCODE -ne 0) {throw 'Native compilation failed.'}
    & $Compiler -std=c++20 -O2 -Wall -Wextra -Werror -static -s (Join-Path $PSScriptRoot 'vision.cpp') -o (Join-Path $root 'vision\HeadPilot.Vision.exe') -lole32 -lmfplat -lmfreadwrite -lmf -lmfuuid -luuid
    if ($LASTEXITCODE -ne 0) {throw 'Vision compilation failed.'}
}
if ($NativeOnly) {return}
$files=(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warnaserror "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$PSScriptRoot\headpilot.ico" "/out:$root\HeadPilot21.exe" "/resource:$PSScriptRoot\Shell.xaml,Shell.xaml" "/resource:$PSScriptRoot\headpilot.ico,headpilot.ico" "/lib:$framework\WPF" /reference:UIAutomationClient.dll,UIAutomationTypes.dll,PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Xml.dll,System.Core.dll,System.dll $files
if ($LASTEXITCODE -ne 0) {throw 'Desktop compilation failed.'}

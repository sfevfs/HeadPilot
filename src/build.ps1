param([string]$Compiler, [switch]$NativeOnly, [switch]$ManagedOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$framework='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
if (!$ManagedOnly) {
    if (!$Compiler) {throw 'Specify -Compiler with the full path to the LLVM-MinGW x64 clang++.exe.'}
    & $Compiler -std=c++20 -O2 -Wall -Wextra -Werror -static -shared -s -I $PSScriptRoot (Join-Path $PSScriptRoot 'bridge.cpp') (Join-Path $PSScriptRoot 'podmotion\tracker.cpp') -o (Join-Path $root 'HeadPilot.Sensor.dll') -lbthprops -lws2_32 -ladvapi32
    if ($LASTEXITCODE -ne 0) {throw 'Native compilation failed.'}
}
if ($NativeOnly) {return}
$files=(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warnaserror "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$PSScriptRoot\headpilot.ico" "/out:$root\HeadPilot.exe" "/resource:$PSScriptRoot\Shell.xaml,Shell.xaml" "/resource:$PSScriptRoot\headpilot.ico,headpilot.ico" "/lib:$framework\WPF" /reference:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Xml.dll,System.Core.dll,System.dll $files
if ($LASTEXITCODE -ne 0) {throw 'Desktop compilation failed.'}

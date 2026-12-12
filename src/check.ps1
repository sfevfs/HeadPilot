param([string]$Compiler)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if (!$Compiler) {throw 'Specify -Compiler with the full path to the LLVM-MinGW x64 clang++.exe.'}
$dest=Join-Path $env:TEMP ('HeadPilot-Tests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dest | Out-Null
$test=Join-Path $dest 'packet_check.exe'
& $Compiler -std=c++20 -O2 -Wall -Wextra -Werror -static (Join-Path $PSScriptRoot 'tests\packet_check.cpp') -o $test
if ($LASTEXITCODE -ne 0) {throw 'Packet test compilation failed.'}
& $test
if ($LASTEXITCODE -ne 0) {throw 'Packet test failed.'}
$replay=Join-Path $dest 'aim-replay.exe'
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:exe /codepage:65001 /optimize+ /platform:x64 /warnaserror "/out:$replay" /reference:System.Drawing.dll,System.Xml.dll,System.Core.dll,System.dll (Join-Path $PSScriptRoot 'Controller.cs') (Join-Path $PSScriptRoot 'tests\aim_replay.cs')
if ($LASTEXITCODE -ne 0) {throw 'Tilt replay compilation failed.'}
& $replay
if ($LASTEXITCODE -ne 0) {throw 'Tilt replay failed.'}
foreach($mode in 'self-test','render','ui-test'){
    $path=Join-Path $dest $mode
    $proc=Start-Process -FilePath (Join-Path $root 'HeadPilot.exe') -ArgumentList "--$mode",('"' + $path + '"') -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) {Get-Content -LiteralPath ($path+'.error.txt') -Encoding utf8;throw "$mode failed"}
    if ($mode -ne 'render') {Get-Content -LiteralPath $path -Encoding utf8}
}
"Results: $dest"

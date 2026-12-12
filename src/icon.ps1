$ErrorActionPreference='Stop'
$framework='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$exe=Join-Path $env:TEMP ('HeadPilot-Icon-'+[guid]::NewGuid().ToString('N')+'.exe')
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warnaserror "/out:$exe" "/lib:$framework\WPF" /reference:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Core.dll,System.dll (Join-Path $PSScriptRoot 'tests\Icon.cs')
if($LASTEXITCODE -ne 0){throw 'Icon build failed'}
$dest=Join-Path $PSScriptRoot 'headpilot.ico'
$p=Start-Process -FilePath $exe -ArgumentList ('"'+$dest+'"') -WindowStyle Hidden -PassThru -Wait
if($p.ExitCode -ne 0){throw 'Icon render failed'}

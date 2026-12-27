[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $compiler)){$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'}
Push-Location -LiteralPath $PSScriptRoot
try {
 & $compiler /nologo /optimize+ /codepage:65001 /platform:anycpu /target:winexe /win32manifest:Coffee108.manifest /win32icon:Coffee100.ico /out:SilverCoffee-1.0.8.exe /resource:Readings.bin,readings Coffee108.cs ScoreReader.cs ScoreMode.cs EndReader.cs Finish.cs InputTiming.cs RunLog.cs PageInput.cs Resume.cs Capture.cs DesktopFrames.cs
 if($LASTEXITCODE -ne 0){throw 'Build failed'}
 $result=Get-Item -LiteralPath 'SilverCoffee-1.0.8.exe'
 if($result.VersionInfo.FileVersion -ne '1.0.8.0'){throw 'Wrong version'}
 Get-FileHash -LiteralPath $result.FullName
} finally { Pop-Location }

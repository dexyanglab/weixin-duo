[CmdletBinding()]
param([string]$OutDir=(Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference='Stop'
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw 'Install .NET Framework 4.8 (x64) before building.'}
$wpf=Join-Path (Split-Path $csc) 'WPF'
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$exe=Join-Path $OutDir 'WeixinDuo.exe'
$icon=Join-Path $PSScriptRoot 'Nest.ico'
$src=Join-Path $PSScriptRoot 'Duo.cs'
& $csc /nologo /target:winexe /optimize+ /platform:x64 "/win32icon:$icon" "/lib:$wpf" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll "/out:$exe" $src
if($LASTEXITCODE){throw 'Build failed.'}
foreach($file in 'Nest.png','Nest.ico','Duo.cs'){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $OutDir -Force}
Write-Output $exe

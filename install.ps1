[CmdletBinding()]
param(
  [string]$InstallDir=(Join-Path $env:LOCALAPPDATA 'Programs\WeixinDuo'),
  [string]$WeixinExe,
  [switch]$NoShortcut
)
$ErrorActionPreference='Stop'
if(Get-Process -Name WeixinDuo -ErrorAction SilentlyContinue){throw '请先在托盘中退出双栖，微信可保持运行。'}
if($WeixinExe){
    $client=Get-Item -LiteralPath $WeixinExe
    if($client.PSIsContainer -or $client.Name -ne 'Weixin.exe'){throw '请选择微信 4 的 Weixin.exe。'}
}
$target=[IO.Path]::GetFullPath($InstallDir)
if((Test-Path -LiteralPath $target) -and (Get-ChildItem -LiteralPath $target -Force) -and !(Test-Path -LiteralPath (Join-Path $target 'WeixinDuo.exe'))){throw '目标目录非空，请指定空目录或现有双栖目录。'}
$build=Join-Path $PSScriptRoot 'build'
& (Join-Path $PSScriptRoot 'build.ps1') -OutDir $build
New-Item -ItemType Directory -Force -Path $target | Out-Null
foreach($item in 'WeixinDuo.exe','Nest.ico','Nest.png','Duo.cs'){Copy-Item -LiteralPath (Join-Path $build $item) -Destination $target -Force}
if($WeixinExe){[IO.File]::WriteAllText((Join-Path $target 'weixin-path.txt'),$client.FullName,[Text.Encoding]::UTF8)}
if(!$NoShortcut){
    $dest=Join-Path ([Environment]::GetFolderPath('Desktop')) '双栖 · 微信工作台.lnk'
    $shell=New-Object -ComObject WScript.Shell
    $shortcut=$shell.CreateShortcut($dest)
    if($shortcut.TargetPath -and $shortcut.TargetPath -ne (Join-Path $target 'WeixinDuo.exe')){
        Write-Warning '桌面同名快捷方式指向其他目录，已保留原快捷方式。'
    }else{
        $shortcut.TargetPath=Join-Path $target 'WeixinDuo.exe'
        $shortcut.WorkingDirectory=$target
        $shortcut.IconLocation=(Join-Path $target 'Nest.ico')+',0'
        $shortcut.Save()
    }
}
Write-Host "已安装到 $target"

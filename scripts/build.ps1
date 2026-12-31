<#
  BrzClevoFanControl 1.8.0 构建脚本（源码树版）
  1) 解码 assets\logo\app.ico.b64 -> src\app.ico + installer\app.ico
  2) 从本机已安装目录（默认 C:/MyEcFanCtrl）复制原厂第三方文件到 src\ec\
  3) dotnet build src\BrzClevoFanControl.csproj -c Release -o build\release

  用法（仓库根目录）:
    powershell -ExecutionPolicy Bypass -File scripts\build.ps1
    powershell -ExecutionPolicy Bypass -File scripts\build.ps1 -InstallDir "D:/MyEcFanCtrl" -Dotnet "dotnet"
  需要: .NET SDK（能编译 net462 / WinForms，含 Microsoft.NETFramework.ReferenceAssemblies）
#>
param(
  [string]$InstallDir = "C:/MyEcFanCtrl",
  [string]$Dotnet = "dotnet",
  [string]$OutDir = ""
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
if (-not $OutDir) { $OutDir = Join-Path $repo "build\release" }

Write-Host "[1/3] 解码 logo"
$b64Path = Join-Path $repo "assets\logo\app.ico.b64"
if (-not (Test-Path $b64Path)) { throw "缺少 $b64Path" }
$b64 = (Get-Content -Raw -Path $b64Path) -replace "\s", ""
$ico = [Convert]::FromBase64String($b64)
foreach ($t in @((Join-Path $repo "src\app.ico"), (Join-Path $repo "installer\app.ico"))) {
  [IO.File]::WriteAllBytes($t, $ico)
  Write-Host ("  -> {0} ({1} B)" -f $t, $ico.Length)
}

Write-Host "[2/3] 复制原厂第三方文件到 src\ec"
$ec = Join-Path $repo "src\ec"
New-Item -ItemType Directory -Force -Path $ec | Out-Null
$drv = Join-Path $InstallDir "驱动"
if (-not (Test-Path $drv)) { $drv = Join-Path $InstallDir "驱动程序_含说明" }
if (-not (Test-Path $drv)) { throw "找不到驱动目录：$InstallDir\驱动 或 $InstallDir\驱动程序_含说明（用 -InstallDir 指定已安装 1.7.x/1.8.0 的目录）" }

$srcMap = [ordered]@{
  "ClevoEcInfo.dll"   = (Join-Path $InstallDir "ClevoEcInfo.dll")
  "Ntport.dll"        = (Join-Path $drv "Ntport.dll")
  "ZNTPORT.SYS"       = (Join-Path $drv "ZNTPORT.SYS")
  "NTPORT2.REG"       = (Join-Path $drv "NTPORT2.REG")
  "NTPORTVB6.REG"     = (Join-Path $drv "NTPORTVB6.REG")
  "NTPortDrvSetup.exe"= (Join-Path $drv "NTPortDrvSetup.exe")
  "Install.cmd"       = (Join-Path $drv "Install.cmd")
}
$dont = Join-Path $drv "驱动说明.txt"
if (-not (Test-Path $dont)) { $dont = Join-Path $drv "说明.txt" }
$srcMap["驱动说明.txt"] = $dont

foreach ($k in $srcMap.Keys) {
  $from = $srcMap[$k]
  if (-not (Test-Path $from)) { throw "缺少第三方文件: $from" }
  Copy-Item -Force $from (Join-Path $ec $k)
  $h = (Get-FileHash -Algorithm SHA256 (Join-Path $ec $k)).Hash.ToLower()
  Write-Host ("  {0}  {1}" -f $h.Substring(0, 16), $k)
}

Write-Host "[3/3] dotnet build"
& $Dotnet build (Join-Path $repo "src\BrzClevoFanControl.csproj") -c Release -o $OutDir
if ($LASTEXITCODE -ne 0) { throw "dotnet build 失败，退出码 $LASTEXITCODE" }
Get-ChildItem $OutDir | Format-Table Name, Length -AutoSize
Write-Host "构建完成: $OutDir"

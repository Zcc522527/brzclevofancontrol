<#
  BrzClevoFanControl 1.8.2 构建脚本（源码树版）
  1) 解码 assets\logo\app.ico.b64 -> src\app.ico + installer\app.ico
  2) 校验 src\ec\ 下随仓库提供的 8 个原厂文件（若 -InstallDir 下存在源文件则先覆盖复制）
  3) dotnet build src\BrzClevoFanControl.csproj -c Release -o build\release

  用法（仓库根目录）:
    powershell -ExecutionPolicy Bypass -File scripts\build.ps1
    powershell -ExecutionPolicy Bypass -File scripts\build.ps1 -Dotnet "C:/path/to/dotnet.exe"
  说明: 原厂文件（驱动 7 件 + ClevoEcInfo.dll）已随仓库提供，无需再准备已安装目录；
        -InstallDir 仅用于从你本机已安装目录重新取用原厂文件（可选）。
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

Write-Host "[2/3] 校验 src\ec 原厂第三方文件"
$ec = Join-Path $repo "src\ec"
New-Item -ItemType Directory -Force -Path $ec | Out-Null
$expected = @{
  "ClevoEcInfo.dll"    = "f1fa68742b86022ce436d9998c3a7de34d64866eefc95e40c12f6439328ba656"
  "Ntport.dll"         = "cb40f61bf56715a5568708a60e5ca29c9a851e392f9db9f7c9f96e9347985f02"
  "ZNTPORT.SYS"        = "9a7c779fa9487bd89816f3600a1b1efaa8c3438d15b311084cf99f0fcc49503e"
  "NTPORT2.REG"        = "d7e81b142fbabf0001d10f8bdcac9d0af0f4c697f8ae74a2ace0e73e307c77a1"
  "NTPORTVB6.REG"      = "9fabfdbaff5739530f78a9cee760516b239f67e41fe4423979f8774312fee6a4"
  "NTPortDrvSetup.exe" = "ae7c5ef7347ed7e82dade673ad1126ba7f01753e751a85d0a2052c78b2186f71"
  "Install.cmd"        = "57be84064968ec17c31b63ad979d27991547ad4310c77ff142e1038073f791aa"
  "驱动说明.txt"        = "64320f20c361f45a1b5ec0e2f78ede94ae06f4f990442e70a9af880f8bd01f38"
}
function Find-Under([string]$base, [string]$rel) {
  if (-not $base) { return $null }
  try {
    $p = [IO.Path]::Combine($base, $rel)
    if (Test-Path -LiteralPath $p) { return $p }
  } catch { }
  return $null
}
$drv = Find-Under $InstallDir "驱动"
if (-not $drv) { $drv = Find-Under $InstallDir "驱动程序_含说明" }
$dont = $null
if ($drv) { $dont = Find-Under $drv "驱动说明.txt" }
if (-not $dont -and $drv) { $dont = Find-Under $drv "说明.txt" }
$srcMap = @{
  "ClevoEcInfo.dll"    = (Find-Under $InstallDir "ClevoEcInfo.dll")
  "Ntport.dll"         = (Find-Under $drv "Ntport.dll")
  "ZNTPORT.SYS"        = (Find-Under $drv "ZNTPORT.SYS")
  "NTPORT2.REG"        = (Find-Under $drv "NTPORT2.REG")
  "NTPORTVB6.REG"      = (Find-Under $drv "NTPORTVB6.REG")
  "NTPortDrvSetup.exe" = (Find-Under $drv "NTPortDrvSetup.exe")
  "Install.cmd"        = (Find-Under $drv "Install.cmd")
  "驱动说明.txt"        = $dont
}
foreach ($k in $expected.Keys) {
  $dst = Join-Path $ec $k
  $from = $srcMap[$k]
  if ($from) { Copy-Item -Force -LiteralPath $from -Destination $dst }
  if (-not (Test-Path -LiteralPath $dst)) { throw "缺少 src\ec\$k：仓库应自带该原厂文件；若被误删，用 -InstallDir 指向本机已安装目录补齐" }
  $h = (Get-FileHash -Algorithm SHA256 -LiteralPath $dst).Hash.ToLower()
  if ($h -ne $expected[$k]) { throw "src\ec\$k 哈希不符（实际 $h，应为 $($expected[$k])）" }
  Write-Host ("  {0}  {1}" -f $h.Substring(0, 16), $k)
}

Write-Host "[3/3] dotnet build"
& $Dotnet build (Join-Path $repo "src\BrzClevoFanControl.csproj") -c Release -o $OutDir
if ($LASTEXITCODE -ne 0) { throw "dotnet build 失败，退出码 $LASTEXITCODE" }
Get-ChildItem $OutDir | Format-Table Name, Length -AutoSize
Write-Host "构建完成: $OutDir"

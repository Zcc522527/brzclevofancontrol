<#
  BrzClevoFanControl 1.8.0 安装器构建脚本（源码树版）
  前置: 先跑 scripts\build.ps1 得到 build\release\BrzClevoFanControl.exe（1.8.0.0）
  流程: 清空并重建 installer\payload（13 件）-> dotnet build 安装器 -> dist\BrzClevoFanControl_Setup_1.8.0.exe
  注意: 交付版安装器 manifest 为 requireAdministrator；-NoElevTest 只用于自动化测试（asInvoker，产物名带 _noelev），
        切勿把测试版复制到发行目录/桌面。

  用法:
    powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
    powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1 -NoElevTest
#>
param(
  [string]$InstallDir = "C:/MyEcFanCtrl",
  [string]$Dotnet = "dotnet",
  [string]$MainOut = "",
  [string]$OutDir = "",
  [switch]$NoElevTest
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
if (-not $MainOut) { $MainOut = Join-Path $repo "build\release" }
if (-not $OutDir) {
  if ($NoElevTest) { $OutDir = Join-Path $repo "build\setup_test" } else { $OutDir = Join-Path $repo "build\setup" }
}

$mainExe = Join-Path $MainOut "BrzClevoFanControl.exe"
$mainCfg = Join-Path $MainOut "BrzClevoFanControl.exe.config"
if (-not (Test-Path $mainExe)) { throw "缺少 $mainExe，请先运行 scripts\build.ps1" }
if (-not (Test-Path $mainCfg)) { throw "缺少 $mainCfg" }

$ec = Join-Path $repo "src\ec"
$payload = Join-Path $repo "installer\payload"
$drvOut = Join-Path $payload "drv"
Write-Host "[1/4] 重建 payload"
if (Test-Path $payload) { Remove-Item -Recurse -Force $payload }
New-Item -ItemType Directory -Force -Path $drvOut | Out-Null

Copy-Item -Force $mainExe (Join-Path $payload "BrzClevoFanControl.exe")
Copy-Item -Force $mainCfg (Join-Path $payload "BrzClevoFanControl.exe.config")

$watchdog = Join-Path $InstallDir "EcWatchDog.exe"
$curves = Join-Path $InstallDir "EcCurves.ini"
if (-not (Test-Path $watchdog)) { throw "缺少原版看门狗: $watchdog（用 -InstallDir 指向已安装目录）" }
if (-not (Test-Path $curves)) { throw "缺少默认曲线: $curves" }
Copy-Item -Force $watchdog (Join-Path $payload "EcWatchDog.exe")
Copy-Item -Force $curves (Join-Path $payload "EcCurves.ini")

Copy-Item -Force (Join-Path $repo "installer\templates\AppSettings.ini") (Join-Path $payload "AppSettings.ini")
Copy-Item -Force (Join-Path $repo "installer\templates\说明.txt") (Join-Path $payload "说明.txt")

foreach ($f in @("NTPortDrvSetup.exe","ZNTPORT.SYS","Ntport.dll","NTPORT2.REG","NTPORTVB6.REG","Install.cmd","驱动说明.txt")) {
  $from = Join-Path $ec $f
  if (-not (Test-Path $from)) { throw "缺少 $from（先跑 scripts\build.ps1 复制原厂文件）" }
  Copy-Item -Force $from (Join-Path $drvOut $f)
}

$count = (Get-ChildItem -Recurse -File $payload | Where-Object { $_.FullName -ne (Join-Path $payload "README.md") }).Count
if ($count -ne 13) { throw "payload 文件数应为 13，实际 $count" }
$bad = Get-ChildItem -Recurse -File $payload | Where-Object { $_.Name -match '\.(pdb|log|tmp)$' -or $_.Name -eq 'debugLog.ini' }
if ($bad) { throw ("payload 含不允许的文件: " + ($bad.Name -join ", ")) }
Write-Host "  payload 13 件 OK"

Write-Host "[2/4] 生成图标"
$b64Path = Join-Path $repo "assets\logo\app.ico.b64"
$ico = [Convert]::FromBase64String(((Get-Content -Raw -Path $b64Path) -replace "\s", ""))
[IO.File]::WriteAllBytes((Join-Path $repo "installer\app.ico"), $ico)

Write-Host "[3/4] dotnet build 安装器"
$proj = Join-Path $repo "installer\BrzClevoFanControl_Setup.csproj"
if ($NoElevTest) {
  & $Dotnet build $proj -c Release -o $OutDir -p:ApplicationManifest=app.noelev.manifest
} else {
  & $Dotnet build $proj -c Release -o $OutDir
}
if ($LASTEXITCODE -ne 0) { throw "dotnet build 失败，退出码 $LASTEXITCODE" }

Write-Host "[4/4] 输出"
$built = Join-Path $OutDir "BrzClevoFanControl_Setup.exe"
if ($NoElevTest) {
  $final = Join-Path $repo "testbuild\BrzClevoFanControl_Setup_noelev.exe"
} else {
  $dist = Join-Path $repo "dist"
  New-Item -ItemType Directory -Force -Path $dist | Out-Null
  $final = Join-Path $dist "BrzClevoFanControl_Setup_1.8.0.exe"
  Copy-Item -Force $built $final
}
Write-Host ("完成: {0}  ({1:N0} B)  SHA256 {2}" -f $final, (Get-Item $built).Length, (Get-FileHash -Algorithm SHA256 $built).Hash.ToLower())

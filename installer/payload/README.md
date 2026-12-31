# installer/payload —— 安装器打包内容（构建时生成，不入库）

`BrzClevoFanControl_Setup.csproj` 把这里列出的 13 个文件作为 `EmbeddedResource`
（`LogicalName="payload.<文件名>"` / 驱动包为 `payload.drv.<文件名>`）编进安装器 exe。
`scripts/build-installer.ps1` 会在构建安装器前**清空并重建**本目录，避免把旧版本或日志打进去。

## 13 件清单与来源

| 目标路径 | 来源 | 字节数 | SHA256（1.8.0 交付） |
|---|---|---:|---|
| `payload\BrzClevoFanControl.exe` | `build\release\BrzClevoFanControl.exe`（本仓库源码构建产物，版本 1.8.0.0） | 710,144 | `f320583f7a4b32c77cb5f1aa3abecd1ca149beee1bf109d1698f1543bf71fd60` |
| `payload\BrzClevoFanControl.exe.config` | `build\release\BrzClevoFanControl.exe.config`（来自 `src\App.config`） | 363 | `0a71b97de1bd1f7451b2c7d5cd46ead9db20fc775592714c5af84cfca9383526` |
| `payload\EcWatchDog.exe` | 原版看门狗（第三方，不入库；取自安装目录或原始备份） | 125,440 | `c7be9762f46c5b938e09b53c6b8f7583d5b209850edc14f90deab38df5a63edc` |
| `payload\EcCurves.ini` | 默认曲线（第三方，不入库；取自安装目录或原始备份） | 228 | `54cf0bfc82a0c2096b08b98c99d907133e75c36021fd443ede9cc116aeec01c5` |
| `payload\AppSettings.ini` | 本仓库 `installer\templates\AppSettings.ini`（全新安装用的干净默认：`startPreset=1` 均衡、`cbShowRPM=True`、`LogoutMode=auto`、`RefreshMs=500`、`OnlyWhenVisible=True`；不含窗口位置） | 220 | `de18f52989c03937b02db3ec7f8d69b806d5ce53a5dfa20c0e3c94a4639b452e` |
| `payload\说明.txt` | 本仓库 `installer\templates\说明.txt`（1.8.0 中文使用说明） | 1,890 | `5456412fdb2fda084c7b7c1a723e0de4b64737771d62d81a81def2845ce3efc3` |
| `payload\drv\NTPortDrvSetup.exe` | `src\ec\NTPortDrvSetup.exe`（原厂） | 163,096 | `ae7c5ef7347ed7e82dade673ad1126ba7f01753e751a85d0a2052c78b2186f71` |
| `payload\drv\ZNTPORT.SYS` | `src\ec\ZNTPORT.SYS` | 12,344 | `9a7c779fa9487bd89816f3600a1b1efaa8c3438d15b311084cf99f0fcc49503e` |
| `payload\drv\Ntport.dll` | `src\ec\Ntport.dll` | 116,152 | `cb40f61bf56715a5568708a60e5ca29c9a851e392f9db9f7c9f96e9347985f02` |
| `payload\drv\NTPORT2.REG` | `src\ec\NTPORT2.REG` | 255 | `d7e81b142fbabf0001d10f8bdcac9d0af0f4c697f8ae74a2ace0e73e307c77a1` |
| `payload\drv\NTPORTVB6.REG` | `src\ec\NTPORTVB6.REG` | 367 | `9fabfdbaff5739530f78a9cee760516b239f67e41fe4423979f8774312fee6a4` |
| `payload\drv\Install.cmd` | `src\ec\Install.cmd` | 1,146 | `57be84064968ec17c31b63ad979d27991547ad4310c77ff142e1038073f791aa` |
| `payload\drv\驱动说明.txt` | `src\ec\驱动说明.txt` | 275 | `64320f20c361f45a1b5ec0e2f78ede94ae06f4f990442e70a9af880f8bd01f38` |

合计 13 件 ≈ 1,789 KB；安装器 exe ≈ 1,424 KB（另含 `app.ico` 129,994 B 与托管代码）。
安装器自身图标 `installer\app.ico` 不入库，由 `scripts/build.ps1` 从 `assets\logo\app.ico.b64` 解码得到。

## 禁区

`.gitignore` 已忽略本目录全部内容（仅保留本 README）。**不要**把 `debugLog.ini`、`*.pdb`、
`*.log`、旧版本 exe 放进 payload；`scripts/build-installer.ps1` 会检查文件数必须为 13。

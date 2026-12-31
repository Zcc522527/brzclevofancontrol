# installer/payload —— 安装器打包内容（13 件，随仓库提供；构建时重建）

`BrzClevoFanControl_Setup.csproj` 把这里列出的 13 个文件作为 `EmbeddedResource`
（`LogicalName="payload.<文件名>"` / 驱动包为 `payload.drv.<文件名>`）编进安装器 exe。
`scripts/build-installer.ps1` 会在构建安装器前**清空并重建**本目录（`README.md` 与仓库自带的
`EcWatchDog.exe` / `EcCurves.ini` 会先暂存、重建后还原），避免把旧版本或日志打进去。

## 13 件清单与来源（1.8.2 交付）

| 目标路径 | 来源 | 字节数 | SHA256（1.8.2 交付） |
|---|---|---:|---|
| `payload\BrzClevoFanControl.exe` | `build\release\BrzClevoFanControl.exe`（本仓库源码构建产物，版本 1.8.2.0） | 714,240 | `8b4c2a37f57366925de70e2c6389becb740a55897ee2462e09f31a37abafe2fb` |
| `payload\BrzClevoFanControl.exe.config` | `build\release\BrzClevoFanControl.exe.config`（来自 `src\App.config`） | 363 | `0a71b97de1bd1f7451b2c7d5cd46ead9db20fc775592714c5af84cfca9383526` |
| `payload\EcWatchDog.exe` | 原版看门狗（第三方，随仓库提供；`-InstallDir` 下存在时优先取安装目录） | 125,440 | `c7be9762f46c5b938e09b53c6b8f7583d5b209850edc14f90deab38df5a63edc` |
| `payload\EcCurves.ini` | 默认曲线（第三方，随仓库提供） | 228 | `54cf0bfc82a0c2096b08b98c99d907133e75c36021fd443ede9cc116aeec01c5` |
| `payload\AppSettings.ini` | 本仓库 `installer\templates\AppSettings.ini`（全新安装用干净默认：`startPreset=1` 均衡、`cbShowRPM=True`、`LogoutMode=auto`、`RefreshMs=500`、`OnlyWhenVisible=True`；不含窗口位置） | 220 | `de18f52989c03937b02db3ec7f8d69b806d5ce53a5dfa20c0e3c94a4639b452e` |
| `payload\说明.txt` | 本仓库 `installer\templates\说明.txt`（1.8.2 中文使用说明） | 1,893 | `4efc3468fea33a0f6b41ca0d2e6964cb5448d215f567a9665842d64f2a1d912e` |
| `payload\drv\NTPortDrvSetup.exe` | `src\ec\NTPortDrvSetup.exe`（原厂） | 163,096 | `ae7c5ef7347ed7e82dade673ad1126ba7f01753e751a85d0a2052c78b2186f71` |
| `payload\drv\ZNTPORT.SYS` | `src\ec\ZNTPORT.SYS`（原厂） | 12,344 | `9a7c779fa9487bd89816f3600a1b1efaa8c3438d15b311084cf99f0fcc49503e` |
| `payload\drv\Ntport.dll` | `src\ec\Ntport.dll`（原厂） | 116,152 | `cb40f61bf56715a5568708a60e5ca29c9a851e392f9db9f7c9f96e9347985f02` |
| `payload\drv\NTPORT2.REG` | `src\ec\NTPORT2.REG`（原厂） | 255 | `d7e81b142fbabf0001d10f8bdcac9d0af0f4c697f8ae74a2ace0e73e307c77a1` |
| `payload\drv\NTPORTVB6.REG` | `src\ec\NTPORTVB6.REG`（原厂） | 367 | `9fabfdbaff5739530f78a9cee760516b239f67e41fe4423979f8774312fee6a4` |
| `payload\drv\Install.cmd` | `src\ec\Install.cmd`（原厂） | 1,146 | `57be84064968ec17c31b63ad979d27991547ad4310c77ff142e1038073f791aa` |
| `payload\drv\驱动说明.txt` | `src\ec\驱动说明.txt`（原厂） | 275 | `64320f20c361f45a1b5ec0e2f78ede94ae06f4f990442e70a9af880f8bd01f38` |

合计 13 件 ≈ 1.76 MB；安装器 exe 1,428,480 B（另含 `app.ico` 129,994 B 与托管代码）。
安装器自身图标 `installer\app.ico` 不入库，由 `scripts/build.ps1` 从 `assets\logo\app.ico.b64` 解码得到。

## 版权与禁区

- 原厂驱动 7 件、`EcWatchDog.exe`、`EcCurves.ini` 均为**原厂字节未修改**，版权归原厂/原作者，随仓库"原样提供"，详见 [THIRD-PARTY.md](../../THIRD-PARTY.md)。
- **不要**把 `debugLog.ini`、`*.pdb`、`*.log`、旧版本 exe 放进 payload；`scripts/build-installer.ps1` 会检查文件数必须为 13。

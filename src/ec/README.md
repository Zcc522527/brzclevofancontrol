# src/ec —— 原厂 EC 驱动文件（8 件，随仓库原样提供）

`src/BrzClevoFanControl.csproj` 把这 8 个文件作为 `EmbeddedResource`（`LogicalName="ec.<文件名>"`）
编进 `BrzClevoFanControl.exe`（单 exe 内嵌驱动）：启动时释放到程序目录并 `SetDllDirectory` 加载，
`zntport` 驱动服务缺失时用其中的原厂安装器一键引导安装。

这 8 个文件来自蓝天代工（Clevo）原厂风扇控制程序包（NTPort 驱动安装包与 ClevoEcInfo EC 访问库），
是**原厂字节、未做任何修改**；**版权归原厂/原作者所有**，本项目仅"原样随包分发"，来源与版权说明见
仓库根目录 [THIRD-PARTY.md](../../THIRD-PARTY.md)。`scripts/build.ps1` 构建前会按下面的 SHA256 逐一校验。

## 文件清单（8 件）

| 文件名 | 字节数 | SHA256 |
|---|---:|---|
| `ClevoEcInfo.dll` | 68,568 | `f1fa68742b86022ce436d9998c3a7de34d64866eefc95e40c12f6439328ba656` |
| `Ntport.dll` | 116,152 | `cb40f61bf56715a5568708a60e5ca29c9a851e392f9db9f7c9f96e9347985f02` |
| `ZNTPORT.SYS` | 12,344 | `9a7c779fa9487bd89816f3600a1b1efaa8c3438d15b311084cf99f0fcc49503e` |
| `NTPORT2.REG` | 255 | `d7e81b142fbabf0001d10f8bdcac9d0af0f4c697f8ae74a2ace0e73e307c77a1` |
| `NTPORTVB6.REG` | 367 | `9fabfdbaff5739530f78a9cee760516b239f67e41fe4423979f8774312fee6a4` |
| `NTPortDrvSetup.exe` | 163,096 | `ae7c5ef7347ed7e82dade673ad1126ba7f01753e751a85d0a2052c78b2186f71` |
| `Install.cmd` | 1,146 | `57be84064968ec17c31b63ad979d27991547ad4310c77ff142e1038073f791aa` |
| `驱动说明.txt`（原厂名 `说明.txt`） | 275 | `64320f20c361f45a1b5ec0e2f78ede94ae06f4f990442e70a9af880f8bd01f38` |

另有 2 个安装器 payload 用的原版文件（`EcWatchDog.exe`、`EcCurves.ini`）见 [installer/payload/](../../installer/payload/)。

## 说明

- 程序运行时只把这些文件当"驱动包"读出/加载：启动释放 `ClevoEcInfo.dll` + `Ntport.dll`，
  其余 6 件在「安装内置驱动」时释放原厂安装器到 `%TEMP%\BrzClevoFanControl_Driver` 并提权运行（运行前复核哈希）。
- 如本机已有安装目录（`C:\MyEcFanCtrl`），`scripts/build.ps1 -InstallDir <目录>` 会优先从该目录重新取用
  这些原厂文件覆盖 `src\ec\` 并做哈希校验；不传 `-InstallDir` 也可直接用仓库自带的这些文件构建。

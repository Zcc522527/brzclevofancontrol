# src/ec —— 原厂 EC 驱动文件（不随仓库分发）

本目录在仓库里**只有这份说明**。`src/BrzClevoFanControl.csproj` 把下面 8 个文件作为
`EmbeddedResource`（`LogicalName="ec.<文件名>"`）编进 `BrzClevoFanControl.exe`，构建前必须先放到
`src/ec/`，否则 `dotnet build` 会报找不到资源文件。

## 为什么不在仓库里

这 8 个文件来自蓝天代工（Clevo）原厂风扇控制程序包（FreeDOS/Win 工具链：NTPort 驱动安装包与
ClevoEcInfo EC 访问库），**版权归原厂/原作者所有**，本项目只做“随安装包原样分发”，因此不把
二进制放进公开仓库，只用下表 SHA256 锁定版本（构建脚本 `scripts/build.ps1` 会从本机已安装目录
复制它们到 `src/ec/`）。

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
| `驱动说明.txt`（原厂名 `说明.txt`，重命名避免与根目录中文说明重名） | 275 | `64320f20c361f45a1b5ec0e2f78ede94ae06f4f990442e70a9af880f8bd01f38` |

另有两个安装器 payload 用的第三方文件（同样不入库，见 `installer/payload/README.md`）：

| 文件名 | 字节数 | SHA256 |
|---|---:|---|
| `EcWatchDog.exe`（原版看门狗） | 125,440 | `c7be9762f46c5b938e09b53c6b8f7583d5b209850edc14f90deab38df5a63edc` |
| `EcCurves.ini`（默认曲线） | 228 | `54cf0bfc82a0c2096b08b98c99d907133e75c36021fd443ede9cc116aeec01c5` |

## 获取方式（二选一）

1. **本机已安装 1.7.x / 1.8.0**（推荐）：直接跑 `scripts/build.ps1 -InstallDir <安装目录>`，
   脚本会从 `ClevoEcInfo.dll`（安装目录）、`驱动\` 或 `驱动程序_含说明\`（驱动 7 件）复制到 `src/ec/`。
2. 手动放置：把上表 8 个文件按原文件名拷进 `src/ec/`，然后用
   `Get-FileHash -Algorithm SHA256` 与上表核对。

## 说明

- 这 8 个文件是**原厂字节**，本项目未做任何修改；程序运行时只会把它们当“驱动包”读出/加载
  （启动释放 `ClevoEcInfo.dll` + `Ntport.dll`，其余 6 件用于“安装内置驱动”时释放原厂安装器）。
- `ec/` 已加入 `.gitignore`（除本 README 外），请勿把二进制提交进仓库。

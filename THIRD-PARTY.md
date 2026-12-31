# 第三方文件与版权说明（THIRD-PARTY）

本项目自有源码（`src/` 中除 `src/ec/` 外的文件、`installer/` 中除 `payload/` 外的文件、`scripts/`、`assets/logo/`）
为自由软件，原作者 **Brz**，本机适配版。
下列文件**不是**本项目自有源码，版权归各自权利人，以“原样随包分发”的方式使用；为方便直接克隆构建，
它们现已**原样随本仓库提供**（位于 `src/ec/` 与 `installer/payload/`），全部为原厂字节、未做任何修改：

## 1. 原厂 EC 驱动包（Clevo / 蓝天 风扇控制工具链，NTPort 驱动）——`src/ec/` 与 `installer/payload/drv/`

来源：原厂风扇控制程序自带的驱动目录（`驱动程序_含说明\`）。

| 文件 | 字节数 | SHA256 | 用途 |
|---|---:|---|---|
| `NTPortDrvSetup.exe` | 163,096 | `ae7c5ef7347ed7e82dade673ad1126ba7f01753e751a85d0a2052c78b2186f71` | 原厂驱动安装器（WinRing/NTPort 驱动服务） |
| `ZNTPORT.SYS` | 12,344 | `9a7c779fa9487bd89816f3600a1b1efaa8c3438d15b311084cf99f0fcc49503e` | 驱动服务本体 |
| `Ntport.dll` | 116,152 | `cb40f61bf56715a5568708a60e5ca29c9a851e392f9db9f7c9f96e9347985f02` | 驱动用户态接口 |
| `NTPORT2.REG` | 255 | `d7e81b142fbabf0001d10f8bdcac9d0af0f4c697f8ae74a2ace0e73e307c77a1` | 注册表脚本 |
| `NTPORTVB6.REG` | 367 | `9fabfdbaff5739530f78a9cee760516b239f67e41fe4423979f8774312fee6a4` | 注册表脚本 |
| `Install.cmd` | 1,146 | `57be84064968ec17c31b63ad979d27991547ad4310c77ff142e1038073f791aa` | 原厂安装脚本（远程机用） |
| `驱动说明.txt` | 275 | `64320f20c361f45a1b5ec0e2f78ede94ae06f4f990442e70a9af880f8bd01f38` | 原厂说明 |
| `NTPortJava.dll` | 53,248 | `9153cb68b7da2660f0e23b5788ab3a40289620ff5fc384c6694d92de54d55e4f` | 原厂附送（本项目**未**使用、未嵌入，**未**随仓库提供） |

## 2. Clevo EC 访问库 ——`src/ec/`

| 文件 | 字节数 | SHA256 | 用途 |
|---|---:|---|---|
| `ClevoEcInfo.dll` | 68,568 | `f1fa68742b86022ce436d9998c3a7de34d64866eefc95e40c12f6439328ba656` | 读写 EC 寄存器（温度/占空比/转速）。由主程序启动时释放并 `LoadLibrary` |

## 3. 原版看门狗与默认曲线 ——`installer/payload/`

| 文件 | 字节数 | SHA256 | 用途 |
|---|---:|---|---|
| `EcWatchDog.exe` | 125,440 | `c7be9762f46c5b938e09b53c6b8f7583d5b209850edc14f90deab38df5a63edc` | 原版看门狗进程：主程序被意外结束时把它重新拉起（原版字节，未修改） |
| `EcCurves.ini` | 228 | `54cf0bfc82a0c2096b08b98c99d907133e75c36021fd443ede9cc116aeec01c5` | 默认风扇曲线（均衡档曲线表） |

## 4. 本项目自有产物

| 文件 | 说明 |
|---|---|
| `assets/logo/logo.svg`、`assets/logo/app.ico.b64`、`assets/logo/NOTES.md` | 本版重绘的新 Logo（深海军蓝 `#0E2A52` 圆角方 + 白色五叶风扇 + 浅蓝 `#3E9BE0` 轮毂点缀），几何与配色记录在 NOTES.md |
| `installer/templates/AppSettings.ini`、`installer/templates/说明.txt` | 安装器写入的默认配置与 1.8.1 中文使用说明 |
| `installer/payload/BrzClevoFanControl.exe`、`BrzClevoFanControl.exe.config` | 本仓库源码构建的 1.8.1.0 主程序与配置（构建时由 `scripts/build-installer.ps1` 覆盖为最新构建产物） |

## 5. 分发注意

- 上述原厂文件（第 1～3 节）**版权归原厂/原作者**，本项目只做“原样随包分发”，未对其做任何修改或逆向；
  如权利人认为不宜随本仓库分发，请联系仓库维护者删除，届时可按 `src/ec/README.md` 的说明从本机合法安装目录取回同名文件。
- 如需自行构建或再分发，请确认你持有的原厂文件来源合法，并遵守原厂许可；本项目对其可用性不作担保。
- 运行环境要求：Windows 10/11 x64，.NET Framework 4.6.2（系统自带），读写 EC 需要管理员权限的
  `zntport` 驱动服务（由 `NTPortDrvSetup.exe` 安装）。

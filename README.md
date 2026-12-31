<p align="center">
  <img src="assets/logo/logo.svg" width="112" alt="BrzClevoFanControl Logo">
</p>

<h1 align="center">BrzClevoFanControl</h1>

<p align="center">面向蓝天（Clevo）模具笔记本的 EC 风扇控制工具 · Windows 桌面托盘程序 · 单 exe 内嵌 EC 驱动</p>

---

## 简介

**BrzClevoFanControl** 是基于原作者 **Brz** 的 Clevo/蓝天模具风扇控制程序（原版 1.5.11.20456）进行适配与重构的版本，面向 **Clevo W65KJ1_KK1**（BIOS 1.07.15）等蓝天模具笔记本，运行在 Windows 10/11 x64 + .NET Framework 4.6.2。

本版在保留原有 EC 控制能力与看门狗机制的基础上，完成了以下改造：

- **去广告、去外链**：移除原版设置页的推广横幅（商品图 + 消毒机文案 + 淘宝链接）与作者联系方式区块，程序内无任何联网代码、外链、二维码或邮箱。
- **界面重做**：浅色商务风工具盘（灰阶 + 单一主色蓝 `#1A63D9` + 告警红 `#B42318`），新品牌 Logo（深海军蓝 `#0E2A52` + 白色五叶涡轮），560×660 可缩放窗口，「监控 / 设置」两页，大字号温度卡、自绘温度曲线、统一状态条。
- **五档风扇模式**：`静音｜均衡｜性能｜自定义｜自动`。前三档为内置曲线（首点 35℃、末点 100%），写 EC 时统一做 **30% 最低占空比保护**，≥90℃ 自动 100%；「自定义」沿用 `EcCurves.ini` 曲线；「自动」交回 EC 固件控制；高级页提供「应急满转（Max）」，60 秒后自动恢复。
- **曲线平滑（1.8.2）**：曲线档位不再直接用瞬时温度跳写 EC——温度先过非对称低通（升温 α=0.55 / 降温 α=0.25）、占空比带 2 个百分点死区、按 **升 +8 / 降 −2 个百分点每秒** 限速，消除“一会快一会慢”；原始温度 ≥85℃ 取消上升限速、≥90℃ 当步 100%（满转后降到 ≤87℃ 才释放迟滞）；另有温度毛刺守卫：单步跳变 >25℃ 需连续 2 次确认、≥95℃ 当步直通、可信参考只由 ≥25℃ 读数更新（EC 垃圾读数不会写坏参考）。详见[曲线平滑](#曲线平滑182)。
- **内嵌 EC 驱动**：exe 内置 `ClevoEcInfo.dll`、`Ntport.dll`、驱动安装器（`NTPortDrvSetup.exe` / `ZNTPORT.SYS` 等）共 8 个原厂文件；启动时自动释放到程序目录（哈希一致则跳过；目录不可写或文件被占用则回退 `%LOCALAPPDATA%\BrzClevoFanControl\ec`）并设置 DLL 搜索路径；检测到 `zntport` 驱动服务缺失时，监控页错误卡片提供「安装内置驱动」一键引导。
- **更低占用**：转速仅在窗口可见且停留在监控页时读取（名义 2 秒一次，遇原厂 DLL 忙等自动退避，最长 8 秒）；托盘/设置页不读转速、不重绘。托盘隐藏时 CPU 约 0.1–0.3%（单核），内存约 35–39 MB。
- **健壮性**：从托盘退出时把风扇交回 EC 自动控制；未处理异常兜底先回 Auto 再退 100%；写配置失败回读校验、保存失败可点「重试」；转速异常尖峰（<0 或 >6000）过滤；原版 `EcWatchDog.exe` 看门狗双向拉起。
- **带驱动的安装程序**：`BrzClevoFanControl_Setup_1.8.2.exe`（商务风向导、管理员权限、可选目录、快捷方式、驱动检测引导安装、静默参数）。

> 说明：原厂驱动 8 件（`src/ec/`）、原版看门狗 `EcWatchDog.exe` 与默认曲线 `EcCurves.ini`（`installer/payload/`）为第三方原厂字节，现**原样随本仓库提供**（版权归原厂/原作者，来源与哈希见 [THIRD-PARTY.md](THIRD-PARTY.md)），克隆后无需另找已安装目录即可直接构建。

## 界面与操作

- **托盘**：关闭窗口仅最小化到托盘；双击托盘图标显示界面；右键菜单「显示界面 / 退出程序」。**退出程序会先把风扇交回 EC 自动模式**，请勿用任务管理器强杀主程序。
- **监控页**：CPU/GPU 温度、功率百分比、转速、目标功率；五档模式段；温度/功率曲线（阴影表示功率，可暂停刷新/清空）；底部状态条显示 `EC 正常 · 固件 07.09`、`看门狗 运行中`。
- **设置 → 常用**：默认模式（静音/均衡/性能/自定义/自动）、显示转速（默认开启）、开机自启（需管理员）、运行看门狗、启动最小化到托盘等。
- **设置 → 高级**：自定义曲线编辑（温度 35–100℃、功率 30–100%）、应急满转、关机/注销时的 EC 动作（建议 Auto）、刷新间隔等。
- **设置 → 关于**：版本、署名与简要使用提示（无外链/邮箱/二维码）。

## 目录结构

```
.
├─ README.md
├─ THIRD-PARTY.md            第三方文件清单、SHA256 与版权说明（原厂文件原样随仓库提供）
├─ assets/logo/              新 Logo 资产：logo.svg（矢量源）、app.ico.b64（图标 Base64 文本，构建脚本解码）、NOTES.md（设计令牌/几何/校验记录）
├─ scripts/
│  ├─ build.ps1              一键构建主程序（解码图标 + 校验 src/ec 原厂文件 + dotnet build）
│  └─ build-installer.ps1    构建安装程序（组装 13 件 payload + dotnet build）
├─ src/                      主程序源码（.NET Framework 4.6.2 / x86 / WinForms）
│  ├─ frmMain.cs             主窗体、五档模式、曲线、设置、托盘、状态条、EC 控制循环
│  ├─ FanSmoother.cs         占空比平滑器（非对称 EMA 温度低通 + 迟滞死区 + 升降限速 + 90/87℃ 临界保持 + ≥85℃ 直通）
│  ├─ TempSpikeGuard.cs      温度毛刺守卫（>25℃ 跳变二次确认、≥95℃ 当步直通、可信参考防垃圾读数污染）
│  ├─ PresetCurves.cs        静音/均衡/性能预设曲线、30% 地板、校验
│  ├─ EcDriverBootstrap.cs   内嵌 EC 驱动释放/加载准备/服务检测/一键安装
│  ├─ ClevoEcInfo.cs         原厂 ClevoEcInfo.dll 的 P/Invoke 封装
│  ├─ SettingsStore.cs       AppSettings.ini / EcCurves.ini 读写与回读校验
│  ├─ Theme.cs / Controls.cs / ECChartPanel.cs   设计令牌、控件、自绘曲线图
│  ├─ Program.cs             入口、单实例、异常兜底、--ecdiag / --fanlog 诊断开关
│  ├─ ec/                    原厂 EC 驱动 8 件（内嵌资源）+ README.md（清单与哈希）
│  └─ Properties/AssemblyInfo.cs
└─ installer/                安装程序源码（Wizard 窗体 + 安装引擎 + payload）
   ├─ SetupForm.cs / InstallEngine.cs / SetupOptions.cs / SetupLog.cs
   ├─ app.manifest           requireAdministrator；app.noelev.manifest 仅供自动化测试
   └─ payload/              安装包内 13 件 payload（主程序、原版看门狗/默认曲线、驱动 7 件、模板）+ README.md
```

## 构建

### 环境要求

- Windows 10/11 x64
- .NET SDK 8（用于编译 `net462`，需还原 `Microsoft.NETFramework.ReferenceAssemblies` 包；无 Visual Studio 亦可）
- PowerShell 5.1（Windows 自带）
- 原厂文件已随仓库提供（`src/ec/` 8 件、`installer/payload/` 中的 `EcWatchDog.exe` 与 `EcCurves.ini`），**无需**再准备已安装目录；
  仅当你想用自己本机安装目录里的原厂文件覆盖它们时，才需要传 `-InstallDir`（脚本会按 [THIRD-PARTY.md](THIRD-PARTY.md) 的哈希校验）。

### 构建主程序

```powershell
# 仓库根目录执行；-Dotnet 可选（默认 PATH 里的 dotnet）
powershell -ExecutionPolicy Bypass -File scripts\build.ps1
# 可选：从本机已安装目录重新取原厂文件覆盖 src\ec\ 后再构建
powershell -ExecutionPolicy Bypass -File scripts\build.ps1 -InstallDir "C:\MyEcFanCtrl" -Dotnet "dotnet"
```

脚本依次：解码 `assets/logo/app.ico.b64` → `src\app.ico` / `installer\app.ico`；校验 `src\ec\` 8 个原厂文件（`-InstallDir` 下存在源文件时先覆盖复制）；`dotnet build -c Release -o build\release`。产物为单 exe（内嵌图标 + 8 个 `ec.*` 资源），无附随托管 DLL。

### 构建安装程序

```powershell
# 先跑上面的 build.ps1，再执行：
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

产物：`dist\BrzClevoFanControl_Setup_1.8.2.exe`。脚本会清空并重建 `installer\payload`（暂存后还原 `README.md`、`EcWatchDog.exe`、`EcCurves.ini`），校验 payload 恰为 13 件且不含 `.pdb/.log/.tmp/debugLog.ini`。`-NoElevTest` 生成 `testbuild\..._noelev.exe`（asInvoker，仅自动化测试用，**切勿**当作发行版分发）。

> 本仓库在作者本机用上述流程验证过可复现构建：主程序 `BrzClevoFanControl.exe` v1.8.2.0（714,240 字节，SHA256 `8b4c2a37f57366925de70e2c6389becb740a55897ee2462e09f31a37abafe2fb`）、安装程序 `BrzClevoFanControl_Setup_1.8.2.exe`（1,428,480 字节，SHA256 `7954c51946fb622735d57584b86cda20eb72ea9abfb2d5be0aaa6d06d2862b48`）；在隔离目录用仓库脚本复跑，产物与交付逐字节一致。

## 安装程序

`BrzClevoFanControl_Setup_1.8.2.exe` 为需要管理员权限（`requireAdministrator`）的向导式安装程序：

- 默认安装目录 `C:\MyEcFanCtrl`（可浏览修改）。
- 可选项：创建桌面快捷方式、创建开始菜单快捷方式、安装完成后启动程序。
- 安装前检测 `BrzClevoFanControl` / `EcWatchDog` 是否在运行；若主程序在运行则提示**先从系统托盘右键退出**并中止（绝不强杀主程序，避免风扇停在固定占空比）。
- 覆盖 `BrzClevoFanControl.exe` / `.config` / `EcWatchDog.exe`；`AppSettings.ini`、`EcCurves.ini`、`debugLog.ini` 已存在则保留，不存在则写入默认模板；把驱动 7 件释放到 `<安装目录>\驱动\` 供手动兜底；对安装目录授予 Users 修改权限，确保非管理员运行时可以保存设置。
- 检测 `zntport` 驱动服务：未安装/未运行时自动引导运行原厂 `NTPortDrvSetup.exe`，完成后复检；仍失败则在完成页提示手动运行 `<安装目录>\驱动\NTPortDrvSetup.exe`。
- 启动主程序时避免继承管理员令牌（优先经 `explorer.exe` 以普通用户身份启动，失败回退直接启动并记录日志）。
- 静默安装参数（便于批量分发/测试）：

| 参数 | 说明 |
|---|---|
| `/S` | 静默安装，无界面；退出码 `0` 成功、`2` 检测到程序正在运行、`3` 失败 |
| `/Dir=<路径>` | 指定安装目录（默认 `C:\MyEcFanCtrl`） |
| `/NoShortcuts` | 不创建桌面与开始菜单快捷方式 |
| `/NoLaunch` | 安装完成后不启动程序 |
| `/NoDriver` | 跳过驱动检测/安装引导 |
| `/Launch` | 与 `/S` 合用，静默安装完成后启动程序 |

安装日志：`%TEMP%\BrzClevoFanControl_Setup.log`（记录每步结果与文件 SHA256）。卸载：先从托盘退出程序，删除安装目录及桌面/开始菜单快捷方式即可（本版未附带卸载器）。

## 配置说明

- `AppSettings.ini`：程序设置与窗口位置。关键键：`startPreset`（0 静音 / 1 均衡 / 2 性能 / 3 自定义 / 4 自动，缺省 1）、`LogoutMode`（`auto` 自动 / `fix` 固定值）、`cbShowRPM`、`cbrefreshMs`/`RefreshMs`、`OnlyWhenVisible`、`WinX/WinY/WinW/WinH` 等；旧键（`gbxStartMode`、`gbxLogoutMode` 等）按旧语义保留以兼容回滚。
- `EcCurves.ini`：用户自定义曲线（`CPU_Temp/CPU_Fan_Power`、`GPU_Temp/GPU_Fan_Power` 各 7 点）。切换「静音/均衡/性能/自动」不会改写该文件；≥90℃ 自动按 100% 输出。

## 曲线平滑（1.8.2）

曲线档位（静音/均衡/性能/自定义）每 500ms 一次的控制输出不再直接用瞬时温度：每个控制步先由 `TempSpikeGuard`（每路独立）过滤毛刺，再交给 `FanSmoother`（每路独立）计算占空比。

**温度毛刺守卫 `TempSpikeGuard`**

| 规则 | 参数 | 作用 |
|---|---|---|
| 高侧直通 | 读数 ≥95℃ **当步接受** | 真实高温不延迟，≥90℃ 立即 100% 由平滑器执行 |
| 跳变确认 | 单步跳变 >25℃（<95℃）先沿用可信参考，**连续第 2 次**仍如此才接受 | 单次 92℃ 毛刺不再把风扇拉满并拖尾约 23 秒 |
| 极低读数 | <15℃ 最多连续 3 次后放行，但**永不写入可信参考** | EC 垃圾整包不会写坏参考值（旧版确认一次 0℃ 后保护永久失效） |
| 可信参考 | 只由 ≥25℃ 的读数更新；切模式只清挂起计数、不清参考 | 切模式/读失败后保护仍然有效 |

**占空比平滑器 `FanSmoother`**

| 环节 | 参数 | 作用 |
|---|---|---|
| 温度低通 | 非对称 EMA：升温 α=0.55（约 0.8 s）、降温 α=0.25（约 1.8 s），每 500ms 一步 | 升温跟得上负载，降温慢而稳，滤掉 ±1~2℃ 毛刺 |
| 迟滞死区 | 2 个百分点 | 曲线目标与当前输出差不到 2% 就不动，避免反复微调 |
| 变化限速 | 升 ≤ +8 点/秒，降 ≤ −2 点/秒（按实际经过时间 dt 计，dt 上限 2 s） | 升快降慢，消除“一会快一会慢”的往复；异常/卡顿后单步跳变受控 |
| 临界保持 | ≥90℃ 当步输出 100%；满转后**保持到 ≤87℃** 才释放（3℃ 迟滞） | 消除 89↔90℃ 抖动时 98↔99↔100 反复写 EC |
| 高温直通 | 原始温度 ≥85℃ 取消上升限速 | 安全不打折 |
| 输出范围 | 30%–100%（与 `PresetCurves` 共用同一组常量） | 防低温停转锯齿 |

- 模式切换、保存自定义曲线后平滑器**瞬时对齐**到当前真实温度与对应占空比（不慢爬、无残留）；若此时温度已久未刷新（读 EC 失败/等锁超时后），则挂起对齐，等下一个有效读数再瞬时对齐，不用陈旧温度。
- EC 读取失败或等锁超时后标记“温度陈旧”，恢复后下一步重新对齐，不会用异常期的旧温度继续积分。
- 「自动」模式仍由 EC 固件控制，不经过平滑器；「应急满转」直接 100%，不经过平滑器。
- 监控页「目标」显示的是平滑后的实际写入值（与 EC 收到的占空比一致）。
- 实机验证（Clevo W65KJ1_KK1，i3-8100）：默认「均衡」档 4 核满载 130 秒，CPU 峰值 78℃ / 稳态 77–78℃，占空比 57→82% 后稳定在 81–82%，写 EC 最大单步跳变 5pp；空载稳态 72 秒占空比仅 1 次 1pp 变化；降温段 80→51% 单调下降（每步 ≤2pp）。
- 诊断开关：`--fanlog`（默认关闭）把控制步写入 `%TEMP%\BrzClevoFanControl_fanlog.txt`（超过 2MB 自动截断重开，退出时关闭），仅排查转速/占空比问题时使用，日常运行不会产生该文件。

## 版本历史

| 版本 | 主要变化 |
|---|---|
| 1.5.11.20456 | 原作者 Brz 原版（本仓库的改造基线） |
| 1.6.0 | 去广告/去外链、界面按商务风重做、五档模式 + 30% 地板、应急满转、低占用重构 |
| 1.6.5–1.6.7 | 修复退出不交回 EC（P0）、保存失败重试、写配置回读校验、转速节流与自适应退避、转速尖峰过滤 |
| 1.7.0 | EC 驱动内嵌进单 exe（8 个原厂文件），启动自动释放/回退加载，驱动缺失一键安装 |
| 1.7.1 | `InitIo=false` 正确进入错误卡片；释放校验与回退逻辑加固 |
| 1.8.0 | 新商务风 Logo、程序名统一为 **BrzClevoFanControl**、带驱动的向导式安装程序（静默参数）、源码开源 |
| 1.8.1 | 风扇曲线平滑：`FanSmoother`（温度 EMA + 2pp 死区 + 升 6/降 2 pp/s 限速 + 85/90℃ 高温直通）；修复“每 5 秒强制重写”从未触发的存量缺陷；`--fanlog` 诊断开关；原厂驱动与 payload 文件随仓库提供，仓库脚本可脱离已安装目录直接构建 |
| 1.8.2 | 新增 `TempSpikeGuard`：>25℃ 跳变二次确认、≥95℃ 当步直通、可信参考只由 ≥25℃ 更新（修复单次高温毛刺拖尾 23 秒、切模式后 EC 垃圾读数导致掉档）；90℃ 满转后保持到 ≤87℃ 释放；非对称 EMA（升 0.55/降 0.25）+ 上升限速 +8 pp/s；读失败标记陈旧并在恢复后对齐、dt 上限 10s→2s；平滑器常量与 `PresetCurves` 合并；`--fanlog` 2MB 轮转；均衡档满载实测峰值 78℃ 未改曲线 |

## 已知限制与未验证项

- 安装程序的 UAC 提权流程（`requireAdministrator`）在开发环境中无法自动点击确认，功能以同源码的 `asInvoker` 测试版实测 + 交付版 manifest 核对；用户双击交付版会正常出现 UAC 提示。
- 「驱动服务缺失 → 自动引导安装 NTPortDrvSetup.exe」仅做只读检测与代码走查，未在真机卸载驱动验证（避免影响正在使用的风扇控制）。
- 平滑器的高温分支（≥85℃ 取消上升限速、≥90℃ 当步 100% 与 87℃ 释放）只做过模拟验证（合成温度序列）；实机满载 130 秒最高 78℃ 未触达该区间，「自定义曲线保存后重置」同样只做了模拟与代码走查。
- 单次 ≥95℃ 的毛刺按“安全优先”当步 100%，随后按 −2 点/秒回落（约 25 秒）；90–94℃ 的单次大跳变（>25℃）会晚 0.5 秒确认才满转。
- 设置页「忽略异常高温读数」选项在 ≥95℃ 当步直通生效后已无实际拦截作用（保留键与界面以兼容旧配置，后续版本再调整语义）。
- GPU 高负载下的温控未实测（本机无法施加 GPU 负载）；高 DPI（125%/150%）、10 分钟以上长稳、真实关机/注销路径、开机自启写注册表（需管理员）等未纳入自动化验证。
- 本工具直接读写 EC 寄存器控制风扇，**仅适用于兼容的 Clevo/蓝天模具机型**；在其它机型上使用可能无效或造成散热风险，请自行确认。

## 第三方与许可

- 原版程序及「原作者 Brz」署名归原作者所有；本仓库是对原版 1.5.11 的适配改造，保留原作者署名，不含原版的推广内容与联系方式。
- `ClevoEcInfo.dll`、NTPort 驱动包、原版 `EcWatchDog.exe`、`EcCurves.ini` 等第三方文件版权归各自权利人，**原样随本仓库提供**（未做任何修改），清单与 SHA256 见 [THIRD-PARTY.md](THIRD-PARTY.md)。
- 本仓库内自有源码、脚本、图标资产按「自由软件、原样提供、不附带任何担保」发布；使用本程序造成的任何直接或间接损失由使用者自行承担。

## 致谢

- 原作者 **Brz**：原版 BrzClevoFanControl 的 EC 控制、看门狗与界面基础。
- 本机适配版：界面重构、驱动内嵌、安装程序与开源整理。

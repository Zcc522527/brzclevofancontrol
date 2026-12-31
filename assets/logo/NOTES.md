# BrzClevoFanControl 品牌图标资产（v1.0 · 对应程序 1.8.0）

设计/生成：简意白（UI/UX）｜生成器：`gen_logo.py`（可复现，改参数重跑即可）

## 文件清单

**本仓库内（`assets/logo/`）**：

| 文件 | 用途 | 说明 |
|------|------|------|
| `logo.svg` | 矢量源（README / 文档） | viewBox `0 0 256 256`，单 `<path>` 定义叶片 + 5 次 `<use>` 旋转，无渐变/无阴影/无文字 |
| `app.ico.b64` | `app.ico` 的 Base64 文本（76 列） | 供 Git 仓库以文本承载二进制；`scripts/build.ps1` 解码为 `src/app.ico` 与 `installer/app.ico` |
| `NOTES.md` | 本设计说明 | 令牌、几何、解码方式与校验记录 |

**设计时本地产出、不随仓库分发的参考文件**（`app.ico`、`gen_logo.py`、`logo_256.png`、`preview_sizes.png`、`verify_*.py` 等由作者本地保留；其中 `app.ico` 可由上面的 `app.ico.b64` 完整还原）：

| 文件 | 用途 | 说明 |
|------|------|------|
| `app.ico` | 程序图标（exe 资源 / 桌面快捷方式 / 安装器） | 7 个尺寸：16 / 24 / 32 / 48 / 64 / 128 / 256；256 为 PNG 压缩段，其余 32bpp BMP + AND 掩码；字节数 129,994 |
| `logo_256.png` | 256×256 透明 PNG（圆角外透明） | 与 ico 的 256 帧同一像素源 |
| `preview_sizes.png` | 审阅用拼图 | 256/48/32/16 浅底 + 深色任务栏底对照 + 16px×6 放大 |
| `gen_logo.py` | 生成器（唯一真相源） | `python gen_logo.py build` 重建全部位图资产（需 Pillow） |
| `verify_ico_native.py` / `verify_geometry.py` | 校验脚本 | GDI 加载 + 逐帧解码；SVG 与位图几何一致性 |

## 设计令牌

| 层 | 令牌 | 值 | 用途 |
|----|------|----|------|
| 原始 | navy-900 | `#0E2A52` | 圆角方形底板（压暗的主色同色相，非纯黑、非艳蓝） |
| 原始 | navy-700 | `#1B3F73` | 内圈结构线（同色系，仅大尺寸可见，1.38:1 装饰层） |
| 原始 | accent-400 | `#3E9BE0` | 轮毂圆心点缀（"一抹浅蓝"） |
| 原始 | white | `#FFFFFF` | 叶片、轮毂 |
| 组件 | icon-plate | navy-900 | 底板 |
| 组件 | icon-blade | white | 叶片 |
| 组件 | icon-hub-dot | accent-400 | 轮毂圆心 |

## 几何（256 画布坐标，位图与 SVG 同源同比例）

- 底板：`x/y=6`，边长 `244`，圆角 `54.9`（22.5%）→ **安全边距 6/256 (2.3%)**
- 内圈：`r=108`，线宽 `3`
- 叶片：5 片，`r_in=28 → r_out=90`，螺旋扫掠 `40°`，半宽 `11 → 13(中) → 8(尖)`，`ease=1.3`
- 整体旋转 `249°`：一片叶正对 12 点方向 → 垂直镜像对称，视觉重心稳
- 轮毂：白圆 `r=20.5`，圆心点缀 `r=9`
- 抗锯齿：1024 画布（4× 超采样）→ LANCZOS 缩到各尺寸；16/24 额外一次轻度 USM（radius 1.2 / 70%）

## 无障碍

- 白 `#FFFFFF` on `#0E2A52`：对比度 **14.2:1**（远超 4.5:1）
- 点缀 `#3E9BE0` on `#0E2A52`：**4.79:1**（图形元素 ≥3:1）
- 图标纯图形无文字，字号无关；SVG 带 `<title>` + `aria-label`

## app.ico.b64 解码方式

```bash
# Git Bash / Linux / macOS
base64 -d app.ico.b64 > app.ico          # 加 -i 可忽略换行

# PowerShell（Windows 自带）
CertUtil -decode app.ico.b64 app.ico
# 或
[IO.File]::WriteAllBytes("app.ico",[Convert]::FromBase64String((Get-Content app.ico.b64 -Raw) -replace "\s","" ))

# Python
python -c "import base64;open('app.ico','wb').write(base64.b64decode(open('app.ico.b64').read()))"
```

注意：`CertUtil` 输出的行尾/校验无影响，二进制内容与 `app.ico` 完全一致（已做往返比对）。

## 校验记录（已完成）

1. `verify_ico`：ICONDIR type=1、count=7，条目 16/24/32/48/64/128/256 齐全，无 0 字节；文件 129,994 字节。
2. `verify_ico_native.py`：Windows GDI `LoadImageW(LR_LOADFROMFILE)` 七个尺寸全部返回有效 HICON；Pillow 逐帧解码中心像素 = 点缀蓝、角像素 = 全透明。
3. `verify_geometry.py`：把 `logo.svg` 的叶片路径栅格化后与 `logo_256.png` 比对，差异仅落在轮廓边缘 1px 抗锯齿带（>40/255 的像素占 2.4%），无形状偏移。
4. `app.ico.b64` 往返解码与 `app.ico` 逐字节一致。

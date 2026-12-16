# 装甲恶鬼村正 · 底部横排文字栏补丁 (`muramasa-horizontal-patch`)

> **适用版本**：《装甲恶鬼村正》**翼之梦汉化版**（`Muramasa_chs.exe`，`1.30_OtomeDream`）。当前仅在**步兵版**上进行了实机验证；由于本补丁不改动反和谐封包（`cg-patch.npa`），**理论上骑兵版同样适用**。

将 Nitroplus 视觉小说《装甲恶鬼村正》（*Full Metal Daemon: Muramasa*）原版的**竖排文字栏**改造为标准 ADV 风格的**底部横排文字栏**，并将原版出现在文字栏上方的**角色表情头像与铭牌**统一移至底部文字栏的**左侧**。

本工具以**无版权文件分发**的纯补丁程序形式实现：所有底图与脚本均在本地直接从玩家自己的游戏本体提取并无损生成，自动备份原版文件，并支持**一键同步转换已有旧存档**以及随时**一键还原原版竖排**。

---

## 效果预览

![底部横排文字栏与左侧角色表情效果预览](assets/preview.jpg)

---

## 主要特性

- **标准底部横排文字栏**：从玩家本地 `cg.npa` 无损提取原版底图，保留原版圆角与红色角色框纹饰，扩展生成 `800×134` 居中底部半透明对话框（适配 `1024×576` 原生分辨率）。
- **角色表情在文字栏左侧**：将所有说话人的表情图（`fw*.png`）与铭牌图（`nw*.png`）统一对齐到文字栏左侧 `(116, 450)`，台词自动在右侧横排显示；旁白自动占满整行宽度，兼容振假名（`<RUBY>`）、回忆棕褐/黑白滤镜及剧情特效。
- **已有旧存档无缝生效**：自动解析 `%APPDATA%\Nitroplus\装甲恶鬼村正\` 下的 `script.npf`（`NPSF`/`NPSS`），采用**等长原位函数替换**更新内嵌脚本，并在首次对话时自动清理旧存档残留的竖排文字框，无需重开新档、不丢任何进度。
- **安全可逆**：
  - 首次打补丁自动将原始 `nss.npa`、`cg2.npa` 及原始存档备份到游戏目录的 `backup_vertical/`（永不覆盖原始备份）。
  - 自动检测 `Muramasa_chs.exe` / `Muramasa.exe` 是否正在运行，防止游戏运行时覆盖封包导致异常。
  - 不修改 1.3GB 的 `cg.npa` 本体，也不改动步兵/骑兵补丁 `cg-patch.npa`，与原有反和谐切换完全兼容。
- **零依赖独立 EXE**：基于 Windows 内置 `.NET Framework 4.x` 编译，体积极小（约 64 KB），无需安装 Python 或任何运行库；支持高 DPI 清晰显示。

---

## 目录结构

```text
muramasa-horizontal-patch/
├── README.md                          # 说明文档
├── LICENSE                            # MIT 开源许可证
├── .gitignore                         # Git 忽略规则
├── build.bat                          # 一键源码编译脚本（调用系统自带 csc.exe）
├── assets/
│   └── preview.jpg                    # 实机效果预览图
├── src/
│   └── MuramasaHorizontalPatch.cs     # 完整补丁与图形界面源码
└── release/
    └── MuramasaHorizontalPatch.exe    # 预编译好的独立可执行程序
```

---

## 如何运行

### 方式一：图形界面一键安装（推荐）

1. **先关闭正在运行的游戏窗口**（确保 `Muramasa_chs.exe` / `Muramasa.exe` 未运行）。
2. 双击运行 `release/MuramasaHorizontalPatch.exe`（也可以将它直接复制到游戏根目录后双击，程序会自动识别当前目录）。
3. 如果程序未自动识别路径，点击右上角 **「浏览...」** 选择《装甲恶鬼村正》游戏根目录（即包含 `nss.npa`、`cg.npa`、`cg2.npa` 的文件夹）。
4. 确认勾选 **「同时转换已有存档（让旧存档立即生效，自动备份原存档）」**（默认已勾选）。
5. 点击 **「应用 / 切换为 底部横排文字栏（含左侧角色表情）」**，等待几秒提示「安装成功」即可。
6. 点击界面上的 **「启动游戏」**（或直接打开 `Muramasa_chs.exe`），新游戏与已有旧存档均会立即以底部横排 + 左侧角色表情显示。

> **还原原版竖排**：关闭游戏后重新打开 `MuramasaHorizontalPatch.exe`，点击 **「还原为 原版竖排文字栏」** 即可一键恢复原始 `nss.npa`、`cg2.npa` 以及所有存档。

---

### 方式二：命令行模式（适合自动化 / 脚本调用）

```bat
:: 应用底部横排补丁（含自动转换已有存档）
release\MuramasaHorizontalPatch.exe --apply "D:\games\galgame\装甲恶鬼村正(带步兵)"

:: 仅修补游戏本体，不转换存档
release\MuramasaHorizontalPatch.exe --apply "D:\games\galgame\装甲恶鬼村正(带步兵)" --no-saves

:: 还原原版竖排（含同步还原存档）
release\MuramasaHorizontalPatch.exe --restore "D:\games\galgame\装甲恶鬼村正(带步兵)"
```

---

### 方式三：从源码自行编译

无需安装 Visual Studio、.NET SDK 或任何第三方依赖，Windows 10 / 11 系统自带的 `.NET Framework 4.x` 编译器即可直接编译：

```bat
git clone https://github.com/saximoerjh/muramasa-horizontal-patch.git
cd muramasa-horizontal-patch
build.bat
```

编译完成后会在 `release\MuramasaHorizontalPatch.exe` 生成最新的独立可执行文件。

---

## 适用版本与注意事项

- **适用版本**：《装甲恶鬼村正》**翼之梦汉化版**（`Muramasa_chs.exe`，`1.30_OtomeDream`，N2System 引擎 / NPA v1 封包）。当前仅在**步兵版**上进行了实机验证；因补丁仅读取 `cg.npa` 文字栏底图并修改 `nss.npa` / `cg2.npa`，不涉及 `cg-patch.npa`，**理论上骑兵版同样适用**。其他版本（如日文原版等）暂未实测。
- **切勿在游戏运行时打补丁或切换版式**：N2System 会在启动时把 `nss.npa` 的文件偏移表缓存在内存中，运行中覆盖会导致游戏读取系统脚本（如点击 X 退出确认框）失败。本程序已内置进程检查以防误操作。
- **原有存档备份位置**：首次转换存档前，完整原始存档会自动保存在 `<游戏目录>\backup_vertical\saves\` 下，可随时手动或通过本工具恢复。

---

## 技术原理简介

1. **NPA v1 封包读写**：实现了 Muramasa 专用字节置换表、文件头/文件名加密、基于流式定位的大文件定向提取（从 1.3GB 的 `cg.npa` 中仅读取 ~41KB 目标贴图），并将生成的宽版贴图按目录字典序写入 `cg2.npa`（引擎挂载前缀为 `cg2/`），同时重算 1-based 父目录索引 `eid`。
2. **脚本等长原位修补**：仅修改 `nss.npa` 内的 `function.nss` 与 `function_stand.nss`（GBK 编码），将其余 900+ 剧情脚本保持原封不动。每个被修改的函数均用尾随空白填充至与原函数**完全一致的字节长度**，保证文件总字节数及所有函数的起始字节偏移与原版零偏差。
3. **旧存档脚本迁移**：由于 N2System 会将开档时 `#include` 的 `function.nss` 与 `function_stand.nss` 完整嵌入每个存档的 `script.npf`（`NPSF` 加密压缩容器内含 `NPSS` 结构），等长原位替换确保存档内预解析函数偏移表完全有效，从而实现旧存档零崩溃、零丢进度直接切换横排。

---

## 免责声明与许可证

- 本项目仅包含补丁工具源代码与编译产物，**不包含任何游戏本体文件、图像、音频或脚本资源**。请支持正版游戏。
- 本项目采用 [MIT License](LICENSE) 开源许可证发布。

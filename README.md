# 《装甲恶鬼村正》本篇与邪念篇横排补丁 v1.2.2

将竖排对白改为画面底部的横排文字栏，角色头像和铭牌移至左侧。**本篇和邪念篇（FD）共用一个工具**，两部游戏需分别选择目录、应用补丁。

[下载 Windows 补丁工具](https://github.com/saximoerjh/muramasa-horizontal-patch/releases/latest/download/MuramasaHorizontalPatch.exe) · [发布记录与校验文件](https://github.com/saximoerjh/muramasa-horizontal-patch/releases/latest)

## v1.2.2 工具界面

| 本篇 · 自动检测 | 邪念篇（FD）· 手动选择 |
| :---: | :---: |
| [![本篇 v1.2.2 完整窗口](assets/patch-tool-v1.2.2.png)](assets/patch-tool-v1.2.2.png) | [![邪念篇 v1.2.2 完整窗口](assets/patch-tool-fd-v1.2.2.png)](assets/patch-tool-fd-v1.2.2.png) |

点击截图可查看原图。本篇截图中的橙色提示表示可升级旧版缩放插件。邪念篇不支持窗口缩放，因此该选项显示为灰色。

**v1.2.2 已将美化界面设为默认界面。** 赤色富士山、纸纹背景和足利茶茶丸「变装·笑脸」图标（B03）都已内置。只需下载一个 EXE。如果已安装 v1.2.1 横排补丁，只想更新工具外观，替换工具即可，无需重新应用补丁或转换存档。

## 安装与版本选择

1. 保存进度并退出游戏，运行 `MuramasaHorizontalPatch.exe`。升级旧版时可直接使用新版工具，请保留原来的 `backup_vertical`。
2. 点击「浏览…」，选择**能直接看到游戏 EXE 和资源包**的文件夹。若工具已填入路径，先核对目录和「游戏版本」右侧的识别结果。
3. 默认使用「自动检测」。无法识别时，从下拉框手动选择「本篇」或「邪念篇（FD）」。若按钮仍不可用，请按下表检查文件，避免把两部游戏放进同一目录。
4. 继续旧进度时，保持「同时转换已有存档」勾选。只想从头开始或暂时不处理存档时可取消。窗口缩放仅限本篇，默认关闭。
5. 点击朱红色的「应用横排 · 左侧角色表情」。等待完成，查看结果和底部的「操作记录」，再点击「启动游戏」。

| 目标版本 | 常见启动文件 | 所需资源包 |
| --- | --- | --- |
| 本篇 | `Muramasa_chs.exe` 或 `Muramasa.exe` | `nss.npa`、`cg.npa`、`cg2.npa` |
| 邪念篇（FD） | `MuramasaAD_cn.exe` 或 `MuramasaAD.exe` | `nss.npa`、`cg.npa`，原版可以没有 `cg2.npa` |

本篇以翼之梦汉化版（1.30_OtomeDream）为准，仅步兵版经过实机验证。邪念篇以 `MuramasaAD_cn.exe` 汉化版为准。能识别启动文件不代表其他发行版已验证兼容。

## 游戏内横排效果

![本篇游戏内横排效果](assets/preview.jpg)

## 升级本篇缩放插件

退出游戏，选中本篇，勾选「启用 16:9 窗口缩放」后重新应用横排。只升级插件时可取消存档转换。旧版和已识别的预览版会自动备份。邪念篇不使用该插件。

自 v1.2.1 起，插件在窗口重绘时使用缓存画面。停止或重播音频时，插件会通知音频线程退出，约 5 秒后仍未退出则中止本次操作。发生渲染冲突、绘制失败或音频等待超时时，插件会在工作目录写入本地诊断日志 `ddraw_diag.log`，通常位于游戏目录。

## 存档、备份与还原

- **存档**　工具分别扫描 AppData 下的本篇和邪念篇存档。首次转换前的备份位于游戏目录的 `backup_vertical\saves`。如读档后仍有旧竖框，请退出游戏，勾选存档转换后重新应用横排。
- **还原竖排**　退出游戏，选回同一个目录并核对版本，点击「还原原版竖排」。需要同步恢复存档中的竖排脚本时，保持存档转换勾选。此操作不会把游戏进度回滚到首次备份时。
- **资源包**　请保留 `backup_vertical` 和 `patch_horizontal`。还原会恢复备份的 `nss.npa` 和原有的 `cg2.npa`。邪念篇原来没有 `cg2.npa` 时会移除补丁生成的包，并清理补丁写入的两张宽版贴图。若自行修改过 `cg2\sys\adv`，请先另行备份。
- **停用本篇缩放**　退出游戏，取消缩放勾选后重新应用横排，或直接还原竖排。只改勾选状态不会生效。其他来源的 `ddraw.dll` 会保留。

[一页使用说明](补丁使用说明.md) · [更新日志](https://github.com/saximoerjh/muramasa-horizontal-patch/releases)

## 本篇窗口缩放与兼容性

**缩放默认关闭。** 仅打开工具或启动游戏不会升级插件。

部分场景逐字显示时仍可能闪烁。若问题持续，请退出游戏，取消勾选缩放并重新应用横排。

窗口模式下，拖动边框或最大化即可等比缩放。原始画面为 1024×576，放大采用 Direct3D 9 双线性过滤，可能略显模糊。非 16:9 屏幕最大化时会留黑边。插件同步调整鼠标坐标和视频区域，并保留上一帧未更新的部分，修复局部刷新时左右交替闪烁的问题。

- **版本限制**　插件启动时按固定地址调整游戏内存，不改写游戏 EXE。安装器只对已验证的翼之梦版 Muramasa_chs.exe 启用缩放（SHA-256 见 WindowScaling.cs）。其他版本仍可尝试横排，缩放会跳过。安装后若要替换游戏 EXE，请先停用插件。
- **同名冲突**　其他画质、兼容性工具也可能使用游戏目录下的 ddraw.dll。工具保留无法识别的文件，不会叠加安装。已识别的旧版升级时备份到 backup_vertical/。
- **显示异常**　显卡驱动、叠加层或高 DPI 环境下可能出现黑屏、闪烁、视频错位、鼠标偏移或启动失败。请退出游戏，取消勾选缩放后重新应用横排。无需转换存档时也可取消存档选项。
- **停用与还原**　取消勾选后应用，或点击还原竖排，都会把已识别的插件移至 backup_vertical/ddraw-*.bak，包括此前手动安装的同版和旧版。下次打开工具时缩放仍默认不勾选。若游戏无法启动，也可关闭游戏后手动改名游戏目录下的本插件，勿改系统目录中的 DLL。

## 自动检测规则

工具优先检查启动文件名和已知版本的 `cg.npa` 大小。本篇为 1,308,328,684 字节，邪念篇为 1,402,084,625 字节。应用横排不会改动这个包。

如果上述两项都无法判断，工具会结合目录名和配套文件识别。本篇检查「村正」「本篇」或 Muramasa 等名称以及 `sound2.npa`、`voice2.npa`。邪念篇检查「邪念」、Janen、FD 等标记以及 `qrtool.dll`、`SdActi.exe`。自动检测遇到冲突会暂停，手动选择仍需通过核心文件校验。

## 命令行

在仓库根目录运行以下示例。每条命令独立执行，请替换为实际游戏路径。

```bat
release\MuramasaHorizontalPatch.exe --apply "D:\Games\Muramasa"
release\MuramasaHorizontalPatch.exe --apply "D:\Games\Muramasa" --game main --scaling
release\MuramasaHorizontalPatch.exe --apply "D:\Games\Janen" --game fd --no-saves
release\MuramasaHorizontalPatch.exe --restore "D:\Games\Janen" --game fd
```

| 参数 | 行为 |
| --- | --- |
| `--game auto`、`--game main`、`--game fd` | 自动检测（默认）、本篇、邪念篇，应用和还原均可用 |
| `--no-saves` | 跳过默认的存档转换 |
| `--save-root "路径"` | 指定存档根目录，需自行确认属于目标游戏 |
| `--scaling` | 仅用于本篇横排，邪念篇应用时传入会报错 |
| `--no-scaling` | 默认行为，本篇会停用已识别的缩放插件 |

退出码 0 表示成功，1 表示主操作失败，2 表示文字栏已处理，但缩放操作跳过或失败。

## 开发与构建

在 Windows 下运行 `build.bat`，使用 .NET Framework 4.x 的 C# 编译器生成 `release\MuramasaHorizontalPatch.exe`。构建会自动嵌入 `src/skin/` 中的三张界面图片和多尺寸图标，无需本地游戏目录。

- [Edition.cs](src/Edition.cs) 负责版本检测、运行状态检查和补丁分派。
- [MuramasaHorizontalPatch.cs](src/MuramasaHorizontalPatch.cs) 包含本篇引擎、共用界面和命令行入口。[Janen.cs](src/Janen.cs) 处理邪念篇的脚本、贴图和存档。
- 两套引擎从本地游戏提取素材，等长修补 `function.nss` 与 `function_stand.nss`，并按选项更新存档中的 `script.npf`。不改写游戏 EXE。
- [WindowScaling.cs](src/WindowScaling.cs) 管理本篇插件。普通构建直接嵌入 `src/scaling/ddraw.dll`。重新生成插件需 Python 3 和支持 i386 的 MinGW binutils，设置 `MINGW_BIN` 后运行 `python src/scaling/build_ddraw.py`，再运行 `build.bat`。

## 许可证

本项目为非官方工具，发布程序不含游戏本体。游戏及汉化内容归各自权利人所有。游戏标志、背景、角色图标及相关截图不在代码的 MIT 许可范围内。工具代码采用 [MIT 许可证](LICENSE)。

# Voxel Project VR 简体中文汉化补丁

[![Unity](https://img.shields.io/badge/Unity-6%20(Mono)-black?logo=unity)](https://unity.com/)
[![BepInEx](https://img.shields.io/badge/BepInEx-5.4.23.6-blue)](https://github.com/BepInEx/BepInEx)
[![Language](https://img.shields.io/badge/语言-简体中文-red)](#)

为 VR 物理破坏沙盒游戏 **《Voxel Project VR》（体素计划 VR）** 制作的无损外挂式简体中文汉化插件。

---

## 功能特点

- **无损外挂，不修改原游戏文件**：基于 BepInEx 5 + Harmony 在游戏运行时动态替换文本，不改动任何 `.exe`、`.dll` 或 `.assets` 原始文件，随时可一键还原。
- **随游戏自动启动**：安装后直接从 Steam 正常启动游戏即可，无需额外开启任何外部程序。
- **Unity 6 TextMeshPro 中文字体防乱码**：运行时自动加载 Windows 系统中文字体（优先等线 / 微软雅黑 / 黑体）生成动态 SDF Fallback 字体，彻底解决中文显示方块问题。
- **高覆盖率简体中文词典**：内置近千条精确中文词条 + 48 条动态正则规则，覆盖：
  - 主菜单、多人联机房间、创意工坊模组浏览器
  - 全部游戏玩法、画面、音频、性能、平板与 VR 控制设置及详细说明
  - 生成菜单（武器、配件、弹药、近战工具、载具、NPC、玩家皮肤、建筑与家具道具等）
  - 任务模式目标与地图名称、VR 操作指引、载具与多管火箭炮（MLRS）提示
  - Workshop 创意工坊编辑器界面
- **版本更新友好**：仅 Hook Unity 底层文本组件，不直接依赖游戏业务代码，常规游戏更新一般不会导致崩溃。
- **漏翻自动记录**：游戏内遇到未翻译的新英文文本时，自动记录到 `untranslated.txt`，方便社区补充完善。

---

## 目录结构

```text
ChineseLocalization/
├── 安装汉化.bat                          # 一键安装到游戏根目录
├── 卸载汉化.bat                          # 一键彻底卸载，恢复英文原版
├── 使用说明.txt                          # 离线使用说明
├── README.md                             # 项目说明文档
├── Patch/                                # 完整汉化补丁包（含 BepInEx 5.4.23.6）
│   ├── winhttp.dll
│   ├── doorstop_config.ini
│   └── BepInEx/
│       ├── core/
│       └── plugins/VoxelProjectChinese/
│           ├── VoxelProjectChinese.dll   # 汉化插件本体
│           └── translations.json         # 简体中文词典（可随时编辑）
└── Source/                               # 插件源码与构建脚本
    ├── VoxelProjectChinesePlugin.cs
    └── build.ps1
```

---

## 安装方法

### 方式一：一键脚本安装（推荐）
1. 下载本仓库（点击右上角 `Code` -> `Download ZIP` 并解压，或 `git clone`）。
2. 将整个文件夹放到游戏根目录（与 `Voxel Project.exe` 同级，例如 `SteamLibrary\steamapps\common\Voxel Project VR\ChineseLocalization`）。
3. 双击运行 **`安装汉化.bat`**。
4. 直接从 Steam 正常启动游戏即可自动加载中文。

### 方式二：手动安装
将 `Patch/` 文件夹内的全部文件（`winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`BepInEx/`）直接复制到游戏根目录（与 `Voxel Project.exe` 同级）即可。

---

## 卸载方法

- 双击运行 **`卸载汉化.bat`**；
- 或手动删除游戏根目录下的 `winhttp.dll`、`doorstop_config.ini`、`.doorstop_version` 和 `BepInEx` 文件夹，游戏即 100% 恢复原状。

---

## 自定义翻译与补充词条

- **修改翻译**：用记事本或 VS Code 以 **UTF-8** 编码打开：
  `游戏根目录\BepInEx\plugins\VoxelProjectChinese\translations.json`
  修改保存后重启游戏即可生效。
- **补充漏翻**：游戏运行后，未翻译的新英文词条会自动写入：
  `游戏根目录\BepInEx\plugins\VoxelProjectChinese\untranslated.txt`
  欢迎将漏翻词条补充到 `translations.json` 并提交 PR 或 Issue！
- **配置文件**：首次运行游戏后，会在 `BepInEx\config\com.voxelproject.chineseloc.cfg` 生成配置文件，可随时开关汉化、关闭漏翻记录或切换首选字体。

---

## 从源码编译

如果你修改了 `Source/VoxelProjectChinesePlugin.cs`，可以直接使用 PowerShell 重新编译（需要本地有 Visual Studio Build Tools / Roslyn 或 .NET Framework `csc.exe`，并确保本项目位于游戏根目录的子文件夹内）：

```powershell
powershell -ExecutionPolicy Bypass -File ".\Source\build.ps1"
```

编译产物会自动输出至 `Patch\BepInEx\plugins\VoxelProjectChinese\VoxelProjectChinese.dll`。

---

## 致谢与声明

- 依赖开源插件加载器 [BepInEx](https://github.com/BepInEx/BepInEx) 与 [HarmonyX](https://github.com/BepInEx/HarmonyX)。
- 本项目仅供学习交流与改善中文玩家游玩体验，不包含任何游戏本体版权资源。

# BossHP

给《怪物猎人：崛起／曙光》和《怪物猎人：世界／冰原》用的独立 Windows 血条。游戏里每只大型怪物占一行，显示中文名、当前血量、最大血量和剩余百分比。鼠标可以直接穿过血条操作游戏。

## 下载和使用

1. 从 [GitHub Releases](https://github.com/OouHzj/BossHP/releases/latest) 下载 `BossHP-win-x64.zip`，解压，双击 `BossHP.exe`。运行环境为 Windows 10（1607 及以上）或 Windows 11 x64，需 .NET Framework 4.8。无需安装 HunterPie。
2. 打开游戏，选窗口化或无边框窗口模式。进入狩猎后，血条默认显示在右上角。《崛起／曙光》一次最多显示五只大型怪物。
3. **在游戏里按住 Ctrl + Shift，再按方向键（↑ ↓ ← →）移动血条。** 点按可微调，长按可连续移动。村庄里没有大型怪物时，按同样的组合会显示两秒的位置预览。位置自动保存，下次启动继续使用。
4. 要恢复角落布局，右键系统托盘里的 BossHP 图标，在「血条位置」里选一个角落。托盘菜单也可以查看读取状态或退出程序。升级前请先从这里退出旧版，再启动新版。

## 版本范围

程序按具体游戏版本选择内置地址表。更新游戏后，如托盘提示版本未收录，需要对应的新地址表。

| 游戏 | 本版内置的版本 |
| --- | --- |
| 崛起／曙光 | Windows 游戏 EXE 文件版本 3.6.1.1、3.9.0.0、3.9.1.0、10.0.2.0、10.0.3.0、11.0.1.0、11.0.2.0、12.0.0.0、12.0.1.1、13.0.0.0、13.0.0.1、14.0.0.0、15.0.0.0、15.0.1.0、16.0.0.0、16.0.1.0、16.0.1.1、16.0.2.0 |
| 世界／冰原 | 游戏窗口标题括号内的修订号 421652、421740、421810 |

v1.1.0 已编译打包，未进行实机游戏验证。

## 从源码构建

在 Windows 上打开 PowerShell，进入源码目录后运行：

```powershell
.\build.ps1
```

脚本使用系统的 64 位 .NET Framework C# 编译器，生成 `dist/BossHP.exe` 和含许可证的 `dist/BossHP-win-x64.zip`。中文名称和游戏版本数据均已内置，构建和使用均可离线进行。

## 来源和许可

怪物列表、血量读取和游戏版本数据提取自 [HunterPie](https://github.com/HunterPie/HunterPie/tree/27095a846fd75a0cf4b8e2767223381f05e5950f)。BossHP 使用 [Apache-2.0](LICENSE) 开源。简体中文怪物名称来自 [HunterPie/localization](https://github.com/HunterPie/localization/tree/5d2646223e00d98946dcc57a889000f92bd8a8a0)，沿用其 [MIT 许可证](LICENSE-localization.txt)。具体改动和署名见 [NOTICE](NOTICE)。

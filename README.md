# 酒诡助手

《酒鬼女神的酒诡》（PUKEY GODDESS SHOT TRICK）的辅助插件。进游戏后点右上角的酒杯图标打开面板，F8 隐藏 / 显示。

## 功能

- **酒杯**：显示三杯酒的种类和度数、自动翻杯、更改酒的种类和度数、指定梵·醺儿喝哪杯 / 喝两杯
- **酒诡**：加卡删卡、自选使用卡牌等级、使用卡牌无视醉酒度、鼠标停在卡上看效果说明
- **梵诡**：自选添加最多 2 个梵诡、清除当前梵诡
- **醉酒&硬币**：随意调整醉酒度、醉酒度上限和硬币

## 下载与安装

到 [Releases](../../releases) 下载 `jiugui-helper-v1.0.zip`（解压后是「酒诡助手」文件夹）：

1. 解压，关掉游戏
2. 双击「一键安装.exe」，会自动找到 Steam 里的游戏（找不到时手动选游戏文件夹）
3. 从 Steam 启动游戏，约 5 秒后右上角出现酒杯图标就装好了

卸载：关掉游戏，双击「一键卸载.exe」。

## 注意

- 硬币、玩家醉酒度上限、删掉的卡会写进存档，卸载后不会恢复，介意的话先备份存档。
- 插件通过 UE4SS 加载（`dwmapi.dll`），部分杀毒软件可能误报。
- 游戏大版本更新后如果闪退，先运行一键卸载。
- 仅供单机娱乐。

## 源码结构

```
mod/Scripts/main.lua          游戏内脚本（UE4SS Lua）：读写游戏数据、执行面板发来的命令
mod/overlay/BacchusOverlay.cs 悬浮窗面板（C# WinForms）
mod/assets/                   面板用的图片（游戏美术素材，不包含在仓库中）
installer/Setup.cs            一键安装 / 一键卸载（同一份源码）
```

面板和脚本之间通过插件目录里的文本文件通信：面板写 `cmd.txt`，脚本写 `state.txt`、`lists.txt`、`result.txt`。

### 编译

用 Windows 自带的 .NET Framework 4 编译器即可：

```powershell
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /optimize+ /utf8output /codepage:65001 /out:BacchusOverlay.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll mod\overlay\BacchusOverlay.cs
```

`mod/assets/` 里的酒瓶、卡面和图标是游戏的美术素材，版权归游戏方，所以没有放进仓库。缺少这些图片时面板功能完全正常，只是不显示图片。

## 致谢

- [UE4SS](https://github.com/UE4SS-RE/RE-UE4SS)（MIT 许可）：Mod 加载器，安装包内附带 v4.0.0 及其许可文件。
- 本插件由 Claude 制作。

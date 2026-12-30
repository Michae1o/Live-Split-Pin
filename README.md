# Live Split Pin

简体中文 · [English](README.en.md)

**PinSplit** 帮你在玩《空洞骑士》时看清 [LiveSplit](https://livesplit.org/) 计时器。当游戏窗口盖住计时器，助手会把计时器移回游戏上方，键盘焦点留在游戏中。

**[下载 Windows 版](https://github.com/Michae1o/Live-Split-Pin/releases/latest) · [使用说明](packaging/使用说明.txt) · [报告问题](https://github.com/Michae1o/Live-Split-Pin/issues)**

![PinSplit 中文界面，使用示例分段文件](docs/zh-CN.png)

## 为什么不用 LiveSplit 的「始终置顶」？

对很多人来说，那个选项确实够用了。我做 PinSplit 是因为自己单屏跑的时候，LiveSplit 老是被游戏盖住——开了始终置顶也一样，游戏一抢焦点计时器就到后面去了。点它回来又会抢游戏的键盘焦点，跑到一半最怕这个。

PinSplit 就是在游戏位于前台时把计时器保持在游戏上方，且不抢焦点。如果你从来没遇到过这个问题，那就不需要它。

## 开始使用

解压 Release 中的 Windows ZIP，运行 `PinSplit.exe`。需要 Windows、.NET Framework 4.8 和单独安装的桌面版 LiveSplit。升级时先退出旧版助手，LiveSplit 可以保持运行。

| 你现在的情况 | 操作 |
| --- | --- |
| LiveSplit 已经打开 | 确认带绿点的版本，点击「置顶当前窗口」。助手复用已有窗口，保留当前计时表和进度。 |
| 还没有打开计时器 | 浏览或拖入平时使用的 `.lss` 文件，在版本菜单选择 LiveSplit.exe，勾选「同时打开计时器」，再点击「置顶当前窗口」。 |
| 想切换语言 | 点标题栏右侧的 **English** 或 **中文**，按 **F2**，或右键托盘图标。选择立即生效，重启后保留。 |

切换到《空洞骑士》即可。助手只在 `hollow_knight.exe` 位于前台时调整窗口层级。

## 计时表和窗口

- **选表**　点击「最近使用」可以换表。点分段数可以查看各段名称。切换语言会保留表名、分段名和游戏数据。
- **选版本**　不同目录的同名程序会分开列出。选中的版本已运行时，助手优先复用它。已经打开的表要在 LiveSplit 内切换。
- **选布局**　默认使用表内关联的有效本地 `.lsl` 布局。在「启动选项」里可手动覆盖。换表时恢复新表关联的布局。
- **快速启动**　开启「下次直接启动」可跳过选择页。按住 **Shift** 打开可重新选择。检测到多个计时器时会显示选择页。
- **托盘操作**　左键重新打开选择页，右键可暂停、恢复、切换语言或退出。退出助手会保留计时器，关闭计时器会结束助手。

| 快捷键 | 功能 |
| --- | --- |
| Ctrl + O | 选择计时表 |
| Ctrl + P | 添加计时程序 |
| Ctrl + L | 选择布局 |
| F1 / F2 / F5 | 帮助 / 切换语言 / 刷新程序列表 |

## 适用范围

- 如果看不到计时器，先确认选对了窗口、计时器没有最小化、自动置顶没有暂停，再检查游戏和计时器是否使用相同的普通权限。独占全屏可能遮挡桌面窗口，可尝试窗口或无边框模式。
- 主要适配桌面版 LiveSplit。其他带独立窗口的计时器仅支持置顶。浏览器标签页和启动后切换进程的程序可能无法跟随。
- 助手读取表的基本信息，向 LiveSplit 传递文件路径。计时、保存、热键和自动分段由 LiveSplit 管理。助手不写入游戏存档、计时表和布局，不向游戏注入代码。
- 选择记录和语言偏好分别保存在 `%LOCALAPPDATA%\PinSplit\settings.xml` 和 `language.txt`。反馈问题时可遮住截图里的个人路径。

## 核验与构建

发布页提供 `SHA256SUMS.txt`。在下载目录中运行下面的命令，与校验文件里相同文件名一行的值比对。

```powershell
Get-FileHash -Algorithm SHA256 .\PinSplit.exe
```

如果发布页附有 `provenance.json`，还可以用 [GitHub CLI](https://cli.github.com/) 核验文件对应的仓库和构建记录。GitHub 构建来源证明与 Windows Authenticode 签名各自独立。当前 EXE 没有 Authenticode 签名。

```powershell
gh attestation verify .\PinSplit.exe --repo Michae1o/Live-Split-Pin
```

在 Windows 上用 PowerShell 从源码构建。构建脚本使用系统 .NET Framework 编译器。打包脚本会重新编译，检查中英文资源并输出发布文件，目标目录应为空。

```powershell
.\Build.ps1
.\tests\Smoke.ps1
.\Package.ps1
```

程序输出到 `build\PinSplit.exe`，发布文件位于 `dist\`。界面翻译集中在 [Strings.xml](src/Strings.xml)。

## 许可与致谢

本项目使用 [MIT 许可证](LICENSE)。图标在 LiveSplit 原标志上加入白色图钉，相关许可见 [LiveSplit-LICENSE.txt](LiveSplit-LICENSE.txt)。这是独立社区工具，与 Team Cherry 和 LiveSplit 项目没有官方隶属关系。仓库不包含游戏、LiveSplit 程序或玩家的计时记录。

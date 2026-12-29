# RinDesk

**Windows 11 x64 桌面套件** · [下载安装包](https://github.com/murasaki-zero/RinDesk/releases/latest/download/RinDesk-Setup.exe) · [版本记录和校验文件](https://github.com/murasaki-zero/RinDesk/releases) · [使用说明](Source/Kit/使用说明.txt) · [源码构建](BUILD.md)

RinDesk 把程序坞、顶部菜单栏、台前调度和桌面工具放进一个控制台。可以只启用需要的组件，也可以从控制台停用套件或恢复安装前的设置。

## 功能

| 模块 | 可以做什么 |
| --- | --- |
| 程序坞与菜单栏 | 固定应用、悬停放大、聚焦搜索、音乐控制、AI 用量和多屏状态栏 |
| 台前调度 | 用浮动侧栏切换窗口组，按显示器独立管理 |
| 通知与控制中心 | 选择小、中、大组件，拖动排序，并排放置小组件，调节亮度、音量和系统深浅色 |
| 桌面工具 | 分类堆叠、窗口按钮、全屏空间、截图录屏、剪贴板历史、快捷键和指针 |
| 性能面板 | CPU、GPU、内存和磁盘详情，可选本机进程内存历史 |
| 玻璃效果 | 顶栏弹窗支持浅色与深色 D3D11 着色器。打开时采集背景，移动指针时更新边缘折射和高光，静止时不持续绘制 |

## 安装

1. 从 [Releases](https://github.com/murasaki-zero/RinDesk/releases/latest) 下载 **RinDesk-Setup.exe**。GitHub 自动生成的 Source code 压缩包用于查看和构建源码。
2. 如已运行独立版 Muelle、Stage Manager for Windows 或 PageKeyLauncher，请先退出并关闭对应的旧自启动项，避免两套程序同时管理桌面。
3. 用日常 Windows 账户打开安装器，选择组件并安装。安装目录为 `%LOCALAPPDATA%\RinDeskKit`。程序坞、台前调度、键位、鼠标指针和登录启动均可单独配置。
4. 再次打开安装包可进入控制台。卸载时用控制台或 Windows「已安装的应用」恢复备份。建议先导出重要偏好。

安装包未使用代码签名证书。可在下载目录运行下方命令，将结果与同一版本的 [SHA256SUMS.txt](https://github.com/murasaki-zero/RinDesk/releases/latest/download/SHA256SUMS.txt) 比对。

```powershell
Get-FileHash .\RinDesk-Setup.exe -Algorithm SHA256
```

## 常用操作

| 快捷键 | 作用 |
| --- | --- |
| Ctrl + Alt + ← | 通知中心 |
| Alt + Shift + M | 桌面工具设置 |
| Alt + Shift + D | 桌面堆叠 |
| Alt + Shift + 4 / 5 | 区域或窗口截图 |
| Ctrl + Alt + Enter | 进入或退出全屏 |
| Ctrl + F | 聚焦搜索，可能与应用内查找冲突，可在 Muelle 设置中修改 |

## 隐私与兼容性

- 桌面工具会按启用的功能访问本机窗口、通知、剪贴板和屏幕内容。AI 用量与天气等联网功能会访问对应服务，请根据需要在设置中关闭。天气组件默认上海。
- **内存压力历史默认关闭**。需要安装到默认目录的 Python 3.10–3.14 x64，含 Tcl/Tk。开启后在本机记录进程名、PID 和内存占用，通常保留约 14 天。数据库在 `%LOCALAPPDATA%\RinDeskKit\Data\Pressure`，卸载后可自行删除。可选深度分析工具 RAMMap 由用户确认后从微软下载。
- 核心安装包自带 .NET 桌面运行时。设置窗口需要 WebView2。未包含个人配置、账号、历史数据库、私人壁纸或从 macOS 提取的堆叠图标。
- 安装器已做隔离环境下的安装和恢复测试。不同显卡、缩放比例、原生全屏程序和全局快捷键可能影响体验。

## 来源与许可

基于 [Muelle](https://github.com/crafter-station/Muelle) 和 [Stage Manager for Windows](https://github.com/e1roy/stage-manager-for-windows) 的定制版本。感谢两个项目及其依赖的贡献者。RinDesk 是独立项目，与 Apple 或上游项目没有官方隶属关系。

项目贡献采用 [MIT](LICENSE)。第三方代码、图形标识及在线服务依各自条款使用，详见 [第三方声明](THIRD_PARTY_NOTICES.md) 和 [许可证目录](Licenses)。Open-Meteo 免费接口限非商业用途。

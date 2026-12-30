<h1 align="center">RinDesk</h1>

<p align="center">
  在 Windows 11 上，用程序坞启动应用，用台前调度切换窗口组，用顶栏查看系统状态。
</p>

<p align="center">
  <strong><a href="https://github.com/murasaki-zero/RinDesk/releases/latest/download/RinDesk-Setup.exe">下载 Windows x64 安装包</a></strong>
  · <a href="https://github.com/murasaki-zero/RinDesk/releases">版本记录</a>
  · <a href="#install">安装与恢复</a>
  · <a href="Source/Kit/使用说明.txt">使用说明</a>
  · <a href="BUILD.md">源码构建</a>
</p>

![RinDesk 桌面套件，通知中心并排显示天气和内存，下方是世界时钟](docs/screenshots/cover.png)

RinDesk 把桌面工具集中在一个控制台里。你可以只用程序坞和顶栏，也可以打开台前调度、桌面堆叠和快捷键。程序坞、台前调度、键位、鼠标指针和登录启动均可单独配置，控制台也能恢复安装前的设置。

<details>
<summary><strong>主分支新增的桌面交互</strong> · 尚未包含在 v1.0.0 安装包中</summary>

- **独立全屏**　让指针停在要切换的屏幕，按 <kbd>Ctrl + ← / →</kbd> 在该屏桌面与全屏应用间切换。另一屏可以继续播放视频或显示文档。
- **跨屏移动**　悬停或右键单击绿灯，选择目标显示器。已最大化的窗口会在新屏幕继续最大化，普通窗口可以用「还原」回到布局前。全屏窗口移屏后，切换键会跟到新屏幕。
- **呼出程序坞**　在 RinDesk 管理的独立全屏窗口中，把指针停在程序坞所在的屏幕边缘，移开后程序坞会收回。
- **找回全屏应用**　点程序坞中的应用图标，优先切到现有普通窗口。如果只有暂存的全屏窗口，会在原屏幕召回。按住 <kbd>Shift</kbd> 点击仍可另开窗口。
- **桌面堆叠**　悬停在分类图标上滚动，逐项查看文件名和图标。单击会展开到对应页并高亮该项。
- **通知中心**　右键调整尺寸、编辑或移除组件。编辑时可用方向键排序。拖到卡片区外松手或按 <kbd>Esc</kbd> 取消拖动。
- **截图与录屏**　框选时按住空格平移。工具栏选区模式下，方向键移动 1 像素，配合 <kbd>Shift</kbd> 移动 10 像素。工具栏关闭前会记住每块屏幕的选区。
- **控制中心**　移开指针后面板保持打开。点外部、再点入口或按 <kbd>Esc</kbd> 关闭。媒体卡片会显示暂停状态。

| 绿灯布局菜单 · 浅色 | 绿灯布局菜单 · 深色 |
| :---: | :---: |
| ![浅色菜单，支持半屏、四角、居中和填充](docs/screenshots/window-layout-light.png) | ![深色菜单，支持全屏和移到另一块显示器](docs/screenshots/window-layout-dark.png) |

**本屏空间栏**　开启 Mac 键位和独立切换后，在有全屏应用的屏幕按 <kbd>Ctrl + ↑</kbd>，也可以从绿灯菜单打开。点击预览直接切换。拖动桌面或应用卡片，或按 <kbd>Shift + ← / →</kbd> 调整顺序。悬停时点左上角的箭头可以退出全屏，应用会保留。

| 浅色 | 深色 |
| :---: | :---: |
| ![浅色空间栏，桌面位于首位](docs/screenshots/space-strip-light.png) | ![深色空间栏，应用卡片左上角显示退出全屏按钮](docs/screenshots/space-strip-dark.png) |

以上预览使用实际控件和演示背景。空间栏显示缩略图，可能包含网页或文档内容。缩略图仅保存在内存中，后台应用使用上次预览，无法取图时显示示意图。独立全屏使用 Windows 虚拟桌面，当前仅在 Windows 11 内部版本 22631 上启用对应接口。切离全屏应用时，任务视图中可能出现暂存桌面。退出全屏后会清理套件创建且确认空闲的暂存桌面。

</details>

## 桌面一览

以下图片来自 RinDesk 运行界面和组件预览。为保护隐私，部分界面使用演示背景和示例数据。点击图片可以查看大图。

### 从程序坞到顶栏

| 程序坞 · 悬停放大 | 顶栏 · 内存压力 |
| :---: | :---: |
| ![鼠标悬停在 Edge 图标上，邻近图标平滑放大](docs/screenshots/dock.png) | ![顶栏内存压力指示灯和最近 60 秒的用量曲线](docs/screenshots/topbar.png) |
| 固定常用应用，分别调整图标大小和放大幅度。 | 看圆灯判断内存压力，点开百分比查看最近一分钟的变化。 |

顶栏支持多屏显示、聚焦搜索、音乐控制和 AI 用量。浅色和深色弹窗都使用 D3D11 渲染玻璃效果。打开弹窗时采集背景，移动指针时更新边缘折射与高光，静止时停止连续绘制。

### 通知中心与控制中心

| 日常视图 | 编辑组件 | 控制中心 |
| :---: | :---: | :---: |
| ![天气、内存、世界时钟、通知与月历](docs/screenshots/center.png) | ![小中大三档尺寸及添加组件入口](docs/screenshots/widgets.png) | ![控制中心深浅色切换、双屏亮度、音量与媒体按钮](docs/screenshots/control.png) |
| 两个小组件可以并排，月历独占一行。 | 拖动卡片排序，选小、中、大，或从底部添加组件。 | 分别调节主副屏亮度，切换系统深浅色，控制音乐和音量。 |

### 整理文件与窗口

| 桌面堆叠 | 台前调度 |
| :---: | :---: |
| ![按文件类型整理的桌面堆叠和右侧分类图标](docs/screenshots/stacks.png) | ![台前调度侧边栏设置，包含宽度、间距、位置和倾斜角度](docs/screenshots/stage.png) |
| 按类型归拢文稿、图片、文件夹等，点击分类展开。 | 在侧边栏切换窗口组。每块显示器独立管理，可选固定或浮动显示。 |

### 截图与录屏

| 窗口截图 | 区域录屏 |
| :---: | :---: |
| ![截图工具的窗口选择和截取按钮](docs/screenshots/studio-window.png) | ![录制选区及倒计时和鼠标指针选项](docs/screenshots/studio-options.png) |
| 选择整个屏幕、窗口或自定义区域。 | 可设置倒计时和鼠标指针，录制为无声 MP4。 |

<details>
<summary><strong>展开查看桌面设置与剪贴板历史</strong></summary>

| 桌面交互 | 剪贴板历史 |
| :---: | :---: |
| ![窗口按钮、全屏、键位和滚动设置](docs/screenshots/settings.png) | ![剪贴板中的示例文本、图片和文件](docs/screenshots/clipboard.png) |
| 按需启用窗口红绿灯、独立全屏、自然滚动和放大指针。 | 选择条目重新复制，历史记录由 Windows 管理。 |

</details>

### 卡顿排查

先从顶栏打开**性能详情**，查看 CPU、内存和 GPU 占用排行。如果需要在重启后回看卡顿时刻，提前在控制台开启**内存压力历史**。下次打开历史页，选择上次开机记录，点击「压力峰值」或直接点选图表上的时间。

<p align="center">
  <img src="docs/screenshots/metrics.png" alt="实时网速、温度、磁盘和进程排行" width="28%">
  <img src="docs/screenshots/history.png" alt="示例内存压力时间线和选中时刻的进程列表" width="69%">
</p>

<a id="install"></a>
## 安装与恢复

1. 前往 [最新版本](https://github.com/murasaki-zero/RinDesk/releases/latest) 下载 **RinDesk-Setup.exe**。GitHub 自动生成的 Source code 压缩包用于查看和构建源码。
2. 如果正在使用独立版 Muelle、Stage Manager for Windows 或 PageKeyLauncher，请先退出并关闭对应的旧自启动项，避免重复管理桌面。
3. 用日常 Windows 账户运行安装器，选择组件和登录启动选项，点击「一键安装并启动」。默认安装到 `%LOCALAPPDATA%\RinDeskKit`。
4. 再次打开安装包即可进入控制台。卸载前建议导出重要偏好，再通过控制台或 Windows「已安装的应用」卸载并恢复备份。

| 选择组件 | 桌面与交互 | 快捷键 |
| :---: | :---: | :---: |
| ![控制台选择安装组件](docs/screenshots/MainTab.png) | ![调整程序坞图标、动画和多屏菜单栏](docs/screenshots/DeskTab.png) | ![设置 Mac 键位和 F 区快捷键](docs/screenshots/KeyTab.png) |

**安装包尚未签名。** 在下载目录运行以下命令，将输出与同一版本的 [SHA256SUMS.txt](https://github.com/murasaki-zero/RinDesk/releases/latest/download/SHA256SUMS.txt) 比对。

```powershell
Get-FileHash .\RinDesk-Setup.exe -Algorithm SHA256
```

## 常用操作

| 快捷键 | 作用 |
| --- | --- |
| <kbd>Ctrl + Alt + ←</kbd> | 通知中心 |
| <kbd>Alt + Shift + M</kbd> | 桌面工具设置 |
| <kbd>Alt + Shift + D</kbd> | 桌面堆叠 |
| <kbd>Alt + Shift + 4 / 5</kbd> | 区域或窗口截图 |
| <kbd>Ctrl + Alt + Enter</kbd> | 进入或退出全屏 |
| <kbd>Ctrl + F</kbd> | 聚焦搜索，可能与应用内查找冲突，可在 Muelle 设置中修改 |

## 隐私与兼容性

- 桌面工具会按启用的功能访问本机窗口、通知、剪贴板和屏幕内容。AI 用量与天气等联网功能会访问对应服务，请根据需要在设置中关闭。天气组件默认上海。
- **内存压力历史默认关闭**。需要安装到默认目录的 Python 3.10–3.14 x64，含 Tcl/Tk。开启后在本机记录进程名、PID 和内存占用，通常保留约 14 天。数据库在 `%LOCALAPPDATA%\RinDeskKit\Data\Pressure`，卸载后可自行删除。可选深度分析工具 RAMMap 由用户确认后从微软下载。
- 核心安装包自带 .NET 桌面运行时。设置窗口需要 WebView2。未包含个人配置、账号、历史数据库、私人壁纸或从 macOS 提取的堆叠图标。
- 安装器已做隔离环境下的安装和恢复测试。不同显卡、缩放比例、原生全屏程序和全局快捷键可能影响体验。

## 来源与许可

基于 [Muelle](https://github.com/crafter-station/Muelle) 和 [Stage Manager for Windows](https://github.com/e1roy/stage-manager-for-windows) 的定制版本。感谢两个项目及其依赖的贡献者。RinDesk 是独立项目，与 Apple 或上游项目没有官方隶属关系。

项目贡献采用 [MIT](LICENSE)。第三方代码、图形标识及在线服务依各自条款使用，详见 [第三方声明](THIRD_PARTY_NOTICES.md) 和 [许可证目录](Licenses)。Open-Meteo 免费接口限非商业用途。

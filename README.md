<h1 align="center">RinDesk</h1>

<p align="center">
  Windows 11 x64 桌面套件 · 独立全屏与多屏切换 · 玻璃质感的程序坞与顶栏
</p>

<p align="center">
  <strong><a href="https://github.com/murasaki-zero/RinDesk/releases/latest/download/RinDesk-Setup.exe">下载 Windows x64 安装包</a></strong>
  · <a href="https://github.com/murasaki-zero/RinDesk/releases/tag/v1.1.0">v1.1.0 更新说明</a>
  · <a href="#install">安装与恢复</a>
  · <a href="#spaces">双屏入门</a>
  · <a href="#keys">快捷键</a>
  · <a href="#faq">常见问题</a>
  · <a href="Source/Kit/使用说明.txt">使用说明</a>
  · <a href="BUILD.md">源码构建</a>
</p>

![RinDesk 桌面套件，通知中心并排显示天气和内存，下方是世界时钟](docs/screenshots/cover.png)

RinDesk 把桌面工具集中在一个控制台里。你可以只用程序坞和顶栏，也可以打开台前调度、桌面堆叠和快捷键。程序坞、台前调度、键位、鼠标指针和登录启动均可单独配置，控制台也能恢复安装前的设置。

> [!IMPORTANT]
> **独立全屏和空间栏目前仅支持 Windows 11 内部版本 22631。** 按 <kbd>Win + R</kbd>，输入 <code>winver</code> 查看版本。其他内部版本的虚拟桌面接口尚未适配。已有 v1.0.0 的用户请先阅读[升级步骤](#upgrade)。

## v1.1.0 有什么变化

| 使用场景 | 这版可以怎么做 |
| --- | --- |
| 主屏写文档，副屏开几个浏览器窗口 | 在副屏打开空间栏，直接选窗口，或拖动预览调整切换顺序。主屏文档保留原位。 |
| 想全屏看网页，又想保留竖排标签 | 用窗口绿灯进入全屏。仍可按浏览器自己的 <kbd>F11</kbd> 隐藏工具栏。 |
| 全屏时用快捷键呼出聊天软件 | 普通应用主窗口获得焦点后，该屏回到普通桌面。原全屏应用留在空间栏里。 |
| 全屏窗口从列表消失 | RinDesk 会核对窗口与桌面的归属，修复可确认的异常记录，重新接通空间栏和程序坞。 |

<a id="spaces"></a>
## 双屏入门

按 <kbd>Alt + Shift + M</kbd> 打开桌面设置，启用「窗口红绿灯」「每块屏幕独立切换」和「Mac 键位」。如果希望保留 Windows 键位，也可以从绿灯菜单进入「本屏空间栏」。

1. **把一个应用放进全屏空间。** 将窗口移到副屏，单击绿灯。再次单击退出。全屏时把指针移到屏幕左上角即可找回红绿灯。
2. **回到副屏桌面。** 指针留在副屏，按 <kbd>Ctrl + ←</kbd>。打开第二个应用，同样点绿灯进入全屏。
3. **选择与排序。** 按 <kbd>Ctrl + ↑</kbd> 查看这一屏的桌面和两个应用。点击预览直接切换，或用左右键选择、回车确认。按 <kbd>Esc</kbd> 取消。

### 窗口布局与跨屏移动

- **独立全屏**　让指针停在要切换的屏幕，按 <kbd>Ctrl + ← / →</kbd> 在该屏桌面与全屏应用间切换。另一屏可以继续播放视频或显示文档。
- **跨屏移动**　悬停或右键单击绿灯，选择目标显示器。已最大化的窗口会在新屏幕继续最大化，普通窗口可以用「还原」回到布局前。全屏窗口移屏后，切换键会跟到新屏幕。
- **呼出程序坞**　在 RinDesk 管理的独立全屏窗口中，把指针停在程序坞所在的屏幕边缘，移开后程序坞会收回。
- **找回全屏应用**　点程序坞中的应用图标，优先切到现有普通窗口。如果只有暂存的全屏窗口，会在原屏幕召回。按住 <kbd>Shift</kbd> 点击仍可另开窗口。
- **平铺与还原**　悬停绿灯约半秒，选择半屏、四角、居中或填充。连续平铺后点「还原」可回到首次布局前的位置。按住右 <kbd>Alt</kbd> 单击绿灯可最大化或还原。

| 绿灯布局菜单 · 浅色 | 绿灯布局菜单 · 深色 |
| :---: | :---: |
| ![浅色菜单，支持半屏、四角、居中和填充](docs/screenshots/window-layout-light.png) | ![深色菜单，支持全屏和移到另一块显示器](docs/screenshots/window-layout-dark.png) |

### 本屏空间栏

按 <kbd>Ctrl + ↑</kbd>，用窗口里的内容辨认要切换的空间。同一个应用打开多个全屏窗口时，每个窗口都有自己的卡片。点击缩略图切换，悬停后点左上角的箭头可退出全屏并保留窗口。

**浅色 · 当前选中项目笔记**

![浅色空间栏，依次显示桌面、笔记正文、数据报表和代码窗口](docs/screenshots/space-strip-light.png)

**深色 · 当前选中代码编辑器**

![深色空间栏，代码窗口的缩略图带有蓝色边框](docs/screenshots/space-strip-dark.png)

直接拖动卡片，或按 <kbd>Shift + ← / →</kbd> 调整顺序。桌面卡片也可以移动。按 <kbd>Ctrl + ← / →</kbd> 会沿新顺序切换。

> 上图用示例窗口和演示数据展示空间栏。后台窗口通常显示上次可见的画面，缩略图仅缓存在内存中。受保护的窗口或不支持抓取的应用可能没有预览。共享屏幕时请留意网页和文档内容。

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

在通知中心点「编辑」添加组件，或右键卡片调整尺寸。编辑时可以用方向键排序。拖出卡片区松手或按 <kbd>Esc</kbd> 可取消拖动。控制中心移开指针后保持打开，点面板外部或按 <kbd>Esc</kbd> 关闭。

### 整理文件与窗口

| 桌面堆叠 | 台前调度 |
| :---: | :---: |
| ![按文件类型整理的桌面堆叠和右侧分类图标](docs/screenshots/stacks.png) | ![台前调度侧边栏设置，包含宽度、间距、位置和倾斜角度](docs/screenshots/stage.png) |
| 按类型归拢文稿、图片、文件夹等，点击分类展开。 | 在侧边栏切换窗口组。每块显示器独立管理，可选固定或浮动显示。 |

在分类图标上滚动鼠标滚轮，逐项预览文件名和图标。单击会展开到对应页并高亮该文件。堆叠只改变显示方式，关闭后文件仍在原来的位置。

### 截图与录屏

| 窗口截图 | 区域录屏 |
| :---: | :---: |
| ![截图工具的窗口选择和截取按钮](docs/screenshots/studio-window.png) | ![录制选区及倒计时和鼠标指针选项](docs/screenshots/studio-options.png) |
| 选择整个屏幕、窗口或自定义区域。 | 可设置倒计时和鼠标指针，录制为无声 MP4。 |

框选时按住空格可以平移选区。工具栏处于选区模式时，用方向键移动 1 像素，按住 <kbd>Shift</kbd> 移动 10 像素。工具栏关闭前会分别记住各屏选区。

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

### 首次安装

1. 前往 [最新版本](https://github.com/murasaki-zero/RinDesk/releases/latest) 下载 **RinDesk-Setup.exe**。GitHub 自动生成的 Source code 压缩包用于查看和构建源码。
2. 如果正在使用独立版 Muelle、Stage Manager for Windows 或 PageKeyLauncher，请先退出并关闭对应的旧自启动项，避免重复管理桌面。
3. 用日常 Windows 账户运行安装器，选择组件和登录启动选项，点击「一键安装并启动」。默认安装到 `%LOCALAPPDATA%\RinDeskKit`。
4. 关闭控制台后，已启用组件继续运行。要修改配置，请打开桌面的「RinDesk 控制台」，调整后点「保存并应用」。若只想补齐没有运行的组件，双击「RinDesk 一键启动」。

| 选择组件 | 桌面与交互 | 快捷键 |
| :---: | :---: | :---: |
| ![控制台选择安装组件](docs/screenshots/MainTab.png) | ![调整程序坞图标、动画和多屏菜单栏](docs/screenshots/DeskTab.png) | ![设置 Mac 键位和 F 区快捷键](docs/screenshots/KeyTab.png) |

**安装包尚未签名。** 在下载目录运行以下命令，将输出与同一版本的 [SHA256SUMS.txt](https://github.com/murasaki-zero/RinDesk/releases/latest/download/SHA256SUMS.txt) 比对。

```powershell
Get-FileHash .\RinDesk-Setup.exe -Algorithm SHA256
```

<a id="upgrade"></a>
### 从 v1.0.0 升级

**已有安装记录时，双击安装包会打开已安装的控制台，不会覆盖升级。** 建议先结束录屏、退出独立全屏并保存手头工作。

1. 在旧版控制台点击「导出偏好」，将文件存到安装目录外。记下需要重新配置的固定应用和快捷键目标。
2. 从旧版控制台卸载并恢复，或关闭控制台后从 Windows「设置 → 应用 → 已安装的应用」卸载 RinDesk。请保留 `%LOCALAPPDATA%\RinDeskKit\Original`，让卸载程序读取安装前的备份。
3. 运行 [v1.1.0 安装包](https://github.com/murasaki-zero/RinDesk/releases/download/v1.1.0/RinDesk-Setup.exe)，点击「载入偏好」，检查组件与按键后再安装。已完成安装时，载入后点「保存并应用」。
4. 打开控制台，确认右上角显示 **1.1.0**。偏好文件只迁移主要开关、尺寸与动画参数。固定应用、按键程序路径、账号和使用历史需要单独处理。

### 停止、卸载与回退

临时停止组件会保留设置。要重新登录后也不自动运行，请先关掉登录启动并保存。完整卸载会恢复安装前备份的 Muelle、桌面工具和台前调度配置，移除套件创建的快捷方式。若需回退，请先卸载当前版本，再从 [v1.0.0 发布页](https://github.com/murasaki-zero/RinDesk/releases/tag/v1.0.0) 下载旧安装包。

<a id="keys"></a>
## 常用操作

| 快捷键 | 作用 |
| --- | --- |
| <kbd>Ctrl + Alt + ←</kbd> | 通知中心 |
| <kbd>Alt + Shift + M</kbd> | 桌面工具设置 |
| <kbd>Alt + Shift + D</kbd> | 桌面堆叠 |
| <kbd>Alt + Shift + V</kbd> | 剪贴板历史 |
| <kbd>Alt + Shift + 4</kbd> | 快速框选截图 |
| <kbd>Alt + Shift + 5</kbd> | 截图与录屏工具栏，录制中再次按下可停止 |
| <kbd>Ctrl + Alt + Enter</kbd> | 进入或退出全屏，注册冲突时使用 <kbd>Ctrl + Alt + Shift + F</kbd> |
| <kbd>Ctrl + ← / →</kbd> | 在指针所在屏幕切换独立空间 |
| <kbd>Ctrl + ↑</kbd> | 打开本屏空间栏，需要 Mac 键位和这块屏幕有独立全屏应用 |
| <kbd>Shift + ← / →</kbd> | 空间栏打开时，移动选中的卡片 |
| <kbd>Alt + 反引号</kbd> | 切换 Mac 与 Windows 键位，左 Alt 对应常用 Command 组合，右 Alt 支持按词移动 |
| <kbd>Ctrl + F</kbd> | 聚焦搜索，可能与应用内查找冲突，可在 Muelle 设置中修改 |

启用「F 区与翻页键」后，可以将 <kbd>F1</kbd>、<kbd>F2</kbd>、<kbd>F3</kbd>、<kbd>PageUp</kbd> 和 <kbd>PageDown</kbd> 分配给本机程序。在控制台「快捷键」页选择程序或清空目标。找不到程序或组合键已被占用时，该项不会接管按键。

<a id="faq"></a>
## 常见问题

<details open>
<summary><strong>全屏窗口不见了，怎么找回来？</strong></summary>

1. 把指针移回应用原先所在的显示器，按 <kbd>Ctrl + ↑</kbd> 查看预览，或点程序坞图标。若该应用另有普通窗口，程序坞可能先激活普通窗口。
2. 等待几秒再试。RinDesk 会比对窗口身份、所在屏幕和虚拟桌面，修复能确认的归属错误。旧版记录缺少来源时，只有原桌面空闲、当前屏幕有同一进程的对应窗口等条件持续满足，才会自动重新关联。
3. 仍找不到时，先处理应用的弹窗，再按 <kbd>Alt + Shift + M</kbd>，点击「恢复窗口」。这会尝试退出受管窗口的全屏状态。若应用进程已经结束，请使用应用自身的会话恢复功能。

切离独立全屏时，RinDesk 会把窗口放到临时虚拟桌面。任务视图中可能因此多出桌面。请先用空间栏或「恢复窗口」取回应用，再整理虚拟桌面。退出全屏后会清理套件创建且确认空闲的暂存桌面。

</details>

<details>
<summary><strong>为什么 Ctrl + ↑ 打开了 Windows 任务视图？</strong></summary>

检查系统内部版本、指针所在屏幕和「每块屏幕独立切换」「Mac 键位」「本屏空间栏」三个开关。先用绿灯进入一次全屏。没有独立全屏应用时，原快捷键仍然可用。游戏独占全屏和浏览器自行进入的 F11 全屏不由空间栏接管。

</details>

<details>
<summary><strong>为什么唤起聊天软件后看不到全屏网页了？</strong></summary>

普通应用主窗口获得焦点时，RinDesk 会切回该应用所在屏幕的普通桌面，避免聊天窗口覆盖全屏网页。用 <kbd>Ctrl + ← / →</kbd> 切回网页即可。若想保留 Chrome 竖排标签，请在桌面设置开启「全屏保留浏览器标签栏」，退出后再用绿灯进入全屏。

</details>

<details>
<summary><strong>重启后，为什么没有上次卡顿的记录？</strong></summary>

确认已提前开启「内存压力历史」，桌面工具正在运行，本机安装了兼容的 Python 和 Tcl/Tk。记录只从启用后开始。实时内存圆灯可以独立使用。

</details>

## 隐私与兼容性

- 桌面工具会按启用的功能访问本机窗口、通知、剪贴板和屏幕内容。AI 用量与天气等联网功能会访问对应服务，请根据需要在设置中关闭。天气组件默认上海。
- **内存压力历史默认关闭**。需要安装到默认目录的 Python 3.10–3.14 x64，含 Tcl/Tk。开启后在本机记录进程名、PID 和内存占用，通常保留约 14 天。数据库在 `%LOCALAPPDATA%\RinDeskKit\Data\Pressure`，卸载后可自行删除。可选深度分析工具 RAMMap 由用户确认后从微软下载。
- 核心安装包自带 .NET 桌面运行时。设置窗口需要 WebView2。未包含个人配置、账号、历史数据库、私人壁纸或从 macOS 提取的堆叠图标。
- 安装器已做隔离环境下的安装和恢复测试。不同显卡、缩放比例、原生全屏程序和全局快捷键可能影响体验。

## 来源与许可

基于 [Muelle](https://github.com/crafter-station/Muelle) 和 [Stage Manager for Windows](https://github.com/e1roy/stage-manager-for-windows) 的定制版本。感谢两个项目及其依赖的贡献者。RinDesk 是独立项目，与 Apple 或上游项目没有官方隶属关系。

项目贡献采用 [MIT](LICENSE)。第三方代码、图形标识及在线服务依各自条款使用，详见 [第三方声明](THIRD_PARTY_NOTICES.md) 和 [许可证目录](Licenses)。Open-Meteo 免费接口限非商业用途。

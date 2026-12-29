# Windows x64 构建

使用 Windows 11 x64、PowerShell 7.2+、Visual Studio C++ 生成工具及 Windows SDK 10.0.26100、.NET 10 SDK、.NET Framework 4.8、Rust stable MSVC、Go 1.27.3 或更高版本和 Python 3.13。构建工具需要能访问 Cargo、NuGet 和 Go 的依赖源。首次编译需预留数 GB 空间。

## 生成安装包

从 [Muelle v0.1.40](https://github.com/crafter-station/Muelle/releases/tag/v0.1.40) 获取原版 Windows x64 设置程序。此处使用安装后的 `muelle-settings.exe`，不要传入上游安装器。脚本会核对原件的 SHA-256。构建动作不需要运行 Muelle。

```powershell
pwsh -File .\Build.ps1 -SettingsExe "$env:LOCALAPPDATA\Programs\Muelle\muelle-settings.exe"
```

脚本在仓库旁边创建时间戳目录，编译台前调度、DesktopTools、快捷键、内存分析、控制台和 Dock，附带运行时及许可文件，生成 RinDesk-Setup.exe 与 SHA256SUMS.txt。安装器通过嵌入清单核对每个文件。最后自动运行 `--lab`，在临时目录测试配置、快捷方式、回滚和卸载。此测试不启动真实桌面组件。

## 源码导航

- `Source/Kit` 包含 WPF 控制台、安装器、打包工具、独立按键程序、指针生成器和按需内存分析。
- `Source/Muelle/apps/dock/src/menubar` 包含顶栏和着色器。编译时嵌入已提交的 CSO。修改 HLSL 后在该目录用 Windows SDK 开发者命令行重新生成。
- `Source/Muelle/apps/dock/DesktopTools` 和 `Source/Pressure` 包含桌面组件及内存历史。调试历史记录器时必须提供父进程 PID，进程结束后记录器退出。
- `Source/Stage` 是台前调度 Go 模块。用 `go test ./...` 运行上游及定制测试。
- `Defaults`、`Cursors`、`Licenses` 是随包资源。不要用个人 AppData 目录覆盖它们。

```powershell
fxc /O3 /Ges /T vs_4_0 /E vs /Fo day-vs.cso day.hlsl
fxc /O3 /Ges /T ps_4_0 /E ps /Fo day-ps.cso day.hlsl
fxc /O3 /Ges /T ps_4_0 /E ps /Fo night-ps.cso night.hlsl
```

## 设置程序

发行包复用上游 0.1.40 的设置程序。仓库保留了同版本的 React 和 Tauri 源码，位于 `Source/Muelle/apps/settings`。这里的 Cargo 工作区仅编译定制 Dock，未包含上游在线图库的全尺寸 JPEG。

要单独构建设置程序，请另取 [上游 v0.1.40 工作区](https://github.com/crafter-station/Muelle/tree/v0.1.40)，保留其根 Cargo.toml 和 Cargo.lock，将本项目的 apps/settings 目录覆盖到相应位置。在 apps/settings 下安装 pnpm 依赖，执行 `pnpm install --frozen-lockfile` 和 `pnpm build`，然后从上游根目录执行 `cargo build --release -p muelle-settings`。自编译二进制不会匹配原版哈希，如需自行发版请先审查并更新 Build.ps1 的固定校验值。

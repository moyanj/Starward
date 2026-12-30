# Starward.Linux 重构计划

## 目标与边界

把当前分支整理成**独立维护的 Linux-only Starward**。本计划针对源码、项目结构和测试；不讨论发布流程，也不要求保留向 Windows 上游回灌的兼容结构。

- 保留 Starward 的游戏发现/安装、主页、账号、游戏记录、抽卡、游玩时长、截图、设置等产品业务；上游来源本身不是删除理由。
- 删除 Linux 产品明确不支持的 Windows 专属功能及其死代码：自动更新/Setup 自更新、Starward 手柄增强、HDR/Win2D 桌面组件、Win32 HWND 专有行为。
- 目标是 Linux 代码只有一条实际实现路径；清理 `OperatingSystem.IsWindows()`、`#if WINDOWS`、Windows-only 依赖和仅供 Windows 路径使用的辅助类型。Uno/WinUI 命名空间中被 Uno/Linux 实现的跨平台控件不因名字含 `Windows` 而机械删除。
- 不把普通单向 XAML converter 的 `ConvertBack()` 未实现当成产品缺陷；按实际调用路径和页面入口评估。
- 云游戏功能暂不在本计划中判定为范围外；保留现状，待产品范围另行确认。

## 当前工作区保护

编写本计划时工作区已有未提交改动，后续执行前必须保留并先检查其意图：

- `Starward.slnx`
- `src/Starward/Features/Background/AppBackground.cs`
- `src/Starward/Features/Background/AppBackground.xaml`
- `src/Starward/Features/Background/BackgroundService.cs`
- `src/Starward/Starward.csproj`
- `tools/linux/UnoMediaPlayerPatch/`

这些改动涉及 Uno/Linux 媒体播放器与背景视频探索。本计划不覆盖、不回滚、不重写它们。阶段 0 先检查 diff 和补丁目的，再以这些文件的当前工作区版本为基线；媒体补丁若验证有效，应先定型并保留，再继续收敛背景代码。

## 阶段 0：建立安全基线与引用清单

**目的：** 确认当前可用版本和已有未提交媒体工作，避免整理时误删运行功能。

### 文件

- `src/Starward/Starward.csproj`：记录当前所有显式 `Compile`、`Page`、`Remove`、PackageReference、ProjectReference 和自定义 Target。
- `Starward.slnx`：确认 Linux 主项目、测试项目和仍被引用的库项目；保留工作区当前改动。
- `src/Starward/Program.cs`、`src/Starward/App.xaml`、`src/Starward/App.xaml.cs`：记录启动到主窗口的实际调用链。
- `src/Starward/AppConfig.Common.cs`、`src/Starward/AppConfig.Configuration.cs`、`src/Starward/AppConfig.Setting.cs`、`src/Starward/AppConfig.ServiceProvider.cs`：盘点配置字段和服务注册引用。
- `tests/Starward.Platform.Tests/Program.cs`、`tests/Starward.Settings.Tests/Program.cs`、`tests/Starward.Runtime.Tests/Program.cs`、`tests/Starward.GameInstall.Linux.Tests/Program.cs`、`tests/Starward.ImageConversion.Tests/Program.cs`：记录当前回归入口。
- `tools/linux/starward-linux-host-smoke.sh` 及现有 Linux 探针：记录启动、单实例、数据根、页面和媒体验证入口。

### 产出/门槛

- 为每个准备移除的页面、服务、设置项生成“引用者 → DI/导航入口 → XAML 资源 → 测试”的闭包清单。
- 留存当前可运行基线：Linux Release 构建、现有测试、隔离数据目录下 host smoke、主页/安装/截图等已用功能的最小回归证据。
- 对阶段 0 工作区改动只做审阅，不通过 checkout/reset 或覆盖式编辑处理。

## 阶段 1：删除明确范围外产品功能

**原则：** 先撤掉用户入口和服务注册，再删除仅服务该功能的代码/资源/依赖；共享模型只有在引用闭包证明不再需要后才删除。每个小组单独构建和回归。

### 1A. 自动更新与 Setup 自更新

Linux 自动更新不属于产品支持范围。删除的是 Linux 应用里的自动更新入口/下载/安装实现，不是所有名为 `Update` 的业务数据，也不顺手删除日志上传或版本元数据共用类型。

- 项目纳入与资源：`src/Starward/Starward.csproj` 不再纳入 `Features/Update/UpdateWindow.xaml(.cs)`、`UpdateService.cs`、`SetupService.cs`；`LogUploadService` 与日志上传模型仍纳入。
- 页面和入口：`src/Starward/Features/Update/UpdateWindow.xaml`、`UpdateWindow.xaml.cs`、`UpdateService.cs`、`SetupService.cs`；检查 `App.xaml.cs`、`AppConfig.ServiceProvider.cs`、`MainView.xaml(.cs)`、`Setting` 页面和更新消息/命令对它们的引用。
- 启动器及模型：搜索 `src/Starward/Features/Update/` 内其余文件的引用；只删除专用于 Setup 更新的差分下载/安装链。`src/Starward.Setup.Core/`、`Starward.Setup.Core.csproj` 以及 `AppConfig.Setting.cs` 的 `InstallType` 等共享类型先做依赖审计，不能仅因名称含 Setup 就整库删除。
- 测试：确认没有 Linux 测试依赖 updater；若有，删除 updater 专属测试/fixture，不删共享数据库和配置回归。

**完成条件：** Linux 主 UI 不出现检查/下载/安装更新入口，启动流程不注册或调用 updater；游戏资源下载、预下载、补丁更新不受影响。

### 1B. Starward 手柄增强

- 项目条目：`src/Starward/Starward.csproj` 不编译 Gamepad 设置 code-behind 或 XAML。
- 设置实现/页面：`src/Starward/Features/Setting/GamepadControlSetting.cs`、`GamepadControlSetting.xaml`，以及 `src/Starward/Features/Setting/GamepadControlSetting.xaml.cs`（确认其目前被 Remove/不纳入后再决定删除）。
- 导航/设置字段：`SettingPage.xaml(.cs)` 已移除该页导航入口；`AppConfig.Setting.cs` 中旧配置字段暂时保留以兼容用户数据，不再从 Linux UI 读写。
- Windows 专属输入实现：`src/Starward/Features/GamepadControl/` 下 `GamepadController.cs`、`SimulateInputTipsWindow.xaml(.cs)` 未纳入 Linux 项目且无 Linux 调用方；物理删除另行确认。
- 项目依赖：清理仅供 GameInput/手柄 Windows API 使用的包或服务注册；先用引用搜索证明无其他消费者。

**完成条件：** 设置和导航不再展示不可用的 Starward 手柄增强；游戏本身通过 Wine/Proton/Steam Input 使用手柄的能力不被干扰。

### 1C. HDR、Win2D 与桌面组件

- Linux 项目清单：`src/Starward/Starward.csproj` 确认未纳入 HDR dialog、Win2D painter 和 Windows 桌面组件；保持不纳入，不用扫描把它们重新引入。
- HDR UI/逻辑：从 `src/Starward/Features/GameSetting/GameSettingPage.xaml`、`GameSettingPage.xaml.cs` 移除 HDR 控件、命令和状态；从 `src/Starward/Features/GameLauncher/GameLauncherSettingDialog.xaml`、`GameLauncherSettingDialog.xaml.cs` 移除仅属于 Starward HDR 开关/能力检测的 UI 与分支。
- HDR 设置数据：审计并清理 `src/Starward/AppConfig.Setting.cs`、`src/Starward/Features/GameSetting/GameSettingService.cs` 中 `EnableGenshinHDR` 等只服务 Starward HDR 的字段/方法。若它们与游戏配置文件中原有字段共用，保留底层通用配置读写，但不提供 Starward HDR 控制入口。
- Windows 桌面组件：检查 `src/Starward/Features/Widget/`、`src/Starward/Features/GamepadControl/`、`src/Starward/Features/GameSetting/GenshinHDRLuminanceSettingDialog.xaml(.cs)` 和相关资源；依赖 Win2D 的桌面窗口/绘图代码在无引用后从 Linux-only 分支删除。Widget 数据/API 服务若被便笺或页面复用则保留。
- 依赖：从 `src/Starward/Starward.csproj` 移除仅服务被删除控件的 Win2D/Windows 图形包（若目前没有显式引用则无需操作）。

**完成条件：** Linux 设置/游戏配置中不显示 Starward HDR 功能；Linux 项目没有被移除的 HDR/Win2D 窗口或绘制类型依赖；游戏/驱动/桌面自己的 HDR 能力不被拦截。

### 1D. Win32 HWND 专有能力

- 边界入口：`src/Starward/Helpers/XamlRootExtension.cs` 的 `GetWindowHandle()` 已移除；仅剩引用位于 `.csproj` 明确排除的 Windows code-behind 文件，不属于 Linux 编译路径。
- 相关调用方重点：`src/Starward/Features/Setting/HotkeySetting.xaml(.cs)`、`ScreenshotSetting.xaml(.cs)`、`src/Starward/Features/Setting/HotkeyManager.cs`、`src/Starward/Features/Screenshot/ScreenCaptureContext.cs`、`ScreenCaptureService.cs`、`ScreenCaptureHelper.cs`、`ScreenCaptureInfoWindow.xaml(.cs)`、`ImageViewWindow.xaml(.cs)`、`ImageViewWindow2.xaml.cs`。
- 只移除依赖 HWND 的 Linux 不支持功能（如 Windows 全局热键、窗口捕获/原生窗口操作）；保留已改用 Linux desktop capture 的全屏截图、图片查看/编辑、截图文件管理。
- Windows 专属辅助文件 `src/Starward/Features/RPC/NamedPipesConnectionFactory.cs`、`src/Starward/Features/Setting/HotkeyManager.cs` 等只有在引用闭包确认无 Linux 共享用途后才删除。

**完成条件：** Linux 产品无 HWND 获取入口和依赖它的编译调用；不影响 Uno/Linux 主窗口、截图文件浏览及 Linux 桌面截图。`GetWindowHandle()` 已删除，两个残留文本调用仅存在于 Linux 项目排除的 Windows code-behind 中。

## 阶段 2：收敛成 Linux-only 平台底座

阶段 1 清除范围外入口后，再清除平台双实现分支。目标是让 Linux 生产路径在编译时唯一确定，不保留永远不可触发的 Windows 路径。

### 应用入口、配置和依赖注入

- `src/Starward/Program.cs`：保留 Linux Uno/X11 宿主和 RPC 子进程参数解析；清理 Windows 启动/Apartment/平台 fallback。X11/XWayland 现状保持，Wayland 是否切换作为独立验收，不混入清理。
- `src/Starward/App.xaml`、`src/Starward/App.xaml.cs`：保留当前已验证的启动、SQLite、单实例、MainWindow 和异常日志流程；删掉 updater/Windows 资源分支及不再使用的启动代码。
- `App.xaml.cs` 启动只通过 `AppConfig.UserDataFolder` 设置 SQLite 与游戏文件数据库根目录；移除重复的显式 `SetDatabase` 调用，数据库路径的现有初始化语义不变。
- `RpcRunner.cs` 子进程同样通过 `AppConfig.UserDataFolder` 初始化两个数据库；删除 setter 之后的重复初始化调用，保留 Unix socket、认证与父进程生命周期逻辑。
- `RpcService.cs` 的 Linux Unix-socket runtime fallback 直接用 libc `getuid` 并设置用户私有目录权限；移除 Linux 主项目中永远不可达的 Windows/非 Linux fallback。
- `GameSettingPage.xaml.cs` 的分辨率候选列表直接使用 Linux Uno `XamlRoot` 尺寸和既有 1920×1080 初始布局回退；移除仅供 Windows `DisplayArea.GetFromWindowId` 的条件分支。
- Linux DI 注册逐项对照上游 `AppConfig.ServiceProvider.cs` 与当前项目实际纳入的页面；恢复 `LauncherConfigSettingDialog` 仍依赖的 `HoYoPlayBetaClient` 注册。未纳入 Linux 项目的账号切换 UI/Registry 服务继续保留上游源码，不接入 Linux DI。
- `AppConfig.Configuration.cs` 的 XDG data/cache/config base directory 仅接受非空绝对环境变量；为空、未设置或相对值时回退到用户 home 下标准目录，并由 Settings 测试覆盖空/相对变量情形。
- 对照上游 `LoadConfiguration` 启动调用后，Linux 启动在创建主窗口前恢复配置文件中的语言；空语言恢复系统 UI culture，非法 culture 回退系统语言，并由 Settings 测试覆盖显式语言与跟随系统。
- 恢复上游配置中的 `UserDataFolder` 启动行为：无 `--data-dir` 时优先加载配置的用户目录（相对值按配置文件目录解析），显式 CLI 目录优先级最高；清除配置后回退 XDG 默认根。Settings 测试覆盖相对配置路径和 CLI 覆盖。
- `src/Starward/AppConfig.Common.cs`、`src/Starward/AppConfig.Configuration.cs`、`src/Starward/AppConfig.Setting.cs`：在上游已有 partial 文件内收敛为 Linux 唯一配置实现，删除 Windows 注册表、安装位置和 HWND 相关 dead path；保留设置 schema 与用户数据兼容，不新增平行 AppConfig 文件。
- `src/Starward/AppConfig.ServiceProvider.cs`：移除 Windows-only 服务注册，按 Linux 唯一实现重排 DI；游戏 HTTP、数据库、安装和记录服务保持注入。
- `src/Starward/Starward.csproj`：在上游项目文件原位移除 Windows-only PackageReference/编译项；保留 Uno/WinUI 跨平台 API 所需依赖。当前用户加入的 `MediaPlayerElement` feature 与 `PatchUnoX11MediaPlayer` 目标必须单独验证并保留有效行为。
- `Vanara.Core` 与 `Vanara.PInvoke.Kernel32` 已从 Linux 主项目移除；`LauncherConfigView` 的文件身份/遍历已改用 `FileSystemAdapter`，其余仍未纳入或条件编译的 Windows 源码不再通过项目依赖污染 Linux 构建。
- `Starward.slnx`：仅移除 Linux 应用不再引用的 Windows Launcher/Setup 项目；保持当前工作区已删除 Setup 项的改动，不覆盖其他 solution 改动。

### 窗口、桌面、文件和运行时

- `src/Starward/Features/WindowBase.cs`、`Features/ViewHost/MainWindow.cs`、`Features/ViewHost/MainWindow.xaml(.cs)`：统一为已用的 Uno/Linux 窗口行为，去掉 Windows HWND、Windowing/Win32 双分支；不扩大为重写窗口业务。
- `src/Starward/Features/X11WindowPlacement.cs`、`src/Starward/Helpers/XamlRootExtension.cs`：只保留 Linux 后端可实现的坐标/缩放/激活能力；删除 `GetWindowHandle` 和无调用的窗口扩展。
- `src/Starward/App.xaml.cs`：直接承载单实例 Unix socket IPC 和启动激活流程；不另设平台 helper 文件。
- `src/Starward/AppConfig.Configuration.cs`：直接承载 XDG 数据根解析、隔离数据根安全校验和路径初始化；不另设 `XdgDataRoot.cs`。
- `src/Starward/Helpers/FileDialogHelper.cs`：承载 Linux `xdg-open` 文件/目录打开行为并保留现有 picker API；不另设 `DesktopUriOpener.cs`，不修改系统 MIME 设置。
- `src/Starward/Helpers/DriveHelper.cs`、`GPUInfoHelper.cs`：只保留 Linux 实际消费的盘符/挂载/GPU 查询；移除 Windows 注册表、DirectX/驱动枚举路径。若 GPU helper 无 Linux 消费者则删除调用入口，不制造替代值。
- `src/Starward/Features/RPC/RpcService.cs`、`RpcRunner.cs`：仅 Unix domain socket、每用户 socket 权限、进程启动/认证；删除 Windows named pipe factory/条件分支。保留 gRPC service contract 与安装业务。
- 游戏运行时接线仍是后续阶段；`RuntimeLauncher`、`RuntimeConfigStore` 尚未接入产品，按用户决定不保留这两个独立文件。重新实现前须先在既有 `GameLauncherService.cs` 与配置/设置文件中确定完整端到端设计，不以孤立测试类型或未接线 helper 计作完成功能。
- `src/Starward.GameInstall/FileSystemAdapter.cs`、`Helper.cs`、`Service/HardLinkService.cs`、`HotUpdate/CutscenePathHelper.cs` 与 `Starward.GameInstall.csproj`：保留已经兼容 Linux 的游戏安装/路径/硬链接实现；删除 Windows-only fallback 和不再需要的 Vanara 依赖，但只在引用扫描证明可删后做。

## 阶段 3：保留业务模块，清理 Windows 分支

此阶段不重写 Starward 产品业务；按文件移除编译不可达的 Windows 分支和死依赖，保持 Linux 已有 UI/数据行为。

### 游戏选择、安装和设置

- `src/Starward/Features/GameSelector/FindGamesDialog.xaml.cs`、`LauncherConfigView.xaml.cs`、`GameEntryService.cs`、`PinnedGameIcon.cs`：保留 Linux 路径扫描、安装目录与图标逻辑；清理 Windows 注册表/盘符枚举分支。
- `LauncherConfigView.xaml.cs` 游戏资源占用扫描现已只使用 `Starward.GameInstall.FileSystemAdapter` 的 Linux 文件身份/枚举实现；移除 Kernel32 目录查询、volume identity 的 Windows 分支和 `Vanara.PInvoke` 引用。Release 构建验证通过。
- `Features/Setting/AdvancedSetting.xaml.cs` 的数据迁移现只保留 Linux 文件复制路径，删除不可达的 Windows 硬链接、注册表写入和 no-op 分支；迁移目录、数据库备份、取消和冲突行为保持。Release 构建验证通过。
- `src/Starward/Features/GameSetting/GameSettingPage.xaml(.cs)`、`GameSettingService.cs`：保留上游 Windows 游戏注册表读写实现，不删除、不改写其语义；Linux 暂不支持依赖游戏注册表的画质、分辨率、语音等设置，UI 明确提示且不触发读写。旧 Linux per-game JSON fallback 代码仅注释保留、当前关闭，禁止创建 JSON 或静默替代注册表；后续接入 Wine 注册表时再恢复 Linux 支持。Starward HDR UI/写入入口已移除。
- `src/Starward/Features/GameInstall/CutsceneResourceWindow.xaml(.cs)`、`InstallGameDialog.xaml(.cs)`、`PreDownloadDialog.xaml(.cs)`、`PreMerge/`：保留 Linux 已在用的安装/资源路径和任务进度；删 Windows-only 文件对话框、盘符和启动后更新逻辑。
- `src/Starward/Features/GameLauncher/StartGameButton.xaml(.cs)`、`GameLauncherPage.xaml(.cs)`、`GameLauncherSettingDialog.xaml(.cs)`、`GameNoticeService.cs`、`GameNoticeWindow.xaml(.cs)`、`GameBannerAndPost.xaml(.cs)`：保留页面/公告/启动交互；将服务实现收敛到 Linux，移除 Windows Registry、Windowing、系统通知分支。云游戏入口暂不删除。
- `GameNoticeService.cs` 目前保留 Windows 注册表回退，Linux 运行路径使用 Starward SQLite 设置；游戏账号注册表相关上游实现保留，Linux 暂不改写注册表读取，后续随 Wine 注册表接入处理。
- 星布谷地“解除鼠标边界限制”依赖 Win32 `ClipCursor`，Linux 实现原先只是 no-op；Linux 设置入口、绑定和启动后调用已移除，旧 `FreePlanetClipCursor` 配置键暂留以兼容已有用户设置。

### 截图、背景、图像和桌面服务

- `src/Starward/Features/Screenshot/ScreenshotPage.xaml(.cs)`、`ScreenshotFolderManageDialog.xaml(.cs)`、`ScreenshotItem.cs`、`ScreenshotHelper.cs`、`LinuxDesktopCapture.cs`、`ImageViewWindow2.cs`、`ImageViewWindow2.xaml`、`ImageBatchConvertWindow.xaml(.cs)`：保留 Linux capture、文件管理、查看、转换；移除仅 Windows 的捕获窗口和 Win2D 实现。逐项明确全屏截图与窗口截图边界。
- `ScreenshotFolderManageDialog.xaml.cs` 打开截图目录已收敛为 Linux `xdg-open` 路径；不再编译保留 Windows `Launcher.LaunchFolderPathAsync` 分支。Release 构建验证通过。
- `src/Starward/Controls/CachedImage.cs`、`ScreenshotItemsPanel.cs`、`WrapLayout.cs`、`src/Starward/Features/Codec/ImageLoader.cs`、`ImageBatchConverter.cs`、`LinuxImageDocument.cs`：保留当前 Linux 已用缓存/解码/布局路径，去掉 Windows-only codec 分支；不重写页面调用方。
- `src/Starward/Features/Background/AppBackground.cs`、`AppBackground.xaml`、`BackgroundService.cs`、`BackgroundViewPage.xaml(.cs)`、`BackgroundViewWindow.xaml(.cs)`、`BackgroundSwitcher.xaml(.cs)`、`BackgroundFileItem.cs`：先整合用户当前的 MediaPlayerElement/Uno patch 工作，再决定 Linux 视频后端的最终实现；共享图片背景、下载、切换逻辑保持。已明确不支持 HDR/Win2D 的图形组件不进入背景模块。
- `src/Starward/Features/Passport/WindowsDeviceFpService.cs`、`PassportService.cs`、`HypLoginWindow.xaml(.cs)`：在上游既有服务文件原位实现 Linux 指纹并保留共用 Passport API/登录 UI；不要新增平行 `LinuxDeviceFpService.cs`。
- `src/Starward/Features/UrlProtocol/UrlProtocolService.cs`、`src/Starward/Helpers/ClipboardHelper.cs`、`InAppToast.cs`、`PointerCursor.cs`：逐个清理 Windows-only native fallback；保留 Uno/Linux 可用的外链、剪贴板、toast、cursor 路径。不可用的系统托盘/全局热键不伪造能力。

### 记录和通用业务

- `src/Starward/Features/GameRecord/`、`Features/Gacha/`、`Features/PlayTime/`、`Features/SelfQuery/`、`src/Starward.Core/`、`src/Starward.Language/`：原则上保持业务代码；仅删除引用闭包确认只服务于范围外窗口/API 的类型。
- 遇到 WinUI/Windows.* 类型时先判断是否为 Uno 在 Linux 后端提供的跨平台 API；只有真实依赖 Win32/WinRT/Win2D 的 API 才移除或替换。
- `src/Starward/Features/CloudGame/` 和 cloud game gacha 页面暂时保留；在范围决策明确前不做目录级删除。

## 阶段 4：删除双平台死代码并调整项目扫描

这是最后阶段，不在功能入口和真实调用链仍变化时提前做。

### 候选 Windows-only 死文件

以下文件/目录先按阶段 1–3 的调用闭包验证，再删除 Linux-only 分支里不再有价值的副本；若仍被 Linux 页面直接引用，先移除引用或替换调用，不能只删文件：

- `src/Starward/Features/RPC/NamedPipesConnectionFactory.cs`。
- `src/Starward/Features/Passport/WindowsDeviceFpService.cs`。
- `src/Starward/Features/Setting/HotkeyManager.cs`、`HotkeyInput.xaml(.cs)`、`GamepadControl/GamepadController.cs`、`SimulateInputTipsWindow.xaml(.cs)`（范围外功能及引用者清理后）。
- `src/Starward/Features/Screenshot/ScreenCaptureContext.cs`、`ScreenCaptureService.cs`、`ScreenCaptureHelper.cs`、`ScreenCaptureInfoWindow.xaml(.cs)` 中仅供 Windows 原生窗口捕获的部分；共享截图模型/文件管理不得误删。
- `src/Starward/Features/Widget/` 与 `GenshinHDRLuminanceSettingDialog.xaml(.cs)` 中依赖 Windows 桌面组件/Win2D 的代码（共享便笺数据代码有消费者时保留）。
- 更新/Setup 阶段 1 已确认无 Linux 产品用途的实现文件。
- `src/Starward/Starward.csproj` 中被移除功能的依赖和资源项。

### 扫描策略

1. 删除并清理范围外代码后，在临时 MSBuild property/分支提交中分别启用 `.cs` 扫描与 `.xaml` 扫描，先收集新增文件列表，不立即切换默认。
2. 将扫描项限制在 `src/Starward` Linux 产品源码根；`bin/`、`obj/`、探针、生成文件必须排除。平台启动/数据路径/桌面打开行为直接位于既有 App、AppConfig 和 FileDialogHelper 文件；不保留 `src/Starward.Linux/`、`Platform/Linux/` 或 `Runtime/` 平行目录。
3. 对新增扫描的文件逐项分类：需要纳入的 Linux 功能、明确范围外应删除的死代码、暂留但不编译的历史代码。完成分类和 XAML 资源闭包后才移除 `EnableDefaultCompileItems=false`、`DefaultItemExcludes` 和手写数百项 `Compile`/`Page` 清单。
4. 删除 `Page Remove`/`Compile Remove` 只在对应文件/功能已从产品边界移除后进行；不能用宽泛排除吞掉尚支持的文件，也不能因某个页面暂时编译失败就把用户功能当垃圾删除。
5. 最终通过 `dotnet msbuild ... -getItem:Compile,Page` 或等价清单检查，确认每个期望源码仅出现一次、所有必要 XAML 与 code-behind 匹配、无 Windows-only 文件意外进入构建。

## 阶段 5：按风险执行与验收

每个 PR/提交只做一个模块组：**断开入口 → 删除/收敛实现 → 静态引用检查 → build → 相关测试 → Linux smoke**。不把所有删除堆成一个大提交。

|批次|范围|最低验收|
|---|---|---|
|A|自动更新/Setup 入口剔除|启动、设置导航、游戏安装/预下载测试；无 updater 服务注册|
|B|手柄增强/HDR/Win2D UI 剔除|设置页 XAML 编译；范围外入口不可达；通用游戏设置回归|
|C|HWND-only 热键/窗口捕获死代码|平台/截图测试；Linux desktop capture、截图查看仍工作|
|D|启动/配置/窗口/RPC Linux-only 收敛|Platform、Settings、Runtime 测试；单实例、重启、Unix socket smoke|
|E|游戏安装与运行时接线|GameInstall/Runtime 测试；导入、安装/预下载、启动/退出、游玩时间关联验证|
|F|图像/背景/文件/公告收敛|ImageConversion、缓存和隔离 Xvfb smoke；图片背景/当前媒体播放器工作区改动专门回归|
|G|源码清单扫描|新增 Compile/Page 集合审阅、全 Release build、全 Linux 测试和 host smoke|

## 全局完成条件

- Linux-only 主项目不再包含 Windows 构建/运行路径，也不依赖为 Windows 原生功能保留的包、项目或代码。
- 自动更新/Setup 自更新、Starward 手柄增强、HDR/Win2D 桌面组件、Win32 HWND 专有能力没有 Linux UI 入口或待移植占位；范围外不等于游戏或桌面本身对应能力被禁用。
- 支持的游戏、安装、记录、抽卡、设置、截图、公告和背景功能保持现有 Linux 行为；已确认的部分实现限制清楚反馈，而非无声空操作。
- 手写项目清单被可审计扫描规则替代；扫描不会纳入历史 Windows-only 源码，也没有 XAML/code-behind 重复生成。
- 每次批次具备对应测试/运行证据；不以静态 build 代替实际 UI、媒体、桌面服务或游戏进程验证。

## 明确不做

- 不为了减少 upstream diff 而恢复双平台架构或 Windows 构建。
- 不整体重写 Starward.Core、游戏安装、抽卡、记录、主页等仍有产品价值的业务。
- 不在未确认产品决策前删除云游戏、托盘、系统通知或其他仅“可能不支持”的功能。
- 不覆盖本计划编写时已有的工作区改动；不把它们与后续清理混入同一批次。

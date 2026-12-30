# Starward Linux 验证记录

[路线图](../ROADMAP.md) · [依赖扫描与源码定位](AUDIT.md) · [Linux 主应用入口](APP.md) · [当前兼容清单](#组合主页与兼容清单) · [串行回归](#串行回归)

## 2026-12-25 · Phase 0 进行中

- 基线 7970990，分支 linux。已获取 main 提交历史，基线可追溯 1331 次提交。部分克隆按需下载旧树和文件。
- SDK 11.0.101 Linux x64 已按微软发布元数据校验 SHA-512，私有工具链位于 .git/phase0。系统 .NET 9 保持原样。
- Starward.Core 和 Starward.Language 在 Linux 上 Release 构建通过，各 0 警告、0 错误。构建不证明注册表路径和游戏 API 在 Linux 正常工作。
- 750 个源文件及项目文件已扫描，89 个 XAML 均可被 XML 解析器读取。分类表仅用于复查。GameLauncherPage 有 29 个绑定及多个自定义控件，StartGameButton 有 45 个绑定、动画图标和独立资源字典。
- 验证顺序为 GameButtonStyle → StartGameButton → GameBannerAndPost → GameLauncherPage → MainWindow 与 App 集成。样式探针单独计数，首轮五个原版文件尚未完成显示验收。没有同版本 Windows 基准截图，暂不计算复用率。

## 重现方法

在仓库根目录执行。系统 SDK 满足 global.json 时可将下列包装命令换成 dotnet。私有 SDK 取自[微软 11.0 发布清单](https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/11.0/releases.json)中的 11.0.101 linux-x64，校验通过后解压至 .git/phase0/dotnet。

```bash
rtk proxy uv venv .git/phase0/venv
rtk proxy uv run --no-project --python .git/phase0/venv/bin/python python tools/linux/audit.py > .git/phase0/audit.md
# 只比较生成段；后面的「主页运行链与副作用边界」是人工复核，不可用重定向覆盖。
rtk proxy cmp -n "$(rtk proxy wc -c < .git/phase0/audit.md)" .git/phase0/audit.md docs/linux/AUDIT.md
rtk proxy bash tools/linux/dotnet-local.sh build src/Starward.Core -c Release
rtk proxy bash tools/linux/dotnet-local.sh build src/Starward.Language -c Release
rtk proxy bash tools/linux/dotnet-local.sh build src/Starward.GameInstall -c Release
rtk proxy bash tools/linux/dotnet-local.sh build tools/linux/UnoProbe -c Release
```

## Linux 运行层参考版本

|来源|已核对内容|
|---|---|
|[原神启动器](https://github.com/an-anime-team/an-anime-game-launcher/blob/c8f6496/Cargo.lock)|SDK 1.36.13、游戏核心 1.39.6|
|[星铁启动器](https://github.com/an-anime-team/the-honkers-railway-launcher/blob/f3a0b5a/Cargo.lock)|SDK 1.36.11、游戏核心 1.39.5|
|[共享 SDK](https://github.com/an-anime-team/anime-launcher-sdk/blob/bec9b38/Cargo.toml)|1.38.3，GPL-3.0-or-later，依赖游戏核心 1.41.2|
|[游戏核心](https://github.com/an-anime-team/anime-game-core/tree/6f9ffac)|与现有安装器存在职责重叠，暂未接入|
|[wincompatlib](https://crates.io/crates/wincompatlib/0.7.7)|两个启动器锁定 0.7.7，发布包标注 MIT。仍需核查维护状态、功能与分发依赖|

下一轮需验证标准外部 Runner 的启动与进程管理，比较独立引入 Rust 组件的维护成本。当前未引入其他启动器代码，也未改变现有游戏环境。

## 2026-12-25 · 首次 Uno 实测通过

Uno.Sdk 7.0.22 对应 Uno 7.0.65，net11.0-desktop Release 构建 0 警告、0 错误。通过项目链接加载上游 GameButtonStyle.xaml，未复制或改写字典。Xvfb 1024×640 下已查看 [中文截图](zh-CN.png) 和 [英文截图](en-US.png)。仅设置 LANG 时首次看到英文，显式指定 Lang.Culture 后两种语言均匹配上游资源。

测试使用普通 Button、原版样式和原版语言库。尚未验证完整 StartGameButton 的事件、进度、图标和动画，也未验证真实桌面缩放或硬件加速。下一步单独测试原始 StartGameButton.xaml 的编译及资源依赖，记录无法直接共享的项。

需要 Xvfb、xvfb-run 和 ImageMagick 的 import。每次输出到独立的 .git/phase0/probe.* 目录，脚本只截取新建虚拟显示器。脚本验证加载事件和文本，图像需另行检查。

```bash
rtk proxy bash tools/linux/probe.sh zh-CN
rtk proxy bash tools/linux/probe.sh en-US
```

## 2026-12-25 · 原版 StartGameButton 交互

当前 probe.sh 已取代首次样式探针。另需 xdotool 和 ImageMagick 7 的 magick。继续运行上面的两条 probe.sh 命令。脚本先构建安装程序集，再构建 UnoProbe，在新建的 Xvfb 内点击主按钮和设置按钮。输出目录保留 window.log、四张原图和裁剪拼图 states.png。点击坐标和截图区域仅适用于该脚本的显示尺寸与缩放。

[中文四态](button-zh.png) · [英文四态](button-en.png)。从左到右、从上到下为启动、运行中悬停、更新中、更新悬停。两种语言均已检查图像，启动和运行中文本、设置命令、进度值及两类 Popup.Opened 均有日志断言。观察到每种弹窗在一次脚本流程中记录两次 Opened，尚未确定是否有重复开启动画。设置齿轮可见，动画细节待核对。

- 原样链接 StartGameButton.xaml、代码隐藏文件、GameButtonStyle、GameState、转换器和 GameInstallProgressDisplay。宿主提供主题资源与测试命令。点击主按钮模拟运行中，点击齿轮模拟更新进度，未调用实际设置页、游戏、网络或安装服务。
- Starward.GameInstall 仍为 net11.0-windows，Release 构建 0 错误。探针使用其中的进度对象和枚举。重新编译探针时出现 136 条 CA1416 平台警告，未屏蔽。增量构建可能跳过编译。此结果不能证明安装器兼容 Linux。
- Windows 同版本对照、动态背景下的模糊和阴影、硬件加速、缩放和桌面环境矩阵尚未验收。保留原样式截图作历史证据。

## 2026-12-25 · 主页依赖分层编译

已在 UnoProbe 中加入可选的 HomeAudit.targets。先运行一次常规探针，确保 DLL 和 NuGet 还原完成。下列诊断命令在当前基线上预期编译失败。不要将其作为发行构建或运行入口。

```bash
rtk proxy bash tools/linux/dotnet-local.sh build tools/linux/UnoProbe -c Release --no-restore -p:HomeAudit=Banner
rtk proxy bash tools/linux/dotnet-local.sh build tools/linux/UnoProbe -c Release --no-restore -p:HomeAudit=Home
```

- Banner 仅在按钮探针基础上加入原版 GameBannerAndPost、CachedImage、PointerCursor、消息和公告分组类型。得到 4 条 UXAML0001、2 条 CS0234、4 条 CS0246。首个 XAML 问题是 CachedImage 的基类 ImageEx 无法解析。另缺 Background、Codec、Vanara 和 GameNoticeService 等引用。需要单独处理公告窗口关闭事件中调用的 User32.SetForegroundWindow。
- [Scighost.WinUI 0.1.0](https://api.nuget.org/v3-flatcontainer/scighost.winui/0.1.0/scighost.winui.nuspec) 依赖组只列出 net8.0-windows10.0.19041 和 WindowsAppSDK。优先在隔离工程验证公告图片所需的 Source、Stretch、点击、缓存与异步加载，保留上游 XAML。替代图片组件需另记适配成本。
- [Animations](https://api.nuget.org/v3-flatcontainer/communitytoolkit.winui.animations/8.2.251219/communitytoolkit.winui.animations.nuspec) 和 [Behaviors](https://api.nuget.org/v3-flatcontainer/communitytoolkit.winui.behaviors/8.2.251219/communitytoolkit.winui.behaviors.nuspec) 的 8.2.251219 包存在 net9.0 依赖组，含 Uno 依赖。尚未实测这些包在当前宿主中的阴影与交互效果。
- Home 另外链接 GameLauncherPage、MainWindow、MainView、PageBase、WindowBase 及主页子控件。仍使用探针 App。上游 App 的 AppLifecycle、数据库、托盘与账号服务未在此进程初始化。编译错误有依赖缺失和级联错误，数量不等于独立不兼容项数。
- 首次主页编译记录 106 条错误。在诊断目标中对齐上游 AllowUnsafeBlocks 后得到 101 条错误，含 41 条 UXAML0001、18 条 CS0234、42 条 CS0246。主要缺项包括 ImageEx、AttachedDropShadow、Interaction、AppBackground、LauncherConfigView、GameSwitcher、Vanara 窗口类型和业务服务。下一步应分别测试工具包引用与图片适配，避免同时替换多个组件后无法归因。

## 2026-12-25 · 切换至 Uno 6

当前 Linux 探针固定 Uno.Sdk 6.7.59，实际还原及运行清单为 Uno.WinUI 6.7.462。保留 SDK 11.0.101 和 net11.0-desktop。项目直接引用上游同版本 CommunityToolkit.WinUI.Animations、Behaviors 8.2.251219，传递引用 Extensions 8.2.251219 和 Uno.Microsoft.Xaml.Behaviors.Interactivity.WinUI 3.0.3。没有编译下载到私有缓存的 Toolkit 源文件。

- Uno 7 上加入工具包时，Home 诊断从 101 条降至 96 条，但独立编译原版 PreDownloadButton 出现 22 条 CS0012 / CS1503，涉及旧 Uno 程序集与 AttachedDropShadow。参见 [Uno 程序集更名说明](https://github.com/unoplatform/uno/blob/7.0.65/specs/058-winrt-assembly-rename/spec.md)。
- Uno 6 下同一控件与启动按钮共同构建成功，0 错误。182 条警告均为 CA1416，涉及 Windows 安装程序集。预下载按钮已由 Home 诊断目标移入常规探针。上述主页错误数仅属 Uno 7 历史记录，未在 Uno 6 验收完整主页。
- 运行前述两条 probe.sh 命令复现。Xvfb 下点击预下载，移出再悬停，检查模拟下载 42% 及进度浮层，点击暂停。继续执行原启动按钮回归。脚本等待两个按钮绘制以避免首帧空白，并输出 states.png 和 predownload.png。

|语言|启动按钮|预下载按钮|
|---|---|---|
|中文|[启动、运行、更新和悬停](uno6-states-zh.png)|[初始、下载悬停和暂停](uno6-predownload-zh.png)|
|英文|[启动、运行、更新和悬停](uno6-states-en.png)|[初始、下载悬停和暂停](uno6-predownload-en.png)|

两种语言均通过交互断言并已人工查看截图。原版 XAML 和控件代码未改动。该轮宿主将 SegoeFluentIcons 映射到 Uno Fluent 字体，悬停暂停图标 U+E62E 显示不正确。黑色背景不足以验证阴影视觉效果。弹窗仍可观察到重复 Opened 事件。尚未触发实际下载、游戏或设置页。

## 2026-12-26 · 原版公告 XAML 离线展示

新增隔离的 BannerProbe：直接链接上游 `GameBannerAndPost.xaml`，用 Starward.Assets 0.7.2 内的图片和模拟横幅/资讯数据，在 Xvfb 下完成中文、英文构建与加载。历史截图只包含控件区域：[中文](banner-zh.png)、[英文](banner-en.png)。首次静态基线的运行日志断言 `Banner probe loaded: banners=1, groups=1`；本节后续动态回归已替换为两组横幅和公告数据。

首次静态基线只验收原版 XAML 的编译及静态显示，不能计作完整上游控件通过：为越过 net8.0-windows 的 Scighost.WinUI.ImageEx 依赖，探针用 [CachedImage 适配器](../../tools/linux/UnoProbe/BannerProbe.cs#L13-L46)替代图片缓存控件，并用无操作 PointerCursor 和代码隐藏适配器提供 x:Bind/事件入口。为支持主页所需的圆角，当前实现为 Border 包含 Image，仅接受 `ms-appx:///Assets/Image/` 下的包内图片。仍未加载或运行原版 `GameBannerAndPost.xaml.cs`，原版网络获取、缓存、5 秒轮播定时器、公告窗口、通知状态及点击跳转仍未验证。

Uno 6 构建为 0 错误；首次完整增量编译有 186 条警告，其中包括 Uno0001 对 `UIElement.OpacityTransition`、`ScalarTransition` 和 `UIElement.IsRightTapEnabled` 的未实现提示，以及共用探针中 Windows 安装程序集的 CA1416。该结果说明原版布局能由 Uno 编译并显示，不代表动画、右键行为或阴影效果等效。

### 动态绑定回归（离线探针，不是原版业务代码）

本轮将 BannerProbe 的模拟视图模型调整为原版同样的 `List<GameBanner>` / `List<GamePostGroup>` 属性替换方式，并通过通知属性在 XAML 加载后先选中第二张横幅，再替换横幅和公告列表，最后替换为空列表。中英文两次 Xvfb 回归都通过：初始 `banners=2, groups=2`，选中索引切到 1，替换后 `banners=1, groups=1`，新图片 `ms-appx:///Assets/Image/icon_zzz.jpg` 收到 Source 变化且解码事件触发，空数据替换到 `0/0`。

探针最初尝试 `ObservableCollection.Clear/Add` 时，Uno 6 Pivot 报 `System.ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'index')`，栈在 `Microsoft.UI.Xaml.Controls.Pivot.SynchronizeSelectedItem()`。该集合变异不是上游控件采用的刷新方式；切换为上游代码实际使用的 List 属性整体替换后，两种语言都通过。此结果只证明数据属性替换、Pivot/XAML 更新和包内图像解码，不证明真实 HoYoPlay 网络请求、ImageEx 缓存/异步取消/错误清理、原版计时器/悬停暂停、messenger 生命周期、公告 WebView 窗口或 Windows 视觉等价。

```bash
rtk proxy bash tools/linux/banner-probe.sh zh-CN
rtk proxy bash tools/linux/banner-probe.sh en-US
```

每次脚本输出写入独立的 `.git/phase0/banner.*` 目录。另以未适配上游代码运行 `HomeAudit=Banner` 对照构建，按预期失败：Uno `UXAML0001 Unable to resolve ImageEx`，并缺 `Scighost`、`Starward.Features.Background/Codec`、`Vanara` 等引用；确认没有探针与原版类型重名。原始日志仅保存在 `.git/phase0/uno6-banner-diagnostic.log`，不纳入版本控制。此对照确认目前只能复用公告 XAML 展示层，不能直接复用原控件及服务代码。

```bash
rtk proxy bash tools/linux/dotnet-local.sh build tools/linux/UnoProbe -c Release --no-restore -p:HomeAudit=Banner
```

该命令预期以非零退出，日志中包含上述依赖错误。

同一隔离项目的 `HomeAudit=Home` 代表性视图集合对照也已运行并按预期失败：除 `ImageEx` 外，`MainView.xaml(19,10)` 找不到 `AppBackground`；首个错误还来自 `DailyNoteButton.xaml`。未出现探针与原版类型重名。日志仅保存在 `.git/phase0/uno6-home-diagnostic.log`。这组页面未组合真实 AppServices、GameSelector 或 Passport 等完整主页依赖，且 XAML 解析先失败；因此不声称完整主页业务/交互兼容，须后续继续逐层解除真实服务及平台依赖。

```bash
rtk proxy bash tools/linux/dotnet-local.sh build tools/linux/UnoProbe -c Release --no-restore -p:HomeAudit=Home
```

该命令同样预期非零退出；不触及用户安装、数据库或配置。

## 2026-12-26 · 主界面启动链静态边界审查

追加源码级调用链审查，未启动原版 `App`/`MainWindow`，也未连接用户现有数据库、Passport、安装目录或缓存。启动路径会先检查 Windows Registry/安装形态并读取配置；之后 `MainView` 会读取 pin 游戏与 Passport 状态，Passport session 验证可联网并更新账号记录；`AppBackground` 会拉取背景元数据并写 cache；`GameLauncherPage` 加载会读取本地安装状态并查询版本/更新元数据。这些路径说明 HomeAudit 的失败不是仅补一个 XAML 类型即可安全运行完整主页。

逐文件证据、范围和后续边界见[主页运行链与副作用边界](AUDIT.md#主页运行链与副作用边界)。后续测试需继续使用独立配置/数据库/cache 和静态模型；实际游戏操作、账号登录及现有 Starward 数据迁移仍不在本阶段授权内。

## 组合主页与兼容清单

2026-12-26，Starward 0.19.6 / Uno.Sdk 6.7.59 / Uno.WinUI 6.7.462 / .NET 11，Xvfb 1024×640、100%。[中文主页](mainview-zh.png) · [英文主页](mainview-en.png) · [模拟账号浮层对照](mainview-accounts.png)。这是独立 Uno 窗口，不是 Windows `MainWindow`。未修改 `src` 下的上游文件。

|首轮对象|实际验证|尚未验证或阻塞|
|---|---|---|
|App|只做源码和依赖审查；运行的是 [UnoProbe.App](../../tools/linux/UnoProbe/App.xaml.cs)|原版启动、注册表、单实例、配置、托盘、数据库和服务容器未加载|
|MainWindow|`Home` 对照包含原版窗口，但编译失败；组合探针只承载原版 `MainView.xaml`|Windows `WindowBase`、HWND、标题栏、WTS 及窗口消息未适配|
|GameLauncherPage|原版 XAML、`PageBase` 和 `Frame` 导航通过；固定星铁、原神两个游戏往返，切回时重新绑定|[离线页面代码](../../tools/linux/UnoProbe/LauncherProbe.cs)替代真实加载、版本检查和命令；无安装、启动或进程检测|
|StartGameButton|原版 XAML、代码隐藏和字典在中英文下响应模拟启动、更新、悬停和进度|实际命令未接入；弹窗重复 `Opened`、动画和阴影待对照|
|GameBannerAndPost|原版 XAML 用静态数据绘制一张横幅和一组公告；点击横幅仅记录事件|原版代码隐藏与 `CachedImage` 在 `Banner` 对照中仍因 `ImageEx` 等依赖无法构建|

组合探针另链接 `GameSwitcher`、`PlayTimeButton`、`PreDownloadButton` 的原版 XAML，及 `GameButtonStyle` 和 `CompactCheckBoxStyle` 资源。只有 `StartGameButton` 和 `PreDownloadButton` 保留原版代码隐藏；其他视图的代码隐藏由探针提供。[游戏切换与账号适配](../../tools/linux/UnoProbe/MainViewProbe.cs)使用上游 `PinnedGameIcon`、`PassportUserInfoModel` 和一个虚构账号，登录开关只回写内存。时长固定为 `12h 34m`，不统计进程。未验证拖动排序、启动器配置、背景切换、云游戏、便笺、区服和外部链接。

### 运行结果与限制

- 两种语言均验证了横幅点击、账号浮层打开/开关回写/关闭、模拟启动文案、`hkrpg_cn → hk4e_cn → hkrpg_cn` 导航。脚本要求首个游戏的加载事件出现两次，公告共加载三次，避免把旧日志误判为切回成功。
- 背景在构造时赋值会报 `X11DisplayInformationExtension couldn't find a X11XamlRootHost.`。改为在 `Image.Loaded` 后载入上游包内默认图，等待 `ImageOpened`、背景与横幅区域有图像细节以及按钮区连续两帧一致。用截图区域签名和 OCR 复核了中英文背景、横幅及启动文案。这些检查只能排除部分空白帧和绑定错误，不能证明像素还原。
- 组合模式一次完整编译为 194 条警告、0 错误；`CA1416` 来自仅面向 Windows 的安装模型，`Uno0001` 涉及 `OpacityTransition`、`ScalarTransition`、`IsTapEnabled` 和 `IsRightTapEnabled`。增量构建可能跳过编译。鼠标点击有响应不代表这些属性均有实现。
- 2026-12-26 清理了 Banner/Home 编译基线中的干扰：两种模式不再编译[原版 PointerCursor](../../src/Starward/Helpers/PointerCursor.cs#L7-L28)，仅加入 [PointerCursorProbe](../../tools/linux/UnoProbe/PointerCursorProbe.cs#L1-L23) 保持附加属性形状，不调用 native cursor。五模式 `Compile` 项检查确认它只进入 Banner/Home。新的预期失败不再包含 `CS0260`；真正指针行为仍未验证，静态 XAML/事件通过不代表光标可用。
- 只读复核已确认原版 Banner 真实代码隐藏不可当作无副作用控件：字段初始化即获取日志、HoYoPlay 与公告服务，Loaded 会查询游戏内容/公告提醒；点击会唤起外链或创建带 HWND 的公告窗口。缓存 miss 会调用 HoYoPlay 客户端；提醒查询会从记录或注册表找 UID。详情和精确源码位置见[公告边界审查](AUDIT.md#主页运行链与副作用边界)。
- **阶段判断**：保留 Uno 6 作为下一轮探针基线。首轮仍有宿主未运行、视图使用替身和同版本 Windows 视觉样本缺失，不统计复用率。尚未验收硬件加速、多屏缩放、主题、动态背景、WebView2 和真实桌面输入。

### 串行回归

2026-12-26 最终回归：五种编译项检查通过；`Banner`、`Home` 均按预期构建失败，未运行。三种运行探针的中文、英文共六组均通过，串行命令退出码为 0。

修复 PointerCursor 编译对照后又串行复跑六组，全部通过；`check-home-audit.sh` 也退出 0。新 Banner 对照构建失败时记录 10 条诊断，Home 记录 96 条（其中有级联错误）；均无 `CS0260`、重复类型或默认项泄漏。Banner 仍报告 `ImageEx`、Scighost/Background/Codec、Vanara、`GameNoticeService` 缺失；Home 还报告 `AppBackground` 等主页业务依赖缺失。两组错误数不等于独立阻塞数。私有日志位于 `.git/phase0/audit-build.M6Ondd/`，运行输出分别保存在各自 `probe.*`、`banner.*`、`mainview.*` 目录。

|模式|本轮重新编译时的警告 / 错误|中英文实测|
|---|---|---|
|默认按钮|182 / 0|启动、模拟更新、进度弹窗，预下载 `42.0% → 暂停 → 42.0%`。已改用上游资源包的 Segoe Fluent Icons；[中文四态](uno6-predownload-resume-zh.png)和[英文四态](uno6-predownload-resume-en.png)依次为初始、下载悬停、暂停、恢复悬停。最后一次点击后的恢复由日志断言。|
|BannerProbe|185 / 0|一张包内横幅、一组公告；等待横幅区域完成绘制再截图。上方首次公告截图是历史样本，当前版本使用 `icon_sr.jpg`。|
|MainViewProbe|194 / 0|背景加载、横幅点击、模拟账号开关、模拟启动和双向游戏切换全部通过。|

完成上方私有 SDK 准备后，在仓库根目录执行。另需 `jq`、Xvfb、`xvfb-run`、`xdotool`、ImageMagick 7 的 `magick` 和 `import`。构建可能需要还原 NuGet 包，离线指探针运行时不接入真实业务服务。所有模式共享 `bin` 与 `obj`，请勿并行构建。

```bash
rtk proxy bash tools/linux/check-home-audit.sh
rtk proxy bash tools/linux/probe.sh zh-CN
rtk proxy bash tools/linux/probe.sh en-US
rtk proxy bash tools/linux/banner-probe.sh zh-CN
rtk proxy bash tools/linux/banner-probe.sh en-US
rtk proxy bash tools/linux/mainview-probe.sh zh-CN
rtk proxy bash tools/linux/mainview-probe.sh en-US
```

[对照脚本](../../tools/linux/check-home-audit.sh)通过 MSBuild 查询默认、`BannerProbe`、`MainViewProbe`、`Banner`、`Home` 的 `Compile`/`Page` 项，检查原版代码与替身的选择。Uno SDK 会在项目末尾自动收录 XAML，故在非组合模式用 `DefaultItemExcludes` 排除切换器专用字典；`PointerCursorProbe` 只进两个编译对照。脚本要求普通模式构建成功，Banner/Home 均重现 `ImageEx` 和其真实依赖错误，Home 还重现 `AppBackground` 错误；若再出现 `CS0260`、`CS0101`、`CS0433` 或 `NETSDK1022` 则失败。对照不运行，也不是全量 Starward 构建；替身不验证 native pointer。

每次执行在 `.git/phase0` 生成独立目录：`audit-build.*` 含编译项 JSON 和两份失败日志；`probe.*`、`banner.*`、`mainview.*` 含窗口日志和截图。[主页脚本](../../tools/linux/mainview-probe.sh)额外保存 `account.png`、`running.png` 和 `switched.png`。所有点击和截图都在专用虚拟显示器内完成。

## 2026-12-26 · 独立 Linux 宿主与 SQLite 实测

新增 [独立宿主](../../tools/linux/StarwardLinuxHost/StarwardLinuxHost.csproj)，使用 Uno.Sdk 6.7.59 / .NET 11 `net11.0-desktop` / X11。没有改动 Windows 主项目或上游源文件；宿主通过链接编译上游 `DatabaseService.cs` 与 `DapperSqlMapper.cs`，数据库创建和版本升级直接调用上游逻辑。宿主自己的 `AppConfig` 仅提供数据库备份代码引用的 `UserDataFolder` 属性，不调用原版配置、注册表、服务或自动备份。

`--data-dir <path>` 是唯一启动参数。目录解析拒绝文件系统根、根目录符号链接、未经宿主标记的非空目录，以及内容不符或本身为符号链接的 `.starward-linux-host-root` 标记。通过后仅在该指定目录创建标记、`cache`、`log` 和上游 `StarwardDatabase.db`。窗口明确展示隔离路径和 schema 版本；它是实际可见的独立验证窗口，不是原版 MainWindow/MainView。

```bash
rtk proxy bash tools/linux/starward-linux-host-smoke.sh
```

2026-12-26 的烟测在 Xvfb `1024×640` 下完成：Release 构建 0 警告 / 0 错误；首次启动窗口映射可见，SQLite `PRAGMA user_version` 为 24 且包含 `GameEntry` 表；同一隔离目录再次启动仍为版本 24。未标记非空目录、错误内容标记、符号链接标记、数据目录符号链接和缺少参数均显示启动错误并拒绝启动；外来目录内容、伪造标记和标记链接目标原样保留。脚本通过 `trap` 清理自己的 `.git/phase0/starward-linux-host.*` 临时目录；本轮先前手动测试创建的临时根也已核验标记后清理。

**阶段判断**：真实启动和隔离数据库迁移已成为证据，不能据此宣称原版 App/MainWindow、主页、账号、网络或游戏路径可用。还未验证普通桌面会话、硬件渲染、原生输入、单实例、真实日志、多语言/主题、动态图片与公告窗口；Phase 0 的 Windows 同版本截图和视觉/输入矩阵仍缺。Linux-only 支持范围已决定，Uno 6 / .NET 11 仍只是临时验证基线，发行技术栈未最终确定，不进入 Phase 1 验收结论。

## 2026-12-26 · 目标范围调整：Linux-only fork

用户明确该 fork 只支持 Linux，不要求 Windows 构建或 Windows 回归。路线图已据此修订；此前“Phase 1 保留原有 Windows 项目”的验收条件不再适用。保留原版视觉、交互与业务功能仍是目标，Windows 同版本截图仍可作为视觉比较基准，而不是 Windows 支持承诺。

运行时策略是保留真实业务 HTTP API，并为 Windows 专有调用提供 Linux 后端；这不是仅在测试中 mock，也不通过全局拦截 P/Invoke 假装 Windows 存在。按窗口、配置/注册表语义、进程、外链、网页等边界逐项适配；没有可等价替换的能力必须记录差异或明确不支持。WinUI/WinAppSDK、WebView2、ImageEx 等编译与 UI 运行时依赖不能靠普通 API mock 消除，仍需换用 Linux 可运行实现。

当前尚无统一的平台边界层：主项目仍以 `net11.0-windows10.0.26100.0`、WinUI 和 Windows 专属依赖构建；`AppConfig`、Registry、`User32`、WebView2 和游戏服务调用分散在启动链及页面代码中。现有 Uno/X11 宿主仍是独立隔离验证宿主，不代表已完成原版应用入口迁移。Linux-only 范围已经确定，但 Uno 6 / .NET 11 仍是临时验证基线，Phase 0 其他技术验证尚未通过；本节只记录范围与实施原则，不声称已实现 Linux 兼容层。

## 2026-12-26 · Linux 入口、数据库、游戏库与运行后端接线

新 Linux Uno 窗口现直接链接上游主 SQLite 服务和安装程序集：`StarwardDatabase.db` schema v24 与 `GameFile.db` schema v1 均由隔离数据根初始化；窗口有简单游戏列表、显式 GameId/GameBiz/可执行文件路径录入和 SystemWine 启动按钮。该入口使用 XDG 数据根、单实例锁和 Unix-domain socket 激活；平台层添加 `StartAsync(XdgDataRoot, ...)` 重载以避免默认 XDG 根被再次按“显式隔离目录”处理。它不调用原版 Windows App/主页和 Windows 设备/托盘/快捷键/更新服务。

Linux 安装器目标 `net11.0` 构建通过，新增文件系统适配路径：Linux `link` 硬链接、`statx` 文件标识；Windows `net11.0-windows` 继续使用 Kernel32。预合并和补丁/截图硬链接调用已接入适配器；Linux 上磁盘寻道查询与 Genshin 注册表渠道名查询明确返回 `null`。`tests/Starward.GameInstall.Linux.Tests` 使用新建临时数据库和文件，实际验证同卷硬链接、statx 标识刷新、索引写回及无匹配条目拒绝。构建仍有 CA1416 警告（主要是 Windows FILE_ID_128 类型经共享模型传递），未屏蔽；没有进行真实游戏安装/更新/修复。

2026-12-26 重验：正式 Uno `Release` 构建 0 警告/0 错误；平台测试通过，覆盖显式隔离根、默认 XDG 根、激活参数转发、跨根并行、释放和重启；运行时独立测试通过 JSON 配置往返、直接进程退出码/时长和缺少 GameMode 命令错误；正式入口 Xvfb 烟测通过可见窗口、主数据库 v24、游戏文件数据库 v1、重复启动转发、重启和拒绝非空外来目录。所有烟测数据仅在仓库 `.git/phase0` 隔离临时根内创建并由脚本清理。入口边界和命令详见 [Linux 主应用入口](APP.md)。

**阶段判断**：现在有可显示和操作的独立 Linux 游戏库 shell，不是已移植完成的 Starward 原版主页。导入只是写 GameEntry；运行按钮只使用系统 Wine 默认配置，尚无运行设置界面；GameInstall 没有由 UI 触发，未测真实下载或安装。账号、在线、图片/公告、原版导航与视图、Proton UI、prefix 配置、游戏更新/修复、迁移、托盘、通知、URL 协议、主题和发行仍未完成。上游正式 `src/Starward` 项目仍 Windows-only。总体完整移植目标保持开放。

## 2026-12-26 · 正式项目改名及运行设置接入

按用户明确要求，将正式上游应用项目文件原位从 `src/Starward/Starward.csproj` 改为 `src/Starward/Starward.Linux.csproj`，并更新 `Starward.slnx` 引用；没有继续使用 `tools/linux/StarwardLinuxHost` 作为正式应用入口。Linux Uno 启动、XDG/单实例、上游主数据库/GameFile 数据库及 GameEntry 游戏库 UI 已移入 `src/Starward/App.xaml.cs`，Uno Linux main 为 `src/Starward/Program.Linux.cs`，Linux-only AppConfig 为 `src/Starward/AppConfig.Linux.cs`。旧 Windows 专属窗口/视图和服务源文件仍保留作后续迁移源，但不编入当前 Linux 项目。

新增 `RuntimeConfigStore`：`RuntimePreferences` JSON 可保存系统 Wine、自定义 Wine、Proton-GE/umu、prefix、额外参数/环境变量、MangoHud、GameMode 和 Gamescope；保存使用同目录临时文件、落盘后原子替换，并拒绝配置文件本身为符号链接。正式入口现有对应 UI 控件，启动时加载 `config/runtime.json`，保存和启动时写入偏好，条目启动使用配置构造 `RuntimeLaunchOptions`。尚需补 RuntimeConfigStore 自身的独立往返/拒绝非法配置测试，并执行新项目完整 Xvfb 烟测。

## 2026-12-26 · 开始接入原版 MainView

按用户最新要求转向直接迁移原版 UI/逻辑，不继续把简化 shell 当目标。`src/Starward/Starward.Linux.csproj` 已开始编译原版 `Features/ViewHost/MainView.xaml` 与其生产代码隐藏；尚未将其设为运行窗口，也未声称主页已迁移。首次真实编译失败，报告 56 条错误，主要是原版依赖尚未进入 Linux 项目：`AppBackground`、`CachedImage`、`LauncherConfigView`、`GameSwitcher`、`PassportUserInfoModel`、MainView 所需服务/页面类型，以及 CommunityToolkit.Mvvm 和 NuGet.Versioning。MainView 原码构造时访问 `AppConfig.GetLogger/GetService`，Loaded 还触发代理检查、Windows HWND 热键、更新检查、日志上传和可选游戏手柄；下一步按真实依赖闭包接入并适配平台调用，不能用探针替代，也不能不初始化服务就直接激活该视图。

本轮接入后项目暂处于编译失败状态。需继续修复依赖闭包并恢复 Release 构建和正式 smoke；后续报告区分已纳入的原版源码与已实际运行的功能。

依赖闭包继续扩展：正式 Linux 项目现编译原版 `GameSwitcher`、`LauncherConfigView`、`GameReservationView`、`PinnedGameIcon`、GameEntry/安装模型、原版消息与 `PointerCursor`，并增加上游 `CommunityToolkit.Mvvm 8.4.2` / `NuGet.Versioning 8.0.1`。第二次 Release 编译到达这些真实控件后暴露 106 条错误（含级联 XAML 错误），定位出不可直接复用的 Win2D `AppBackground`/Scighost `ImageEx`、尚未接入的 `CachedImage`、UI 共享资源/指针适配、launcher/service/page 源闭包及 DI。此记录不把尝试编译等同于运行。接下来需要先落地真实 Linux 图像/背景能力和 AppConfig 服务容器，再把 MainView 挂到正式窗口；视频背景、设备指纹、热键、游戏手柄及拖动区分别做平台实现或明示能力边界，不调用 Windows 原生 API。

2026-12-26 后续实测补入原版导航页 `GameLauncherPage`、`ScreenshotPage`、`GachaLogPage`、`GenshinBeyondGachaPage`、`GameRecordPage`、`SelfQueryPage`、`SettingPage`、`BlankPage` 及公共 `PageBase`，并加 `CommunityToolkit.WinUI.Controls.Primitives 8.2.251219`。对 `CachedImage`/`ImageEx` 已改为 Uno/Linux `Border + Image` 控件契约，原版背景 XAML 保留双层图像布局；加入 Linux `WrapLayout` 换行算法。最新命令 `rtk bash tools/linux/dotnet-local.sh build src/Starward/Starward.Linux.csproj -c Release` 仍失败，0 warnings / 82 errors：页面资源/控件闭包（`RarityToGIBgConverter`、`BackgroundSwitcher`、`GameBannerAndPost`、`StartGameButton`、`PreDownloadButton`、`CloudGameButton`、`DailyNoteButton`、`Interaction`、截图模型）、服务与消息类型（GameLauncher/GameInstall/Gacha/SelfQuery/GameRecord/Passport、GameState 及安装/窗口消息）尚未纳入或移植。错误数含 XAML 级联，不能直接当作独立问题数。

当前 Linux 图片控件支持 `ImageSource`、`Uri`、路径/URL 字符串、Stretch 和 CornerRadius，但仍未实现上游 `CachedImage` 的磁盘缓存、缩略图解码/生命周期语义；`AppBackground.Linux.cs` 仅设包内默认图，真实 per-game 背景服务、动态主题图、视频尚未接回。故它们只是继续编译原版页面的适配层，不代表背景和图片功能移植完成。MainView 仍未设为启动窗口，正式 Linux App 端到端 Xvfb smoke 尚未重跑；项目当前为 red 状态。

随后继续纳入原版 `GameBannerAndPost`、`StartGameButton`、`PreDownloadButton`、`PlayTimeButton`、`CloudGameButton`、`DailyNoteButton`、`BackgroundSwitcher` 及 `GameLauncherService` 源码/页面，加入截图模型、Gacha 转换器和主页消息。最新 Release 构建结果从 82 条降到 72 条错误，0 warnings；主要未解析项转为 Gacha/公告模型与统计卡、Toolkit `Segmented`、Overlay/GameSetting/Update/Gamepad/Codec、Gacha UIGF、GameRecord 及 Passport/PlayTime/GameInstall/公告/每日便笺服务闭包。仍未有可运行的正式 MainView；此轮只推进了原版编译依赖接线，不能作为主页功能或安装/账号/游戏启动验收。

## 2026-12-26 · 原版 SQLite 设置接入 Linux 正式项目

将上游 `AppConfig.Setting.cs`、`StartGameAction`、`MainWindowCloseOption` 和 `LocalizationKeyAttribute` 纳入 `Starward.Linux.csproj`，让 Linux 项目复用原版 Setting 表及全局/游戏级设置 API；`AppConfig.Linux.cs` 改为 partial，以便与上游设置分部共用正式类型。另给 `MainWindowCloseOption` 显式引用 `Starward.Language`，不依赖 Windows `Program.cs` 的 global using。

## 2026-12-26 · MainView 设备指纹 Linux 边界

新增 `src/Starward/Features/Passport/LinuxDeviceFpService.cs`，沿用上游 `Starward.Core.DeviceFp.DeviceFpClient` 的 ext-list/getFp API 和请求 DTO，以 Linux `/etc/machine-id`、`/etc/os-release`、DMI、procfs、sysfs、网络接口和挂载盘信息采集 ext fields；设备 ID、seed ID/time、device FP 通过上游 SQLite Setting API 持久化。`MainView.InitializePassportUser` 已改为请求该服务。`MainView_Loaded` 不再直接调用 HWND 热键初始化或 Windows GameInput 手柄初始化；这两项目前没有等价 Linux 实现，不代表相关交互已迁移。

验证命令 `rtk bash tools/linux/dotnet-local.sh build src/Starward/Starward.Linux.csproj -c Release` 仍失败（0 warnings / 24 errors）；WindowsDeviceFpService 未再报错，但整体构建失败，不能声称 Linux 指纹实现已通过完整项目编译或真实账号登录验证。剩余当前错误包括 `WindowBase`/UIGF 窗口、Overlay 的 GamepadControl/User32/OverlayWindow、RPC 的 ASP.NET Core/Serilog/Grpc、PlayTimeStats 数据类型、游戏设置 schema、UpdateState 和 BBSWebBridgeWindow。MainView 仍未作为启动窗口，后续需先继续完成真实依赖与服务容器闭包，再做正式 Xvfb/账号集成测试。

离线回归扩展到 `tests/Starward.Settings.Tests`：`rtk bash tools/linux/dotnet-local.sh run --project tests/Starward.Settings.Tests/Starward.Settings.Tests.csproj -c Release` 通过，日志为 `PASS: upstream AppConfig SQLite settings and Linux device-fingerprint request; schema=24, rows=6, stable identity, ext fields, global/per-game round-trip, cache reset.` 该测试只构造请求和核对 SQLite 持久化，不发起真实 device-fp 网络请求，也不验证 Passport 登录。

新增 `tests/Starward.Settings.Tests`，链接真实上游 `DatabaseService`、`DapperSqlMapper`、`AppConfig.Setting.cs` 与 Linux AppConfig，在独立临时目录验证 schema v24、全局 bool/string、游戏级 key、清缓存后的持久化。执行 `rtk bash tools/linux/dotnet-local.sh run --project tests/Starward.Settings.Tests/Starward.Settings.Tests.csproj -c Release` 通过：`PASS: upstream AppConfig SQLite settings; schema=24, rows=3, global/per-game round-trip, cache reset.`

正式应用仍未恢复可编译。紧接着的 Release 构建失败，0 warnings / 26 errors；未解析边界包括真实 `WindowBase`/UIGF 窗口、MainView 的 Linux 设备指纹与游戏手柄、Overlay Win32 API、RPC 运行器依赖、PlayTime/GameSetting/Update 类型及 BBS WebView 窗口。不得通过空窗口类或无操作服务消除错误；下一步继续沿真实上游服务和平台边界接线。独立设置测试通过只证明 SQLite 设置路径，MainView 仍未启动，原版页面/账号/运行和更新链未完成，完整 Linux 移植 Goal 继续开放。

## 2026-12-26 · Uno/Linux 窗口基础适配

新增 `src/Starward/Features/WindowBase.Linux.cs`，为后续上游窗口迁移提供 Uno `Window` 后端，使用 Uno `AppWindow` 的 Show/Hide/Resize/Presenter 与标题栏 API，移除 Windows `HWND` 子类钩子、User32 DPI/置顶/前台激活和 Kernel32 图标加载；窗口定位明确交由 X11/Wayland compositor 管理，系统缩放交由 Uno/桌面平台。非空图标路径走 Uno `AppWindow.SetIcon`，空路径使用平台默认图标；不模拟 Windows 行为。

验证：`rtk bash tools/linux/dotnet-local.sh build src/Starward/Starward.Linux.csproj -c Release` 仍失败，但错误由 24 降至 **21**（0 warnings）。`WindowBase` 与 `UIGF4GachaWindow.xaml` 相关错误已消失，证明平台窗口 API 适配可编译；剩余错误仍含 Overlay 的 User32/GamepadControl/OverlayWindow、RPC 依赖、PlayTime/GameSetting/Update 类型和 BBSWebBridgeWindow。MainWindow/MainView 尚未作为正式启动窗口，UIGF 实际运行和 Linux 服务容器仍未验证。

## 2026-12-26 · Passport 密钥的 Linux 主机标识

`src/Starward/Features/Passport/PassportService.cs` 的 Stoken 加密密钥原先直接从 Windows Registry 读取 MachineGuid；改为从 `/etc/machine-id` 读取稳定主机 ID，文件不可用或不可读时回退到 `Environment.MachineName`，密钥派生算法保持不变。Release 构建仍因前述 21 个依赖/平台错误失败（0 warnings），未新增 PassportService 错误。当前没有真实 Passport 登录/跨重启加密回归证据，不能宣称账号链已验证。
## 2026-12-26 · 原版 MainWindow 作为 Linux 正式入口

正式 App 的启动路径改为创建 `MainWindow`，项目纳入原版 `MainWindow.xaml` 和 `MainWindow.Linux.cs`。窗口内容直接承载上游 `MainView`，Linux 代码隐藏保留标题栏、初始尺寸、Esc 隐藏、游戏启动后按原设置隐藏/最小化、关闭行为及主窗口状态消息；Linux 后端不调用 HWND/User32。XDG 数据目录、双 SQLite 初始化和单实例激活保留，二次实例激活请求切回主窗口。原先 `App.xaml.cs` 中手工拼装的简化游戏/运行时表单已从启动和 App 代码中移除；Wine/Proton 后端实现仍在，但尚未接入原版游戏启动/设置 UI。原版 Toast 行为挂点暂未移植。

Release build 验证：补齐 `GameStartedMessage` 编译项后，`rtk bash tools/linux/dotnet-local.sh build src/Starward/Starward.Linux.csproj -c Release` 仍因 **21 errors / 0 warnings** 失败；MainWindow/MainView 新增链路没有新增编译错误。剩余包括 Overlay 的 GamepadControl/User32/OverlayWindow、RPC 依赖、PlayTime/GameSetting/Update 类型和 BBSWebBridgeWindow。正式程序集构建未通过，本轮不能声称 MainWindow 已实际启动或 X11 展示成功；Linux DI 运行时解析、原版导航真实页面和上述服务闭包仍待验证。

回归测试：设置测试通过，日志 `PASS: upstream AppConfig SQLite settings and Linux device-fingerprint request; schema=24, rows=6, stable identity, ext fields, global/per-game round-trip, cache reset.`；平台测试通过 `PASS: isolated-root refusal, argument and empty activation forwarding, root parallelism, release/restart`；运行时测试通过 `PASS: JSON round-trip, direct launch, exit duration, missing-wrapper error`。这三项分别只证明后端/SQLite独立测试，不证明正式 MainWindow 已可启动。
## 2026-12-26 · Linux 游戏进程生命周期边界

将 Linux 正式项目的 `RunningGame`/`RunningGameService` 编译项切换到新增 `RunningGame.Linux.cs` 与 `RunningGameService.Linux.cs`：用 `Process` 实例和 PID 追踪 Starward 启动的游戏进程，定时清理已退出进程，供上游游戏启动/云游戏页与运行时长链调用；不伪造 HWND、前台窗口或 Overlay。Linux `GetLatestActiveGame()` 目前返回 null（尚无 compositor foreground-window 集成），`OpenOverlayWindow()` 返回 false；截图/Overlay/手柄功能仍不支持，待对应真实 Linux 平台后端。

`tests/Starward.Settings.Tests` 加入真实 `sleep 0.2` 子进程回归，验证进程登记为 1、退出后变为 0。测试通过：`PASS: upstream AppConfig SQLite settings, Linux device-fingerprint request, and game-process lifecycle; schema=24, rows=6, stable identity, ext fields, live process registration/exit cleanup, global/per-game round-trip, cache reset.`

正式 Release build 的未解决错误从 21 降至 **14**（0 warnings）：当前余项为 RPC 的 ASP.NET Core/Serilog/Grpc 引用，PlayTimeStats/PlayTimeItemStruct 类型、GameSetting 的 GraphicsSettings schema 类型、UpdateState 和 BBSWebBridgeWindow。新 Linux 进程追踪源码和 MainWindow 入口没有新增错误；正式应用仍未能构建/运行，导航、DI 解析和 X11 实机展示未验证。

## 2026-12-26 · 接入游玩时长/游戏设置/更新上游模型

将原版 `PlayTimeItem.cs`、`GraphicsSettings_PCResolution_h431323223.cs`、`UpdateState.cs` 纳入 Linux 正式项目编译项；不添加影子模型或空类型。重跑正式 Release build 后错误由 14 降为 **8**（0 warnings）：剩余为 RPC 的 ASP.NET Core/Serilog/Grpc 引用（7 条编译诊断）及 `GameRecordPage` 所需的 `BBSWebBridgeWindow`（1 条）。当前仍未 build 成功，故 MainWindow/MainView 未能进行正式启动验收。

## 2026-12-26 · 主页设置与平台依赖闭包继续迁移

继续将上游设置页接入正式 Linux 项目：截图设置保留目录、格式、质量和 SDR/剪贴板偏好，截图捕获按钮明确提示 compositor portal 后端尚未连接；游戏手柄与全局快捷键仍展示上游设置页，但禁用依赖 Windows GameInput/全局钩子的操作并标注不可用。该代码路径尚未做窗口交互验收。

为解除实际编译闭包错误，接入上游 `FileHashHelper`、安装大小格式化、游玩时长图表 helper、GameRecord rank helper、云游戏进程查询、DX12 说明页、截图目录管理、云游戏祈愿窗口和游戏过场资源窗口；增加 Linux sysfs GPU 信息读取；移除公告窗口的 Windows 透明 backdrop 依赖，窗口位置交由 compositor；Gacha 激活改为 Uno 主窗口激活；XamlRoot 到 AppWindow 的 Linux 适配明确不提供 HWND。应用重启路径改为先释放 Linux 单实例锁再启动替换进程。以上集成仍需在成功构建后进行运行验证。

最新验证命令 `rtk bash tools/linux/dotnet-local.sh build src/Starward/Starward.Linux.csproj -c Release` **失败：2 warnings / 7 errors**。当前 7 条均由原版 `ImageBatchConvertWindow.xaml.cs` 的 Win2D/Windows Codec 依赖引起（`Starward.Codec.*` namespace 缺失及 `CanvasBitmap` 类型未解析）；不能把原始 Win2D 窗口当作 Linux 批量图片转换已移植。下一步应以 Linux 图像解码/编码后端保留该原版 XAML 与批量转换工作流，再继续处理 WebView2 及其他平台边界；尚未进行正式应用 Xvfb smoke。

本轮回归 `rtk bash tools/linux/dotnet-local.sh run --project tests/Starward.Settings.Tests/Starward.Settings.Tests.csproj -c Release` 通过：`PASS: upstream AppConfig SQLite settings, Linux device-fingerprint request, and game-process lifecycle; schema=24, rows=6, stable identity, ext fields, live process registration/exit cleanup, global/per-game round-trip, cache reset.` 为适配当前 Linux AppConfig 编译闭包，测试项目显式引用了 GameInstall、Setup.Core、XDG 根解析及 Linux DriveHelper；测试仍不启动正式 MainWindow，也不覆盖 WebView 或屏幕捕获。

## 2026-12-27 · 截图批量转换 Linux 编解码后端

按用户反馈将批量转换作为截图页的次要闭包项顺手处理，不改变原版窗口 XAML 和格式/输出目录/质量/重名交互。正式 Linux 项目加入 Magick.NET-Q8-AnyCPU 15.1.2；Linux 分支在保留目标扩展名的临时文件中编码后再原子替换目标，取消时不留下半成品；JPEG、PNG、AVIF、JPEG XL 均经实际 Magick.NET 编解码调用验证。Windows 原有 Win2D/AVIF/JXL 实现继续放在 `#if WINDOWS` 分支。

回归 `rtk bash tools/linux/dotnet-local.sh run --project tests/Starward.ImageConversion.Tests/Starward.ImageConversion.Tests.csproj -c Release` 通过，日志：`PASS: Linux Magick.NET backend converted PNG to JPEG, PNG, AVIF and JPEG XL; dimensions preserved; cancellation honored.` 此为后端文件格式/尺寸/预取消验证，不是 Uno 窗口交互测试。

修复 RpcRunner 的 ASP.NET Core extension imports 后重跑正式 Release build：**317 warnings / 5 errors**；RPC 的 4 条 extension/API 错误消失，剩余 5 条全部来自未纳入正式项目的原版 `ImageViewWindow2`（ScreenshotPage 与 ToolboxSetting 调用该窗口）。因此批量转换后端已独立通过，但整应用仍未构建成功，MainWindow/MainView Xvfb 运行验收仍未完成。当前阻塞转为保留原版图片查看器 UI/编辑交互的 Linux 图像呈现、窗口和导出适配；不得以空类型消掉调用闭包。

## 2026-12-27 · 正式 MainWindow 启动与更新窗口 compositor 适配

Linux DI 补齐 MainView 启动链当前需要的真实服务：`HttpClient` factory、`IMemoryCache`、`ReleaseClient` 和 `SetupService`；不再因缺少 `ReleaseClient` 而跳过更新初始化。原版 `UpdateWindow` Linux 分支不再查询 Uno 尚未实现的 `DisplayArea.GetFromWindowId` 或调用不支持的 `MoveAndResize`，保留原 3:4 最近更新预览与 4:3 更新说明窗口比例，由 compositor 决定位置，尺寸分别为 450×600 / 800×600。

正式 Xvfb smoke `rtk bash tools/linux/starward-linux-host-smoke.sh` 通过：窗口标题精确为 `Starward`、X11 几何 1200×676、正式进程存活；主数据库 `user_version=24`、GameFile 数据库 `user_version=1`；同数据根第二进程激活转发、主进程保持存活；重启复用 schema v24；未标记的非空目录被拒绝且原文件未改动。测试使用真实 `Starward.Linux.dll` / 上游 MainWindow 与 MainView，不是 UnoProbe/独立宿主；界面数据目录为空，因此没有已安装游戏卡片。编译全量增量构建在本轮首次显示 318 条 Uno/CA1416 警告、0 错误；适配 `UpdateWindow` 后 `rtk bash tools/linux/dotnet-local.sh build src/Starward/Starward.Linux.csproj -c Release -v:q` 再验证通过，报告 **2 个 NU1510 警告 / 0 错误**（属于增量构建，不代表已消除其他源文件警告）。正式 Xvfb smoke 同时通过。

再次启动日志显示真实 HoYoPlay 查询与日志上传路径已执行，但测试环境将 HTTP proxy 指向 `127.0.0.1:1`，请求被拒绝；在线目录、更新服务端响应、账号和安装服务未验证。当前仍存在多条 Uno0001（WebView2 Cookie/注入、DisplayArea/窗口位置、文件启动器、MediaSource/BitmapDecoder、ItemsWrapGrid、动画等）及 Windows-only API 的 CA1416 警告；编译通过并不等于这些功能已完整迁移。下一步按原始服务链继续补全 Linux 服务注册并逐项验证 MainView 导航、HoYoPlay 在线/缓存行为、账号、安装和导入流程。

## 2026-12-27 · Linux 游戏设置持久化边界

`GameSettingService` 原本所有分辨率、语音、帧率和 HDR 设置都直接读写 Windows Registry；Linux 上这些调用会在运行时失败。现在保留 Windows Registry 行为，并在 Linux 将同一 value-name/value-type 映射到 `${AppConfig.UserDataFolder}/GameSettings/<SHA-256(keyPath)>.json`，字节数组使用 Base64、整数保持整数类型，写入采用临时文件后替换。这样保留原始设置字段和业务解析逻辑，同时避免伪造 Windows 注册表。正式 Release build 通过 0 errors；本轮复核为 251 个警告，仍有 Uno/平台边界警告，尚未完成游戏设置端到端 UI 烟测。适配后正式 Xvfb smoke 仍通过：1200×676、单实例激活转发、重启 schema v24、外部非空目录拒绝。


`FileSystemAdapter` 现在公开跨平台值类型接口 `TryGetFileIdentity(path, out volumeId, out fileIdLow, out fileIdHigh)`；Linux 使用 `statx` 的设备主/次号与 inode 生成稳定身份，Windows 继续保留原生 `FILE_ID_128` 快路径。`LauncherConfigView` 在 Linux 不再按文件大小重复计算硬链接文件，而是持久化 `VolumeId/FileIdLow/FileIdHigh`，与上游 `GameFileItem`/`HardLinkService` 的去重字段一致；不可读文件记录 debug 并跳过，不伪造身份。

回归命令 `rtk bash tools/linux/dotnet-local.sh run --project tests/Starward.Settings.Tests/Starward.Settings.Tests.csproj -c Release` 通过，输出 `PASS: upstream AppConfig SQLite settings, Linux device-fingerprint request, and game-process lifecycle; schema=24, rows=6, stable identity, ext fields, live process registration/exit cleanup, global/per-game round-trip, cache reset.` 测试同时创建 4 字节文件及 hard link，并断言两个路径的非零 volume ID 与 128 位文件身份相同。正式 Release build 通过：0 errors；本轮报告 292 个警告，主要是既有 Uno0001/CA1416 平台边界警告。

同一修改后的正式程序集再次通过 `rtk bash tools/linux/starward-linux-host-smoke.sh`：X11 窗口 1200×676；同数据根激活转发且主进程保持存活；重启重新打开 schema v24；外部未标记非空目录被拒绝且文件保留。图片后端回归 `Starward.ImageConversion.Tests` 也通过，覆盖 JPEG/PNG/AVIF/JXL、尺寸/元数据、取消操作。

## 2026-12-27 · 游戏公告 UID 的 Linux 持久化回退

`GameNoticeService.GetUidFromRegistry` 在 Linux 上不再访问 Windows Registry；当没有已选中的真实游戏角色时，改从 SQLite 设置 `GameNoticeLastUid/<GameBiz>` 读取最后 UID，Windows 分支保持原 Registry 行为。该回退已通过正式 Release 编译（0 errors，248 warnings）；目前尚未有公告 UID setter 或在线公告端到端测试，因此只证明平台边界可编译，不能宣称游戏公告在线链路已验证。

随后再次复核正式构建：`rtk bash tools/linux/dotnet-local.sh build src/Starward/Starward.Linux.csproj -c Release -v:q` 通过，**248 warnings / 0 errors**。警告仍集中在 Uno 尚未实现的 WebView2/Launcher/MediaSource/ItemsWrapGrid API 以及其他未迁移的 Windows Registry 边界。

## 2026-12-27 · 云游戏发现的 Linux Registry 边界

`CloudGameButton` 的 Linux 编译分支不再调用 Windows 卸载注册表；打开云游戏弹出层时保留原版共享 UI，但明确记录“Linux 云游戏发现尚未有注册契约”并返回，不伪造安装路径或运行进程。Windows 分支保持原始 Registry 发现逻辑。该变更后正式 Release 构建通过 **0 errors / 244 warnings**。

期间发现 smoke 脚本失败并非应用错误，而是退出 trap 中 `printf "--- %s ---"` 将以 `-` 开头的格式串误当作选项；已改为安全的 `%s` 格式。修复后 `tools/linux/starward-linux-host-smoke.sh` 再次通过：真实窗口 1200×676、单实例激活转发、重启 schema v24、外部非空目录拒绝且内容保留。

## 2026-12-27 · 高级设置的 Linux 配置边界

`AdvancedSetting` 的“转为安装版”配置写入现在仅在 Windows 编译分支访问 `HKCU\Software\Starward`；Linux 不再触碰 Registry，并明确使用现有 XDG 数据根作为活动配置边界。该修改后的正式 Release build 通过 **0 errors / 237 warnings**。

第一次复跑 Xvfb smoke 遇到瞬态 `XLIB ERROR: Cannot connect to X server`，失败日志已保留；立即重试通过，真实窗口 1200×676、激活转发、schema v24 重启和外部目录拒绝检查全部通过。

本轮扩展 `tests/Starward.Settings.Tests` 以直接调用真实 `GameSettingService`：在临时 XDG 数据根写入 hk4e_global 的 1920×1080 非全屏分辨率，随后读取并断言 JSON 持久化结果；与 SQLite 设置、Linux 设备指纹、硬链接身份和进程生命周期回归合并执行，测试通过并输出原有 `PASS: ... global/per-game round-trip ...` 结果。该测试覆盖服务层往返，不替代正式设置页面交互验收。

`GameNoticeService.GetLastUid` 在 Linux 角色数据库成功取到 UID 时同步写入 `GameNoticeLastUid`，用于后续角色数据库暂不可用时的持久化回退；Windows 注册表路径保持不变。正式项目随后以 Release 构建通过，`0 errors / 237 warnings`。警告仍主要集中在 Uno WebView2、Launcher、DisplayArea 未实现 API，以及尚未完全替换的 Windows 平台代码；账号、导航、安装导入和在线公告尚未完成端到端验收。

在该改动后再次执行 `tools/linux/starward-linux-host-smoke.sh`：正式 `Starward.Linux` Xvfb 窗口保持 `1200×676`，同数据根第二实例激活转发且主进程持续存活，重启重新打开 SQLite schema v24，外部非空未标记目录被拒绝且内容保留；脚本退出码为 0。

随后重跑 `tests/Starward.Settings.Tests`，退出码为 0，仍通过 SQLite schema v24、Linux 设备指纹稳定性、硬链接身份、游戏进程生命周期及全局/游戏设置往返回归。该回归未覆盖需要真实网络的 Passport/GameNotice HTTP 请求。

截图设置页的“打开截图目录”命令已从 Uno `Launcher.LaunchFolderPathAsync` 改为 Linux `xdg-open`，参数通过 `ProcessStartInfo.ArgumentList` 传递，失败时在原设置页显示明确错误；正式 Release 构建通过 `0 errors / 236 warnings`。截图捕获本身仍明确等待 compositor/portal 后端，不伪造捕获结果。

背景管理页的“打开缓存目录”也采用同一 Linux `xdg-open` 边界，避免调用 Uno 未实现的 `Launcher.LaunchFolderPathAsync`；正式 Release 构建复核通过 `0 errors / 235 warnings`。

文件管理设置页的“打开最近备份”和“打开日志目录”同样保留原始交互，但在 Linux 分支改用 `xdg-open` 的 `ArgumentList` 传递路径，并在目录不存在时创建目录；Windows 分支仍使用原生 FolderLauncher。该改动后的正式 Release 构建通过 `0 errors / 228 warnings`（含 NU1510 包引用警告）。随后正式 `tools/linux/starward-linux-host-smoke.sh` 复跑通过：真实 X11 窗口 `1200×676`、同数据根激活转发、schema v24 重启以及外部非空目录拒绝且内容保留。`rtk git diff --check` 通过。该烟测未覆盖文件管理页面的实际点击和桌面环境中的 `xdg-open` 可用性。

截图目录管理对话框的“打开目录”按钮也在 Linux 下改用 `xdg-open`，保留原有截图目录列表和备份交互；Windows 继续使用 `Launcher.LaunchFolderPathAsync`。正式 Release build 复核通过 **0 errors / 227 warnings**，比文件管理适配前再减少一条 Uno Launcher 警告；该页面仍需在真实桌面环境点击验收。

截图页的“在文件管理器中打开”“使用默认应用打开”“选择应用打开”菜单在 Linux 分支统一通过 `xdg-open` 传递文件或父目录路径；原始 Windows 分支保留 FolderLauncher/LauncherOptions 的应用选择行为。正式 Release build 通过 **0 errors / 220 warnings**；Linux 的 `xdg-open` 依赖桌面 MIME 配置，尚未做真实桌面点击验收。

祈愿记录页的缓存目录和导出后目录打开也改为 Linux `xdg-open`，Windows 仍保留原始 FolderLauncher 行为。修复 `VirtualKey` 条件引用后，正式 Release build 通过 **0 errors / 214 warnings**；该改动未声称完成祈愿数据网络或桌面交互验收。

游戏设置页的分辨率列表在 Linux 不再调用 Uno 尚未实现的 `DisplayArea.GetFromWindowId`；Windows 继续使用显示器外框，Linux 使用当前 `XamlRoot.Size`，早期布局尺寸为零时回退 1920×1080。正式 Release build 通过 **0 errors / 2 NU1510 warnings**。该修复仅覆盖分辨率列表初始化，未宣称真实多显示器枚举已完成。

在该修复后复跑正式 `starward-linux-host-smoke.sh`：真实 Starward.Linux X11 窗口为 1200×676；同一数据根激活转发、重启复用 schema v24、外部非空目录拒绝且保留内容均通过。该烟测验证启动/单实例/数据库边界，不覆盖在线账号、安装下载或桌面 MIME 行为。

启动链进一步调整：`App.xaml.cs` 现在仅在真实 `MainWindow` 构造并处理启动参数后输出 `Starward.Linux ready`，避免数据库初始化成功被误报为应用可用。首次 Xvfb 尝试出现瞬态 `XLIB ERROR: Cannot connect to X server`，保留日志后立即重试成功；重试完整烟测通过，证明这是 X11 环境瞬态而非代码回归。

BBS 游戏记录窗口的 Linux 定位也改为调用 `WindowBase.CenterInScreen(900, 600)`，不再触发 Uno 未实现的 `DisplayArea.GetFromWindowId`/`AppWindow.MoveAndResize`；Windows 分支保留原始 16:9 工作区计算。正式 Release build 通过 **0 errors / 211 warnings**。

## 2026-12-27 · Linux 服务容器编译回归

复核最新正式 Release 构建时发现 Linux 服务容器引用了 `Starward.Features.GameAccount`，但该 Windows 注册表账号切换服务并未编入 Linux 项目，导致构建失败（CS0234）。移除未编译服务的 using 与 DI 注册；这不是账号切换功能的 Linux 实现，也不改变 UI 能力声明，Linux 游戏账号切换仍未移植。

复核命令 `rtk bash tools/linux/dotnet-local.sh build src/Starward/Starward.Linux.csproj -c Release -v:q` 通过：**0 errors / 209 warnings**。警告包含 Uno 未实现的 WebView2、动画、Launcher 与窗口 API，以及若干 nullable/平台分析项；没有因本次变更屏蔽警告。随后 `rtk bash tools/linux/starward-linux-host-smoke.sh` 通过：正式 X11 窗口 1200×676、同数据根单实例激活转发、重启复用 schema v24、外来非空目录拒绝且内容保留，测试临时数据已清理。

下一项继续优先验证原版主页服务与交互闭包。截图查看器 `ImageViewWindow2` 当前已纳入 Linux 正式项目，其编译阻塞属于历史记录；查看器菜单经 `xdg-open` 打开文件/目录的桌面交互仍缺单独验收，不能据此宣称截图工作流完整移植。

## 2026-12-27 · 主导航点击与截图桌面打开回归

针对主界面点击/切换问题，修正 `MainView.NavigationView_ItemInvoked`：不再因被点击项已处于 `IsSelected` 状态而提前返回；设置项与普通导航项按 `Frame.SourcePageType` 去重导航。导航异常改为记录错误，不再静默吞掉。当前 Xvfb+Openbox smoke 用 `xdotool` 实测 provider tab 点击后选中态改变，并定位到首启时更新内容 WebView2 弹窗覆盖主界面；Linux 现在跳过该不可用窗口。随后发现无本地安装时返回键会隐藏启动器选择层，已添加 Linux 边界保护，且返回后标题区截图非黑。当前 smoke 的可重复交互范围是启动器提供方选择和无安装返回，不代表所有主页入口均通过。

新增平台层 `DesktopUriOpener`，`ImageViewWindow2` 的打开文件/显示目录菜单用 `xdg-open` 的单一 `ArgumentList` 参数执行，并等待退出；缺路径、处理器不可启动或非零退出均在查看器 InfoBar 显示错误。`Starward.Platform.Tests` 以临时的假 `xdg-open` 可执行文件实际验证带空格文件路径与目录均作为单一参数传递，并覆盖缺少目标和处理器退出码 23；回归通过。该测试证明进程调用和错误传播，不证明真实桌面 MIME 默认应用已安装或打开成功。

最终强制完整 Release 重建通过 **0 errors / 218 warnings**；`Starward.Platform.Tests` 通过；随后 smoke 最终通过：WebView 更新弹窗不出现、provider tab 选择态改变、无安装返回后标题区域仍可见、同数据根激活转发、schema v24 重启复用、外来目录拒绝且内容保留。smoke 在 Xvfb+Openbox 的临时显示器运行，不接触主机桌面。

另按用户要求，在持久 tty `starward-xvfb-ui-run` 的 Xvfb `:91` + Openbox 中启动当前 Release 应用供继续观察/手动测试，数据根为 `/tmp/starward-linux-ui-xvfb.ZhlYAu`，设置本地拒绝代理避免真实外网访问。该 tty/应用刻意保持运行；不要清理该临时数据根，除非用户结束测试。

## 2026-12-27 · Linux 游戏卡片导航资源与依赖修复

用户报告点击游戏卡片后出现 `Cannot locate resource ... GameButtonStyle.xaml`。Linux 项目此前把 `StartGameButton.xaml` 声明为 Uno `Page`，却漏掉其 `ResourceDictionary` 依赖；现显式加入 `GameButtonStyle.xaml`，并一并纳入预订视图引用的 `ReservationMediaTransportControlsStyle.xaml`。当前 Release 构建通过（0 errors）；在独立 Xvfb `:92` + Openbox 的联网 UI 会话，真实加载 HoYoPlay 游戏列表并点击卡片，预订卡片进入可交互预订页面，非预订卡片在修资源后进一步暴露 Linux DI 缺项 `GameRecordPlanetService`，已加入 Linux 服务注册。再构建后重复点击非预订卡片，成功进入《绝区零》游戏主页，标题背景、活动/公告/资讯区及右下操作入口均显示，无 ResourceDictionary 或 DI 构造异常。

用户明确要求移植需完整实现交互：点击按钮必须有反馈，即使系统 toast 不支持也需采用应用内反馈，不把缺少原生 toast 当作可忽略理由。按此要求又实际点击游戏主页右下操作入口，确认弹出“选择安装路径”窗口（非静默无响应）；由于当前是未安装游戏且没有选择目标路径，未继续触发安装或系统通知。独立测试根 `/tmp/starward-linux-ui-resources.xxcDCF` 为联网 UI 观察数据，Xvfb `:92` + Openbox 中保留运行；既有持久用户测试 tty `:91` 未被修改。

本轮变更后重新运行正式 `tools/linux/starward-linux-host-smoke.sh`，全部通过：启动窗口、provider tab 切换、无游戏返回、同数据根激活转发、schema v24 重启以及外来非空目录拒绝。该脚本使用本地拒绝代理，不能稳定取得在线 HoYoPlay 卡片数据，因此卡片 → 游戏主页的真实 UI 路径目前由隔离联网 Xvfb `:92` 实测覆盖，未冒称已纳入自动 smoke；后续若需自动化，应通过 fixture 注入卡片数据而非让基础 smoke 依赖外网。

## 2026-12-27 · 恢复 Linux 主窗口应用内提示层

继续核对“toast 不支持时按钮仍需给用户反馈”后，发现 Linux 版 `MainWindow.xaml` 曾移除 `InAppToast` 的 `Interaction.Behaviors` 和承载 StackPanel；而启动检查、游戏安装/启动、截图、祈愿记录、设置等大量流程仍通过 `InAppToast.MainWindow?.Information/Warning/Error` 发送应用内 InfoBar，静态单例因此一直为空，部分错误反馈会被空条件调用吞掉。现已在 MainWindow 根 Grid 恢复 `sh:InAppToast Tag="MainWindow"` 和底部承载 StackPanel，特意不恢复 Uno 未实现的 AddDeleteThemeTransition；提示中的 ActionButton 仍保留可点击命中测试。Linux 以应用内 InfoBar 作为可用反馈，不要求桌面通知 daemon。

Release 构建通过 **0 errors / 210 warnings**；正式 Xvfb+Openbox smoke 随后通过（启动、provider 切换、无游戏返回、单实例、数据库 schema v24、外来目录保护）。更新版本在 Xvfb 中成功构造 MainWindow 并显示启动界面；本轮尚未成功触发一条具体的业务 InfoBar 并验证其截图/按钮动作，因此不宣称 toast 视觉与交互端到端验收完成，下一步应构造一个可重复触发的实际反馈场景并验证其操作按钮。

后续复跑 `starward-linux-host-smoke.sh` 仍退出码 0，所有上述启动和平台烟测通过。额外用真实 Xvfb UI 试了代理提示、游戏卡片和未安装游戏主操作：游戏主页与“选择安装路径”对话框有响应，但代理场景未显示可辨识 InfoBar，安装场景本身也不安全地继续至真实安装。因此该轮只确认恢复了提示容器和 MainWindow 启动，不把应用内 toast 显示/ActionButton 点选记作通过；需要一个安全且稳定的真实消息触发场景，不能通过执行真实安装制造测试结果。

## 2026-12-27 · 恢复 Uno 控件模板资源并修复主界面模板显示

已保存用户给出的 Windows 主界面 PNG 基准至 `docs/linux/windows-mainview-reference.png`（2374×1339）；同时移除了同一图像的冗余 WebP 副本，仅保留原始 PNG。

在 Xvfb :92 + Openbox 的实际 Linux 界面复现主导航图标缺失、顶栏游戏图标不显示、主操作按钮标签不可见以及游戏设置弹窗只有空轮廓。只读对照仓库内可工作的 `UnoProbe/App.xaml` 和 `StarwardLinuxHost/App.xaml` 后发现应用 `App.xaml` 将 `XamlControlsResources` 直接放在 ResourceDictionary 子节点而非 MergedDictionaries。将其改为合并资源后，重新运行同一应用：主导航图标/活动选择样式恢复，游戏设置弹窗显示“游戏设置”、左侧设置页签、安装信息/定位游戏、命令行参数及选项控件。由此确认主要故障是应用级默认控件模板资源未合并，而不是缺少 NavigationView 页结构。

因此撤回为绕过原生导航而临时增加的重复 Linux 侧栏和对应路由代码；主视图恢复原 NavigationView/Frame 布局。保留 StartGameButton 的显式 TextBlock 前景绑定和游戏设置 FlipView 纵向普通 StackPanel 改动，后者与 Uno desktop 对 VirtualizingStackPanel Orientation 的限制相符。修复后的实际主界面尚未确认顶栏 GameSwitcher 头像条完整显示、主按钮文字及点击效果；当前截图观察设置弹窗为可见内容，不能据此宣称这些余项通过。

资源字典调整 Release 构建通过（0 errors / 209 warnings）；正式 `tools/linux/starward-linux-host-smoke.sh` 通过：provider tab/no-game navigation、单实例转发、schema v24 重启、外来目录拒绝与内容保留。`git diff --check` 通过。尚待下一轮用最终 Release 进程验证恢复原生 NavigationView 后布局、GameSwitcher 顶栏、主按钮标签和弹窗导航，并将有效的回归加入合适的 Xvfb 覆盖。不可将 smoke 的平台/启动断言等同于完整视觉验收。

## 2026-12-27 · 亚克力、游戏图标与游戏设置交互修复

用户提供新的 Windows 游戏设置参考图 `windows-game-settings-reference.png`，并指出 Linux 亚克力回退、游戏 Logo、启动按钮文字、设置页操作按钮重叠及侧栏切换问题。恢复应用级 `CustomAcrylicBrush`/`CustomOverlayAcrylicBrush`，显式设置 `AlwaysUseFallback="False"`，回退色仍保留半透明；Uno 文档说明 Skia 默认可能走纯色回退。Linux `CachedImage` 改为控件挂载后再解析资源图，并使用上游 `FileCache` 对 HTTP(S) 图片落盘缓存，缓存根为隔离数据根内的 `cache/images`。

游戏设置页把“定位游戏”和“卸载游戏”分置两列，侧栏点击直接设置目标 `FlipView.SelectedIndex`。游戏启动按钮在版本状态未决时显示本地化加载文本并禁用空操作，避免 `GameState.None` 时只剩右侧齿轮。Release 构建通过 **0 errors / 208 warnings**；`git diff --check` 通过。Xvfb+Openbox 实际启动联网 UI，等待背景完成加载后观察到底图/部分服务端卡片可见，隔离目录中产生了图片缓存文件。当前测试数据库没有已安装游戏记录，因此本轮未能运行时打开游戏设置弹窗或验证其各分页/卸载状态；截图上的这两项仍需用户的隔离安装样本做最终目视验收，不把静态布局修复写成端到端通过。

## 2026-12-27 · Uno/Linux 缓存与游戏设置分页复验

对照上游 `origin/main`（`7970990a251f7dfffe3920204dda12beaa3dbf5e`）复核 `StartGameButton` 原始布局：文字仍位于 Button 内容中，并依赖 `BoolToVisibilityReversedConverter`；Linux App 曾省略该转换器注册且 Linux csproj 未编译转换器实现。现为 Linux 项目加入上游共用转换器及资源注册，恢复按钮文本；Xvfb 实测原神详情页的 “Install Game” 可见。

设置侧栏实测暴露出 FlipView 的选择高亮会变、垂直 StackPanel 中的内容却留在旧页。现监听 `SelectionChanged` 并仅显示当前索引的 FlipViewItem；在 Xvfb :151 + Openbox 下逐项验证“基本信息”“启动设置”“自定义背景”“图形设置”内容与选中项一致。未安装游戏样本使资源管理项隐藏，卸载/打开安装目录按钮无法进行运行时验证；没有触发真实安装、启动或卸载。

Linux `CachedImage` 使用上游 `FileCache`；FileCache 修复网络下载重试边界、取消传播、缓存目录隔离、唯一临时文件与原子替换，并将缓存删除与带目录前缀的内存键保持一致。`tools/linux/dotnet-local.sh run --project tests/Starward.Runtime.Tests/Starward.Runtime.Tests.csproj` 通过，覆盖缓存键、磁盘命中、并发命中/下载、失败清理和取消传播。Linux Release 构建（`-p:Optimize=false`，规避 Uno DevServer 对优化构建的限制）通过 **0 errors / 208 warnings**；`git diff --check` 通过。

展示截图归档于 [showcase](showcase/starward-linux-showcase.png)：首页、游戏详情、基本信息、启动设置、自定义背景、图形设置。联网 API 与图片可从公开服务加载；Xvfb 未提供真实桌面合成器，不能据其证明不同桌面环境下亚克力/毛玻璃最终效果；用户数据库、真实安装目录、卸载、游戏启动及完整热更新流程均未纳入本轮验证。

## 2026-12-27 · CachedImage 磁盘命中与游戏设置图标复验

Linux `CachedImage` 继续通过上游 `FileCache` 下载并落盘 HTTP(S) 图片；在隔离数据根 `/tmp/starward-next-ScL8Gz/data` 中，原神 `display.icon.url` 映射到 PNG `cache/images/91A096FF0AD5A07656956DEF0B331F6957FCED601E6CE612`（96×96），`display.logo.url` 映射到透明字标文件 `003965B418B7BAE8540DC18CDA38A23645BF75B57CF1B31D`。Xvfb :151 + Openbox 上复验游戏设置弹窗：带逐图诊断的构建中，设置模型给出正确 URL、缓存文件命中并赋到内部 `Image.Source`，且游戏图标实际显示；移除临时日志、用最终源码重建后再次冷启动，设置页图标没有显示。故障仍未修复，现有证据表明其表现有时序/生命周期不稳定，不应将中间一次显示归功于代码改动或宣称 Linux 图标已可靠工作。

Linux `CachedImage` 现在保留 `ImageFailed` 警告，便于发现解码/加载失败；临时的逐图加载、缓存路径和赋值信息日志已移除，避免生产日志被图片请求淹没。最终源码 Release 构建通过（0 errors / 209 warnings）；最终冷启动基本信息截图 `docs/linux/showcase/settings-basic.png` 和拼图记录图标缺失这一当前结果。曾出现图标的中间截图仅作本轮诊断证据，不覆盖最终构建验证结果。此验证只覆盖联网隔离数据中的公开图像与游戏设置基本信息；没有真实安装样本，卸载、启动及安装目录操作仍未覆盖，Xvfb 也不能验收真实桌面合成器下的亚克力/毛玻璃效果。

## 2026-12-27 · CachedImage 取消令牌生命周期修复与复验

追查上一轮“首次空白、再次出现”的非确定性后，定位到 Linux `CachedImage.LoadSourceAsync` 的明确生命周期缺陷：`using var` 在一次加载结束时释放 `CancellationTokenSource`，但字段仍指向已释放对象；下一次 source/Loaded 更新在 try 之前调用 `Cancel()`，抛出未观察到的 `ObjectDisposedException`，导致后续加载中断。现改为每次加载拥有独立 CTS，先替换当前字段再取消旧任务，并在各自 `finally` 中释放；只有字段仍指向当前任务时才清空，避免较早任务收尾时清掉较新的取消句柄。

Release 构建通过（0 errors / 209 warnings）；`Starward.Runtime.Tests` 通过，覆盖 FileCache 键、磁盘命中、并发、失败清理与取消传播。Xvfb :151 + Openbox 中按单步“启动→打开游戏设置→关闭→再次打开→关闭→第三次打开”截图检查，后两次等待 GameInfo 加载完成后图标均可见；游戏详情页的 Genshin Logo/背景图也已显示。当前 `settings-basic.png` 和拼图更新为修复后图标可见的运行截图。该验证覆盖一个联网隔离数据根和多次弹窗加载，不等于所有图片编码、并发源替换、真实桌面合成器或整个 Linux 功能面均已验收；真实安装、卸载、启动与完整热更新仍待验证。

## 2026-12-27 · 游戏设置不再被游戏信息网络请求阻塞

Xvfb :151 + Openbox 复测暴露出设置弹窗此前先 `await InitializeBasicInfoAsync()`，该方法会等待 HoYoPlay `GetGameInfoAsync`；网络请求超时最长可达 HttpClient 的 100 秒，导致之后的图形设置、资源管理等初始化一直未运行，表现为图标空白且图形分页消失。`OnLoaded` 现启动基本信息加载但不等待它，然后继续初始化启动参数、自定义背景、图形设置和资源管理；基本信息仍在请求成功后异步写入绑定属性，失败仍由原方法记录错误。

验证：Linux Release build（`-p:Optimize=false`）通过，0 errors / 209 warnings；`Starward.Runtime.Tests` 通过，覆盖 FileCache 磁盘命中、并发、取消和运行时入口；`git diff --check` 通过。使用新构建重新启动隔离数据根 `/tmp/starward-next-ScL8Gz/data`，单步截图确认游戏主页加载完成；打开设置后“图形设置”入口立即可见，等待基本信息请求后 Genshin 图标及名称也出现。对照旧实例日志，确认旧版请求曾在 100 秒超时。此改动未改变网络请求/缓存策略，当前图标成功显示依赖本次 API 正常返回；弱网下基本信息仍可能延迟或为空。截图未覆盖真实已安装游戏的卸载/打开目录操作，抽卡记录样本无记录，真实热更新和桌面合成器亚克力仍未验证。

## 2026-12-27 · CachedImage 解码失败缓存失效处理

Linux `CachedImage` 的内部图片解码失败事件现在记录原始 Source，并在失败图片仍是当前显示源时按原始 HTTP(S) URL 调用 `FileCache.DeleteCacheFile`，避免像上游通用实现那样拿缓存文件 URI 去删 URL 键，也避免旧图片的迟到失败事件误删已替换的新缓存。Release 构建通过（0 errors / 209 warnings），`Starward.Runtime.Tests` 通过，`git diff --check` 通过。

运行时验证：在隔离数据根 `/tmp/starward-next-ScL8Gz/data` 将原神图标 URL 对应的缓存文件替换为非空无效内容，冷启动后日志明确出现 `Cached image failed to open from https://fastcdn.hoyoverse.com/...png: Image load failed (Failed to decode image)`，原缓存文件随后消失，确认 Uno 实际触发解码失败事件且按原始 URL 清除了磁盘缓存。关闭并重新打开游戏设置后，图标再次显示；同一缓存键文件重新生成，`file` 确认为 96×96、约 15.7 KB PNG，证明页面重载触发了重新下载并恢复图像。另在相同 Xvfb 实例单步点击“图形设置”，确认高亮与 HDR 内容同步切换。首次把有效文件在进程内替换成坏内容时没有触发新解码，是因为图片已在内存载入；因此验证必须冷启动。该测试只覆盖一个隔离数据根和一张 HTTP(S) PNG，不覆盖所有图片格式、刷新策略或所有并发 Source 替换时序；未触碰用户数据库和安装目录。

## 2026-12-28 · Linux 快速搜索不再访问 Windows 注册表

在独立 Xvfb `:153` + Openbox、显式清空 `WAYLAND_DISPLAY` 的干净启动中实测“更多 → 查找已安装游戏 → 快速搜索”，捕获到 `FindGamesDialog.FindFromRegistryAsync` 原第 69 行 `Registry.CurrentUser.OpenSubKey` 在 Linux 上触发 `NullReferenceException`。Linux 分支现读取 Steam `libraryfolders.vdf` 中的库路径并搜索各库 `steamapps/common`，另覆盖 `~/Games`；复用现有 HoYoPlay 元数据匹配与目录扫描，Windows 仍保留注册表发现路径。当前机器只读检查确认 VDF 声明了 `/mnt/game/SteamLibrary`，而此路径不在默认 Steam 根下。

正式 Release build 通过，**0 errors / 212 warnings**（Uno 未实现 API、nullable 及 NU1510 等告警）。最新构建在独立 Xvfb `:153` + Openbox 中重新打开“查找已安装游戏”并点击“快速搜索”，最终 UI 显示“未找到游戏文件”，没有 NRE；HoYoPlay 请求虽有 26–32 秒延迟，但这次已观察到扫描结束。此机 `libraryfolders.vdf` 记录的 `/mnt/game/SteamLibrary` 当前不存在，故该结果只表示当前可读库目录没有匹配安装，不能证明该缺失挂载库的发现行为，也不能算成功发现游戏。最终截图在 `/tmp/starward-linux-recheck-20261228/latest-search-result.png`；没有修改任何游戏安装目录或用户数据库。

同一最新构建中再以 `xdotool` 单步点击 HoYoPlay 游戏卡片及主侧栏：主页卡片导航到游戏主页；“祈愿记录”切换后标题、工具栏和空记录占位正确显示；“截图”切换后批量选择/转换/管理目录工具栏出现，因隔离数据无截图而显示空内容；底部应用设置切换到 About，再点 Advanced 后能显示迁移说明和目标路径。上述页面没有导航异常。未点击 Advanced 的“迁移数据”按钮，也没有触发真实截图目录操作；因此只验收页面导航/显示，不宣称这些写入类或外部桌面操作已验收。各步截图留在 `/tmp/starward-linux-recheck-20261228/`（`game-card-click.png`、`gacha-nav.png`、`screenshot-nav.png`、`settings-nav.png`、`settings-advanced-nav.png`）。

## 2026-12-28 · Linux HttpClientFactory Brotli 自动解压

此前只在 `GenshinBeyondGachaClient` 无参构造路径设置了 `SocketsHttpHandler.AutomaticDecompression`，而 Linux DI 注册会向该 Singleton 注入 `IHttpClientFactory.CreateClient()` 返回的默认 `HttpClient`，因此该设置不会生效。现将 Brotli/GZip/Deflate 自动解压及 HTTP/2/3 连接设置移到 Linux `AddHttpClient().ConfigureHttpClientDefaults(...)` 的 primary handler，覆盖该实际注入链；Genshin 客户端手动构造时的 handler 设置保留。

Linux Release build 通过（0 errors / 212 warnings）。首次在干净根未暴露分析入口；随后找到并重启既有隔离 fixture（不触碰工作区原始数据库），Xvfb `:153` 中单步打开 Genshin 主页及「千星奇域颂愿」页。应用日志确认 `GenshinBeyondGachaInfo.json` 请求由默认 `HttpClient` 返回 HTTP 200，页面有完整统计卡/记录；隔离库 `GenshinBeyondGachaInfo` 从原有 1,013 条更新到线上 1,981 条，合成祈愿记录仍为 16 条，未见该请求对应的 JSON 解析异常。该证据覆盖 DI 注入链、Brotli 解压、JSON 反序列化和隔离库更新；运行日志中其他 HoYoPlay 请求仍有 TLS connection reset，不影响这次静态资料请求成功。截图与日志留在 `/tmp/starward-httpcheck-20261228/`。原始数据库保持未改动。

## 2026-12-28 · 已安装状态游戏设置布局目视回归

用 SQLite `.backup` 从分析 fixture 建立独立副本 `/tmp/starward-ui-installed-fixture-20261228`，只在副本 `GameEntry` 添加指向临时目录 `/tmp/starward-ui-installed-fixture-20261228/game` 的 Genshin Global 样本。首次空目录时 Xvfb `:153` 中主按钮 “Resume Download” 可见，设置 Basic Information 中卸载按钮位于标题行、打开安装目录入口位于独立路径行，二者没有重叠。随后只在该临时目录添加 0 字节 `GenshinImpact.exe` 与 `game_version=99.0.0` 的合成 `config.ini`，重启后页面显示 “Start Game”；点齿轮后再次确认设置按钮分离且 Genshin Logo 可见。没有执行该占位 exe，也没有触发真实安装/卸载。截图为 `/tmp/starward-ui-installed-fixture-20261228/home.png`、`genshin.png`、`settings-basic.png`、`genshin-startgame.png`、`settings-startgame.png`。

此项只证明当前英文环境和合成安装路径下按钮排布、Resume Download 与 Start Game 文本可见。随后单步点击设置侧栏“Resource Management”，内容面板/选中项同步切换并显示 Cutscene Resource Management 控件与说明；在隔离数据库中将开关开/关各一次，打开后本地资源容量和 Manage Resource 按钮出现，关回后隐藏，最终 SQL 确认 `EnableCutsceneManage=False`。截图 `/tmp/starward-ui-installed-fixture-20261228/settings-resource-management.png`、`settings-resource-on.png`、`settings-resource-restored-off.png`。未点击 Manage Resource、打开目录、卸载、修复、下载或启动按钮，不代表这些操作行为正确；也未覆盖中文布局、不同缩放/分辨率或真实游戏安装样本。原始用户数据库与安装目录未修改。

随后发现点击 Manage Resource 时 `CutsceneResourceWindow` 使用无参对象初始化，Loaded 阶段 `CurrentGameId` 尚未可靠赋值，导致 `GameEntryService.GetFromId` 报 SQLite 参数缺失。现改为 `CutsceneResourceWindow(GameId currentGameId)` 必需构造参数，并在唯一调用点传入当前游戏。Release build 通过（0 errors / 212 warnings），Linux 安装器回归通过。冷启动隔离 fixture 后再次点击 Manage Resource，日志已实际进入 `cutscene.en-us.json`、区域列表和 `query_cur_region` 请求，未再出现 SQLite 参数异常；Xvfb 当前只稳定显示设置窗口，WebView 管理页面尚未形成可展示独立窗口，故不宣称管理页视觉/删除流程已验收。相关截图和日志在 `/tmp/starward-ui-installed-fixture-20261228/`。

## 2026-12-28 · Genshin 热更新检查路径 Linux 化

审阅原版 Genshin 热更新检查发现 11 处 `Path.Combine(installPath, folder, @"Persistent\\...")` / `@"StreamingAssets\\..."` 把 Windows 反斜杠子路径当作一个片段。在 Linux 上它会查找文件名中含反斜杠的错误路径，导致 ChannelName、ScriptVersion、base resource hash、DownloadPref、PatchDone 及 revision 检查都误判缺文件，Linux 热更新状态探测无法按标准目录工作。现改成独立的 `Path.Combine` 片段，保留文件名大小写与目录结构；Windows 上 `Path.Combine` 仍产出原生反斜杠路径。

Linux 正式 Release 构建通过（0 errors）；`Starward.GameInstall.Linux.Tests` 通过，覆盖 Linux GameFile schema、statx 文件身份、同卷硬链接创建、无匹配拒绝，并在临时安装树中反射调用实际的 `CheckChannelNameAndScriptVersionAsync`、`CheckBaseResVersionHashAsync` 与 `CheckDownloadPrefAsync`：分别读取 `GenshinImpact_Data/Persistent` 标记、读取 `GenshinImpact_Data/StreamingAssets/res_versions_streaming` 并核对 MD5、以及解码 `Persistent/DownloadPref` 后检查逐行 JSON manifest 的资源分类。`git diff --check` 通过。当前没有真实 Genshin 安装树或下载/补丁 fixture，因此没有端到端调用 `CheckUpdateAsync` 或执行网络热补丁；联网 revision/patch 节点、真实文件替换和中断恢复仍未验收。没有修改用户安装目录或数据库。

## 2026-12-28 · Genshin Beyond 祈愿分析页 Pivot 初始化兼容

用同一 Xvfb 实例单步点击 Genshin “千星奇域颂愿”侧栏后，旧版在 `GenshinBeyondGachaPage.InitializeComponent()` 创建 `Pivot` 子项时被 Uno `Pivot.SynchronizeSelectedItem()` 的 `NullReferenceException` 中断，主导航只记录失败，页面无法打开。两处统计 Pivot 在 XAML 逐项建项时显式设置 `SelectedIndex="0"`；移除这两个过早的初始索引，保留 Windows 侧的默认初始选择和运行时双向选择同步。

Linux Release build 通过，**0 errors / 212 warnings**。重启当前隔离实例并逐步点进该页后，`Miliastra Wonderland Ode` 标题、记录更新工具栏和无记录占位正常显示，未再出现 Pivot/导航异常。之后页面的静态资料更新请求收到无法解析为 JSON 的响应（首字符 `S`），由既有 `UpdateGachaInfoAsync` catch 记录；该网络资料失败没有阻止页面打开，但当前隔离数据库无该分析页记录，故统计图表及有数据的 Pivot 交互仍未验收。截图 `/tmp/starward-linux-recheck-20261228/pivot-fix-page.png`。

随后只读核对原始 `StarwardDatabase.db` 与现有 UIGF 文件，`GenshinBeyondGachaItem`/`hk4e_ugc` 均为 0 条；原数据库 `GenshinBeyondGachaInfo` 有 1013 条静态元数据。为验证真实 XAML 数据模板而不把假数据写进原库，将静态表复制到新建隔离副本 `/tmp/starward-linux-gacha-fixture-20261228`，另插入 16 条明确使用 fixture UID `900000001` 的合成 2–5 星记录（两类卡池各 8 条）。Xvfb 中完整打开分析页，两类统计卡、计数/平均值、列表图标和物品名均显示；再分别点击左栏 3★ 与右栏 4★，两侧列表和分段选中态同步变化，未触发 Pivot 异常。截图 `/tmp/starward-linux-recheck-20261228/gacha-synthetic-stats.png`、`gacha-synthetic-left-pivot.png`、`gacha-synthetic-right-pivot.png`。这验证的是布局、绑定和切换交互，不是统计公式对真实记录的正确性；原始数据库保持只读、未改动。静态资料在线刷新仍报非 JSON 响应，合成副本已有静态图标表所以不依赖该请求显示图标。

## 2026-12-28 · 资源管理窗口 Linux 映射复验

继续用隔离 Genshin fixture 在 Xvfb + Openbox + xdotool 下逐步验证主页 → Genshin 详情 → 游戏设置 → 资源管理。主页背景、详情 Logo、启动按钮文字、游戏设置 Logo、资源管理侧栏和“定位游戏/卸载游戏”布局均实际显示。独立 `DISPLAY=:155` 中发现构造阶段 `CenterInScreen` 令新窗口保持 `IsUnMapped`；现将资源管理窗口 Linux 尺寸设置留在构造阶段，窗口 `Activate()` 后再定位，并使用 Uno 推荐的 `Window.Activate()` 显示窗口。另保留资源管理 Window 引用并在关闭事件清理。Linux Release 构建通过 **0 errors / 213 warnings**，`git diff --check` 通过；独立 Xvfb 实测管理窗为 `624x900`、`IsViewable`，且 WebView 子窗口存在。

Linux X11 不实现 `WebResourceRequested` 自定义响应，因此不能直接复用 Windows WebView2 拦截器。现改用 Uno X11 WebKit 后端已经提供的 `unoWebView` ScriptMessage 通道：页面加载完成后注入受限 `fetch` shim，由 `WebMessageReceived` 在宿主端处理 `/api/cutscene/listfile`、`/api/cutscene/progress` 和 `/api/cutscene/update`，响应再通过 `ExecuteScriptAsync` 返回页面。独立 `DISPLAY=:155` 冷启动并单步点击后，管理页面不再显示 “Cannot connect to Starward”，实际显示 `Files 0 / 310`、分类筛选、清单条目和“无本地 cutscene 文件”提示；截图 `/tmp/starward-ui-webmessage-20261228/manage-page.png`。这证明了页面加载、消息往返、manifest 解析和无本地资源状态渲染，不等于删除/下载/热更新执行已验收；本轮未点击删除、下载、修复或启动，原始用户数据库和真实游戏安装目录未修改。既有展示图见 [showcase](showcase/starward-linux-showcase.png)。

随后用公开 `cutscene.en-us.json` 中 `OSRELWin7.3.0` 的首条 manifest path，在隔离游戏安装树内创建 0 字节 `Cs_ZD_AQ703703_BCM_Boy.usm` 占位文件。首次刷新仍显示 `Files 0 / 310`，核对 fixture SQLite 后发现当前实例的 `GameEntry.InstallPath` 指向另一个隔离目录；把占位文件放入数据库实际指向的 `/tmp/starward-ui-installed-fixture-20261228/game` 后，仍为 0，定位到资源管理器自己的 `CNVideoPath`/`OSVideoPath` 常量含 Windows 反斜杠，Linux `Path.Combine` 把整个子路径当成错误单段。现改为使用正斜杠分隔的相对路径（Windows .NET 也接受），Linux Release build 通过 **0 errors / 213 warnings**。新构建冷启动、同一实例点清单刷新后页面显示 `Files 1 / 310`、`244.6 MB / 47.20 GB`，并将 Chapter VII 显示为部分本地状态；展开该章节后其 Act VIII 子组标记与父组汇总一致。截图 `/tmp/starward-ui-cutscene-pathfix-20261228/manage-start.png`、`manage-expanded.png`。此处仅为 0 字节合成文件的目录枚举/manifest 匹配与页面状态验证，没有勾选删除、没有下载/修改真实游戏资源，也未验证真实更新执行。
## 2026-12-28 · Linux WebView 消息桥边界复核

复核 X11/WebKit 的 `unoWebView` 消息桥后，为 Linux cutscene 请求增加 JSON object 形状检查、请求 ID 范围（1–1,000,000）和 64 KiB 请求体上限；继续要求消息来源为 HTTPS `starward-static.scighost.com`，只处理 `listfile`、`progress` 和 `update` 三个固定路径/方法。该改动只收紧宿主边界，不扩大网页可调用的本地 API，也没有改变 Windows WebView2 拦截路径。

变更后正式 `Starward.Linux` Release 构建通过（**0 errors / 213 warnings**），`git diff --check` 通过；在 tmux 中运行 `tools/linux/starward-linux-host-smoke.sh`，Xvfb + Openbox 下窗口映射、提供方切换、无游戏返回、同数据根激活转发、schema v24 重启复用和外来非空目录拒绝全部通过（`SMOKE_EXIT=0`）。资源管理页面此前的 manifest/fixture 截图仍有效：`/tmp/starward-ui-webmessage-20261228/manage-page.png`、`/tmp/starward-ui-cutscene-pathfix-20261228/manage-start.png`、`manage-expanded.png`。

本轮没有点击删除、下载、修复、启动，也没有对原始数据库或真实游戏安装目录写入；真实 cutscene 热更新和真实 Genshin 热更新仍未端到端验收。
## 2026-12-28 · CachedImage/FileCache 回归

在 tmux 中运行 `tests/Starward.Runtime.Tests/Starward.Runtime.Tests.csproj`，通过 `runtime launch and FileCache key, hit, concurrency, cancellation checks`（`RUNTIME_TEST_EXIT=0`）。该测试覆盖磁盘缓存文件名/命中、并发合并和取消清理；结合前述 Xvfb 页面截图，当前可以确认 CachedImage 的 Linux 磁盘缓存链路和主要图片显示路径已验证，但未把所有远端图片源、断网恢复和真实桌面缩放矩阵视为完成。

## 2026-12-28 · Cutscene blocklist 删除路径约束

沿 cutscene 更新调用链复核发现，界面虽过滤 `..` 子串，但安装器 `CutsceneManageStep` 仍直接将 blocklist 条目交给 `Path.Combine` 并删除文件；绝对路径或绕过 UI 的调用可能影响安装根目录外的目标。新增 `CutscenePathHelper.TryResolve`，只接受 Genshin 两种明确的 `StreamingAssets/VideoAssets/StandaloneWindows64/` 相对路径前缀，拒绝 rooted/`.`/`..` 路径，并在实际删除入口再次解析到安装根目录内；Windows 反斜杠清单路径在 Linux 统一规范化为 `/`。UI 过滤和 installer 删除入口共用同一校验；UI 请求只要包含无效条目就立即失败，避免列表被滤空后误走“下载全部缺失 cutscene”的更新路径。另通过 HTTPS 读取上游公开英文清单（`OSRELWin7.3.0` 等 dispatch，共 1,178 条），逐条检查路径前缀和路径段：**1,178 条全部符合，0 条含空段、`.` 或 `..`**；该检查只验证公开 metadata，不请求或修改游戏文件。

`Starward.GameInstall.Linux.Tests` 通过，新增有效相对路径、根目录边界、Windows 分隔符、路径遍历和绝对路径用例（`GAMEINSTALL_TEST_EXIT=0`）。正式 Linux Release 全量构建通过（**0 errors / 213 warnings**），最终增量构建通过（**0 errors / 2 warnings**）；`starward-linux-host-smoke.sh` 在 Xvfb/Openbox 下通过（`SMOKE_EXIT=0`），`git diff --check` 通过。未启动真实 cutscene 更新任务；本次校验没有删除任何 fixture 或真实游戏文件，因此下载/更新执行与取消恢复仍需单独在可丢弃安装副本中验证。

## 2026-12-28 · Linux 桌面测试截图

截图设置页原 Linux `TestCaptureAsync` 固定提示不可用。现新增 `LinuxDesktopCapture`：Wayland 会话优先调用 `grim -`，X11 使用 `import -window root png:-`，捕获输出先落同目录临时文件、成功且非空后原子替换目标；截图设置页保存到 `Screenshots/Starward/`，按当前 PNG/AVIF/JXL 选择用现有 Linux `ImageBatchConverter` 转码，并在开启自动复制时调用 Wayland `wl-copy` 或 X11 `xclip`。X11 clipboard-owner 可能继续后台持有 selection，因此应用最多等待 1 秒确认 xclip 启动后返回，避免截图命令/UI 一直忙碌。全局截图快捷键仍未接入 Linux compositor，当前仅替换设置页“测试截图”路径；Wayland 实际捕获尚未在本机 Wayland compositor 验收。

Runtime 测试通过 fake capture/clipboard 命令覆盖 stdout 保存、失败退出不发布半成品，以及 `xclip` 的 MIME/含空格路径参数（`RUNTIME_TEST_EXIT=0`）。Xvfb `:163` + Openbox 中逐步进入 Screenshot 设置后点测试按钮，实际生成 `/tmp/starward-linux-capture-ui-20261228/Screenshots/Starward/Starward_20261228_06324558.png`（PNG，1200×800）；读取 X11 clipboard 的 `/tmp/starward-linux-capture-ui-20261228/clipboard.png` 与保存文件 SHA-256 相同，clipboard target 为 `image/png`。页面截图证据为 `/tmp/starward-linux-capture-ui-20261228/screenshot-settings-final.png` 与 `test-capture-result.png`。仅 PNG/X11 已端到端确认；AVIF 第二次 UI 点击未生成新文件，故 AVIF/JXL 实际格式输出、Wayland `grim`/`wl-copy` 和全局游戏截图仍未验收。最终 Release build **0 errors / 213 warnings**，最终正式 Xvfb smoke 通过，`git diff --check` 通过。

随后在同一隔离 Xvfb `:163` + Openbox 会话中重新逐步导航到 Screenshot 设置页，确认 AVIF 与 Auto Copy 选项处于选中状态，再单击一次 Test Screenshot。此次成功生成 `/tmp/starward-linux-capture-ui-20261228/Screenshots/Starward/Starward_20261228_07011458.avif`；`magick identify` 确认 AVIF、1200×800、8-bit sRGB，文件大小 100,778 bytes。X11 clipboard target 为 `image/avif`，读回内容与文件 SHA-256 均为 `aaf191d316dfdd48c4eedf333f0b3fec175e8fb7fbc6f121a8856982b0745d48`；未残留临时 PNG。逐步截图为 `step-game-card.png`、`step-app-settings.png`、`step-screenshot-settings.png`、`step-avif-test.png`。因此 AVIF/X11 测试截图和自动复制现已端到端验证；JPEG XL、Wayland 桌面捕获/剪贴板与全局游戏截图快捷键仍未验收。

继续在同一设置页单步切换 JPEG XL 并执行一次 Test Screenshot，成功生成 `/tmp/starward-linux-capture-ui-20261228/Screenshots/Starward/Starward_20261228_07034993.jxl`；`magick identify` 确认 JXL、1200×800、8-bit sRGB，大小 88,310 bytes。X11 clipboard target 为 `image/jxl`，读回内容和文件 SHA-256 均为 `0b6694a8a9fb6dd862e0ba226d6d91792e680f49e60e7044a0e8f08a834c5755`。设置页逐步截图为 `step-jxl-selected.png` 与 `step-jxl-test.png`。至此 PNG、AVIF、JPEG XL 三种测试截图在 X11 下均有 UI 端到端保存验证；AVIF/JXL 自动复制也分别以 MIME 和字节哈希确认。Wayland 和全局游戏截图快捷键仍未验收。

同次会话的实际主视图回归中，从启动后的游戏选择页点 Genshin 卡片后进入主页，主页 Logo、标题、公告和 Install Game 文本可见；底部应用设置入口可打开设置页，设置子侧栏切至 Screenshot 正常。无游戏时选择页返回箭头按 `LauncherConfigView.GoBack()` 的 Linux 分支有意保持选择页可见，避免关闭唯一可用的游戏选择面；该行为不是鼠标失效。选中游戏后，MainView 侧栏切到 Screenshot 显示批量选择/转换/目录管理工具栏，切到 Wish Records 显示标题、更新/设置工具栏和“No Gacha Records”空态。证据截图：`step-game-card.png`、`step-app-settings.png`、`step-screenshot-settings.png`、`step-main-sidebar-screenshot.png`、`step-main-sidebar-gacha.png`。这些只验证导航与页面可见性，未触发游戏启动、祈愿导入、目录管理或其他写入动作。

## 2026-12-28 · UIGF 窗口与 Linux 文件选择器复测边界

继续针对祈愿记录分析页，用与 RandR 一致的 Xvfb `:164`（1280×1024）+ Openbox 逐步点击设置 → Import & Export → UIGF v4.2。设置和菜单导航可用，但二级窗口实际仍为 1024×640、左上角 `(0,0)`，未按 `CenterInScreen(1200,676)` 调整；窗口内容可显示，但不能据设置意图声称已居中/正确尺寸。先前 Xvfb `:163` 根窗口尺寸与 RandR 不一致也造成截图裁切，该旧现象不作为窗口定位根因。尝试的 X11 原生几何方案没有纳入源码，保留既有实现；UIGF v4.2 窗口定位仍是明确待修项。证据：`/tmp/starward-linux-capture-ui-20261228/xvfb-1280-uigf-xlib-result.png`，根/子窗口树与 geometry 可用 `xwininfo -root -tree` 复核。

在 Xvfb 中点 UIGF v4.2 Import 页的 Select File 后没有 X11 chooser 窗口；同时观测到当应用错误继承宿主 `WAYLAND_DISPLAY`/session DBus 时，Uno picker 请求会进入宿主 `xdg-desktop-portal` 的请求树而非 Xvfb。取消并终止的仅是 `/tmp/starward-linux-capture-ui-20261228` 隔离应用。清除宿主 Wayland/DBus 变量重启 Xvfb 后仍未出现 chooser；没有执行 UIGF 导入，也没有向分析页写入真实抽卡记录。因此当前 Xvfb 证据不证明 Linux 文件选择器可用，分析数据导入及非空统计面板仍需在 Linux/X11 picker backend 修复后验证。UI 截图：`xvfb-1280-uigf-import-tab.png`、`xvfb-1280-file-picker.png`、`step-uigf4-file-picker.png`。

## 2026-12-28 · KDialog X11 picker 实际可见性复验

Linux X11 文件选择器改为优先启动 KDialog，未安装时再使用 Zenity；Wayland 仍由 Uno picker/portal 路径处理。`LinuxFileDialogCommand` 为打开单/多文件、保存和目录选择分别构造 argv，调用时使用 `ProcessStartInfo.ArgumentList`，不经过 shell。Runtime 回归覆盖过滤器、多选、含空格的建议保存路径和目录参数，通过；Linux Release build 通过 **0 errors / 213 warnings**。

在现存隔离数据根 `/tmp/starward-linux-picker-20261228` 上以 Xvfb `:165` + Openbox 重走主页 → Wish Records → Setting → Import & Export → UIGF v4.2 → Import。页面点击 Select File 后，X11 窗口树出现可见 `KDialog`，实际截图中 chooser 居中显示、JSON 过滤器为 `*.json`；点 Cancel 后 KDialog 退出，Starward 页面仍存活。逐步截图：`step-02-wish-records.png`、`step-03-wish-settings-menu.png`、`step-04-import-export.png`、`step-05-uigf42-window.png`、`step-06-uigf42-import-tab.png`、`step-07-native-picker.png`、`step-17-picker-cancel-button.png`，均在 `/tmp/starward-linux-picker-20261228/`。

这次只证明 X11 下从正式 UIGF Import 页发起的文件选择器可见且可取消；尚未成功选中样本、观察导入预览或执行导入，因此不宣称数据导入/非空分析完成。UIGF v4.2 子窗口仍实际位于 `(0,0)`、约 `1024x640`，尺寸/居中问题未解决。输入法映射干扰了本轮自动路径输入，未确认所选文件；没有向隔离数据库或用户原始数据库写入祈愿记录。

## 2026-12-28 · UIGF 窗口尺寸复验

在 Xvfb `:167`/`:169`/`:170` 等全新隔离实例中复查窗口创建时序：原窗口在构造阶段未设置尺寸，实际 client geometry 为 `1024x640`；现在 `UIGF4GachaWindow.InitializeWindow()` 显式请求 `1200x676`。Release build 通过 **0 errors / 213 warnings**。Xvfb/Openbox 窗口树确认 UIGF 窗口已从 `1024x640` 变为 `1200x676`，截图 `/tmp/starward-linux-uigf-verify-20261228/step-06-uigf-window.png`。

窗口位置仍未修复：X11 下 AppWindow `CenterInScreen` 与经 Xlib/EWMH 尝试的程序定位没有移动 Openbox frame；手动 WM 移动实验可以把窗口移到 `(40,174)`，证明 compositor 本身支持移动，但不证明应用已实现自动居中。未保留无效 helper。最终可确认的是尺寸正确、位置仍在 `(0,0)`，不能宣称居中通过；真实 UIGF 文件选择/预览/导入也仍未完成。

## 2026-12-28 · UIGF X11 选择与隔离导入端到端验证

为避免键盘布局造成路径输入歧义，将现有用户 UIGF v4.2 文件只读复制到专用临时 HOME：`/tmp/starward-linux-uigf-fixture-home-20261228/gacha.json`；副本 SHA-256 与来源 `/home/moyan/Games/Starward/Starward_UIGF_20261225_204913.json` 完全一致。该文件包含原神 392 条、星铁 711 条抽卡记录。以 Xvfb `:175` + Openbox 启动全新隔离数据根 `/tmp/starward-linux-uigf-import-20261228`，从原版 Wish Records → Setting → Import & Export → UIGF v4.2 → Import 逐步操作；KDialog 初始目录直接列出 `gacha.json`，JSON 过滤器正确，选中并打开后原版预览显示两份 UID 档案、记录数、最近时间/名称和头像。逐步证据在 `/tmp/starward-linux-uigf-import-20261228/`，特别是 `step-07-picker-home.png`、`step-09-preview.png`、`step-12-import-result.png`。

在点击 Import 前确认隔离 DB 的 Genshin/Star Rail/ZZZ/Genshin Beyond 四类记录均为 0；点击后 UI 两行均显示 “Import successful”，服务日志报告 hk4e 392 条、hkrpg 711 条。SQLite 复核结果为 `GenshinGachaItem=392`、`StarRailGachaItem=711`、其他两表为 0。输入文件只复制未改，真实用户原始 DB、游戏目录和原始 UIGF 文件均未写入。

该全新隔离实例没有任何 `GameEntry`/pinned game；因此回到主 Wish Records 后仍显示无记录态，是无当前游戏的导航状态，不作为导入失败证据。为排除尝试加的测试入口，已从临时 DB 删除所有误写的源码脱敏占位 GameId/setting 行；最终 fixture `GameEntry=0`、`CurrentGameId` 设置行=0，导入的 392/711 条仍在。要继续验证非空分析图表和统计，需要先在另一个隔离 fixture 中创建一个合法 pinned `GameEntry`（含真实 HoYoPlay game ID/launcher ID），或通过原版游戏选择流程建立该入口；这项目前未验收。UIGF 窗口依旧为 `1200x676`、左上角 `(0,0)`，自动居中问题未解决。

## 2026-12-28 · 非空祈愿分析页和统计卡片 Uno 兼容修复

在独立数据根 `/tmp/starward-linux-uigf-pinned-20261228` 中通过原版 Find Installed Games → Select Folder 选择本机原神目录 `/mnt/game/hk4e_cn`。发现器联网取得当前 HoYoPlay 游戏元数据，界面匹配并展示原神、安装路径、`7.2.0` 和目录大小；经原版 Add Games 写入隔离数据库，得到 1 条 pinned `GameEntry`。没有对该安装目录执行修改、更新、卸载或启动。之后从原版导航进入 Wish Records，UI 显示导入的 UID，统计卡片分别呈现 Permanent Wish 32、Character Event Wish 359、Weapon Event Wish 1，卡内包含时间范围、五星平均/UP、星级统计和保底条形图。截图 `/tmp/starward-linux-uigf-pinned-20261228/step-08-find-results-loaded.png`、`step-09-game-added.png`、`step-20-gacha-after-fix.png`；SQLite 复核该隔离库为 392 条 Genshin 记录和 1 条 GameEntry。原始数据库、UIGF 文件和游戏安装目录没有被写入。

非空页首次打开时复现 `GachaStatsCard.InitializeComponent()` 期间 `Pivot.SynchronizeSelectedItem()` 的 `NullReferenceException`，定位到 Pivot 在 XAML 逐项创建 PivotItem 时设置 `SelectedIndex="0"` 过早触发同步。移除 `GachaStatsCard` 与 `ZZZGachaStatsCard` 的该初始属性，保留原有 `SelectionChanged` 处理与运行期选择。修复后正式 Linux Release 构建通过（0 errors / 213 warnings），同一隔离数据库、同一 Xvfb `:176` 会话冷启动并重新打开 Wish Records 后完整显示三张非空统计卡；截图 `step-20-gacha-after-fix.png` 是修复后证据。Runtime 测试命令退出码为 0，`git diff --check` 通过。此处只验证原神祈愿卡片在单一 X11 分辨率/语言环境下；ZZZ 卡片仅做同类初始化修复并由构建覆盖，尚无非空 ZZZ 数据实测，其他缩放/语言组合也未覆盖。

## 2026-12-28 · Wayland host 版本边界

用户澄清目标为 Wayland 桌面可用且行为与 X11 一致，不要求原生 Wayland 协议后端。本项目继续使用 Uno X11 host（`Program.Linux.cs`），在 Wayland 桌面由 XWayland 提供兼容显示；本机 Hyprland 会话的 `WAYLAND_DISPLAY=wayland-1`、`DISPLAY=:1`，`xdpyinfo` 可正常连接 XWayland。Uno 7.0.65 WebView 文档要求 Wayland 会话下将 GTK WebView 设为 X11 backend，因此 Linux 入口现于同时检测到 Wayland 与 X display 时设置 `GDK_BACKEND=x11`，使宿主和嵌入式 WebView 选择一致的 XWayland 路径。该配置改动已落地，正式 Linux Release 构建通过（0 errors / 212 warnings），`git diff --check` 通过；用户明确无需 Wayland 运行实测。此处的“Wayland 可用”指 Wayland 桌面上的 XWayland 兼容运行，并非原生 Wayland host；原生 host 另受当前 Uno 稳定版 API 能力限制，不作为本轮要求。

## 2026-12-28 · UIGF 子窗口居中调用时序复验

在 Xvfb `:176`/Openbox、显示尺寸 `1280×1024` 的实际 UIGF v4.2 窗口中确认新建窗口仍位于 `(0,0)`。Linux `WindowBase.CenterInScreen` 的 Uno `AppWindow.Move` 调用分别从内容 `Loaded` 与首次 `Activated`（再延迟到 Dispatcher 下一轮）触发，均未移动 UIGF 窗口；`wmctrl` 手动移动可将其移到 `(40,174)`，证明 Openbox 允许移动。无效的事件/dispatcher 尝试已撤回；当前仍仅显式设为 `1200×676`，自动居中未修复。截图 `/tmp/starward-linux-uigf-pinned-20261228/step-37-after-activation-center.png` 显示未居中的裁切画面，`step-38-manual-center-control.png` 显示 WM 手动移动后的完整窗口；本项不声称通过。

本轮先排除 X11 ABI 编译错误，Release build 一度恢复为 **0 errors / 212 warnings**。进一步按 Xvfb `:176` + Openbox 逐步重启并重开 UIGF：主页和非空原神祈愿分析均正常，设置菜单能打开，UIGF v4.2 窗口可见且尺寸 `1200×676`，但 client geometry 仍为 `(0,0)`。尝试通过 EWMH `_NET_MOVERESIZE_WINDOW`、`XMoveWindow` 和首次 `Activated` 后排队调用 `CenterInScreen`，均未改变新窗口位置；直接 `xdotool windowmove` 能将其移至 `(40,174)`，说明 WM 接受手动移动。无效的临时 helper 与事件调用已撤回，正式项目保留此前 `AppWindow.Move` 路径，居中仍未解决。新截图 `/tmp/starward-linux-uigf-pinned-20261228/step-50-wish-records.png`、`step-51-settings-menu.png`、`step-52-import-menu.png`、`step-56-uigf-center-final.png`；最后一张用于显示失败状态，不作为视觉验收通过证据。需要基于 Uno X11 窗口 host 的实际生命周期/窗口 ID 继续定位，不再叠加未验证的 X11 ABI helper。

## 2026-12-28 · UIGF 子窗口 X11 居中修复

对 `Uno.WinUI.Runtime.Skia.X11` 6.7.462 的 `X11WindowWrapper` IL 和运行日志复核后，发现 `WindowBase.CenterInScreen` 在 Linux 调用 `DisplayArea.GetFromWindowId` 会抛异常，因此此前 `AppWindow.Move/Resize` 实际没有执行。Linux X11 适配现改为通过 `XOpenDisplay` / `XDefaultScreen` / `XDisplayWidth` / `XDisplayHeight` 获取屏幕尺寸，不调用未实现的 `DisplayArea`；仍使用 Uno 的 `AppWindow.Move/Resize`。UIGF 窗口首次激活后延迟 200ms 调用居中，避免在 X11 host 完成创建/映射前设置几何。

正式 Release 构建通过 **0 errors / 210 warnings**。在 tmux 中用 Xvfb `:176`（1280×1024）+ Openbox，逐步进入主页、Wish Records、Setting、Import & Export、UIGF v4.2；`wmctrl -lG` 与 `xwininfo` 均确认 UIGF client 为 **1200×676、(40,174)**，截图 `/tmp/starward-linux-uigf-pinned-20261228/step-62-x11-sized-center.png` 显示完整窗口及两条祈愿档案。`docs/linux/PROGRESS.md` 前一节记录的是本修复前的失败实验，现由本节成功结果取代。当前只在 Xvfb/Openbox 单显示器验证；多屏和非 X11 原生 host 的定位未覆盖。

同一隔离运行实例继续复核主页与游戏设置 UI：Genshin 详情页的 Logo、动态背景、公告卡片和 `Install Game` 文本均可见；游戏设置弹窗的 Logo 正常，逐步切换 `Basic Information`、`Startup Setting`、`Custom Background`、`Graphics Setting` 后，内容和侧栏高亮同步变化。截图为 `/tmp/starward-linux-uigf-pinned-20261228/step-65-game-detail.png`、`step-66-game-setting.png`、`step-67-startup-settings.png`、`step-68-custom-background.png`、`step-69-graphics-settings.png`。该 UI 当前呈现未安装状态，因此卸载游戏、打开安装目录和资源管理入口没有显示；虽然隔离 DB 保留一条指向现存目录的 GameEntry，本次尚未确认应用为何未将其识别为已安装，也没有点击定位/卸载或触碰游戏目录。游戏安装态的按钮重叠修复因此仍未获得真实可见状态验收。

随后以隔离运行日志和只读 DB 记录交叉核对上述未安装状态：`GameLauncherSettingDialog` 查询的 `CurrentGameId.GameBiz` 为 `hk4e_global`，隔离 DB 中唯一安装项为 `hk4e_cn`；同区域条目数为 0、同 ID（忽略大小写）也不匹配。已确认这次状态由 fixture 区域选择与安装记录不一致导致，不是 `/mnt/game/hk4e_cn` 路径失效。没有伪造 global GameId/LauncherId 或添加别名记录，也没有改真实/隔离数据库。卸载、安装目录操作按钮的布局仍需通过正常选择 CN 区服并匹配真实 GameEntry 的界面流程验收；本轮只读取了当前设置画面。

## 2026-12-28 · 截图目录的 Linux 分隔符兼容

检查截图页的游戏内截图路径时，发现 Star Rail 的默认相对目录仍以 Windows 反斜杠拼接；HoYoPlay 返回的配置目录也可能带反斜杠。在 `ScreenshotPage.GetGameScreenshotPathAsync` 将最终相对路径中的 `\` 转换为当前平台的目录分隔符，再交由 `Path.Join` 组合，避免 Linux 下把反斜杠当作文件名字符而漏扫游戏目录。Release 构建通过 **0 errors / 210 warnings**。

运行时边界：现有 Xvfb `:176` 实例当前停留在无 pinned game 的选择器页面，无法进入真实游戏截图目录并证明扫描结果；本轮没有伪造 UI 验收。截图 `/tmp/starward-linux-uigf-pinned-20261228/step-77-current-screen.png` 记录了此时页面状态。文件扫描/变更监听代码仍需用含真实游戏截图样本的隔离安装 fixture 端到端检查；Wayland 截图捕获 portal 与截图设置中的捕获操作仍未接通。

补充检查游戏发现入口：单步点击搜索按钮后，原版 `Find Installed Games` 对话框显示 `Quick Search`、`Select Folder`、`Scan All Drives` 三项（`step-78-open-find-games.png`）；点击 `Select Folder` 后成功打开 KDialog 文件夹选择器（`step-79-folder-picker.png`）。该 Xvfb 环境的键盘布局把直接路径输入转换成非预期文本，剪贴板粘贴也没有在 KDialog 中导航到目标目录；已取消选择并关闭对话框，未写入安装记录或游戏目录。由此确认入口与 Linux picker 可见可开，但扫描目录成功路径仍未在本会话复验。

## 2026-12-28 · 截图库与缓存回归复核

重新运行 `rtk bash tools/linux/dotnet-local.sh run --project tests/Starward.Runtime.Tests/Starward.Runtime.Tests.csproj -c Release`，通过 `runtime launch, FileCache, and Linux desktop capture command checks`。测试源码覆盖 FileCache 磁盘命中、同 URL 并发合并、缓存删除后失效、HTTP 下载落盘/临时文件清理和取消传播；隔离运行目录 `/tmp/starward-linux-capture-ui-20261228/cache/images` 当前也有真实缓存图片文件，说明主应用已创建 Linux 图片缓存目录并使用磁盘缓存。该回归不等于 CachedImage 所有图片源和桌面缩放组合完成。

在 Xvfb `:164` 单步点开左侧 Screenshot 导航，截图 `/tmp/starward-linux-capture-ui-20261228/step-87-screenshot-navigation.png` 显示截图页工具栏/导航可用，但当前隔离实例没有 pinned game，列表为空，不能证明游戏目录截图已扫描。随后切换该显示器到临时 US 键盘布局并逐步复查游戏发现：关掉一个覆盖主窗口的 UIGF 子窗后，发现器三项仍可见（`step-91-uigf-closed.png`），但再次点击 Select Folder 没有弹出 KDialog（`step-92-folder-picker-open.png`）。picker 的点击/导航成功路径、游戏安装态按钮以及截图列表端到端仍待解决；这里只改变了 Xvfb 显示器键盘布局，未改系统键盘设置、用户数据库或游戏安装目录。

## 2026-12-28 · Linux Quick Search 纳入挂载盘游戏目录

前述 Quick Search “No game files were found” 的根因是 Linux 搜索根只包含 Steam 库和 `~/Games`，没有检查常见挂载点 `/mnt`。Linux 分支现在额外检查 `/mnt`、`/media` 和 `/run/media/$USER`；Windows 注册表分支不变。Release build 通过 **0 errors / 210 warnings**。

使用新隔离根 `/tmp/starward-quick-search-mounts-20261228/data` 在 Xvfb `:164`/Openbox 按步骤复测：原版 Quick Search 找到原神 `/mnt/game/hk4e_cn`（7.2.0，141.15 GB）和星铁 `/mnt/game/hkrpg_cn`（4.8.0，128.03 GB），见 `step-05-quick-search-result.png`；通过 Add Games 加入隔离库，SQLite 只读复核恰为两条 GameEntry，随后切到原神详情页（`step-07-genshin-selected.png`）。原有游戏目录仅被扫描/读取，未改动或启动。

原神 Screenshot 导航页成功打开（`step-08-genshin-screenshots.png`），当前显示空列表。只读检查发现游戏安装目录内没有受支持扩展名的游戏截图样本，因此不能把空列表判作扫描失败，也没有向真实游戏目录写入样本。该次实测证明 Linux Quick Search 的挂载根修复和 Screenshot 页导航；没有验证游戏截图非空展示、FileSystemWatcher 新建/删除更新或截图捕获 portal。

## 2026-12-28 · 截图画廊布局与文件监听实测

为验证非空截图页，在隔离数据根下通过 UI 的 Manage Screenshot Folders → Add Folder，把 `/tmp/starward-quick-search-mounts-20261228/screenshot-fixture` 加入原神截图来源；fixture PNG 是从 Xvfb 桌面截取生成的，不写入真实游戏目录。首次扫描的计数变为 1，但列表内容区域空白。源码对应的 `ItemsWrapGrid` 在 Uno/Linux 有明确未实现诊断，故尝试替换为通用 Toolkit `WrapPanel`；实测它用于该 GridView ItemsPanel 后 UI 进程 CPU 持续升高、截图调用卡住，已撤销该尝试。

最终在 `ScreenshotPage.xaml` 使用 Linux 专用 `ScreenshotItemsPanel`，固定 218×128 卡片、按可用宽度换行并将日期组标题独占一行。Release build 通过 **0 errors / 205 warnings**。重启隔离实例后，截图页真实显示一个 PNG 缩略图；随后向同一 fixture 新建另一张桌面截图，FileSystemWatcher 将计数从 1 更新到 2，第二张缩略图出现；删除该临时文件后计数回到 1，剩余图仍显示。证据在 `/tmp/starward-quick-search-mounts-20261228/step-16-screenshot-fixture-scanned.png`、`step-22-panel-visible.png`、`step-23-filewatcher-added-item.png`、`step-24-filewatcher-removed-item.png`。

边界：初次扫描的第一张 fixture 图在双图截图中显示为空白卡片，但 watcher 新增的第二张图正常显示，删除第二张后第一张仍显示；初始图解码/绑定时序仍需单独追踪。FileSystemWatcher 创建/删除事件均已实测；真实游戏截图样本、截图捕获 portal、不同分辨率下布局与滚动尚未覆盖。此前“截图页列表为空因没有真实样本”的状态由本节隔离 fixture 实测补充，不表示真实安装目录存在截图。

2026-12-29 继续追查首扫与 watcher 路径差异：watcher 新增文件会先调用 Linux `ScreenshotHelper.WaitForFileReleaseAsync`，而目录初次枚举没有等待，存在在文件尚未写完时立即建立缩略图绑定的路径差异。初次枚举现在也在建立 `ScreenshotItem` 前等待文件可读，使用页面卸载 token；Release 构建通过 **0 errors / 198 warnings**，`Starward.Runtime.Tests` 通过（FileCache 与桌面捕获命令回归）。

随后以 SQLite `.backup` 克隆隔离 DB，保留匹配的 `hk4e_cn` GameEntry，并在单独截图 fixture 中预置两张完整 PNG；Xvfb `:198` + Openbox 冷启动后逐步进入截图页，计数为 2，两张缩略图均可见，更新展示图 [screenshot-gallery-cachedimage.png](showcase/screenshot-gallery-cachedimage.png)。此证据覆盖双图冷启动显示，不模拟并发写入中的图片文件；因此“等待文件可读”改动通过编译/现有运行时回归，尚未被专门的写入竞态测试隔离证明是首张空白的根因。测试未写真实 DB 或游戏目录。

## 2026-12-29 · Genshin cutscene 热更新 symlink 路径边界

审查热更新 blocklist 路径时发现，`CutscenePathHelper` 原先只检查相对路径、允许前缀及词法 `GetFullPath`；若安装目录中的上游目录段是指向外部的符号链接，词法路径仍位于安装根下，但删除操作最终可能作用于根外目标。现对安装根及相对路径逐组件解析现存 symlink，并按平台大小写规则拒绝解析后逃出安装根的目标；正常的缺失末端文件仍可作为未来下载目标解析。

`Starward.GameInstall.Linux.Tests` 覆盖外部 symlink 逃逸拒绝、安装根内合法 symlink 解析及深层目录 symlink 越界拒绝；专项测试通过（包含 Linux GameFile schema/statx identity、hard-link install/no-match refusal 和 hot-update path checks）。正式 Linux Release 构建通过 **0 errors / 2 warnings**，`git diff --check` 通过。该证据仅覆盖路径解析逻辑，不执行真实游戏 cutscene 删除、下载或热更新；这些有副作用步骤仍未端到端验收。

随后运行 `tools/linux/starward-linux-host-smoke.sh`，Xvfb/Openbox smoke 通过：主窗 1200×676 并映射于 `(40,174)`、provider tab 视觉切换和无游戏返回保护、同数据根二次启动激活转发、schema v24 重启复用、非空外来目录拒绝且保留原文件；脚本清理 disposable data。该 smoke 不覆盖 WebView 登录、真实游戏下载或 Genshin 热更新执行。

同日尝试从隔离数据根打开公开游戏公告 WebView：Xvfb `:199` 中首页与原神详情页可显示，HoYoPlay 公告卡内容加载；但 `GameBannerAndPost` 的 `Button_InGameNotices` 未出现在本次画面，单击候选 Pivot 右侧区域后没有新窗口，运行日志也没有 `GameNoticeWindow.InitializeWebViewAsync` 记录。虽然 Linux 项目启用了 Uno `WebView` feature、游戏功能表对 `hk4e_cn` 声明公告窗口可用，本次未能证明按钮可达或 WebKit 导航完成；没有登录、账号或 UID 凭据参与。公告弹窗/WebView 端到端仍待查明入口可见条件后再验证。

## 2026-12-29 · CachedImage 本地文件流解码冷启动实测

Linux `CachedImage` 现在对 `file:` URI 通过 `FileStream` + `BitmapImage.SetSourceAsync` 解码，避免把本地图片交给 X11/Skia 的 URI 加载路径；HTTP(S) 仍走 `FileCache`，其他 URI（包括应用资源 URI）继续交给 `BitmapImage(Uri)`。Linux Release 构建通过 **0 errors / 199 warnings**；`Starward.Runtime.Tests` 的 FileCache 回归通过，覆盖磁盘命中、并发下载/命中、删除失效、失败清理和取消传播。

用独立 tmux 会话托管 Xvfb `:192` 与 Openbox，复制隔离 DB 后从游戏发现器加入原神/星铁，并通过截图页 Manage Screenshot Folders 将既有桌面 PNG fixture 加入当前隔离游戏配置。首次打开截图页扫描后，计数为 1 且唯一首张缩略图已在冷启动首轮直接显示；截图证据为 [screenshot-gallery-cachedimage.png](showcase/screenshot-gallery-cachedimage.png)。本轮没有写真实用户 DB 或游戏目录；只证明 Xvfb/Openbox 单分辨率下本地 PNG `file:` URI 的加载/显示，不覆盖所有远端图片源、动图格式、缩放/裁剪及真实桌面合成器下的缓存命中视觉效果。临时运行数据和 Xvfb 会话已清理。

## 2026-12-29 · Linux 截图查看器 PNG 解码实测

首次从 Xvfb 截图画廊单击 fixture 缩略图时，查看器窗口虽出现但显示 `Failed to Display Image`，InfoBar 报告 Uno 的 `DataWriter.DetachStream()` 未实现。Linux 查看器已移除 `DataWriter` 路径，改用保活的 `MemoryStream.AsRandomAccessStream()` 直接赋给 `BitmapImage.SetSourceAsync`。正式 Linux Release 构建通过 **0 errors / 198 warnings**。

复用同一隔离游戏和 PNG fixture，重启新构建后从游戏页逐步打开截图画廊，再单击唯一缩略图；Xvfb `:193` + Openbox 窗口树只出现一个 `Starward_20261228_12000000.png` 查看器。单窗截图显示原图画面、`1280×1024` 像素尺寸、`730.18 KB` 文件大小与 `100%` 缩放，没有图片错误提示，证据为 [screenshot-viewer.png](showcase/screenshot-viewer.png)。验证范围仅为单张 PNG 显示及查看器打开；导航切换、缩放/平移、编辑/导出、格式矩阵和多屏定位尚未覆盖。测试数据库、真实用户数据和游戏目录未被写入；临时运行数据及专用 Xvfb/Openbox/tmux 已清理。

## 2026-12-29 · 已安装游戏设置页按钮与侧栏复验

### 游戏目录打开按钮桌面 handler 复验

点击已安装游戏设置中的目录图标后，观察到 Xvfb `:195` 弹出 kitty 而非文件管理器。源码检查确认该按钮通过 Uno `Launcher.LaunchUriAsync(new Uri(InstallPath))` 发起目录 URI；当前用户的 `inode/directory` 默认 handler 是 `/usr/share/applications/kitty-open.desktop`，其 `Exec=kitty +open %U` 且 MIME 列表包含 `inode/directory`。Xvfb 进程树中同时观察到 `xdg-open /mnt/game/hk4e_cn` 和 `kitty +open /mnt/game/hk4e_cn`。因此这次 kitty 行为来自桌面默认关联，不是按钮传入路径错误；没有改动系统全局 MIME 设置。

另在 `/tmp/starward-open-folder-app-20261229-copy/xdg-config` 设置隔离 Dolphin 目录关联，并用 SQLite `.backup` 从既有隔离库复制 `hk4e_cn` 安装记录（`/mnt/game/hk4e_cn`），没有使用真实用户数据库。应用以 Xvfb `:196` + Openbox 启动，选择顶部 CN 原神条目进入已安装态设置页；单击安装路径右侧的打开目录图标后，进程树显示 Starward → `xdg-open /mnt/game/hk4e_cn` → `dolphin /mnt/game/hk4e_cn`，窗口标题为 `hk4e_cn — Dolphin`，并实际显示 1 个目录与 9 个文件。新截图为 [open-game-folder-linux.png](showcase/open-game-folder-linux.png)。这是应用按钮在隔离 Dolphin 关联下的端到端验证；没有更改用户真实 handler 或游戏目录。

更新 [starward-linux-showcase.png](showcase/starward-linux-showcase.png) 拼图，纳入主页、已安装游戏设置、背景设置、截图画廊/查看器及 Dolphin 目录页；旧拼图中的未安装态主页误标为“Game Details”，因此不再放入总览。拼图仅汇总既有截图，不扩大各截图本身的验证范围。

在独立 Xvfb `:194` + Openbox 运行最新 Release，从 Quick Search 将原神 `/mnt/game/hk4e_cn` 与星铁加入隔离 DB，再进入原神已安装态游戏设置。Basic Information 画面同时显示 Uninstall Game、安装目录路径/打开图标、Relocate Game 与 Repair Game，彼此分栏且没有重叠；没有点击这些有副作用的操作，真实游戏目录只被搜索读取。已逐步点击 Basic Information、Startup Setting、Custom Background、Graphics Setting、Resource Management，五页的侧栏高亮与内容均同步切换。Resource Management 只检查开关页，没有启用 cutscene 热更新，避免对真实安装资源产生改动。已安装态设置截图为 [settings-basic-installed-linux.png](showcase/settings-basic-installed-linux.png)。此验证不覆盖按钮实际打开目录、卸载/迁移/修复、启动流程或热更新执行；临时隔离 DB 与 Xvfb/Openbox/tmux 均已清理。

### 公告按钮可达性与 WebView 加载边界复验

在隔离 Xvfb `:200` + Openbox 实例中，原神详情页公告卡右侧的小喇叭图标可见；单击一次后窗口出现加载层，并启动 WebKitNetworkProcess/WebKitWebProcess。加载状态截图为 [notice-webview-loading-linux.png](showcase/notice-webview-loading-linux.png)；等待超过 10 秒后窗口自行关闭并回到主页。源码中的 `GameNoticeWindow.Grid_Loaded` 对整个初始化固定设置 10 秒 timer，只有 `DOMContentLoaded` 成功执行脚本后才停止；因此已确认入口命令触发和 Linux WebKit 子进程启动，但公告页面未在超时内到达 DOMContentLoaded，不能宣称 WebView 已完成导航或页面可用。对无账号凭据的公开 UID 直连公告 URL 返回 HTTP 200（285 ms），只说明站点入口可达，不能证明 WebKit 内资源加载成功。本次未登录账号、未读取/写入真实用户数据。

将上述“尚无导航事件”诊断更新如下：新增独立 `tools/linux/UnoProbe` WebView 模式，以内联 HTML 和公开原神公告 URL 分别对照。Xvfb `:202` 证明 Uno X11 WebView 能创建独立 GTK 原生窗口；内联 HTML 可见，公开公告 URL 也在原生窗口中完整渲染，探针收到 `NavigationStarting`、`NavigationCompleted(IsSuccess=true)`。但 WebKit 后端没有触发 `CoreWebView2.DOMContentLoaded`，即使远端页面已经显示也如此。

上一轮正式窗口虽已确认 `EnsureCoreWebView2Async`、导航完成，但在 bridge 脚本尚未接到 Linux 对应事件时呈白屏；截图 [notice-webview-blank-linux.png](showcase/notice-webview-blank-linux.png) 是该失败阶段的历史证据，**已由下方最终修复验收取代**，不得作为当前状态。

### 公告 WebView Linux 修复验收

将公告页面初始化从仅依赖 `DOMContentLoaded` 改为 Linux 也响应 `NavigationCompleted`，并用一次性保护避免两个事件重复执行；Linux 在 `EnsureCoreWebView2Async` 前显示控件，使 X11 独立 GTK WebView 能完成原生创建；公告冷加载超时调整为 30 秒，Windows 仍保持 10 秒。导航完成后再注入原有关闭、外链和去背景脚本，脚本完成后才显示 WebView 并停止超时计时器。

在隔离数据库、Xvfb `:207` + Openbox 中逐步选择原神并单击公告按钮，最终日志依次出现 `WebView core initialization returned`、`navigation started`、`navigation completed`、`page bridge applied`；截图 [notice-webview-linux.png](showcase/notice-webview-linux.png) 显示公告分类、版本 7.3 正文和图片，未使用账号凭据或真实游戏目录。该结果证明公告按钮与公开公告 WebView 在 Linux X11 下可用；仍未把账号登录、公告内外链跳转和其他游戏公告逐一验收为完成。

## 2026-12-30 · 按代码分级的 Linux 功能清单

本节只依据当前 Linux 项目的实际源码和编译清单，不把旧版 Windows 源码目录中未纳入项目的文件算作已移植功能。`ConvertBack` 中为单向 XAML converter 保留的 `NotImplementedException` 不单独计为 Linux 缺陷；以下只记录明确的 Linux 平台缺口或尚未接入的调用链。

### 完整实现

- 应用启动、主窗口、主界面导航、单实例、XDG 数据目录、SQLite 数据库、设置和多语言。
- Unix socket IPC、游戏选择器、游戏配置、安装路径、HoYoPlay 数据、游戏安装/预下载/补丁基础链路。
- Linux Wine/Proton/umu-run 运行时基础类、游戏记录、抽卡记录、UIGF、游玩时长、自查询和 URL 协议。
- 图片查看、图片转换、静态图片背景以及公告 WebView 的 Linux X11 接入。

### 半成品

- Linux Wine/Proton/umu 游戏启动链尚未接入产品；先前孤立的运行时 helper 已按用户决定移除，须在既有启动和设置文件中完成真实接线。
- Linux 桌面截图、图片查看和转换已接入；全局快捷键、部分删除 RPC 和完整多格式/多屏工作流仍未闭合。
- 静态图片背景可用，视频背景仍缺少 Linux 媒体后端。
- Passport、Token 和 Linux 设备指纹已接入；交互式登录仍需独立端到端验收。
- 普通设置已接入；截图快捷键、手柄和全局快捷键使用 Linux 降级实现。

### 未实现

- 全局快捷键。
- 云游戏发现与启动。

### 范围外

- Linux 自动更新、Setup 安装器和自更新替换流程不在本 fork 的支持范围内，不作为待移植项或验收项。
- Starward 手柄增强、按键映射和模拟输入增强不在 Linux 支持范围内；游戏手柄由游戏运行时、Wine/Proton 或 Steam Input 负责。
- HDR、Win2D 及依赖 Win2D 的桌面组件不在 Linux 支持范围内；HDR 由游戏、Wine/Proton、驱动和桌面合成器负责。
- 依赖 Win32 HWND 的窗口能力不在 Linux 支持范围内；Linux 窗口使用自身的 Uno/桌面后端能力，不提供 Win32 句柄兼容层。
- Windows 构建、Windows 原生窗口效果和 Windows 专用功能不在 Linux-only 验收范围内。

## 2026-12-30 · 原位收敛 Linux 平台实现文件

按用户要求从上游干净 `main` 基线迁入可运行 Linux 代码，但不保留平行替代文件/目录：Linux AppConfig 实现在既有 `AppConfig.Common.cs`、`AppConfig.Configuration.cs`、`AppConfig.Setting.cs`；设备指纹逻辑位于既有 `Features/Passport/WindowsDeviceFpService.cs`（实现与 DI/调用类型同步改名）；正式 Linux 项目沿用 `src/Starward/Starward.csproj`；单实例 Unix socket 实现在 `App.xaml.cs`，XDG 数据根逻辑在 `AppConfig.Configuration.cs`，桌面 `xdg-open` 在 `Helpers/FileDialogHelper.cs`。`RuntimeLauncher`、`RuntimeConfigStore` 及仅服务它们的独立测试未迁入，因为其没有产品调用链，用户明确要求移除。

验证：`dotnet build src/Starward/Starward.csproj -c Release --no-restore -p:Optimize=false` 通过（0 错误；Uno/旧代码产生 194 条警告）；`dotnet run --project tests/Starward.Settings.Tests/Starward.Settings.Tests.csproj -c Release --no-restore` 通过，覆盖 SQLite 设置往返、Linux 设备指纹请求和游戏进程生命周期。NuGet vulnerability feed 当前不可达，恢复时关闭 NuGetAudit 后使用缓存包完成。该验证没有替代真实游戏 Wine/Proton 启动验收；该产品功能仍未完成。

原位收敛后的复验：Linux 主项目 Release build 通过（因 Uno DevServer 限制使用 `-p:Optimize=false`，0 errors）；设置/设备指纹测试、GameInstall Linux 测试、ImageConversion 测试通过。更新 host smoke 到现有 `Starward.csproj` 和系统 SDK 后，Xvfb 下验证真实主页窗口/提供方切换/无游戏返回、同数据根二次启动转发、原数据重启复用及非空外来根拒绝，全部通过。`src/Starward.Linux/`、独立 Platform helper 和 Runtime 文件均不再存在；Linux 项目文件保持 `src/Starward/Starward.csproj`，测试仅链接现存源路径。

## 2026-12-30 · 关闭 Linux 不支持的应用更新与手柄入口

应用自更新批次已提交 `b3425d2`：MainView 自动更新检查、About 页预览/手动检查入口、ReleaseClient/SetupService/UpdateService DI 与 updater 项目编译项退出 Linux 产品路径。保留 `LogUploadService`、游戏 `GenshinHotUpdateService`、游戏安装/补丁数据和用户设置兼容字段。Release build 通过（0 errors，2 warnings）。updater 原始源文件未物理删除，待用户确认。

后续手柄批次从 `SettingPage.xaml` 删除 Controller Enhancement 导航，从 `SettingPage.xaml.cs` 删除对应反射导航，从 `Starward.csproj` 排除其 code-behind 与页面 XAML；既有 `AppConfig.Setting.cs` 手柄字段留存而不再显示/写入。设置页构建通过（0 errors）。`GamepadController`/提示窗口不纳入 Linux 项目且无 Linux 引用，未物理删除。

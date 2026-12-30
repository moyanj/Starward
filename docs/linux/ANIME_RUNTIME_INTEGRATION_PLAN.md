# An Anime Team 运行时能力接入计划

更新：2026-12-30

## 目标与结论

为 Starward.Linux 用 C# 重实现一套可配置、可观测、可维护的 Wine/Proton 游戏运行时管理和启动能力，并复用 Starward 已有的安装、参数生成、游戏状态、UI 和游玩时长能力。本版正式范围包括：从 An Anime Team 运行时索引下载 Wine、导入本地 Wine、切换默认 Wine、创建和重建全局共享 prefix、HUD/Wine 运行参数、Wine 注册表服务、账号注册表接入、Linux 托盘，以及每个游戏覆盖全局运行参数。**所有游戏必须共享同一个 Starward Linux prefix；逐游戏设置不得创建、切换或覆盖独立 prefix。** 首阶段仍需先保证已安装游戏能够可靠启动和退出；下载、导入、注册表和 prefix 操作必须在隔离目录、校验、确认和可回滚边界内完成。

**建议复用 An Anime Team 的运行时设计，不直接把其 Rust launcher 或 `anime-launcher-sdk` 接入 .NET 进程。** An Anime Team launcher 是 GTK/Relm4 前端，主要运行时职责交给 Rust SDK；SDK 通过 `wincompatlib` 处理 Wine/DXVK，并为游戏模块提供状态、命令和配置能力。SDK 的 game `run()` 为同步阻塞接口，部分命令由 shell wrapper 组装；这些边界不适合直接成为 Starward 的 UI 调用接口。当前 Starward 已有 C# 进程启动骨架，可沿用它的无 shell 参数传递与进程句柄模型，在 Starward 的 Linux 服务层实现等价能力。

## 上游能力分析

|能力|An Anime Team 的职责边界|Starward.Linux 的处理建议|
|---|---|---|
|游戏状态和游戏专属行为|SDK 提供 Genshin、Star Rail、ZZZ、Honkai 等 feature-gated 模块；启动器 UI 决定启用哪些模块|继续由 Starward/HoyoPlay 服务提供游戏路径、版本状态和游戏专属参数，不引入 SDK 的游戏模块|
|Wine 组件索引和版本解析|SDK 解析组件元数据、构建组、版本和功能；launcher 管理选择和下载流程|设置页读取 An Anime Team 索引，展示版本、架构、来源、校验信息；支持下载、导入、本地扫描和默认版本切换|
|Wine/DXVK 安装|SDK 的组件 API 能解析和调用安装/卸载；底层操作交给 `wincompatlib`|本版纳入 Wine 组件管理；下载到版本隔离目录并校验后登记，不能覆盖用户导入或正在使用的版本。DXVK 安装作为可选组件管理能力接入，不能静默修改 prefix|
|Prefix 和 DXVK|游戏模块消费 prefix、环境和功能设置；DXVK 安装和运行时环境注入分属组件/游戏启动链|提供一个全局共享 prefix 的路径、初始化、重建、备份提示和回滚边界；所有游戏使用同一 prefix，重建是影响全部游戏的显式破坏性操作，必须确认|
|环境、命令包装和 launch args|SDK 组合 Wine 命令、游戏参数、用户变量及 wrapper 模板；可包含 `gamemoderun` 等包装|使用 `ProcessStartInfo.ArgumentList` 逐项传参；环境变量按优先级合并；不把可执行文件/参数拼成 shell 字符串|
|进度和错误|SDK 给状态回调与 `Result`，UI 负责调度和呈现；同步 `run()` 调用期间线程阻塞|C# 接口使用异步任务、取消令牌、结构化阶段/错误；UI 线程只消费状态，不等待阻塞式 Rust API|
|Proton/umu|SDK 源码分析未发现专用 umu API；Proton 构建可通过 Wine 元数据/自定义命令表示|Starward 通过 `umu-run` 外部进程显式支持 Proton-GE；按 umu 文档核对变量和参数，不推断 SDK 已提供 Proton/umu 集成|

来源：`an-anime-team/an-anime-game-launcher`、`an-anime-team/anime-launcher-sdk` 的仓库文档与源码索引。以上描述限定于所检查的 repository API；发布前需重新核对其默认分支、tag、Cargo feature 和许可证。SDK 及 launcher 的 GPL-3.0-or-later 属性、`wincompatlib` 的独立许可证与 Starward MIT 的兼容/分发影响需由项目维护者单独审核；本计划不把 Rust SDK 作为运行时依赖。

## 当前 Starward 基线与缺口

- worktree 中曾有 `src/Starward.Linux/Runtime/RuntimeLauncher.cs` 与 `RuntimeConfigStore.cs` 原型，但当前主项目已经移除独立 `src/Starward.Linux/` 目录；本计划不把旧原型视为已接入功能，而是将等价 C# Runtime 服务重新接入现有 `src/Starward/Starward.csproj`。
- 当前配置模型仍只有全局偏好；本版需要增加运行时索引、已安装运行时、默认运行时、导入来源、下载校验状态、全局共享 prefix、HUD/Wine 设置和逐游戏运行参数覆盖模型。prefix 不属于逐游戏可覆盖字段。
- 本版需要提供 Wine 注册表读写接口，供游戏启动前配置、兼容性修复及后续功能统一读写共享 prefix 中的 Windows 注册表；具体需求以项目中现有依赖注册表的功能清单为准，调用方不能各自拼接 `wine reg` 命令或直接编辑 hive 文件。
- 游戏账号、Passport 适配和后续兼容性功能必须通过该注册表服务访问共享 prefix；不得在业务模块中直接执行 `wine reg`、设置 `WINEPREFIX` 或修改 hive 文件。账号注册表项必须支持白名单、备份、恢复和敏感值脱敏。
- `tests/Starward.Runtime.Tests` 通过链接源文件测试运行时骨架；这不等于应用已使用该代码。
- `src/Starward/Features/GameLauncher/GameLauncherService.cs` 仍以 Windows `ProcessStartInfo`/ShellExecute 链启动游戏并记录游玩时间；`GameLauncherPage` 期望 `Process` 生命周期与退出检测。
- `AppConfig.ServiceProvider.cs` 没有注册 Linux runtime 服务，Linux app project 的显式编译清单也没有把 `src/Starward.Linux/Runtime` 纳入应用。当前 runtime 因此与真实启动按钮、游戏启动参数、游戏退出状态和游玩时长没有端到端连接。
- 当前主项目没有 Linux 托盘服务；托盘需要以 D-Bus StatusNotifier/AppIndicator 适配层接入，不依赖 Windows `NotifyIcon`，也不能成为主窗口启动的硬依赖。
- 需要先解决抽象边界：Linux runtime 返回的 `RuntimeProcessHandle` 不能直接赋给 UI 当前的 `Process` 属性；游戏启动记录需要监督实际游戏进程，而不只是 `umu-run`/Wine wrapper 进程。系统 Wine 启动后也不能假设 wrapper PID 等于游戏 PID。

## 实施阶段

### 阶段 0：冻结接口与运行时契约

0. 固化 prefix 不变量：Starward Linux 只有一个全局共享 prefix。启动计划、全局配置和逐游戏配置都不得产生第二个 prefix；逐游戏配置只能覆盖运行参数，不能覆盖 prefix 路径、prefix 名称或 prefix 策略。
1. 盘点 `GameLauncherService.StartGameAsync` 的游戏可执行文件定位、HoYoPlay/DX12/登录票据参数、第三方工具路径、取消、错误提示和 play-time 入口，形成 Linux/Windows 条件分支表。
2. 明确统一启动结果契约：游戏业务 ID、可执行文件、参数、环境、prefix、runtime kind、启动器 PID、游戏 PID/进程发现策略、启动时间、退出码、取消/失败原因。
3. 决定现有 C# runner 需要的最小扩展及异常语义；不将 Rust SDK 同步阻塞 API 暴露给 UI。
4. 定义外部工具探测规则、绝对路径/`PATH` 解析、配置迁移和单游戏/全局覆盖优先级；旧配置缺失时保持可预测的默认值。
5. 设计 Wine 注册表访问接口，明确 hive/key/value 类型、运行时选择、共享 prefix 绑定、并发访问、导入/导出和错误语义；盘点现有及计划中的注册表消费者。

验收：接口审查能说明每个字段的生产者、消费者、生命周期以及错误出口；不更改现有游戏或用户 prefix。

### Wine 注册表访问接口

这里的“注册表”指 Windows Registry 数据，存放在 Wine prefix 中。该接口不是运行时目录登记表，也不是 Windows Registry Editor UI。它为游戏功能、兼容性修复和后续功能提供统一的类型化读写能力。

建议提供应用内部服务 `IWineRegistryService`，至少支持：

- 按 hive、key path 和 value name 查询单个值，并返回存在状态、注册表类型和值。
- 写入或更新 `REG_SZ`、`REG_EXPAND_SZ`、`REG_DWORD`、`REG_QWORD`、`REG_BINARY`、`REG_MULTI_SZ` 等明确支持的类型；类型转换必须显式且可验证。
- 删除指定 value；删除 key 必须作为单独的高风险操作，要求调用方声明用途并走确认/审计策略。
- 枚举指定 key 的子项和值，供功能检测、迁移和诊断使用。
- 按需导出/导入 `.reg` 内容；导入前解析并校验目标 hive/key 和操作范围，默认拒绝覆盖接口未声明允许的区域。
- 批量操作使用有序操作集，报告逐项结果；Wine 注册表没有可靠事务时，接口不得假装提供原子事务，需提供备份/恢复或明确部分成功结果。

实现与生命周期约束：

1. 所有操作绑定当前选定的 Wine/Proton 运行时和唯一全局共享 prefix；逐游戏设置可以选择不同运行时，但注册表始终落在同一共享 prefix。
2. 优先通过选定运行时的 `wine reg`/对应兼容命令调用 `reg.exe`，以 `ArgumentList` 分离参数，设置明确的 `WINEPREFIX` 和必要环境；禁止 shell 拼接。
3. 不直接修改 Wine 的二进制 hive 文件，不让调用方自行设置 `WINEPREFIX`，避免绕过共享 prefix 不变量。
4. 对共享 prefix 的并发注册表操作进行串行化；与 prefix 重建、运行时变更和游戏启动协调，重建期间拒绝注册表读写及新游戏启动。
5. 定义 Windows 路径大小写不敏感规则、默认值语义、字符串转义、DWORD/QWORD 范围、二进制编码、多字符串编码和错误到 .NET 类型的映射。
6. 将命令不可用、prefix 未初始化、权限错误、键/值不存在、类型不匹配、无效数据和部分批量失败区分为结构化结果；敏感值不得进入日志。
7. 为现有及未来功能提供稳定的异步服务接口和 fake 实现；调用方依赖服务，不依赖 shell 命令格式或 hive 文件布局。

建议接口形态（具体签名在实现阶段按项目风格确定）：

```text
IWineRegistryService
 ├─ ReadValueAsync(hive, keyPath, valueName)
 ├─ WriteValueAsync(hive, keyPath, valueName, typedValue)
 ├─ DeleteValueAsync(hive, keyPath, valueName)
 ├─ EnumerateKeyAsync(hive, keyPath)
 ├─ ExportAsync(scope)
 └─ ImportAsync(validatedRegistryDocument)
```

注册表功能验收：在隔离测试 prefix 中用 fake runtime 或测试用 Wine 验证各类型读写、缺失值、转义、键枚举、导入/导出、部分失败、并发串行化和重建锁；确认所有操作使用同一共享 prefix，且日志中不泄露值内容。

### 阶段 1：在现有 Starward 主项目中建立 C# Runtime 边界

1. 在现有 `src/Starward/Starward.csproj` 的 Linux 编译路径中纳入 Runtime 服务并注册 `IRuntimeLauncher`、`RuntimeConfigStore`；不恢复平行的 `src/Starward.Linux/` 项目。配置写入 Starward 用户数据目录，保持 Linux 配置与 Windows 设置互不污染。
2. 让 `GameLauncherService` 保持共享的游戏路径和游戏专属参数逻辑，将 Linux 进程创建委托给 `IRuntimeLauncher`，Windows 原有启动语义不变。
3. 把 Wine/umu 所需参数转为独立 argv 项；明确 runtime 专有变量、游戏自定义变量、Starward 临时变量的合并与覆盖优先级。
4. 让 `GameLauncherPage` 使用跨平台游戏会话/运行状态，而不是强耦合 `Process`；监听启动器及真实游戏退出，刷新按钮状态并显示失败。
5. 调整 `PlayTimeRecordService` 接入运行时游戏 PID 和生命周期。无法可靠识别游戏 PID 时，明确标记为 wrapper 监控模式并验证统计正确性，不把 wrapper 存活时间直接冒充游戏时长。
6. 保留取消启动、重复启动保护、日志记录、toast 错误和 launcher 页面卸载行为；不能让 UI 卸载误杀已启动游戏。

验收：以脚本伪造 Wine/umu 命令和游戏文件，可在真实 Starward 服务链验证选项、argv、环境、prefix、退出码、取消、重复启动保护和进程清理；不要求安装或启动真实游戏。

### 阶段 2：运行时索引、下载、导入与默认运行时管理

1. 在设置页增加 An Anime Team 运行时索引源配置和刷新操作，保存索引版本、来源 URL、获取时间和校验结果；远端索引不得直接执行其中的命令或脚本。
2. 展示可用 Wine/Proton 构建的版本、架构、渠道、文件大小、校验值、发行说明和安装状态，支持取消下载、断点恢复、临时文件清理和失败重试。
3. 下载到 Starward 用户数据目录下的版本隔离目录；下载完成后先校验哈希、文件结构和可执行权限，再原子登记为可用运行时。
4. 支持从本地目录或压缩包导入 Wine/Proton；导入时扫描入口、架构、`wine`/`wine64`/`umu-run` 依赖和版本信息，复制或链接策略必须由用户明确选择，不能覆盖已有版本。
5. 同时支持系统 PATH 中的 Wine、用户导入的 Wine、索引下载的 Wine 和 `umu-run` + Proton-GE；设置页可以切换全局默认运行时。
6. 提供“检测运行时”结果：解析到的命令、版本探测、架构、目录完整性、依赖命令和可执行权限；检测失败给出可操作错误。
7. 允许删除 Starward 管理的未使用运行时；禁止删除当前默认版本、正在运行游戏使用的版本和用户仅引用未托管的系统 Wine。
8. 运行时配置保存失败、索引损坏、下载中断或校验失败时，保留旧配置和旧版本，不静默回退覆盖。

验收：设置页可以刷新索引、下载一个版本、导入一个本地版本、切换默认 Wine、重启后恢复选择，并能在无效路径、网络失败、校验失败和取消下载时保留可用旧状态。中文/英文界面可用，配置保存权限为用户私有，日志不记录敏感环境值。

### 阶段 3：Prefix、HUD/Wine 设置与逐游戏覆盖

1. 设置页提供全局运行时设置：
   - 默认 Wine/Proton 版本
   - 全局共享 prefix 路径
   - Wine 语言
   - ESync、FSync、NTSync
   - Wine Wayland
   - 虚拟桌面
   - timeout workaround
   - drive mappings
   - MangoHud/HUD 开关和参数
   - GameMode
   - Gamescope 及其参数
   - 通用环境变量
   - 通用启动 wrapper
2. 运行时设置页的行为和布局仿照 An Anime Game Launcher 的 Components/Wine/Environment/Wine Settings 组织方式，但保留 Starward 的 Fluent UI、导航和本地化体系，不复制其 UI 代码。
3. 提供全局共享 prefix 初始化和重建操作。重建前必须明确显示“所有游戏共享此 prefix”、prefix 路径、当前关联运行时、将被删除/重新生成的内容和影响范围，并要求二次确认；默认先创建备份或提供用户选择的备份路径。
4. 全局共享 prefix 重建必须使用临时目录完成初始化和健康检查，成功后再原子切换；失败时保留原 prefix，不将半成品设为可用。重建期间禁止启动任何游戏。
5. 提供每个游戏的独立运行时设置界面，字段覆盖顺序为：
   - Starward 内置安全默认值
   - 全局运行时设置
   - 当前游戏设置
   - 本次启动临时参数
6. 每个游戏至少可以单独覆盖以下运行参数，但**不能覆盖 prefix**：
   - Wine/Proton 版本
   - Wine 参数
   - ESync/FSync/NTSync
   - Wine Wayland、虚拟桌面和 timeout workaround
   - drive mappings
   - MangoHud/HUD 和参数
   - GameMode/Gamescope 和参数
   - 环境变量
   - wrapper 和游戏启动参数
7. 设置页明确显示当前游戏最终生效值及其来源（默认、全局、游戏覆盖或本次启动），支持逐项恢复全局值。
8. 对比 SDK 当前 tag、`wincompatlib` API 与发行包策略；明确运行时资产目录、数据格式版本、并发锁、校验值、失败恢复、保留旧版本和用户手工安装路径。
9. 如发现必须直接依赖 GPL 代码或资源才能实现目标，先做许可证与分发评审再决定，不在本阶段默认拉入依赖。

验收：全局设置和单游戏设置均可保存、继承、覆盖和恢复默认；所有游戏启动计划解析出的 prefix 路径必须完全相同。至少完成一次全局共享 prefix 创建和一次二次确认后的重建。HUD、Wine 参数、Gamescope 和环境变量在最终 argv/环境中可观察，prefix 重建失败不会损坏旧 prefix。

### 账号注册表接入

1. 账号、Passport 和游戏兼容性功能只能依赖 `IWineRegistryService`，不得直接执行注册表命令或访问 hive 文件。
2. 为每个游戏登记允许读写的注册表范围；超出声明范围的写入必须拒绝或进入显式确认流程。
3. 账号导入、登录配置写入和兼容性修复均使用共享 prefix，并在写入前生成可恢复备份。
4. 注册表写入与游戏启动、Prefix 重建、runtime 变更互斥；游戏运行期间默认禁止破坏性注册表操作。
5. 日志只记录 hive、键路径和操作结果，不记录账号值、票据、密码或完整 `.reg` 内容。

验收：在隔离共享 prefix 中完成账号注册表读写、备份、恢复、失败回滚和游戏启动前配置；确认不同游戏的账号配置不会绕过共享 prefix 约束。

### 阶段 4：Linux 托盘与后台任务

1. 提供独立 `ITrayService`，实现 D-Bus StatusNotifier/AppIndicator 适配，不依赖 Windows `NotifyIcon`。
2. 托盘菜单至少包括显示 Starward、打开设置、打开运行时目录、打开 Prefix 目录、查看下载状态、查看运行游戏和退出程序。
3. 关闭主窗口与退出进程分离；隐藏到托盘后，runtime 下载、Prefix 操作和游戏会话继续运行。
4. 托盘状态显示当前下载、游戏运行和错误状态；敏感路径和账号内容不得出现在 tooltip 或菜单中。
5. KDE、Xfce、Hyprland 作为首轮验收环境；GNOME 没有 StatusNotifier 扩展时允许明确的无托盘降级，不阻塞主应用启动。

验收：托盘服务缺失时 Starward 仍可启动；支持隐藏/恢复窗口、后台下载状态更新、游戏运行状态显示和安全退出；退出 Starward 默认不终止用户正在运行的游戏。

### 阶段 5：真实桌面与游戏验收

1. 先以用户授权的独立游戏副本和独立的全局共享 prefix 验证启动、退出、重启 Starward 后的游戏状态、时长统计和异常关闭；测试多个游戏时仍使用同一个 prefix。
2. 验证 X11/XWayland 与 Wayland 会话下的环境继承、GameMode/MangoHud/Gamescope 组合和日志脱敏。
3. 逐游戏记录 Wine/Proton 版本、umu 版本、驱动、prefix 架构、游戏版本、命令和结果；区分 runner 正确性与反作弊/游戏自身兼容性。
4. 完整记录尚未验证的在线登录、反作弊、游戏更新和特定发行版限制；Starward 不承诺运行时可以绕过反作弊限制。

验收：至少一个授权测试游戏完成从 UI 配置、启动、观察运行、退出到时长记录的端到端闭环；未测游戏不宣称可运行。

## 测试矩阵

|层级|覆盖内容|证据|
|---|---|---|
|单元/组件|runtime 选型、索引解析、下载校验、导入扫描、命令解析、argv 分离、环境合并、全局/游戏配置合并、共享 prefix 校验、Wine 注册表各类型读写/导入导出/错误映射|隔离临时目录和测试 prefix，不启动用户游戏|
|进程集成|fake Wine/umu wrapper、长驻进程、子进程、退出码、取消、重复启动|自动化进程夹具与结构化日志|
|应用链|DI 注册、设置页、索引下载、运行时切换、prefix 重建、GameLauncherService、UI 状态、PlayTimeRecordService|Starward Linux 集成测试或独立宿主测试|
|账号/托盘|账号注册表白名单、备份恢复、D-Bus 托盘、隐藏/恢复窗口、后台下载和安全退出|隔离共享 prefix、D-Bus 会话测试与桌面环境记录|
|桌面验收|桌面会话、可选 wrapper、实际游戏 PID 和时长|单独授权的真实环境记录|
|回归|Windows 启动代码、Linux 游戏安装/更新链、原设置迁移|按改动范围运行项目测试和 Linux build|

## 风险与决策门

- **进程身份**：Wine/umu wrapper 与游戏进程 PID 不同，可能破坏运行状态和游玩时长。阶段 0/1 必须先设计观察与跟踪方式。
- **配置扩散**：现有配置类和用户数据路径可能已有 Linux-specific 改动。先确认配置版本、权限和并发写入模型，再决定存放位置。
- **进程树清理**：退出 Starward 时终止进程树可能杀掉用户正在玩的游戏；会话默认应脱离 UI 生命周期，只有用户明确停止游戏时才终止。
- **Shell 注入/参数破坏**：继续使用逐项参数，不执行来自配置或远端元数据的 shell 字符串；兼容 SDK 的 wrapper 模板不意味着照搬 shell 展开行为。
- **Prefix 数据风险**：所有游戏共享一个 prefix，prefix 初始化、重建、DXVK 安装、Wine 更新和注册表写入会同时影响全部游戏；须先预览并确认，且提供隔离测试和回滚策略。不得按游戏自动复制或切换 prefix。
- **运行时资产风险**：索引内容、下载地址、压缩包和版本元数据均属于外部输入；必须校验 HTTPS/来源、哈希、归档结构和可执行入口，禁止执行安装包内脚本，不能用未校验文件替换已登记版本。
- **配置覆盖风险**：全局和逐游戏设置合并错误会导致实际启动参数与 UI 显示不一致；必须保存来源信息并在启动前生成可审计的最终配置快照。prefix 必须始终来自全局共享配置，不能被逐游戏覆盖。
- **重建风险**：共享 prefix 重建属于影响全部游戏的破坏性操作；没有备份/确认/临时目录健康检查和失败回滚时，不得提供“重建”按钮。
- **许可证**：An Anime Team launcher/SDK 与 Starward 的许可证不同。采用相同架构思想不等于复制代码或无条件加入依赖；分发前做正式审核。
- **支持承诺**：兼容层能启动不代表游戏可玩。在线服务、反作弊及不同驱动/桌面差异必须单独记录。

## 本轮范围

本计划只定义分析结果、接入边界、实施阶段和验收标准。本版计划包含运行时索引下载、Wine 导入和切换、一个全局共享 prefix 的创建/重建、HUD/Wine 设置以及逐游戏运行参数覆盖；执行阶段仍需在独立目录中验证，不得直接改写用户现有 Wine、Proton 或共享 prefix，不启动未经授权的真实游戏。

# 项目状态

## Windows 2.0.4 正式发布（2026-12-17）

[GitHub 正式版](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/windows-v2.0.4) 已设为 Latest，标签指向 `875bf569f4135bdbb8084187f8471201ed2be58b`。[安装包](https://github.com/wyl20020808/ClaudeLauncher/releases/download/windows-v2.0.4/ClaudeLauncherSetup-2.0.4.exe) 共 9,711,070 字节，SHA-256 为 `f5f3fd8d6e056f61c39ea4437fc461276273027d83e433a06483bbcd4285487e`。更新清单已签名，安装包无 Authenticode 签名。macOS 沿用 1.9.5，清单和 DMG 与上版逐字节一致。

- 一次构建在启动器测试处中断，发布脚本隐藏了断言输出。相同提交随后单独测试、完整构建、发布重建及发布后原测试程序复跑均通过，未定位首次失败原因。GitHub 首次转正式时连接中断，清单回滚后沿用相同签名和草稿，重新验签并下载比对全部附件后发布。
- GitHub API、版本直链和 `latest/download` 的四份附件哈希均与发布文件一致。用 2.0.3 的原更新代码从公开入口获取清单和安装包，验签、新版本判断、文件大小、哈希及 `ValidateSetup` 均通过。1.7.3 及更早版本使用的旧自建地址两次连接中断，未核实旧服务。当前更新入口只使用 GitHub。
- 从公开安装包提取主程序和采集器，与构建输出逐字节一致。自检 340 项、`test-master-package.ps1 -StartupSeries` 243 项通过，含 10 次独立模拟启动。使用隔离进程和临时数据，未安装到用户桌面，未在客户机或真实账号上操作。普通符号链接创建受限，实测了 NTFS 目录联接和复制回退。原日志不足以判定凌晨事件的发起方。

## Windows 2.0.4 发布前复测（2026-12-17）

2.0.4 重跑下列各组测试，结果一致。发布预演完成，离线发布校验 10 项、更新同步 16 项通过。从预演安装包提取的主程序和采集器均与构建输出逐字节一致，解包测试通过 228 项。普通符号链接创建仍受权限限制。详见[更新说明](RELEASE-windows-2.0.4.md)。

### 会话同步与进程复核（2.0.3 基线）

基于 `9aed2bb`，该提交的 Windows 源码与 `windows-v2.0.3` 一致。12 月 16 日 11:12 和 11:13 的两次同步分别选中 14 条、1 条，均在账号 02 的 `ClaudeCodeConfig\skills` 被拦截。旧代码在账号 02 和 03 的整目录联接上复现相同提示。新代码仅在同步会话时跳过该目录链接的目标，仍检查链接本身的类型和所有者。合成账号各新增 14 条再新增 1 条，30 对 JSONL 与侧栏记录按 ID 一一匹配，技能联接和目标文件未变。往返替换、项目链接拒绝、其他同名链接拒绝和原有启动隔离检查均通过。

03:14:53 的导出只显示同轮未见 02、03，发现没有目录参数的新 01。没有相应的 Master 启动请求、回执或更新后重开标记。谁结束了旧进程、谁创建了新进程、技能链接何时出现均无法据此确定。现有诊断文件若仍保留，可按事发时间和 PID 核对 `account_click`、`account_launch`、`account_process_exit` 和 `account_process_state`。退出码不能单独证明退出原因。

另行复现一个需要手动点选并确认的缺陷。模拟点击 01 后，02、03 在首次存储检查期间消失，旧版仍提示确认并发出一次启动请求。修复后确认、派发均为零。已知进程仍存活却未出现在扫描中时，保留上次完整清单并暂停操作。用独立测试进程模拟 02 和 03 正常退出、外部入口新建默认 01，连续刷新六次，未额外启动或更新最近使用。普通导出可核对原句柄的退出时间和退出码、父 PID、Master PID、可识别的包版本和启动回执。

本地 Windows 测试通过。主程序 608 项、同步与启动流程 226 项、会话同步 498 项、教程 80 项、自检 340 项。NTFS 目录联接实测通过。当前权限不能新建普通符号链接，对应分支跳过，已测复制回退。未操作客户机、真实账号或真实窗口，未改 macOS。测试构建沿用 2.0.3 显示版本。

便携测试 ZIP 的 SHA-256 为 `a415b346f598f781514fcd9029575f6f96a80b4a3d70a1cf36b366cbcda2ba63`。两个程序与构建目录逐一核对哈希。解包后用 `test-master-package.ps1 -StartupSeries` 通过 243 项检查，包含 10 次独立模拟启动。宿主拒绝与存活句柄冲突的创建时间，另将错误时间送入采集器测试其独立复核，其他可核实账号仍能计时。

## macOS 1.9.5（2026-12-12，构建 46，已发布）

北京时间 14:07，GitHub 已将 [macos-v1.9.5](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/macos-v1.9.5) 设为最新正式版，源码提交为 `813d65f`。[更新说明](RELEASE-macos-1.9.5.md)列出通用存储风险确认和两类账号内链接误报修复。

[macOS 安装包](https://github.com/wyl20020808/ClaudeLauncher/releases/download/macos-v1.9.5/ClaudeLauncher-1.9.5.dmg)为 13,591,859 字节，SHA-256 为 `a0c837691ce9be14decf11cd3c686d512a486e7ae3e17867ebb1ce57f3389791`。四项草稿附件回读通过。更新入口短暂返回 1.9.4 清单，复查已返回 1.9.5。直链、更新入口与本地正式 DMG 逐字节一致，两端更新清单验签和附件哈希核对通过。与 1.9.4 的应用签名身份和更新公钥一致，沿用项目本地签名证书，未经 Apple 公证。Windows 安装包和清单均保持 2.0.3。

只读挂载公开安装包，镜像、签名、版本、主程序和观察器的 arm64 与 x86_64 架构核验通过。在 arm64 上从挂载包复跑原生自检、M1～M8、04 运行时 01 和 03 的单次风险确认及 19 张离屏渲染，全部通过。启动调用由替身接收，未实测 Intel 设备或客户登录环境，未替换日用安装。

客户截图显示 1.9.4 的 01、03「存储检查失败」，04 运行中。该状态来自手动启动的存储校验失败分支。旧版在这里结束请求，重试会再走同一分支。截图没有具体存储项，不能证明发生了跨账号共享、串号或掉登录。未运行的卡片还会错误显示「运行中实例的 Code 配置未确认」，已改为说明下次启动的目录用法。

在独立 HOME 中编译 `macos-v1.9.4` 的原始控制器，用临时目录与启动替身模拟 04 运行。01 的 `Code Cache → Code Cache.noindex` 仅指向自己的同目录缓存，03 的两个 UUID 会话文件名仅在自己的同一项目内共用一个空文件。旧版均显示「存储检查失败」，确认与启动调用均为 0。1.9.5 对照实验中两者各正常确认并提交一次。再把 01、03 的 `Local Storage` 换成无法验证的链接，旧版仍然拒绝，新版各出现一次「继续启动」，选择后各提交一次。这里只复现了会产生同样状态的原因，未认定客户机器上的具体文件。

固定证书构建在 macOS 27.0.1 arm64 上通过 M1～M8、原生自检、Go 观察器、更新辅助程序 4 项和发布附件 9 项测试。覆盖实际 AppKit 测试窗口、19 张离屏渲染、01 和 03 并行场景、跨账号链接、目录重定向、非缓存存储、硬链接、默认 Code 元数据、默认取消、单次继续、变更后重新确认、隐私和严格同步与删除检查。未操作真实账号，未读取登录凭据，未捕获认证回调，未修改官方客户端。

## macOS 1.9.4（2026-12-12，构建 45，已发布）

北京时间 13:41，GitHub 已将 [macos-v1.9.4](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/macos-v1.9.4) 设为最新正式版，源码提交为 `191a55a`。[更新说明](RELEASE-macos-1.9.4.md)列出多账号缓存检查、单次「继续启动」及「重试启动」的变化。

[macOS 安装包](https://github.com/wyl20020808/ClaudeLauncher/releases/download/macos-v1.9.4/ClaudeLauncher-1.9.4.dmg)为 13,565,734 字节，SHA-256 为 `c2a87392b5439270a769eb44f7de3c9dfcc31614694a6b7ab61625ddc327d57d`。GitHub 四项草稿附件回读通过。更新入口短暂返回 1.9.3 后已更新到 1.9.4。公开直链、更新入口与本地正式 DMG 逐字节一致，两个平台的清单签名和附件哈希均核验通过。应用签名身份及更新公钥与 1.9.3 一致，使用项目本地签名，未经 Apple 公证。Windows 2.0.3 安装包和清单未变。

只读挂载公开 DMG 后复核镜像、版本、深度严格签名、主程序和观察器的 arm64 与 x86_64 架构。直接在 arm64 上复跑原生自检、M1～M8、03 运行时启动 01 和 02、缓存与手动重试、18 张离屏渲染，全部通过。未在 Intel 上运行，未替换本机已安装应用。

在独立 HOME 中从 `macos-v1.9.3` 源码编译原生控制器，使用临时目录和启动替身。03 模拟运行，三个账号均独占缓存，01、02 指向各自的 `Cache.noindex`，03 指向自己的 `Cache.noindex.2`。旧版点 01 和 02 都显示「未运行 · 请检查」，两者确认次数、启动调用次数均为 0。只移除 03 的测试链接，01 和 02 各出现一次确认并各提交一次请求。另模拟系统启动错误，旧版显示同一状态。客户只提供了这句状态，不能确定现场原因。

修复后同一夹具下，01 和 02 在保留 03 的情况下各确认一次、提交一次，独立的进程回执可同时核实三个账号。另覆盖缓存目录缺失、写权限、未识别的其他账号链接、后续分区反向共享、普通目录反向共享、首次取消、重试重新确认、系统错误码和未检测到进程。运行中、请求未返回或后台刷新均不重试。未操作真实 Claude 账号、未读取登录凭据、未修改官方客户端。

macOS 27.0.1 arm64 上固定证书构建通过原生自检、M1～M8、Go 观察器、更新辅助程序 4 项及发布附件核验 9 项测试。界面测试包含实际 AppKit 测试窗口和 18 张离屏渲染，核对了重试按钮点击区域、错误码及缓存确认框。启动请求由替身接收，不代表已验证客户设备上的系统启动结果或登录状态。

## macOS 1.9.3（2026-12-12，构建 44，已发布）

北京时间 13:01，GitHub 已将 [macos-v1.9.3](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/macos-v1.9.3) 设为最新正式版，标签对应源码 `8a6eb7b`。[更新说明](RELEASE-macos-1.9.3.md)列出缓存校验变化和单次启动确认的适用范围。候选构建通过更新辅助程序 4 项测试和发布附件核验 9 项测试。

[macOS 安装包](https://github.com/wyl20020808/ClaudeLauncher/releases/download/macos-v1.9.3/ClaudeLauncher-1.9.3.dmg)为 13,548,965 字节，SHA-256 为 `949d4273aabf23b52c2a503dde88a2c015f1a15a21d3a93926b56eec8534acd6`。草稿附件回读通过。公开更新入口首次返回 1.9.2 清单，随后已更新至 1.9.3。两端的公开更新清单与版本直链内容一致，签名、安装包大小和哈希均通过核验。应用签名要求和更新公钥与 1.9.2 一致，沿用项目本地证书，未经 Apple 公证。Windows 2.0.3 安装包和签名清单保持不变。

从版本直链和更新入口下载的 DMG 与本地正式包逐字节一致。只读挂载后验证了镜像、应用签名和版本。主程序和观察器均含 arm64、x86_64，且与本地正式构建逐字节一致。在 arm64 上直接从公开包复跑原生自检、M1～M8、缓存误报与单次确认回归和 17 张离屏渲染，全部通过。未在 Intel 设备上运行。

在本机临时账号 04 创建 `Cache → Cache.noindex`，目标为同一账号下本人所有、权限 0700 的真实目录。调试已发布签名包时启动调试器超时，改用 `macos-v1.9.2` 标签原始源码编译独立校验程序，复现「隔离检查失败：链接未指向本账号对应位置的专属缓存。（Cache）」和「链接指向：Cache.noindex」。旧规则只识别对应的 `Library/Caches` 镜像和 `/dev/null`，即使同目录目标安全也会拒绝。新实现检查同一夹具通过。另复现并修复了 03 的同目录缓存尚未创建时连带拦住 04 的问题。

现在只对本账号、同一位置且通过目录链、目标树和其他账号核对的 `Cache.noindex` 使用正常启动确认。仅剩缓存末级目录缺失或本目录缓存命名不常见时，可在确认框核对风险并选择「继续启动」，默认取消。新请求须重新确认。链接或目标改变、跨账号、反向共享、二次跳转、权限异常及其他存储失败均不可绕过。同步和删除保持严格校验，日志不保存路径。具体条件见 [缓存校验补充](SPEC.md#macos-cache-check)。

在 macOS 27.0.1 arm64 的固定证书通用构建上复测通过。覆盖 01、03、04 的顶层与三个分区、02 的确认与取消、确认后替换目标及共享拦截。M1～M8、Go 观察器、自检和深度严格验签通过。界面测试生成 17 张离屏图，新增缓存警告框。未操作真实 Claude、未改变客户数据或已安装应用。客户实际缓存目录是否存在、是否独占仍未核实。

## macOS 1.9.2（2026-12-12，构建 43，已发布）

北京时间 12:13，GitHub 已将 [macos-v1.9.2](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/macos-v1.9.2) 设为最新正式版，标签对应源码 `c59d2e0`。[更新说明](RELEASE-macos-1.9.2.md)列出启动确认、已有账号登录保护以及已知限制。候选构建通过下方专项验收、更新辅助程序 4 项测试和发布附件核验 9 项测试。

[macOS 安装包](https://github.com/wyl20020808/ClaudeLauncher/releases/download/macos-v1.9.2/ClaudeLauncher-1.9.2.dmg)为 13,520,613 字节，SHA-256 为 `a0018f3fbc5cbb0ee31f0ffc112160051b1d3703bef22d59c09101cab0362f29`。已通过 GitHub 草稿附件回读与正式更新入口核对。对比 1.9.1 公开安装包，应用签名要求与更新公钥均未变。沿用项目本地签名证书，未经 Apple 公证。Windows 2.0.3 安装包和已签名清单保持不变。

从客户下载直链和应用更新入口取回的 DMG 均与本地正式包逐字节相同。两端清单均重新验签，安装包大小和哈希均匹配。只读挂载公开 DMG 后通过镜像校验、深度严格验签和版本检查。主程序与观察器均含 arm64 和 x86_64，和本地正式构建逐字节相同。直接从挂载包在 arm64 上复跑原生自检、M1～M8 隔离用例和 16 张离屏渲染，全部通过。未在 Intel 上运行，未安装或替换日用应用，未操作真实 Claude 账号。

## macOS 多账号登录保护与启动行为对齐（2026-12-12，开发阶段验收记录）

在 `dev` 交接基线 `dc7b3b4` 上完成 macOS 修复。运行中的 Claude 只显示状态，已登录账号可并行工作。冷启动需要选定目标并再次确认。首登和已有账号重新登录均可主动选择保护，外部实例冲突只提示，保护由用户手动结束。同步修复进程与回执核对、目录及 Code 隔离、项目交接、两个同步入口、用量与环境检查。详见 [专项验收、证据和复测步骤](ACCEPTANCE-macos-login-2026-12-12.md)。

macOS 27.0.1 arm64 上通过 M1～M8 隔离场景、原生自检、Go 观察器测试、通用构建、固定证书深度验签和 16 张离屏界面测试。原生测试窗口显示、隐藏和关闭后，两个心跳进程身份未变。实际浏览器回调归属、官方更新重开、真实会话失效及客户现场均未验证，**客户掉登录原因未确定**。未触及真实账号或官方客户端。该阶段未改 Windows、未发布或替换已安装应用，当时 macOS 正式版为 1.9.1。

## macOS 多账号登录保护与启动行为对齐（2026-12-12，原始交接记录）

已补充 [macOS 规格](SPEC.md#macos-启动与登录保护2026-12-12待实现) 和 [Mac 执行提示词、代码入口及验收表](HANDOFF-macos-login-windows-2.0.3.md)。客户描述同时登录两个账号后，其中一个需要重新登录。现有信息不能确认回调错投、目录混用或会话失效的原因。Mac 1.9.1 的已有账号菜单缺少重新登录保护入口，仍保留代关、激活及快捷键路径。请按 Windows 2.0.2、2.0.3 的不干扰行为对齐，并单独复测登录保护。

本次仅做静态核对及文档交接，未改应用、未验证 Mac 运行行为、未发布新版本。Windows 正式版仍为 2.0.3，macOS 仍为 1.9.1。

## Windows 2.0.3（2026-12-12，已发布）

北京时间 11:08，GitHub 已将 [windows-v2.0.3](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/windows-v2.0.3) 设为最新正式版，标签指向 `ed889a6`。[更新说明](RELEASE-windows-2.0.3.md)涵盖启动复查、进程识别、后台文件共享、提醒和同步保护。

Windows 安装包为 9,710,396 字节，SHA-256 为 `a3a0865454e7088aedfb57832bb60eda409262786136efe4137567efbf2354a3`。安装包直链和 GitHub 更新入口回读内容与正式构建一致。更新清单使用项目原有 RSA 密钥签名，2.0.2 公开包中的更新模块也通过了对新清单的离线验签及安装包哈希核对。Windows 安装包未做 Authenticode 签名。macOS 1.9.1 清单与 DMG 逐字节沿用上一版。

从公开安装包解出的主程序和采集器与正式构建一致。227 项包内检查、28 次模拟扫描中的 11 项账号断言均通过。模拟 02、03 退出后连续刷新 6 次没有启动 01。已有 01 时 PID 未变。另复测后台读取时并发写入与改名、提醒保存失败、同步目标开始运行和确认后关闭主窗口，均符合预期。未在客户机安装或操作真实 Claude，原事件的退出原因仍未确定。

1.7.3 及更早版本的旧更新入口两次复核均未建立 TLS 连接，建议直接下载 GitHub 安装包。当前更新入口的两端清单和安装包均已核验。

## Windows 后台干扰复查（2026-12-12，2.0.3 发布前验证）

对比 2.0.2 公开安装包提取件和修复版，用独立临时目录、合成进程、离屏 WPF 及拦截的启动请求复测。复现并修复以下问题。

- Master 隐藏时，刷新仍可能读取显示名。旧版读取期间，另一个程序打开同一文件写入和改名均得到 Windows 共享冲突 32，修复后两者都成功。项目识别同样放行并发写入与替换。保留原有属主、重解析点、单链接和目录保护。
- 模拟用量达到 100% 并故意使提醒状态无法保存，弹窗请求从一次降到零。原先的用量显示和用户设置保留。
- 模拟用户确认后收起窗口，旧请求从派发一次改为零次。用户仍可从托盘重新点击并确认。本次修改不尝试撤回已经发出的进程创建，也不代关 Claude。
- 同步目标在选择期间启动时，旧流程会继续查找目标目录。修复后先复查，遇到运行中的目标立即停止，未进入目录定位。测试未访问真实会话或凭据。

复核 Windows 主程序的编译结果，未发现关闭、激活或还原 Claude 的调用。结束进程的两处调用分别针对限时查询安装位置的 PowerShell 和自身采集器。安装器的退出消息针对旧 Master。Windows 账号菜单仍不提供代关 Claude 的操作。

在 2.0.2 源码上叠加两轮修复后，主程序 578 项断言、自检 333 项、配置同步 209 项、会话同步 497 项、教程 80 项、打包隔离检查 227 项和采集器 Go 测试通过。合成任务通过 28 次扫描、11 项专项断言。符号链接创建受限，已测复制降级。未在客户机验证，未运行真实 Claude、安装器或可见 GUI，未修改 macOS。仍不能确定客户原任务中断的原因。

## Windows 启动确认和进程识别复查（2026-12-12，2.0.3 发布前验证）

在留存的 2.0.2 公开安装包提取件上，用临时程序模拟 02、03。空白命令行、非标准目录开关和不完整的进程类型参数可被归到 01。另一个用例先手动选择 01，再让 02、03 在启动确认期间从扫描结果消失。旧版仍派发一次，修复版为零。该用例有手动操作，不能解释无人操作时谁让客户的 02、03 退出。

Windows 现在拒绝含义不明的参数，按账号、PID 和创建时间核对变化。确认框显示账号号，默认取消。确认期间观察到进程变动或扫描失败即取消，派发前再次比较。安装位置查找只在确认后执行。普通启动器日志区分进程出现、未见原进程和启动回执。仅记录固定标记的含义，不保存原始命令行。没有新增自动切换、补启动或结束进程功能。

只读检查开发机 Claude Desktop 18.57950.1.0 的应用代码，发现一条 Windows Server 专用的更新后计划重开分支。该分支构造的参数包含 `--reopened-after-update`，未附账号目录。未运行官方更新，未核实客户系统、客户端版本或当时的命令行，不能用这条分支给现场定因。

基于 Windows 2.0.2 源码的隔离回归通过 575 项主程序断言、333 项自检、193 项配置同步、497 项会话同步、80 项教程检查、227 项打包检查及采集器 Go 测试。另用测试进程完成 28 次扫描和 11 项专项断言。符号链接创建受限，已测复制降级。未启动真实 Claude，未操作客户机，未验证可见窗口交互，未改 macOS 行为。

## Windows 2.0.2（2026-12-11，已发布）

当次正式版为 [windows-v2.0.2](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/windows-v2.0.2)，源码为 `8f4cc0d`。Windows 更新清单已用原 RSA 密钥签名并验签。公开安装包为 9,708,997 字节，SHA-256 为 `d2a0b9b940b8c28c1a48800d67aa62a13f638ba391a515a261220e9d89f1d9b9`。已从 GitHub 更新入口回读两端清单及安装包，macOS 1.9.1 的 DMG 和签名清单与上一版完全相同。

从公开下载的 Windows 安装包提取主程序和监测程序，逐字节对照构建件，227 项包内检查全部通过。另用临时进程通过 11 项账号回归，覆盖 02、03 先后退出、01 原已运行、扫描失败和启动确认超时。只在手动确认的对照用例捕获到一次启动请求。未在客户电脑上运行或安装。

1.7.3 及更早版本使用的旧自建更新入口在发布端两次核查均未建立连接。这些客户可从本次 GitHub 发布页下载安装包。

保留 2.0.1 的兼容性修复。Windows 版移除代为激活、还原、关闭 Claude 窗口、托盘二次启动及账号快捷键。用户确认冷启动后重新核对进程和回执；02、03 消失不会补启动 01。客户原中断的退出方尚未确定。见[更新说明](RELEASE-windows-2.0.2.md)。

## macOS 1.9.1（2026-12-10），预览分区 HTTP 缓存

北京时间 18:26，GitHub 已将 `macos-v1.9.1` 设为 Latest，标签对应源码 `3e0d959`。从客户下载直链取回的 DMG 与本地实装包逐字节相同。挂载下载包后重新执行全部 26 个目录用例，与发布前的结果逐项一致。客户端更新入口的两个签名清单和两个安装包也已核对通过。[正式发布页](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/macos-v1.9.1)

客户补充的路径是 `Partitions/launch-preview-static/Cache`。在临时账号 04 放置该链接后，本机已安装的 1.9.0 返回了与截图相同的错误。1.9.1（构建号 42）识别顶层和分区的独立缓存镜像，也识别直接指向系统空设备的 HTTP 缓存。无法确认时，弹窗会显示链接目标。[客户测试说明](RELEASE-macos-1.9.1.md)

| 本地验证 | 结果 |
| --- | --- |
| Electron 渲染 | 本机 Claude 18.35363.2 随附 Electron 45.6.1。从官方客户端静态资源确认静态预览、会话预览、工作区预览三种分区名。在原版 Electron 45.6.1、45.7.0 使用临时账号 01、03、04，逐一加载默认分区和三个预览分区的本地测试页面。普通目录、专属缓存链接、空设备共 72 次，页面内容均正确。两版干净环境均生成普通目录。重定向时 Electron 未能报告磁盘缓存大小，因此未确认磁盘缓存写入。 |
| 签名 DMG | 在挂载的包中使用上述 18 个账号目录逐一执行启动前校验。18 个均通过。独立构造的 8 个异常目录均被识别，包括指向他人、被他人反向引用、同账号错分区、断链、缓存内二次链接、目录可被他人写入，以及 Cookies、Code Cache 被替换成链接。 |
| 账号启动前弹窗 | 在测试替身中调用启动器实际的账号检查与弹窗代码，截获弹窗的默认取消动作，结束于启动 Claude 之前。9 种正常组合均无弹窗，8 种异常组合均出现弹窗。对缓存链接核对了目标显示、主目录缩写和日志用错误信息。 |
| 自检和界面 | DMG 内 Apple Silicon 与 Intel 两个架构分别通过自检，AppKit 界面完成 14 张离屏渲染。本机从同一 DMG 安装后再次通过自检，主程序逐字节一致，签名身份与备份的 1.9.0 相同。 |

整个验证使用临时账号和本地页面。客户目录的链接目标及其实际登录、启动结果仍待现场确认。Windows 本次沿用正式版 2.0.0。DMG 共 13,413,630 字节，SHA-256 为 `4b65b5188d02bf0df321c0dac8de593e24ab4bb1cd56f61ae62632c8ce21b224`。

## macOS 1.9.0（2026-12-10，已正式发布）

北京时间 18:02，`macos-v1.9.0` 已在 GitHub 设为 Latest，标签对应 `f7cccaa`。发布使用已完成账号 04 启动前回归和双架构自检的原 DMG，构建号 41。[正式发布页](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/macos-v1.9.0) · [客户测试说明](RELEASE-macos-1.9.0.md)

发布后，从客户端实际访问的 `releases/latest/download` 重新下载两份清单和两个安装包，均与草稿附件逐字节一致。两份清单分别用客户端内置的对应公钥验签通过。macOS 1.9.0 安装包 SHA-256 为 `dbc7d2d6d3d359ea953801766c570a320b8056c4dfb06844eac3c1386eef1fe4`。Windows 正式更新沿用 2.0.0 及原签名，2.0.1 仍为测试草稿。已开启 GitHub 更新的 macOS 客户可重新打开启动器或手动检查更新。客户现场账号 04 的启动结果待反馈。


## 2026-12-10 · macOS 1.9.0（build 41），修复账号顶层 Cache 链接误报

客户提供的账号 04 完整日志定位到顶层 `Cache`。在本机的临时账号目录中，1.8.8 和 1.8.9 都会拒绝指向本账号专属缓存的链接。1.9.0 接受 `~/Library/Caches/<固定账号目录名>` 或其 `Cache` 子目录。仅核对链接、目录和文件的元数据。其他目标、断链、缓存内的二次链接或硬链接，以及其他账号可能指回本缓存，仍会提示。客户机器上的实际目标尚未核实。

同一组账号 04 夹具从 1.8.9 和 1.9.0 的启动前弹窗入口分别执行六种情形。1.9.0 对普通目录、本账号绝对路径和相对路径通过；指向其他账号、另一账号指回本账号、目标缺失，均触发提示。测试在继续启动前结束。DMG 中 arm64 和 x86_64 两种架构均通过完整自检，14 个离屏界面通过。安装到本机后再次通过自检。原 1.8.9 已备份，官方 Claude 和真实账号未参与测试。

`ClaudeLauncher-1.9.0.dmg` 共 13,396,154 字节，SHA-256 为 `dbc7d2d6d3d359ea953801766c570a320b8056c4dfb06844eac3c1386eef1fe4`。DMG 和应用沿用本机固定签名。Windows 沿用 2.0.1 安装包。两份当前附件已从 GitHub 取回，与本地安装包逐字节一致。[安装包草稿](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/untagged-694b495b4a300caae631)


## 2026-12-10 · macOS 1.8.9（build 40）、Windows 2.0.1 兼容修复

本机 Claude Desktop 18.35363.2 随附的 Claude Code 2.1.330 会创建 `debug/latest` 日志索引。用同一个临时账号目录验证，macOS 1.8.8 把这个索引报为隔离失败，1.8.9 能识别其指向同目录会话日志的合法形式。Windows 也已对齐。跨目录、断链、二次链接等仍会触发提示。客户截图截断了路径，无法据此判定 01、03、04 三个账号具体命中了哪一项。新日志在 macOS 显示账号内相对路径，取消打开后卡片保留原因。macOS 的项目识别和会话同步也已支持新版 `recordKind: "ccd"`。

macOS 从 DMG 挂载运行，Apple Silicon 和 Intel 两种架构的自检、14 个离屏界面均通过。DMG、应用签名及磁盘映像校验通过。本机已用同一固定证书的 1.8.9 更新「应用程序」里的 1.8.7，备份在 `build/compat-1.8.9/安装前备份`。实装版自检通过。未使用真实账号测试冷启动。

Windows 在原生 NTFS 上核对了相对、绝对、跨目录和断开的文件链接。账号操作及设置同步 184 项、会话同步 497 项、安装成功／回滚／拒绝篡改 3 个场景通过。交付的安装包在临时 Windows 主机上静默安装，主程序和采集器与打包输入逐字节校验一致，实装版通过 343 项自检。[安装包验证记录](https://github.com/wyl20020808/ClaudeLauncher/actions/runs/48501217511) · [会话与账号验证记录](https://github.com/wyl20020808/ClaudeLauncher/actions/runs/48501671650)

Windows 启动器界面回归通过 500 项断言。完整界面套件在托管机上未全部通过。单独对照网络监测界面时，2.0.0 与 2.0.1 在同一台机器上停在相同的采集器权限断言。一次完整套件重复运行还遇到 Windows 回收站无法清理临时夹具。以上测试只使用合成数据。[同机对照与界面回归](https://github.com/wyl20020808/ClaudeLauncher/actions/runs/48502635806)

两端修复源码为 `fe1627d`。两个安装包已上传至仓库草稿，从 GitHub 取回的文件均与本地逐字节一致。正式自动更新仍指向原版本。[安装包草稿](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/untagged-dae4b77f5fe6dedcd12c)

| 安装包 | 字节数 | SHA-256 |
| --- | ---: | --- |
| `ClaudeLauncher-1.8.9.dmg` | 13,379,812 | `1874259293e3e39e2b7fd1b4413f51dedeb7e97b6db78ea02095aba31df1c59e` |
| `ClaudeLauncherSetup-2.0.1.exe` | 9,629,781 | `48bdcf525b24b7a45c294335967621be224111e7f9543f5769d947723fdb89e4` |

## Windows 2.0.0（2026-12-09，已发布）

[正式发布页](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/windows-v2.0.0) 已设为 Latest，标签指向 `9e5c545`。本版修复 Windows 启动状态误报，支持新版 Code 会话记录和异名记录安全替换。macOS 沿用 1.8.8 的原 DMG 和签名清单。

Windows 启动与界面等主程序断言 538 项、会话同步 497 项、自检 331 项通过。升级成功、回滚、篡改拒绝三个场景通过。从 GitHub 取回正式安装包后，解出的主程序和采集器通过 227 项隔离检查。测试使用临时目录和合成进程。真实账号冷启动未运行。

`ClaudeLauncherSetup-2.0.0.exe` 共 9,710,089 字节，SHA-256 为 `09d1931bb880f4aac594939ea234a0cfd76fbe4ae8c01bbf86bda58f9927fac4`。草稿附件和 GitHub `latest/download` 的四项附件均与本地匹配。旧版过渡自建地址的两份清单在 HTTPS 复查时连接中断，当前客户端的 GitHub 更新通道已验证。

## 2026-12-09 · 新版 Claude Code 会话记录兼容（开发分支）

异名记录替换已修复两处重复写入。大写会话 UUID 现在能匹配回原记录。混合目录里，若目标记录类型未知或有多条记录使用同一 UUID，写入前即停止。Windows 在临时目录运行会话同步的 497 项检查通过，覆盖从列表读取目标、替换和侧栏 ID 回读。macOS 已更新对应实现和回归用例，仅核对源码。

本机 Windows Claude 18.57950.1.0 的两处 Code 记录写入代码都在开头生成 `"recordKind":"ccd"`，随后是原有四个字段。旧记录以 `sessionId` 开头。本机现存的 99 条历史记录仍是旧格式。在只含新版记录的临时目标中，1.9.9 的新增入口复现了“不兼容，未写入”，修复版成功写入。复用新版客户端的纯格式检查函数，实际生成的最小副本通过校验。

Windows 会话同步 491 项检查、主程序 534 项断言、331 项自检通过。模拟覆盖旧版与新版目标、已有官方记录使用不同文件名时的替换和侧栏 ID 保留。macOS 已更新对应读写逻辑及替换用例，未在 macOS 运行。此次没有操作真实账号的会话，也没有发布版本。

## 2026-12-09 · Windows 本地启动状态修复

1.9.9 在账号 02 启动后读到缺少映像路径的 WMI 记录，将整轮刷新失败提示为权限问题。主进程在 16:13:00 已创建，Master 在 16:13:49 确认窗口。本地修复增加有限权限路径复核与一次完整重扫。信息持续缺失时保留未知，等待期间继续防止重复启动。

Windows 回归通过 534 项主程序断言；本机安装目录的修复程序通过 331 项自检，与原采集器组合通过 227 项离屏包检查。真实账号冷启动待人工验证。这次仅替换本机启动器文件，备份原文件，下次完全退出并打开 Master 时生效。

## macOS 1.8.8 · Claude 大师（2026-12-03，已发布）

版本号 1.8.8，构建号 39。验收修复及脱敏报告在 `ced4c46`，发布标签 `macos-v1.8.8` 指向 `7098764`。已推送 dev 并快进合入 main。本版含会话往返同步修复。GitHub 已将此版设为 Latest。[发布页](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/macos-v1.8.8) · [版本说明](RELEASE-macos-1.8.8.md)

| 公开下载附件 | 字节数 | SHA-256 |
| --- | ---: | --- |
| `ClaudeLauncher-1.8.8.dmg` | 13,363,334 | `321a40867b25d88680bb64e10fd03537c23ba5716072d6ac29a74845870d703b` |
| `latest-macos.json` | 711 | `44ed472317cf8540bd8cfcf731820960820c799bf0cbb943c64ae8b2fcd15e39` |
| `ClaudeLauncherSetup-1.9.9.exe` | 9,709,476 | `d20134011733f0ed0977959853c644167b4ab1d2646e6becee03f74215ce0531` |
| `latest-windows.json` | 722 | `62dac2dbdd8b2728f921d994304240b3111f346af5b629d351d655bc5d7dfe7d` |

签名打包演练、草稿回读及正式 `latest/download` 四项复核均通过。按正式标签再次下载，Windows 两个文件与原 `windows-v1.9.9` 附件逐字节相同，两端清单均通过项目公钥验签。公开 DMG 与本地发布产物逐字节相同，磁盘映像校验通过。只读挂载后，DMG、宿主和助手均通过既有本地自签名证书校验，宿主与助手均含 arm64 和 x86_64。本版无 Apple 公证。

在 Apple M4 上直接从公开 DMG 运行宿主。arm64 原生及 x86_64（Rosetta）各通过 23 项自检及独立人工启动入口自检。原生离屏界面自检通过，生成 14 张界面图。另运行了 4 个更新安装夹具及 9 个附件复核夹具，均通过。三项网络行为的实机窗口与回环测试来自同一套产品源码的开发构建，条件与未知项见[脱敏验收报告](ACCEPTANCE-macos-claude-master-1.9.9-baseline.md)。Intel 实体机、真实官方客户端的公网出口及用户现场覆盖安装仍未验证。

## macOS 对照 Windows 1.9.9 真机验收（2026-12-03，dev 开发构建）

在 Apple M4 上修复了 AppKit 实例清单布尔值、清单转交延迟、TCP 握手状态及回退时的监听地址族。固定签名双架构构建和本地夹具实测已完成。九次冷启动中，指定节点匹配 2 次、路径风险 2 次、证据不足 5 次，公网出口核实 0 次。[实测条件、窗口结果与脱敏导出](ACCEPTANCE-macos-claude-master-1.9.9-baseline.md)

## Windows 1.9.9 · Claude 大师（2026-12-03，已发布）

[GitHub 正式发布页](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/windows-v1.9.9) 已设为 Latest，标签指向 `a06c2f67e67220b3c0935be34de718849358788f`。Windows 安装包包含宿主及采集器，大小 9,709,476 B，SHA-256 为 `d20134011733f0ed0977959853c644167b4ab1d2646e6becee03f74215ce0531`。Windows 更新清单已用项目既有 RSA 发布密钥签名并验签。安装程序未做 Authenticode 签名。

发布前逐字节复核四个草稿附件，发布后从 GitHub 的 `latest/download` 再次核对两份清单、Windows 安装包和原 macOS 1.8.7 DMG。旧客户端过渡自建服务的两份清单未能经 HTTPS 复核，独立复试返回 TLS 握手失败。当前客户端使用 GitHub。安装更新的成功、回滚和篡改拒绝三个夹具，以及发布复核的十个离线场景均通过。

从正式 Setup 解出两份 EXE，与构建输入逐字节一致，再将它们交给离屏 WPF 入口验证，244/244 项通过。十次已知冷启动得到七次指定节点、一次 DIRECT、一次清单外节点和一次缺证。另测得入口未监听。受限采集器拒写普通文件，两个主进程及一个子进程的 TCP 归属、预览与导出一致性均通过。未在用户日常环境执行安装。

macOS 正式附件继续提供 1.8.7。对应监测源码、双端规格和实际样例已推送，Mac 端接手步骤见[交接提示词](HANDOFF-macos-claude-master-1.9.9.md)。Windows 实际退出时间、完全未留痕的运行、客户现场可判定率和平台停用原因均保留既有证据边界。

## 2026-12-03 · 启动时美国代理核验，本地开发版

Windows 最终 ZIP 的 244 项隔离验收通过。十次连续冷启动中，七次命中客户指定节点，一次 DIRECT、一次清单外节点、一次只见入口。混合旧记录和未提前记录的完整报告中，路径可判定 10/18，真实公网 IP 可核实 0/18。另有一次启动前后指定端口均未监听。客户环境的判定率与官方实际接收地址尚未实测。[查看实包脱敏报告](examples/claude-master-us-startup.txt)

报告首页默认汇总本机所有已识别的 Claude Desktop 冷启动。先列启动前后指定显式代理入口的监听状态，再列首批连接对指定美国节点、已知美国出口 IP、DIRECT、入口绕过或失败的核对结果。之后才切换节点或断线不会改写这次启动。没有 Clash 日志时，手动开启记录也可继续读取系统连接。只查旧 Clash 文件时，候选决策与有实例身份的历史证据分开。

Windows 预览包 `build/Claude-Master-Windows-preview.zip` 的 SHA-256 为 `1130e191ae193b61edc86ae4990c6e71988dcf7a29730d2cc178a734c54864df`。上一版 8a923ac7 已单独保留。macOS Intel 与 Apple Silicon 开发包已交叉构建，待真机验证。[客户使用说明](CLAUDE-MASTER.md) · [启动场景验收对照](CLAUDE-MASTER-VERIFICATION.md)

## Claude 大师报告首页的启动与覆盖摘要（2026-11-28，本地开发版）

账号和最近 1 小时、24 小时或 7 天筛选同时作用于摘要及逐次运行明细。摘要列出窗口内看见的运行数、其中窗口前已经存在的次数、启动回执的证明强度，以及 Master 存续和实例采样各自完整、有缺口、资料不足的次数。窗口内只剩实例计时也可核对覆盖时长。沿用既有记录、权限和导出入口。[报告读法](CLAUDE-MASTER.md) · [双账号实包导出](examples/claude-master-windows-summary.txt)

Windows ZIP `8a923ac759f599c59606e379625667ad432db08112645959115d6978ceda3798` 离屏验收 213/213。原 7cf14c46 基线本轮复跑 84/84。新包核对 10 个摘要视图，12 次导出与界面逐字节一致，受限令牌、两个主进程及子进程 TCP 归属通过回归。macOS 两架构交叉构建与离线回放通过，待真机验证。[时间表、实测与剩余未知](CLAUDE-MASTER-VERIFICATION.md)

## Windows 受限采集器与单文件追加授权（2026-11-28，开发版）

WPF 使用受限令牌和 Untrusted 完整性级别创建助手，只允许继承协议管道。记录与导出各需一次授权，宿主在专属目录新建文件，给助手单文件追加句柄。临时同级普通配置和所选日志的直接写访问均被内核拒绝，旧助手和普通宿主可以写同一普通配置。读取范围与禁止主动联网由代码控制，子进程禁令由内核强制。实际令牌对照、夹具哈希和复现命令见[验收记录](CLAUDE-MASTER-VERIFICATION.md)。

低完整性进程枚举会漏掉正在运行的普通 Claude。采集器改为复核宿主提供的主进程和已知子进程，详情标明失去证据的层次。Mac 助手及测试的两个架构均已交叉构建，权限、实际启动与系统采样仍待 Mac 真机验证。

## Claude Master 被动启动核验与历史日志来源（2026-11-28，开发版）

Mac 已移除监测专用启动参数。源代码对照已通过，当前系统回调最多能确认返回的账号实例。Windows 的直接创建证据及旧版已核实记录继续生效。两端逐运行报告将覆盖分子、分母、逐流证据及未知项放在运行段开头。Clash 事后对账核对文件身份和行位置，独立副本无法继承原文件的可读时段或账号匹配。

Windows 采集器以本进程的 OS 缓解策略禁止创建子进程，目录外普通写权限仍须由程序约束。现有双架构 Mac 助手无 App Sandbox，权限和收件端行为待真机验证。[两处回归、操作台账与权限实测](CLAUDE-MASTER-VERIFICATION.md) · [更新后的示例](examples/claude-master-run.txt)

## Claude Master 启动来源与逐次运行复盘（2026-11-28，开发版）

Windows 和 macOS 手动启动、激活、后台采集和历史预览已按同一次进程运行关联。两端可按创建时间定位运行，查看证据、有效覆盖及空档。外部先启动的实例在缺少独立回执时保留来源未知。

Windows 临时账号、实际进程与离屏界面验收通过，未在真实客户账号验收。Mac 的 Intel 与 Apple Silicon 宿主、助手和测试程序共六个 Mach-O 已交叉编译链接；原生运行及发行签名待 Mac 真机验证。开发版未发布。[测试对照与资源实测](CLAUDE-MASTER-VERIFICATION.md) · [脱敏报告](examples/claude-master-run.txt)

## Claude Master 网络记录开发版（2026-11-28）

**Claude Master**（Claude 大师）保留手动多开，新增默认关闭的被动网络监测。两端从「日志记录 → 网络记录…」或常驻菜单进入，支持逐实例记录、预期节点核对、停用时间标记和本地脱敏导出。已有公网出口证据须与本机连接逐条匹配。[使用方法和判定依据](CLAUDE-MASTER.md)

- 设置中的自动记录开关由客户亲自开启。关闭详情可继续后台计时。报告显示本机及实例的有效监测时长，并用已有 Clash/Mihomo 日志发现缺少同期监测凭据的连接。证据不足的进程名、域名、浏览器流量和采集空档分别列示。
- Windows 离屏界面 477 项断言、自检 331 项通过，覆盖自动开关、暂停、再次打开、录制中另选旧日志和脱敏导出。离线夹具覆盖并发、休眠、时钟回拨、缺少进程名及同名 CLI 的归属边界。macOS 后台计时和日志选择仍待真机验证。

- Windows 已通过离线监测测试、真实本机回环套接字归属、输入日志可轮换、重定向目录拒绝、WPF 开始至导出的完整流程及启动器自检。旧的「最近会话」列表在 150% 缩放下差一行，本次补足高度并复核现有布局断言。
- Windows 安装包构建和 Visual Studio 两个工程构建通过。MSBuild 沿用源码中已有的 .NET Framework 4.8 声明，并与脚本一样把双语教程嵌入主程序。C# 符号服务不可用，相关调用通过定向源码检索、构建及运行测试核对。当前环境不能创建普通 Windows 符号链接，原套件走复制回退；监测目录联接的拒绝用真实联接验证。
- macOS AppKit 宿主与记录组件已面向 Intel 和 Apple Silicon 交叉构建。签名应用在 macOS 上的启动、菜单栏提醒、网卡输出和流量归属待真机验证。此开发版未发布。

## macOS 往返同步漏报修复（2026-11-18，未发布）

- 复现：用旧代码和临时合成账号（仓库目录下的一次性夹具，未接触真实账号）A→B，B 追加后回传 A，A 再追加并保留修改时间，`SessionVersionAt` 给 B 返回“已是最新”。
- 修复：对齐 Windows 1.9.8。`SessionSyncRows` 带上文件大小，`CleanSession` 带上来源快照大小；`MergeLinkedSessions` 先按修改时间、再按同步版本序号排序，同时间两端都在上次同步后改过时标记冲突；`SessionVersionAt` 返回 3 表示冲突。每条成功写入后 `SessionSyncRecordBaseline` 更新偏好 `sessionSyncBaselines`（`账号:会话ID` → 时间、字节数、版本序号）。同步窗口和最近会话共用同一个读取函数和判断；冲突行不可勾选、菜单项停用，显示“多端同时有更改，无法判定先后”。`PublishSyncedSession`／`ReplaceSyncedSession` 在发布前给临时正文设置并核对来源时间（主流程不再事后调用 `SetSyncedSessionDate`），替换额外核对目标仍是列表时的大小和时间。
- 自检：`scripts/build.sh` 构建并 `--self-test` 全部通过；新增 `TestSessionRoundTrip`：真实列出、清理、发布／替换，偏好每轮从磁盘重读，共 6 次写入（A→B 首发，再 B→A、A→B 交替 5 轮，第 1 轮后时间不变），每轮断言来源账号、目标“有更新”、写后两端最新、目标 JSONL 含此前每轮消息；另覆盖第三个账号停在旧版本、同时间双端修改为冲突、列表后目标变化拒绝替换（字节与废纸篓不变）、旧关联按时间判断并在下一次同步后补记、偏好校验。同步窗口与最近会话菜单的冲突／版本序号状态在 `--self-test` 与 `--ui-self-test`（须给绝对输出路径）中断言，均通过。变异检查：让基线失效后自检在第 2 轮失败。
- 未验证：真实账号同步与官方客户端显示、GUI 手动操作；版本号未改（仍 1.8.7），未生成 DMG、未发布。

## Windows 1.9.8 往返同步漏报修复（2026-11-18，已发布）

- [Windows 1.9.8 发布页](https://github.com/wyl20020808/ClaudeLauncher/releases/tag/windows-v1.9.8) 已设为 Latest，标签对应 `805eda1`。安装升级、回滚、篡改拒绝 3 个场景与发布校验 10 个离线场景通过。发布脚本预演及正式构建均通过。
- 草稿附件逐字节校验通过。正式发布后，GitHub 的两端清单、Windows 安装包及沿用的 macOS 1.8.7 DMG 均经 `latest/download` 核验。安装包 `ClaudeLauncherSetup-1.9.8.exe` 共 8,410,230 字节，SHA-256 为 `9b60e13958b5fd5b187c7924b880cd4c3f896f8ebffc2cfdec8258a30016eda5`。供 1.7.3 及更早客户端使用的自建服务两份清单均因 TLS 握手失败未能复核，发布保留。

- 旧代码在合成账号中复现：同步后向副本追加消息并保留 JSONL 修改时间，列表仍显示两端都已是最新。Windows 现按各端上次成功同步的时间、字节数和版本序号判定。“最近会话”和项目页同步窗口共用判断，旧关联在下一次成功同步时补记元数据。
- 回归以两个临时账号实际写入四轮，重新加载关联并核对来源、勾选状态和目标 JSONL 的新消息。另覆盖同时间双端修改、第三个账号仍持旧版本、预览后目标变化拒绝替换。未访问客户账号。
- Windows 构建通过。LauncherTests 452、SyncTests 179、SessionSyncTests 484、TutorialTests 80、内置自检 331 均通过。默认 DPI 下，修复前后均有最近会话分页布局断言失败（显示 9/10 行）；在构建脚本进程内为子进程设置 `__COMPAT_LAYER=DPIUNAWARE` 后整套通过。符号链接创建因环境限制跳过，拷贝回退通过。客户机与真实 GUI 未验收。
- macOS 源码核查：`SessionVersionAt` 与同步窗口都只比较文件修改时间，相同时间的追加也可能漏报。本轮仅核查 Mac，未进行 Mac 构建或实机复现。

## Windows 1.9.7：跟上 macOS 1.8.7 副本标题与建组指令（2026-11-17，已发布）

- 发布（用户 2026-11-17 要求）：提交 `9838b1d`，dev 推送，main 快进到同一提交并推送（一并带上 macOS 1.8.7 提交）。`test-install.ps1` 3 个场景与 `publish-release.ps1 -DryRun` 通过后正式运行，已发布为 `windows-v1.9.7`（Latest）：草稿附件经 API 核对通过，GitHub latest/download 两份清单、Setup、DMG 复核 OK；脚本退出 2（未回滚，自建更新服务连接被关闭，与前几版相同）。附件 `ClaudeLauncherSetup-1.9.7.exe` 8409098 字节，SHA-256 `2c160136794f5637cdae654fa8ca3920af5f43e1ff2213ed2ad752f25038a1d4`；原样带入 macOS 1.8.7 DMG 与 `latest-macos.json`。
- 发布说明见 [RELEASE-windows-1.9.7](RELEASE-windows-1.9.7.md)。
- 范围：按 [HANDOFF-windows-title-prefix](HANDOFF-windows-title-prefix.md) 补齐 macOS 1.8.7 的验收修复，行为以 SPEC「同步会话 · 侧栏分组」为准，两端一致。
- 标题：`SessionSync.WithoutGroup` 只处理带已知同步后缀的旧副本；先排除后缀再判断剩余文字，为空或全是空白时保留原样，其余文字不 trim。不带后缀的标题（如「【门店】毛利分析」）不动。
- 关联分组：`Merge` 给每个版本带上分组（只在内存）；新增 `LegacyTitleGroup`：来源自己的分组优先，来源未分组时用各版本里唯一的分组，冲突或都没有时为 null。只用于去标题前缀，`CleanedSession.Group`、预览和建组清单仍只用来源行自己的分组。
- 新版副本标记：每条副本成功写入（新增或替换）后，在设置目录 `session-links.json` 旁的 `session-plain-titles.json` 记「账号号:会话ID」（`{"version":1,"sessions":[…]}`，不存标题、分组名或正文）；有标记的不再去前缀。读取失败当作没有标记、本次不写；取消预览或写入失败不加；恢复默认设置不清除。
- 指令：`SidebarGroups.InstructionHead` 换成与 `src/SessionSync.m` 逐字相同的文字（脚本比对一致）；删除 `english.strings` 中“下条保留供 Windows 使用”的旧 key，两端共用新 key。
- 测试：`SessionSyncTests` 新增 `TitleMigration`（中英文后缀、空白剩余、人工标题、标记后连续两次同步不变、未分组旧副本按关联分组替换后 JSONL 和记录去前缀且官方分组文件逐字节不变、关联冲突不去前缀、标记文件去重／损坏抛出／无效项丢弃）及指令新增句子的中英文断言。
- 自检（`build.ps1`，本机）：LauncherTests 452、SyncTests 179、SessionSyncTests 458（1.9.6 为 372）、TutorialTests 80、自检 331，全部通过；编译警告 2 条与 1.9.6 相同。`test-install.ps1` 3 个场景通过。只用临时目录里的合成数据，未读真实账号，未向 Claude 发请求。
- 未验证：GUI 手动测试、真实账号同步、官方 Claude 执行新指令；删除旧英文 key 后 macOS 自检需在 Mac 上复跑（本机无 macOS 工具链）。
- 版本号 1.9.7（程序集 1.9.7.0）。

## macOS 1.8.7：同步标题与建组指令验收修复（2026-11-17）

- 发布（用户 2026-11-17 要求）：`macos-v1.8.7`（目标 dev `d770bfe`，未合并 main：其中的 Windows 第一轮改动尚未编译），版本号 1.8.7（build 38），发布说明见 [RELEASE-macos-1.8.7](RELEASE-macos-1.8.7.md)。提交前变基到远端 Windows 1.9.6（`8d77681`）之后，STATUS 冲突两边都保留。固定证书构建，arm64／x86_64 `--self-test` 各 22 项 PASS，`--ui-self-test` 通过，`scripts/publish-macos.sh --dry-run` 通过后正式运行，草稿 API 核对、转 Latest、latest/download 复核全部通过；DMG `ClaudeLauncher-1.8.7.dmg`（9104250 字节，SHA-256 `c62fac8b…89afc2c5`），Windows 文件沿用 `ClaudeLauncherSetup-1.9.6.exe`。/Applications 中的安装版需用户自行用新 DMG 更新。
- 范围：仅 macOS；Windows 只有下一节的第一轮改动（未编译），本轮保护见 [HANDOFF-windows-title-prefix](HANDOFF-windows-title-prefix.md)。以下规则替代下一节初版中“旧前缀下次替换一定去掉”的笼统描述；历史发布结论保留。
- 标题：仅迁移带同步后缀的旧副本；先排除后缀再做非空判断，保护「【甲】」及只剩空白的标题。保留其余文字，不擅自 trim 用户标题。
- 未建组旧副本回同步：合并关联时保留各版本的分组（只在内存）；来源未分组且已知关联分组唯一时，只用它匹配旧标题前缀。未知或冲突时不猜测，不改变来源分组展示或官方分组数据。
- 人工标题：普通标题首次同步保持原样。成功写入后，启动器自己的 `sessionSyncPlainTitles` 仅保存账号号和会话 ID，后续同步不再清理新版副本的前缀；设置重置保留标记。旧版人工同时带分组前缀和同步后缀的标题无法可靠辨别，需用户检查预览。
- 指令：保持工具不限，补充查全分页／数量受限列表、无法确认归属不移动、不直接读写官方账号文件、仍遵守工具和系统授权；不采用“查不到就按 ID 直接移动”，避免违反“不移出别的分组”。macOS 中英文同步，保留 Windows 原英文 key。
- 文档：修复接口注释；恢复 SPEC 的 1.9.3 历史原文，仅追加取消说明；使用说明区分工具选择与官方授权确认。
- 验证：仓库外源码副本 `scripts/build.sh` 通过（SDK 15.4，arm64／x86_64 通用构建，ad-hoc 签名）；arm64 与 x86_64 的 `--self-test` 均 22 项 PASS。`--ui-self-test <输出目录>` 通过，14 张离屏图，新增偏好标记去重／重新读取／设置重置保留检查通过。独立复现程序的 8 项验收全部通过（修复前 6 过、2 失败）；14336／14337 UTF-16 边界和 2000 条会话超长回退通过。中文／英文指令头分别 537／1728 UTF-16 单元，规则均为 1～7；英文 key 精确匹配，Windows 原 key 保留。`git diff --check` 通过。测试进程禁止联网和访问真实账号／钥匙串，只用合成数据。
- 未验证：真实账号同步、官方 Claude 执行新指令；未发布 DMG，未更新 /Applications，未提交或推送。

## 副本去掉分组前缀、建分组指令不限工具（两端，2026-11-17，未发布）

- 问题（用户 2026-11-17 截图）：“打开并建分组”预填的指令只许用侧栏和改标题两类工具；官方“列出分组”只返回分组名和数量，看不到每条会话所在分组和标题，规则无法判断，那边的 Claude 停下来请求用“列出会话”，前缀也就没去掉。用户不想要「【分组名】」前缀。
- 修改一（不限工具）：指令开头改为举例常用官方工具（列出分组、列出会话、新建分组、移动会话），说明工具不限、可先查找加载，看不到所在分组时先查清再动手；删去工具禁令，“侧栏工具不可用就停止”改为“确实无法完成时说明原因并停止”。
- 修改二（不要前缀）：副本标题不再加「【分组名】」，不论是否建分组。来源标题已以本组前缀开头（旧副本同步回来、或替换旧副本）时去掉这一段，去掉后为空则保留。指令删去改标题规则（原第 5 条），其余规则重新编号；同步窗口的分组提示和预览不再说加前缀。macOS `SessionTitleWithoutGroup`（原 `SessionGroupTitle`）、Windows `SessionSync.WithoutGroup`（原 `GroupTitle`）；两端 `InstructionHead`、界面文字、`english.strings`、测试同步；SPEC、AGENTS、使用说明、Windows README／USER_GUIDE 已同步。
- 已有带前缀的副本：不会自动改名（启动器不调用官方工具）；该会话下次被替换同步时标题会去掉前缀，或用户自己改名。
- 验证：macOS `scripts/build.sh` 通过，`--self-test` 全部 PASS，`--ui-self-test` 通过（ad-hoc 签名，未出 DMG）。
- 未验证：真实账号里同步、发送新指令后那边 Claude 的实际表现；Windows 未编译、未运行测试（本机无 Windows 工具链）。

## Windows 1.9.6：最近会话页（2026-11-17，已发布）

- 发布（用户 2026-11-17 要求）：提交 `3e323b8`，dev 推送，main 快进到同一提交并推送（一并带上 macOS 1.8.6 提交）。`publish-release.ps1 -DryRun` 通过后正式运行，已发布为 `windows-v1.9.6`（Latest）：草稿附件经 API 核对通过，GitHub latest/download 两份清单、Setup、DMG 复核 OK；脚本退出 2（未回滚，自建更新服务连接被关闭，与前几版相同）。附件 `ClaudeLauncherSetup-1.9.6.exe` 8408847 字节，SHA-256 `7b45af94b55e65529ddbddcc1ea80b8ed4eda22611c651a5050cbe49bc6efa2f`；原样带入 macOS 1.8.6 DMG 与 `latest-macos.json`，未重签。日志：`build/v1.9.6-*.log`。已安装的启动器需用户自行更新。

- 内容：跟上 macOS 1.8.6 的最近会话页（代码见 `f77ae1b`），发布说明见 [RELEASE-windows-1.9.6](RELEASE-windows-1.9.6.md)，核对结论见 [HANDOFF-windows-recent-sessions](HANDOFF-windows-recent-sessions.md) 文首。
- 修复（相对 `f77ae1b` 的 Windows 代码）：① `SyncTests` 引用已删除的 `now`，测试程序编译失败；② 英文界面下行内和菜单的账号名、“同步到…”按钮仍是中文（行和菜单不在窗口逻辑树里，整体翻译走不到）；③ 一页 10 行时出滚动条（默认 ListBox 模板写死 1 像素内边距）。②③ 都先写测试复现失败再修。
- 补测试：模板生成 50 高的行、显示全部只生成可见行、10 行无滚动条、副本说明与分组、刷新中停用同步、英文界面无中文；启动恢复到最近会话页（旧值 `accounts`）不读取；自检加 `VersionAt` 与相对时间分界。
- 自检（`build.ps1`，本机）：LauncherTests 452、SyncTests 179、SessionSyncTests 372、TutorialTests 80、自检 331，均不少于 1.9.5（452／175／372／80／330，同机重跑）；`test-install.ps1` 3 个场景通过。编译警告 2 条与 1.9.5 相同。
- 离屏 UI：`preview-ui.ps1` 生成 `recent.png`、`recent-unloaded.png`，面板 36,124,736×502、行高 50、刷新 664,56、页码 y640、显示全部 672,639，与 macOS 一致；`guide-recent.{zh,en}.jpg` 用 `UiPreview.exe --guide` 重新生成（英文配图示例标题为中文，与 macOS 相同）。
- GUI 手动测试（2026-11-17，开发版 `artifacts\bin\ClaudeLauncher.exe`，本机只有账号 01）：① 通过——点侧栏“最近会话”读取 54 条，当前正在用的会话排第一、写“刚刚”，页码 `1 2 … 6`，“显示全部”可滚动、按钮变“分页显示”；行内“同步到…”菜单为标题行加“gshh · 01 · 来源”。英文界面（临时改启动器自己的 `settings.json` 语言，看完恢复原文件）：行、摘要“54 sessions · read just now”、“Sync to…”、菜单“Sync to (the target must have quit normally)”“gshh · 01 · source”均为英文，会话标题是用户原文。`settings.json.usageTrend` 修改时间仍为 10-31，未被读写。② 同步到另一账号、③ 运行中／有更新／替换进回收站：**未验证**（用户没有其他账号，2026-11-17 决定跳过）。观察：启动器窗口不在前台时点“同步到…”，菜单要等窗口回到前台才显示。
- 开发版检查更新时日志记 `update_select version=1.9.5`，随后 `IsNewer` 判断不提示，属正常。测试中开发版以“关闭到托盘”方式隐藏，最后结束了这个开发版进程（只此一个，非 Claude）。
- 版本号 1.9.6（程序集 1.9.6.0）；`updates/public/*.json` 待发布时生成。

## macOS 1.8.6：最近会话页取代用量趋势页（2026-11-16，两端；macOS 已发布，Windows 见上方 1.9.6）

- 发布（用户 2026-11-17 要求）：`macos-v1.8.6`（目标 dev `f77ae1b`，未合并 main），版本号 1.8.6（build 37），发布说明见 [RELEASE-macos-1.8.6](RELEASE-macos-1.8.6.md)。提交前变基到远端 Windows 1.9.5（`18b272f`）之后，STATUS 与使用说明冲突两边都保留。固定证书构建，arm64／x86_64 `--self-test` 与 `--ui-self-test` 通过，`scripts/publish-macos.sh --dry-run` 通过后正式运行，草稿 API 核对、转 Latest、latest/download 复核全部通过；DMG `ClaudeLauncher-1.8.6.dmg`（9076958 字节，SHA-256 `61166109…ffafff60`），Windows 文件沿用 `ClaudeLauncherSetup-1.9.5.exe`。/Applications 中的安装版需用户自行用新 DMG 更新。

- 需求（用户 2026-11-16）：侧栏第二页改为“最近会话”：各账号会话按修改时间排在一起，每行显示标题、账号、项目、时间，可直接同步（选目标 → 预览 → 确认，复用同步窗口写入代码）。用户选择：进入页面才读、启动恢复不读；每页 10 条可显示全部；趋势停止记录、旧数据不动；Windows 写代码和测试并附交接。AGENTS.md 新增「最近会话例外」。规格见 SPEC 文首。
- 点击数：打开页面后 2 次到预览（原同步窗口 5～7 次），全程 4 次（原约 8 次）。
- macOS：`main.m` 新页（`recentPage:`、`updateRecent`、`loadRecentSessions`、`recentRow:width:`、`recentTargetMenu:`、`recentSyncTo:`），同步窗口拆出 `readSessions:done:` 与 `previewSessionSync:to:`；`SessionSync.m` 新增 `SessionVersionAt`；删除 `UsageTrend.m/.h`。教程配图 `guide-recent.*.jpg` 用 `--tutorial-demo -3` 重新生成。
- macOS 验证：`scripts/build.sh` 通过，`--self-test` 全部 PASS（含 `SessionVersionAt`）；`--ui-self-test` 通过（未加载状态、点侧栏才读、分页、显示全部、菜单状态、空列表诊断），离屏截图 `recent.png`、`recent-dark.png`、`recent-unloaded.png` 已查看。
- macOS 未验证：真实账号下的 GUI 点击、从这一行实际同步到另一账号并打开、大量会话时的读取耗时。
- Windows：代码和测试已写，**未编译、未运行**（本机无 Windows 工具链）；`assets/tutorial/guide-recent.*.jpg` 暂为 macOS 截图占位。交接见 [HANDOFF-windows-recent-sessions](HANDOFF-windows-recent-sessions.md)。
## Windows 1.9.5：账号内含链接时可删除（2026-11-16）

- 现象：删除账号 02 报“账号内容含链接，未删除任何尚未处理的目录：…\Claude-Second\ClaudeCodeConfig\skills\caveman”（即 1.9.4 记录的 skills 目录联接）。
- 修复：`ProfileDeletion.ValidateTarget` 遍历账号内容时，链接不再报错，也不进入；整个目录照旧用 Shell `IFileOperation` 移入回收站，链接本身随之移走，目标不动。账号根目录及上级是链接仍拒绝。SPEC「删除账号」同步。
- 验证：`build.ps1` 通过：LauncherTests 452、SyncTests 175、SessionSyncTests 373、TutorialTests 80、自检 330；删除测试原“联接阻止删除”改为“联接不阻止删除”，并在其后真实移入回收站、核对联接指向的另一临时账号文件不变。
- 未验证：真实 GUI 删除。
- 发布：用户 2026-11-16 要求提交并发布，版本 1.9.5，发布说明见 [RELEASE-windows-1.9.5](RELEASE-windows-1.9.5.md)。先变基到远端 macOS 1.8.4／1.8.5 之后（`2cd35f8`），`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun` 通过；中途 gh 令牌失效，用户重新登录后继续。main 快进到 `2cd35f8` 并推送（一并带上 macOS 1.8.4／1.8.5 提交）。已发布为 `windows-v1.9.5`（Latest）：草稿附件经 API 核对通过，GitHub latest/download 两份清单、Setup、DMG 复核 OK；脚本退出 2（未回滚，自建更新服务连接被关闭，与前几版相同）。附件 `ClaudeLauncherSetup-1.9.5.exe` 8328944 字节，SHA-256 `c5d35af2476c063422fa57939aa47559c131d18e5b0659e1bd2c7d067ab381eb`；原样带入 macOS 1.8.5 DMG 与 `latest-macos.json`，未重签。日志：`build/v1.9.5-*.log`。HANDOFF-windows-1.9.5 的两项（压缩边界回溯、静默更新重开提示）不在本版，仍待做。

## macOS 1.8.5：官方静默更新后的重开提示（2026-11-14，已发布）

- 发布（用户 2026-11-14 要求）：`macos-v1.8.5`（目标 dev `09d9a3c`，未合并 main），固定证书构建，`scripts/publish-macos.sh --dry-run` 通过后正式运行，草稿 API 核对、转 Latest、latest/download 复核全部通过；DMG `ClaudeLauncher-1.8.5.dmg`（8976197 字节，SHA-256 `88f82e4d…50bbb6`），Windows 文件沿用 `ClaudeLauncherSetup-1.9.4.exe`。推送前本机 `gh` 令牌失效，用户重新登录后完成。
- 现象（客户反馈，本机也有）：三开挂着不动时，其中一个 Claude 会“自己关掉”。
- 原因（本机只读 `~/Library/Logs/Claude/main*.log`、崩溃报告和官方 `app.asar`）：官方静默更新。更新下载好后，实例空闲约 10 分钟（源码 `Cos=6e5`；无进行中任务、窗口不在前台且非全屏）就记 `[stealth-update] Triggering stealth update after idle timeout`，正常退出并调用 `autoUpdater.quitAndInstall()`。各实例分别计时，逐个退出；最后一个退出后只重启一次，而且不带 `--user-data-dir`，只有 01 回来。11-13：06:31:36、06:43:22、07:02:46 先后退出，07:02:53 只拉起 01，02、03 到 10:07 才手动重开；11-14：08:17:01、08:36:22、08:36:34 先后退出，08:36:41 拉起的是无参数的实例（01），03 直到检查时都没运行。11 天里官方推了 8 次更新，静默退出 14 次；所有退出记录都是 `completed: true`。已排除：启动器（只有“关闭”菜单会请求退出，日志 2 次都是手动）、真崩溃（没有 `.ips`，`.diag` 都是 `disk writes`、`Action taken: none`）、内存被杀（没有 Jetsam 报告）。
- 修改：`UpdateQuits` 用进程列表和官方 `Info.plist` 版本判断“退出后官方版本变了”的账号；`refresh` 记日志并显示窗口内提示，`offerUpdateQuitIfReady` 在启动器处于前台且空闲时逐个询问一次，点“重新打开”走普通启动流程。启动器“关闭”请求的那次退出不提示。`ClaudeBundlePath` 由原启动代码提出共用。SPEC「启动与激活」、使用说明、英文词典已同步。
- 验证：`scripts/build.sh build/update-quit` 通过，全部自检通过（新增 `TestUpdateQuits`：只读一次版本、关闭请求不计入、版本不可读时不询问、按账号顺序各问一次、在当前版本退出的不问、重新运行后撤销），无编译警告；`arch -x86_64 … --self-test` 也通过。
- 未验证：真实官方更新下的 GUI 提示和重新打开（要等下一次官方更新）、英文界面截图；Windows 未实现，也没实测官方更新在 Windows 上的行为。

## macOS 1.8.4：压缩会话同步、建分组去前缀（2026-11-13，已发布）

- 发布（用户 2026-11-13 要求）：`macos-v1.8.4`（目标 dev `0170be2`，未合并 main），固定证书构建，`scripts/publish-macos.sh --dry-run` 通过后正式运行，草稿 API 核对、转 Latest、latest/download 复核全部通过。DMG `ClaudeLauncher-1.8.4.dmg`，8951518 字节，SHA-256 `9a818ac14fab26338b6ae6c3ddeee0a2aba5ceaa5ab2b4f2bc328fbfc6df6f40`。Windows 文件沿用 `ClaudeLauncherSetup-1.9.4.exe`，未重签。日志：`build/v1.8.4-publish.log`。

- 现象：账号 03 的会话“高清档材料恢复与五官检查”（自动压缩后跑到限额）同步时报“来源会话没有可同步的对话文字”。
- 原因：压缩边界的 `logicalParentUuid`（`5edd9fc2…`）不在 JSONL 里，回溯在边界断开；压缩后只剩工具调用、工具结果和被跳过的压缩摘要，全会话唯一一条用户消息在压缩前。
- 修复：`CleanSession` 回溯遇到父 ID 找不到的 `compact_boundary` 时，退回文件中边界前最近的用户／助手行继续。SPEC「清理」同步；Windows 见 [HANDOFF-windows-1.9.5](HANDOFF-windows-1.9.5.md)。同版带上 `ca7eff4`（建分组去前缀，macOS 首次构建）。`build.sh` 版本 1.8.4（build 35）。
- 验证：`build.sh` 自检全部通过，`SessionSync.m` 无警告；临时程序对上述真实文件只读运行 `CleanSession`，修复前报错，修复后保留 2 条消息、143 条工具说明。未验证：安装后实际同步、建分组指令实际改标题。

## Windows 1.9.4：skills 目录联接放行（2026-11-13）

- 现象：账号 02 自行退出后再启动，弹“账号存储隔离检查未通过：仅支持普通符号链接。”，不带路径。启动器只有用户点“关闭”才调 `CloseMainWindow`，当天启动器日志无关闭记录，退出不是启动器触发的（原因未查，未读 Claude 日志）。
- 原因（只读元数据）：`Claude-Second\ClaudeCodeConfig\skills\` 下 `caveman`、`karpathy-guidelines`、`moonshot-prompt`、`ponytail` 是 10:05 建的目录联接（tag `0xA0000003`），指向 `~/.claude/skills\` 同名目录；不是启动器建的（配置同步只建符号链接）。`ConfigSync.LinkTarget` 只认符号链接 tag，直接抛错，`Storage.Check` 也没带路径。
- 修复：`LinkTarget` 同时解析目录联接（路径区偏移 16，只接受盘符绝对路径，拒绝卷挂载点），之后走原有白名单、目标判定和内容树检查；`Storage.Check` 把链接检查异常补上路径。SPEC「配置同步链接例外」同步。
- 验证：`build.ps1 -OutputDirectory build/junction-fix` 通过：LauncherTests 452、SyncTests 175、SessionSyncTests 373、TutorialTests 80、自检 330（新增：白名单 skills 联接放行、目标解析、指向用户目录的联接拒绝且提示含路径）。新程序对真实 4 个联接调用 `SharedLinkAllowed` 均为 True（只读）。日志：`build/junction-fix-build.log`。
- 未验证：新程序对真实 `Claude-Second` 的完整 `Storage.Validate` 在本终端停在 `subagents\agent-*.jsonl` 硬链接名枚举——本终端处于 Claude MSIX 容器内，`AppData\Roaming` 下任何文件 `FindFirstFileNameW` 都返回 50（`Temp`、`Documents` 正常），与本次改动无关；经 WMI 在容器外运行被拒绝访问。真实 GUI 启动未测。
- 发布：用户 2026-11-13 要求提交并发布，版本 1.9.4，发布说明见 [RELEASE-windows-1.9.4](RELEASE-windows-1.9.4.md)。改版本号后完整 `build.ps1` 结果同上（自检 330），`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun` 通过。dev 与 main 同为 `ec9672c`（main 快进推送）。已发布为 `windows-v1.9.4`（Latest）：草稿附件经 API 核对通过，GitHub latest/download 两份清单、Setup、DMG 复核 OK；脚本退出 2（未回滚，自建更新服务连接被关闭，与前几版相同）。附件 `ClaudeLauncherSetup-1.9.4.exe` 8328515 字节，SHA-256 `a712107d2fc9bc32ff5dddc913f73f9c4cffe64e63e1dba5395568bc44b6d656`；原样带入 macOS 1.8.3 DMG（8959147 字节）与 `latest-macos.json`，未重签。日志：`build/v1.9.4-*.log`。

## Windows 1.9.3：子代理任务输出硬链接及隔离收紧（2026-11-07；2026-11-08 发布）

- 现象：打开账号 02 弹“账号存储隔离检查未通过：存储项与账号目录外的文件共用硬链接，已停止：…\Claude-Second\ClaudeCodeConfig\projects\D--shijing-wanxiang\<会话 ID>\subagents\agent-afa6c355ac2b14d0b.jsonl”。1.9.1 只放行“全部名字在账号目录内”的硬链接（file-history），这是另一种来源。
- 原因（此前本机核实，只看元数据）：按文件 ID 查到该文件另一个名字是 `%TEMP%\claude\a20177659752a04a\<同一会话 ID>\tasks\afa6c355ac2b14d0b.output`。Claude Code 把子代理记录硬链接成后台任务输出。`.claude` 与 `Claude-Second` 两处共 12 个硬链接的 `agent-*.jsonl`，对应 12 个 `.output`，全部是“同会话 ID、同代理 ID、`tasks` 下”的形状，没有其他去向；该记录不是本次对新规则的真实账号验收。
- 修复：保留方案 A 的输出路径与会话／代理 ID 匹配，同时收紧 `Storage.LinksWithin` 的全部账号内名字：仅允许 `file-history` 和明确形状的项目会话／子代理记录。原先“全部在账号内即放行”也收紧，防止配置、身份数据或缓存借用会话豁免；任何敏感或其他位置名字混入都整体拒绝。
- 临时路径及稳定性：比较前规范化绝对路径、展开短名；逐级检查所有别名的目录链、重解析点、所有者及文件身份。临时／账号根目录内仍须本人所有，系统祖先额外允许 SYSTEM／TrustedInstaller。枚举数量须与链接数一致；枚举前后核对文件身份和链接数，异常最多完整检查两次，不能确认就报错。只读元数据、全共享句柄，不锁定或修复官方数据。
- 同步边界：`LocalFiles.cs`、`SessionSync.cs` 和启动／同步调用流程未改；来源读取与目标替换仍要求单链接，启动警告的“仍然继续”不传递给同步。
- 验证：2026-11-08 完整 `powershell -NoProfile -ExecutionPolicy Bypass -File windows/scripts/build.ps1` 通过：LauncherTests 452、SyncTests 175、SessionSyncTests 373、TutorialTests 80、自检 326（修改前 281）。保留原 9 类任务输出用例，新增敏感名字＋合法子代理名＋合法输出、纯内部敏感共享、项目未知位置、合法内部关联及长路径、路径规范化、临时上级／内部重解析点、持续链接数变化、重试后稳定、原路径被替换、扫描错误及同步单链接防线。首轮沙箱临时文件移动权限失败，改为沙箱外运行；修正新增长路径夹具的清理后通过。现有 CS0649／CS0219 警告仍在；符号链接创建不可用，相关配置同步测试走拷贝回退，目录 junction 测试已执行。日志：`build/hardlink-isolation-build.log`。
- 未验证：本次未访问真实账号文件、未打开会话或登录数据、未启动 Claude，真实 `Claude-Second` 新规则和 GUI 均未验证。此前终端有 Claude MSIX AppData 虚拟化、真实文件 `FindFirstFileNameW` 返回 50 的限制，本次不把历史元数据观察或合成测试当作真实账号通过。不同用户所有者 ACL 场景未做实机验收。
- 复核（2026-11-08，另一会话，只读元数据）：重跑 `build.ps1` 结果相同（自检 326）。按路径统计真实 `Claude-Second` 各存储项内链接数大于 1 的文件共 12 个，全部是 `projects\…\subagents\agent-*.jsonl`，均在新规则允许的账号内位置，没有会被收紧误伤的；`file-history` 当前没有多链接文件。真实目录链所有者：`C:\` TrustedInstaller、`C:\Users` SYSTEM、`C:\Users\WYL20` 与 `AppData` Administrators、`Local`／`Temp`／`Temp\claude\<目录>`／`Roaming`／`Claude-Second` 本人，均在允许范围。仍未用新程序对真实账号跑一次完整校验（本终端 `FindFirstFileNameW` 受 MSIX 虚拟化限制）。
- macOS：代码未改；SPEC 写明待实现方案，在允许位置内按 `(st_dev, st_ino)` 计数，等于稳定的 `st_nlink` 才放行，不能遍历完整或发生变化时拒绝。本次未编译、未实测 macOS。
- 发布：用户 2026-11-08 要求提交并发布 Windows 版，版本 1.9.3（含下一节“建分组去前缀”），SPEC 顶部加「[Windows] 1.9.3」一节，发布说明见 [RELEASE-windows-1.9.3](RELEASE-windows-1.9.3.md)。本地 dev 曾与远端分叉（1.9.2 发布时远端重整过提交），已把未发布的去前缀提交接到 `origin/dev` 之后，原本地分支备份为 `backup/dev-before-1.9.3`。改版本号后完整 `build.ps1` 第一次在 SyncTests 的 5 秒异步回调等待超时（“1.7.17: asynchronous callback completed”，与本次改动无关的计时项），原样重跑通过：LauncherTests 452、SyncTests 175、SessionSyncTests 373、TutorialTests 80、自检 326。`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun` 通过。dev 与 main 同为 `c8f543e`（main 快进推送）。已发布为 `windows-v1.9.3`（Latest）：草稿附件经 API 核对通过，GitHub latest/download 两份清单、Setup、DMG 复核 OK；脚本退出 2（未回滚，自建更新服务连接被关闭，与前几版相同）。附件 `ClaudeLauncherSetup-1.9.3.exe` 8328433 字节，SHA-256 `3ef4e17fadb8ebd24f7c45aba65f7e2e05a102658758bf559e4a04f434d4fb8e`；原样带入 macOS 1.8.3 DMG（8959147 字节）与 `latest-macos.json`，未重签。

## 建分组后去掉标题前缀（两端，2026-11-06；Windows 随 1.9.3 发布，macOS 未发布）

- 用户要求：分完组后副本标题里的「【分组名】」前缀多余，要去掉。采用方案：只改预填指令，让目标账号的 Claude 建好分组后用官方改会话标题工具去掉前缀；启动器仍只预填、不代发，不新增写官方数据的入口。
- 改动：`SidebarGroups.InstructionHead`（Windows）、`SessionSync.m` 的 `InstructionHead`（macOS）、`english.strings` 同一条，三处文字相同。新第 5 条：只改清单里已在对应分组、标题正好以「【分组名】」开头的会话，去掉这一段、其余原样，去掉后为空不改，改标题工具不可用就跳过并汇报；第 6 条“除第 5 条外不删改”；第 1 条允许查找加载这两类官方工具；汇报加“去掉了几条前缀”。AGENTS「分组预填例外」、SPEC「原生分组」、Windows 用户指南同步。两端测试各加一条断言。
- 验证：Windows `build.ps1` 通过（LauncherTests 452、SyncTests 175、SessionSyncTests 372、TutorialTests 80、自检 264）。
- 未验证：macOS 未构建、未跑自检；真实账号里那边的 Claude 能否加载并调用改标题工具、改名后重启是否保留，未实测。同一会话再次替换同步时标题会重新带前缀（替换会改标题），需再建一次分组。

## Windows 1.9.2：跟上 macOS 1.8.1～1.8.3（2026-11-06）

- 范围：[HANDOFF-windows-1.9.2](HANDOFF-windows-1.9.2.md) 的 5 项，逐项先用代码核对（交接里的行号与现状一致）。规格见 SPEC 顶部「[Windows] 1.9.2」一节。
  1. 用量提醒只提示：文本与 macOS 相同（“账号 NN 五小时已用 X%（提醒阈值 Y%）。”），去掉卡片“切换到账号”按钮；`RecommendedAccount` 只留给交接默认选择。
  2. 趋势图断线：`UsageTrend.Runs` 按回落或超过额度窗口（5 小时／7 天）分段，图表改用它。
  3. 页面精简：去副标题、设置说明与提示框、项目页提示框和底部说明，日志页只显示条数；项目页四个按钮放到标题行（宽度按译后文字计算），说明改为按钮内的 i 图标；日志、设置、趋势页内容从 y=124 开始。
  4. 同名分组复用：`SidebarGroups.InstructionHead` 第 2 条换成 macOS 原文；`english.strings` 删除旧的“多个就跳过”词条，两端共用新词条。
  5. 预填时同时复制：在预填链接交给目标账号时（`Launch`／托盘转交的 `Activate`）把指令写入剪贴板（`ClipboardWriter` 可注入），完成窗口加提示；复制失败只记诊断日志。
- 交接里漏掉、一并处理的：
  - 教程配图：macOS 1.8.2（`6c769f1`）更新了项目页和趋势页的教程图，Windows 的 `assets/tutorial/guide-projects.*.jpg`、`guide-trend.*.jpg` 还是旧布局。已用 `UiPreview.exe --guide` 从演示数据重新生成（实例页配图未变，未替换）。
  - 趋势页错位：Windows 趋势页内容比窗口矮时被 ScrollViewer 居中，标题和建议条比其他页低约 35 px、右移 10 px，标题也是 24 号。改为靠左上、32 号标题，与其他页对齐。
  - 英文占位符：Windows 的翻译匹配不认 `%.0f` 和 `%%`（且转义后才替换占位符，`%.0f` 的点被转义），所以用量提醒等带百分号的文本没有英文。已修，提醒的英文有测试。
  - 删除了只被已删说明文字使用、两端都不再引用的 45 条英文词条（macOS 1.8.2 删掉的说明也在内）。
  - SPEC 里过时的“界面语言 Windows 待实现”（两处）改为已实现；设置页布局描述同步。
- 新发现的问题（顺带修复，请留意）：本机这次的 `build.ps1` 在原 dev（`bf41fec`，未改动）上也失败于 SessionSyncTests “a link inside the project resolves outside”。原因：当前终端从 Claude 桌面版启动，继承了进程缓解策略 `EnforceRedirectionTrust`（实测 flags=0x1），系统拒绝穿过用户建的目录链接（`CreateFile` 返回 448）；`SessionSync.Real` 打不开就退回上级目录按字面判断，于是把项目内指向项目外的链接算成项目内。已改为：存在却解析不了（错误码不是 2／3）时返回 null，按项目外处理；`Within(null)` 返回 null。从资源管理器启动的启动器通常没有这个策略，行为不变。
- 验证（本机，本终端带上述策略）：`build.ps1` 通过——LauncherTests 452、SyncTests 175、SessionSyncTests 371、TutorialTests 80、自检 264；`-Preview` 离屏渲染四个页面，人工看过中文项目、趋势、日志、设置（常规）页和英文项目页截图。新增测试：提醒文本不含切换、不推荐低用量账号、卡片无切换按钮、提醒英文；`Runs` 分段（5 小时线超过 5 小时的空档断开、回落断开、周线 13 小时空档不断、超过 7 天断开、起点前的点跳过）与图上折线条数；指令含“不要再建同名分组”“排在最前的那个”、不含“有多个就跳过”及英文对应；完成窗口含剪贴板提示、预填启动时复制、复制失败仍启动、普通启动不复制；项目页四个按钮同一行且相邻、i 图标在按钮内、各页不再出现已删说明、数据目录路径保留、趋势页靠上对齐到 y=124。
- 未验证：
  - SessionSyncTests 的“同一目录经两条路径出现算一个”（junction 去重）在本终端被策略阻断，输出 SKIP 未运行；需要在普通终端（不从 Claude 桌面版启动）跑一次 `build.ps1` 确认。尝试用 WMI 脱离父进程运行被权限拒绝，未再尝试。
  - 安装后的真实窗口：点击 i 图标弹出说明、项目页按钮点击、英文界面实际宽度、高 DPI。
  - 真实账号：用量提醒触发、冷启动“打开并建分组”后剪贴板内容和粘贴、同名分组复用由官方 Claude 执行的效果（指令文字与 macOS 相同，macOS 已用真实账号测过冷启动丢 `q`）。
  - macOS 只改了 `SessionSync.m` 的注释和 `english.strings`（删除未用词条），未在 macOS 上构建。
- 发布：用户 2026-11-06 要求推送并发布。已发布为 `windows-v1.9.2`（Latest），目标 `9602b56`（dev 与 main 同一提交，快进推送），发布说明见 [RELEASE-windows-1.9.2](RELEASE-windows-1.9.2.md)。发布时本机工作区有另一会话未提交的“去掉【分组名】前缀”改动，为不混入，在干净的临时 worktree 里把两个提交接到远端 dev（`bfc580e`）之后构建和发布，STATUS 顶部冲突手工合并。`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun` 通过；正式发布退出 2（未回滚，自建更新服务返回 502，与前几版相同），草稿附件经 API 逐字节核对通过，GitHub latest/download 两份清单、Setup、DMG 复核 OK。附件 `ClaudeLauncherSetup-1.9.2.exe` 8324312 字节，SHA-256 `cd0dbedfbb6154cf9a977d192cfc5c5906e5d0dbb1d6557f9117ce72691d170b`；原样带入 macOS 1.8.3 DMG（8959147 字节）与 `latest-macos.json`，未重签。

## macOS 1.8.3：存储校验硬链接误报、01 配置目录（2026-11-06，已发布）

- 发布（用户 2026-11-06 要求）：`macos-v1.8.3`（目标 dev `bf41fec`，未合并 main），固定证书构建，`scripts/publish-macos.sh --dry-run` 通过后正式运行，草稿 API 核对、转 Latest、latest/download 复核全部通过。DMG `ClaudeLauncher-1.8.3.dmg`，8959147 字节，SHA-256 `972b559ce8e817a41d3f8e954d877a4aec80ae57b33874385523891e61b66841`。Windows 文件沿用 `ClaudeLauncherSetup-1.9.1.exe`，未重签。

- 范围见 [RELEASE-macos-1.8.3](RELEASE-macos-1.8.3.md)：`39b19cd`（file-history 检查点硬链接放行）、`ea94488`（启动 01 前清除 `CLAUDE_CONFIG_DIR`）。`build.sh` 版本 1.8.3（build 34）。
- 验证：`build.sh` 自检全部通过；真实账号 02 的硬链接核对通过。未验证：安装后真实启动 02、从 02 的 Code 终端启动 01。

## macOS 存储校验检查点硬链接误报（2026-11-06，已推送 dev，未发布）

- 现象：本机启动账号 02 弹“存储文件有硬链接：…/Claude-Second/ClaudeCodeConfig/file-history/<会话>/<哈希>@v3”。02 的 `file-history` 有 68 个文件各有两个名字，都在本账号 `file-history` 内。与 Windows 1.9.1 同一原因。
- 修复（`39b19cd`）：`FileHistoryLinkCounts` 统计本账号 `ClaudeCodeConfig/file-history` 下各（设备，inode）出现次数，链接数等于次数才放行。比 Windows 严：只放行 `file-history` 内部的硬链接（macOS 没有列出全部名字的 API，只能在已知目录里计数）。自检新增放行／账号外拒绝用例，`--self-test` 通过。真实 02 核对通过；GUI 内真实启动未执行。

## macOS 01 继承 CLAUDE_CONFIG_DIR 修复（2026-11-05，已推送 dev，未发布）

- 现象：账号 01 的几个 Code 会话显示“在磁盘上未找到会话”。原因：09:44 在 02 的 Code 会话里用测试程序冷启动 01，02 终端的 `CLAUDE_CONFIG_DIR` 被继承，01 实例（09:44～18:36）把会话记录写进了 `Claude-Second/ClaudeCodeConfig/projects`。正常重开 01 后，在 `~/.claude` 里找不到这些记录。记录已复制回 `~/.claude/projects`，原件保留。
- 实测：NSWorkspace 会把调用者的环境合并给新进程，`environment` 只能覆盖、不能删除；调用前先 `unsetenv` 才能挡住。修复：启动前从启动器自身环境 `unsetenv("CLAUDE_CONFIG_DIR")`，02～10 仍由 `environment` 显式设置。SPEC 里原来写的“macOS 不继承启动器环境”已更正。Windows 版本来就会移除，不受影响。
- 构建与自检通过。真实启动 01 的 GUI 验证：未执行。另外，以前那个 10-26 的 `Claude-Second` 旧痕迹（见下文）可能也是同一原因，未确认。

## Windows 1.9.1：同步会话硬链接误报（2026-11-06）

- 现场：客户机同步会话写入 0 条，提示“存储项是硬链接，已停止：…\Claude-Second\ClaudeCodeConfig\file-history\<会话 ID>\<哈希>@v3”。同步前的完整存储校验（`LauncherUI.cs` 写入前 `ValidateStorage`）拒绝一切硬链接。本机核实：`~/.claude/file-history` 695 个文件中 178 个有两个名字，分别在两个会话 ID 目录下，没有一个在 `file-history` 外，是 Claude Code 续接／分叉会话时硬链接备份。
- 修复（Windows）：`Storage.LinksWithin` 用 `FindFirstFileNameW` 列出全部名字，都在同一账号目录内才放行；规则见 SPEC「存储校验」硬链接例外。自检新增：账号内硬链接放行（含长路径）、跨账号拒绝、账号内外混合拒绝；原有指向账号外的硬链接拒绝用例保留。`build.ps1` 通过：LauncherTests 369、SyncTests 162、SessionSyncTests 369、TutorialTests 80、自检 264。
- 发布：已发布为 `windows-v1.9.1`（Latest），目标 `44fdde6`（dev 与 main 同一提交，快进推送）。`build.ps1`、`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun` 通过；正式发布退出 2（未回滚，自建更新服务返回 502，与前几版相同），草稿附件经 API 逐字节核对通过，GitHub latest/download 两份清单、Setup、DMG 复核 OK。附件 `ClaudeLauncherSetup-1.9.1.exe` 8399029 字节，SHA-256 `407c695a0f490e9971052d6400efd4248a8f7299b4dc58c02f0274b0ccaebe13`；原样带入 macOS 1.8.2 DMG 与 `latest-macos.json`，未重签。
- macOS：已于 2026-11-06 修复（见上方“macOS 存储校验检查点硬链接误报”）。
- 未验证：客户机真实账号同步。

## Windows 1.9.0：界面改版与用量读取修复（2026-11-06）

- 发布：用户要求把 1.8.9 之后本地的改动发布为新版本（2026-11-06）。内容为下方“Windows 用量捕获修复”和“Windows → macOS 交接”所列 1.8.9 之后的界面改动（`96a152e`、`7e940d2`），按十进制进位定为 1.9.0，发布说明见 [RELEASE-windows-1.9.0](RELEASE-windows-1.9.0.md)。已发布为 `windows-v1.9.0`（Latest），目标 `9488217`（dev 与 main 同一提交，快进推送）。先跑 `build.ps1`（LauncherTests 369、SyncTests 162、SessionSyncTests 369、TutorialTests 80、自检 257）、`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun`，都通过；正式发布退出 2（未回滚，自建更新服务返回 502，与前几版相同）：草稿附件经 API 逐字节核对通过；GitHub latest/download 的两份清单、Setup、DMG 复核均 OK。附件 `ClaudeLauncherSetup-1.9.0.exe` 8398463 字节（高清卡片图使安装包由约 3.4 MB 增至 8.4 MB），SHA-256 `51489a0138e789afd6d67a1f0a47cae577352ac014ae5349e082e4815197ade0`；原样带入 macOS 1.8.2（`ClaudeLauncher-1.8.2.dmg` 8946737 字节，SHA-256 `f32b91c8…0c503`）和 `latest-macos.json`，未重签。
- 未验证：沿用下方各节的未验证项——安装后真实窗口的点击、悬停、拖动和高 DPI；新构建持续读取真实用量；英文界面；客户机。

## Windows 用量捕获修复（2026-11-05，本地提交 dev，未发布）

- 现场证据：运行中的本地 1.8.9.0 在账号 02 两次展开时共读了 6 次，均只有五小时值；此前两项成功，Claude 重启后旧周值因身份变化被丢弃。用户保持弹窗展开后旧版也读到两项，因此没有证据认定当前官方面板格式已全面失效。
- 修复：展开后立即读取，缺项时再延迟 200、500、1000、2000 ms，最多 5 次；每个 PID 独立结束，同 PID 合并；排队必须等待真实读取完成，不再消耗重试次数，清空数据会取消待执行读取。补英文周额度及指标空白／大小写兼容，保留官方页面、面板链接、重复指标和冲突拒绝规则；最小化窗口不读取。
- 可观察性：日志与只读检查增加原因及结构计数，不输出控件文字、百分比、页面或凭据。缺失圆环显示占位及状态；历史趋势只在悬停中标为“非当前额度”，不跨进程恢复当前值。估算零值显示 `≈0%` 与“估算”，不进入新趋势和提醒；既有历史数据不改写。
- 验证：隔离构建 `build/usage-fix/ClaudeLauncher.exe`；LauncherTests 369、SyncTests 162、SessionSyncTests 369、TutorialTests 80、自检 257 通过。覆盖两个账号同时展开、同 PID 合并、等待超过旧重试窗口后仍重试、清空取消、解析边界和历史显示。符号链接创建不可用，原有复制回退测试通过；已有 CS0649／CS0219 警告保留。
- 真实只读验收：用户手动保持官方面板展开，修复构建在 Claude 4.16336.0 账号 02 读到两项，648 ms，`reason=complete`，1 个按钮、1 个核实面板；未点击或激活官方界面、未联网、未读取凭据。合成缺失／单项／估算三种状态离屏预览通过。新构建的持续真实事件监听、真实英文界面及交互尚未验收；当前运行中的旧启动器未替换。
- 构建脚本新增 `-OutputDirectory`，用于避开正在运行的开发版；使用说明及 SPEC 同步。按用户要求提交到本地 dev，保留无关的侧栏调查工作；未合并、推送、签名或发布。

## Windows → macOS 交接（2026-11-05）

- 1.8.9 之后的 Windows 界面改动（下方七节）已提交并推送 dev，未发布、未打标签、未合并 main（用户要求只同步远端，不发新版本）。推送前在副本中跑 `build.ps1`：LauncherTests 366、SyncTests 154、SessionSyncTests 369、TutorialTests 80、自检 248 通过；本机工作区的 `windows/artifacts/bin` 被运行中的开发版占用，未在原位重建。
- macOS 同步清单见 [HANDOFF-macos-windows-1.8.9](HANDOFF-macos-windows-1.8.9.md)：Windows 1.8.7～1.8.9 的同步列表、诊断、分组只读与预填，以及卡片／用量圆环／趋势页／教程入口。诊断、分组、预填在 AGENTS.md 中只授权了 Windows，Mac 实现前须先获用户同意。

## Windows 标题栏主题配色（2026-11-04，已推送 dev，未发布）

- 主窗口通过DWM使用应用纸色标题栏、主题文字颜色并隐藏强调色边框。启动、应用主题切换及系统主题通知都同步；保留原生窗口操作。Windows 11支持，旧系统使用原生回退。
- 验证通过，LauncherTests 366、SyncTests 154、SessionSyncTests 369、TutorialTests 80、自检248；隐藏测试窗口的DWM调用接受浅色／深色标题栏、文字与边框设置。真实窗口截图未核对，Computer Use打开测试版时授权超时，随后按用户要求仅按所附截图评估。原生拖动、最小化与关闭交互待人工验收。

## Windows 重新生成高清卡片背景（2026-11-04，已推送 dev，未发布）

- 圆环进一步左移24个逻辑像素、下移5个逻辑像素，圆心位于卡片垂直中心；移除圆内白底，新增位置和透明填充断言。

- 后续按用户要求恢复左侧白色渐变信息底，覆盖名称与限额区域，左端100%不透明并向右降为0%；保留新高清PNG及右侧完整图案。新增渐变范围断言。

- 使用imagegen重新生成山水、樱花、夕阳湖景、秋景四张插画。工具原始输出约3∶1；按场景选取横幅裁切，最终为1960×310，精确匹配196∶31卡片比例，无放大。新素材为resources/ui/card-1-hd.png至card-4-hd.png。
- 构建脚本及两个csproj直接内嵌无损PNG，去掉运行时二次裁切；保留名字旁的圆环及整卡点击。旧macOS WebP素材保留。
- 原始生成图保留在本机Codex生成目录；项目消费的四张最终横幅均已入工作区。LauncherTests 359、SyncTests 154、SessionSyncTests 369、TutorialTests 80、自检248通过；四张素材的中文150%及英文暗色预览已查看，内嵌教程截图已更新。符号链接创建受环境限制跳过，拷贝回退通过；真实输入和系统高DPI交互待人工验收。

## Windows 高清横幅裁切与紧凑限额（2026-11-04，已推送 dev，未发布）

- 修正卡片资源先缩到640像素再放大的问题。构建保留1600像素原图，构建脚本更新时使图片缓存失效。运行时按784×124比例裁切横幅，保留湖面，采用高质量缩放。
- 左侧图像遮罩不透明度由约7%提高至82%以上，整卡有图案和色彩；圆环内增加浅底，两个圆环再向左移60／72像素，靠近名称。
- 新增原图像素、裁切比例和圆环位置检查，增加150%离屏预览。LauncherTests 356、SyncTests 154、SessionSyncTests 369、TutorialTests 80、自检248通过。中文150%及英文暗色预览已查看。符号链接创建受环境限制跳过，拷贝回退通过；真实输入及系统高DPI交互待人工验收。

## Windows 卡片插画与中部用量布局（2026-11-04，已推送 dev，未发布）

- 按用户纠正恢复原插画色彩和分账号彩色编号，右侧画面清晰保留。背景仍铺满整卡，只在名字和中部圆环区域局部渐淡，不再按有无数据改变整卡明暗。
- 两个限额圆环移到名字右侧偏中间。长名称截断并可悬停查看全文，更多菜单增加独立浅底保持可见。整卡点击和菜单独立命中保留。
- 验证通过，LauncherTests 354、SyncTests 154、SessionSyncTests 369、TutorialTests 80、自检 248。中文浅色及英文暗色正常／悬停预览已查看，圆环位于名称右侧，右侧插画清晰；整卡命中与菜单独立命中通过。符号链接创建受环境限制跳过，拷贝回退通过；真实输入和高 DPI 待人工验收。

## Windows 无用量卡片背景（2026-11-04，已推送 dev，未发布）

- 两项限额均无数据时，背景图覆盖整卡并以 60% 不透明度显示；任意一项有数据时恢复 16%，两种状态随本地观察结果自动切换。保留整卡点击及独立菜单。
- 验证通过，LauncherTests 354、SyncTests 154、SessionSyncTests 369、TutorialTests 80、自检 248。新增无数据、单项数据、重新读到数据时的背景切换断言；中文浅色与英文暗色预览已查看。符号链接创建受环境限制跳过，拷贝回退通过；真实鼠标键盘与高 DPI 待人工验收。

## Windows 整卡交互与水墨底色（2026-11-04，已推送 dev，未发布）

- 启动／打开点击区域覆盖整张卡片，含插画、用量区和空白区域。更多菜单及切换建议为独立同级按钮，不触发卡片操作。
- 复用启动器原生圆角按钮模板，替换系统亮蓝悬停色，统一暖纸色底、淡水墨全卡背景、茶色编号与整卡悬停／按下／键盘焦点反馈。
- 合成点击命中与样式测试通过，LauncherTests 351、SyncTests 154、SessionSyncTests 369、TutorialTests 80、自检 248。覆盖名称区、用量区、空白区命中同一主按钮，更多按钮命中独立目标，圆角整卡悬停颜色切换及插画透明度。真实输入和高 DPI 待人工验收。

## Windows 用量趋势独立页面与教程入口（2026-11-04，已推送 dev，未发布）

- 原账号管理改为用量趋势，仅展示原有趋势图、观察值和轮换建议。移除账号表、搜索、排序、别名编辑与配置同步入口；既有别名继续展示。持久化页面键沿用 accounts，旧默认页与恢复上次页面自然进入趋势页。
- 教程移入系统设置的关于页；七步引导同步更新，结束后恢复原页面与设置分类。
- 验证通过，LauncherTests 344、SyncTests 154、SessionSyncTests 369、TutorialTests 80、自检 248。中文浅色与英文暗色离屏预览已查看，教程高亮无重叠、入口属于关于页、返回时恢复原设置分类；内嵌中英文教程截图已重新生成。符号链接创建受环境限制跳过，拷贝回退通过；两项既有编译警告保留。真实鼠标键盘及高 DPI 验收待执行。

## Windows 卡片交互与用量圆环（2026-11-04，已推送 dev，未发布）

- 卡片左侧支持点击及键盘启动／打开；移除独立操作按钮。三个点仅保留启动／打开、关闭、删除，保留删除保护及二次确认。
- 正常关闭先扫描唯一官方主进程并核对启动时间，再发送关窗请求。Claude 留在托盘时提示用户从托盘退出。
- 卡片横向加宽，两个用量圆环靠拢，加入时钟和日历图标，从底部顺时针绘制，按 60%／80% 阈值着色。倒计时每秒本地更新，仅显示天与小时或小时与分钟；缺失项隐藏，未知重置格式及观察时间保留在悬停说明。 圆环标题与倒计时固定使用英文，不随界面语言切换。标题为 `5-hour`、`weekly`，时间为 `2h 30m`、`3d 5h` 等简写。
- `build.ps1 -Preview` 通过，LauncherTests 364、SyncTests 154、SessionSyncTests 369、TutorialTests 83、自检 248。中文浅色及英文暗色合成预览已查看，覆盖绿／黄／红圆环与缺失用量。符号链接创建受环境限制跳过，拷贝回退通过；保留两项既有编译警告。真实账号启动／激活／关闭、鼠标键盘与高 DPI 待人工验收。
## macOS 1.8.2：去掉切换推荐、修趋势图、精简文字与布局（2026-11-05，已发布）

- 发布（用户 2026-11-05 要求）：`macos-v1.8.2`（目标 dev `6c769f1`，未合并 main），固定证书构建，`scripts/publish-macos.sh --dry-run` 通过后正式运行，草稿 API 核对、转 Latest、latest/download 复核全部通过。DMG `ClaudeLauncher-1.8.2.dmg`，8946737 字节，SHA-256 `f32b91c81c649a7422dd718055f0d951ac53069c6c02d660a4239ea9cc70c503`。Windows 文件沿用 1.8.9。
- 范围见 [RELEASE-macos-1.8.2](RELEASE-macos-1.8.2.md)；`build.sh` 版本 1.8.2（build 33）。规格同步 SPEC 用量提醒条目（只提示，不推荐／切换）。
- 实现：`alertUsage:` 只写提醒文本，删除 `suggestButton` 与 `switchToSuggested:`（`SuggestedAccount` 仍供项目交接使用）。`UsageTrendView` 在相邻观察间隔超过该限额窗口（5 小时／7 天）时断开线段。`pageTitled:` 去掉副标题参数；设置行静态说明与 `settingsNote` 删除；`infoButton` 改为 `addInfo:to:`，把 i 放在按钮内右侧，`ActionButton` 有子视图时内容左移 10pt。项目页按钮按文字宽度右对齐成一行，刷新改为图标按钮；日志、设置、趋势页内容上移；趋势页滚动视图关闭自动内边距，使标题与其他页齐平。
- 验证：`build.sh` 自检全部通过；离屏截图（中英文项目页、日志、设置、趋势）已查看；中英文教程配图（项目、趋势）重新生成。
- 未验证：安装后的真实 GUI 点击／悬停（按钮内 i 的命中与弹出位置）、真实数据下的趋势图外观。

## macOS 1.8.1：界面同步 Windows 1.8.9 之后的改动（2026-11-05，已发布）

- 发布（用户 2026-11-05 要求）：`macos-v1.8.1`（目标 dev `20f5233`，未合并 main），固定证书构建，`scripts/publish-macos.sh --dry-run` 通过后正式运行。草稿创建和四个附件上传成功，但脚本经 API 下载草稿核对时网络中断（unexpected EOF）退出，草稿保留未发布。随后按脚本同一规则手动完成：重新下载草稿，DMG 哈希与本地一致，Windows 清单与 Setup 与当前 Latest 一致，`latest-macos.json` 用 Mac 公钥验签通过；转正式并设为 Latest（上一版 Latest 为 `windows-v1.8.9`），latest/download 的两份清单逐字节一致、DMG 与 Setup 哈希一致。DMG `ClaudeLauncher-1.8.1.dmg`，9713451 字节，SHA-256 `10f76a4e94fbb5bd2122322454f32cc4ce1dab921000ee799d369504e153c28a`。Windows 文件沿用 1.8.9。本版同时包含下节的同步改进和此前 dev 上的格式兼容检查（不再按 Claude 版本号白名单）。
- 未验证（发布后）：安装到 /Applications 后的 GUI；新版 Claude 上真实同步一条会话后的显示与续聊。
- 范围：交接第 6～11 项（用量趋势页、教程入口、整卡启动与“···”精简、关闭、用量圆环与倒计时、高清卡片背景）；第 12 项（Windows 标题栏）不做。第 1～5 项见下节，已在前一会话完成并获用户同意（AGENTS.md 已写 macOS 同一例外）。规格见 SPEC 顶部「[macOS] 1.8.1 界面同步」。
- 实现：`main.m` 新增 `CardButton`（透明原生按钮覆盖整卡，悬停／按下／焦点环，按点位给圆环或卡片提示）、`CardArt`、`CloseAccountBlocker`、`closeAccount:`（重扫进程、核对 PID 与内核启动时间后 `NSRunningApplication -terminate`）、`tickCountdowns`（窗口可见且在实例页时每秒只改本地文字）。`UsageInterface.m` 新增 `UsageResetCountdown`（按 Windows `ResetCountdown` 同一格式）和 `UsageQuotaColor`。删除账号表、搜索／筛选／排序、别名编辑、复制选中路径、账号详情、Finder 显示／复制路径、重新登录保护菜单入口、“同步配置…”入口（`ConfigSync.m` 及其自检保留）和侧栏教程入口。关于页版本并入检查更新行，新增“使用教程”行。`build.sh` 改为打包 `card-*-hd.png`，不再打包 `card-N.webp`。
- Mac 差异：Windows 的“关闭”用 `CloseMainWindow` 只关窗；macOS 关窗不退出应用，改发正常退出请求（等同 ⌘Q，Claude 可询问或拒绝）。核对过的 Mac 重置说明格式：`14:00 重置`、`周三19:00 重置`、`周四 01:10 重置`（启动器自己保存的观察记录只读核对）、`Resets Thu 01:10`；“发送第一条消息后开始计时”和五小时占位说明隐藏倒计时。
- 自检：`scripts/build.sh` 编译无警告，`--self-test` 全部 PASS（新增倒计时：时钟／中文星期／英文星期／12 小时制／相对时长／到期 0m／9 种未知格式隐藏／未来观察和坏数据隐藏；圆环颜色阈值 59.9／60／80／80.1）。`--ui-self-test` PASS：整卡按钮覆盖卡片且指向启动／打开，“···”在卡片按钮之上，圆环区域点击仍归卡片；缺失周额度隐藏整项；登录保护、Claude 未运行的状态移入提示；关闭守卫拒绝 PID／启动时间变化、多进程、未知、忙碌和登录保护；趋势页无搜索／下拉／同步配置；教程 7 步（无账号 6 步），最后一步高亮关于页“查看教程”，结束恢复原页面和设置分类。
- 离屏预览：14 张（实例页浅／深、趋势页浅／深、设置 6 类等）已查看：插画铺满整卡，名字和圆环区域可读；关于页 6 行不溢出。中英文教程配图（实例、项目、趋势）用 `--tutorial-demo -3` 演示数据重新生成。
- 未验证：真实 GUI（鼠标悬停／按下反馈、Tab 焦点环、空格／回车触发整卡、圆环提示的悬停位置、“···”菜单弹出位置）、“关闭”对真实 Claude 的效果（是否弹确认、托盘／菜单栏残留）、高分屏以外显示器、DMG 体积（新增约 4.8 MB PNG）。未生成 DMG、未安装、未发布。

## macOS 1.8.1：同步 Windows 1.8.7～1.8.9 的会话同步改进（2026-11-04，随 1.8.1 发布）

- 范围：列表以官方记录为准（1.8.7）、问题诊断（1.8.8）、按侧栏分组与预填建分组（1.8.9）。发布说明草稿 [RELEASE-macos-1.8.1](RELEASE-macos-1.8.1.md)；`build.sh` 版本 1.8.1（build 32）。
- 实现：`ProjectImport.m` 新增 `EnumerateSessionRecords`（逐级安全打开记录目录，只取 `cliSessionId`、`cwd`、`isArchived`、`sessionId`；不安全的层或读取出错的组织目录只跳过它并给出原因）、`SyncedSidebarId`（按 `cliSessionId` 读回目标记录的侧栏 ID）、`SyncTargetRecordFormat`；`RegistrationChildren` 加可选原因。`SessionSync.m` 新增 `SessionSyncRows`／`SessionSyncScan`、`SidebarGroupsRead`、`SidebarGroupInstruction`、`SidebarNewSessionLink`、`SidebarLinkValid`、`SessionGroupTitle`，`CleanSession` 加分组参数；旧的 `SessionSyncList` 只留给诊断统计旧列法。新文件 `SupportReport.m`。`main.m`：同步窗口分组层与整组勾选、预览说明、写入后读回侧栏 ID、完成窗口“打开并建分组”、诊断入口与报告窗口、报告保存（最近 10 份）。预填链接经打开账号的 `prepare` 回调设置，在启动或激活的那一刻取走，取消打开不会残留到下次点击。
- macOS 核实（只读查 4.16336 程序包 `app.asar`）：`code/new` 读 `q`（或 `prompt`）截到 14336、`folder`；参数里的 `claude://` 链接只在启动就绪时处理（`for (e of process.argv) cu(e) && …`）；`second-instance` 处理器只显示窗口，不读参数里的链接；`open-url` 由系统选实例。结论：只在目标账号冷启动时把链接作为参数交给它；已运行时退回“复制到剪贴板 + 激活该账号”，不走 `open-url`（可能落到别的账号）。
- 本机只读实测：两个真实账号跑新列表（只输出计数）：账号 01 共 37 条记录、列出 35 条，比旧列法少的是没有记录的旧段（P1 17→16、P2 14→13、P7 4→2）；账号 02 列出 23 条，另有 3 条没有 `cliSessionId` 的记录（还没开始对话），改为单独计数，不再报“格式不对”。诊断报告 1702 字，不含主目录和标题，结论 1 个问题（清单里一个目录不存在）、1 个注意（账号 01 有多套账号／组织目录）。
- 分组格式实测：用户同意后，在账号 02 用官方侧栏工具建临时分组「启动器测试」并放入本会话，只读核对 `claude_desktop_config.json`：`dframe-group-scopes[账号/组织]` 有 `groups`（id、name、mode=code）、`assignments`（`code:local_…`）、`order`，`dframe-code-sections` 多一个 `kind:"manual"` 区块，与 Windows 相同；新代码读出该会话的分组和顺序。随后删除分组，两处恢复原状。
- 自检：`scripts/build.sh` 通过，编译无警告，`--self-test` 全部 PASS。新增：记录列表（归档不列、无正文不列、worktree 归项目、嵌套归最深、大小写 ID、未开始的记录单独计数、坏的一层只跳过它）、读分组与侧栏顺序（非 code 分组跳过、其他分区和无文件为空）、副本标题前缀不重复、指令排序／去重／丢弃无效 ID／分组名 JSON 转义、链接编码往返／超长、斜杠、空文字不给链接／无项目省略 folder、只放行启动器链接、侧栏 ID 读回（含官方异名记录）、同步窗口分组层与整组勾选、诊断各项原因与打码（不含标题、主目录、组织目录名）、GitHub 链接长度、报告只留最近 10 份。“关于”页截图核对布局（原末尾说明并入“本地使用帮助”行）。
- 第二轮测试（同日）：
  - 补边界用例：项目按整段路径判断（`/a/b` 不含 `/a/bc`）、符号链接的项目和已删除的 worktree 仍归到项目、列表顺序不影响取最深项目；怪记录（`isArchived` 为字符串 "true" 不算归档、数组、数字或非 UUID 的 ID、相对 cwd、他人可写、符号链接）只计数不崩溃；没有 `projects` 文件夹或没有账号目录时什么都不列并给出原因；分组配置的各种坏结构读成没有分组、同名分组合并、硬链接的配置文件不读；指令和链接里的 `& # + %`、引号、反斜杠、换行往返无误，`+` 一律转义（官方用 `URLSearchParams`，否则会变成空格），控制字符、别的写法和超长链接不放行，孤立代理字符不生成链接。
  - 修一处：`SidebarGroupInstruction` 收到非字符串的分组名会崩溃（调用方只传字符串，属防御），改为跳过。
  - 端到端（合成数据）：带分组的 worktree 会话 → 列表 → 清理（标题「【乙】源标题（同步 …）」）→ 写入目标 → 读回 `local_<ID>` → 目标账号重新列表时副本归到同一项目 → 反向再同步前缀不叠加 → 改成官方异名记录后替换 → 读回官方 ID → 指令和链接里正好是这两个侧栏 ID。写夹具时发现：官方记录前四个键顺序不对时，格式检查会拒绝替换（符合预期）。
  - `--self-test` 连跑 5 次全部通过（每次 20 组），不留测试目录；`--ui-self-test` 通过，新增同步窗口分组层的离屏截图（14 张），核对显示：分组按侧栏顺序、未分组最后、整组勾选后项目为半选、没有分组的项目不多一层。
  - 更正：上一轮记的“`--ui-self-test` 停在已有断言、基线同样失败”是测试方法错误：在 `/private/tmp` 下运行时，项目测试把夹具当成临时目录而拒绝。按 `build.sh` 的方式在仓库目录运行，两项都通过。
  - 同名分组（用户追加要求，仅 macOS）：分组指令第 2 条改为“已有同名分组就直接放进去，不再建同名分组；有多个时放进‘列出分组’结果里排在最前的那个并说明；没有才新建”。此前（与 Windows 相同）多个同名分组会跳过整组。只改指令文字，英文另起一条，Windows 指令和词条不变；SPEC、使用说明、发布说明已注明差异。自检新增：中文指令含新规则、不含“有多个就跳过”，英文词条对应。真实账号上 Claude 是否按此执行**未验证**（随预填实测一起测，可先在目标账号手动建两个同名分组）。
  - 真实账号只读复跑两次结果完全一致（冷 1.4 秒、热 0.2 秒）；报告与 75 条真实会话标题逐一比对无一出现，也不含账号／组织目录名。
- 预填实测（2026-11-05，账号 01 已退出）：没有做真实同步，用与启动器相同的 `SidebarGroupInstruction`／`SidebarNewSessionLink` 生成链接（两个假 ID，分组「启动器测试」），按启动器打开 01 的方式（`NSWorkspace` 新实例，参数只有链接）冷启动。第一次：项目目录生效（日志 `checkTrust: cwd=…/ClaudeLauncher`），输入框为空（用户确认）；日志依次为 `mainView not ready in time; delivering cold deep link`、`initial mainView load loadURL superseded`、`navigateTo loadURL rejected`。查 4.16336 的 `navigateTo`：冷启动先 `loadURL` 一个 `q` 置空的地址，加载成功后才 `dispatchNavigate` 完整链接，加载被打断时补发不执行。用 SIGTERM 正常退出后再冷启动：日志无警告，输入框填好且未发送（用户确认）。两次都没有新建会话记录、没有发消息。处理：冷启动带链接时同时把指令复制到剪贴板，完成提示加一句“账号启动较慢时输入框可能是空的，粘贴即可”（新词条已加英文）。我这边没有截屏和辅助功能权限，窗口内容靠用户确认。
- 未验证：目标账号运行中时改为复制的提示（要先做一次真实同步才走得到）；Claude 是否照指令复用同名分组；官方侧栏工具建的分组在 macOS 重启后是否保留（请用户复核）；同步窗口分组层、完成窗口、诊断窗口和提交到 GitHub 的实际点击；英文界面。未生成 DMG、未安装、未提交。

## Windows 1.8.9：按侧栏分组同步（2026-11-04）

- 发布：用户在两个真实账号上实测完整流程（同步 → 打开并建分组 → 预填 → 发送后建组）后回复“可以了没毛病”，要求发布新版本（2026-11-04），发布说明见 [RELEASE-windows-1.8.9](RELEASE-windows-1.8.9.md)。已发布为 `windows-v1.8.9`（Latest），目标 `4c49116`（dev 与 main 同一提交，快进推送）。先跑 `build.ps1`、`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun`，都通过；正式发布退出 2（未回滚，自建更新服务连不上，与前几版相同）：草稿附件经 API 逐字节核对通过；GitHub latest/download 的两份清单、Setup、DMG 复核均 OK。附件 `ClaudeLauncherSetup-1.8.9.exe` 3405019 字节，SHA-256 `f3da422066038cbff21974ce03ca22b71b71e16b30ab980e688862819a232898`；原样带入 macOS 1.8.0（`ClaudeLauncher-1.8.0.dmg` 3939218 字节，SHA-256 `3a1700ab…ddac4`）和 `latest-macos.json`，未重签。

- 背景：客户的诊断显示账号 01 只有两个项目有未归档会话，客户侧栏里“很多项目”其实是很多自建分组。用户要求同步按“项目 + 分组”进行。
- 调查：用户同意后，在账号 02 用侧栏工具建临时分组并放入本会话，确认分组存在账号目录的 `claude_desktop_config.json`（`preferences.epitaxyPrefs` 的 `dframe-group-scopes`、`dframe-code-sections`，按“账号目录名/组织目录名”分区）；查完已删除该分组，会话回到未分组，两处都恢复为空。账号 01 里用户建的「测试1／2／3」结构相同。
- 第一版只写 `claude_desktop_config.json`：用户实测（开发版，17:01:27 写入成功、留了备份）后打开账号 02，17:01:38 Claude 用自己的本地存储把文件覆盖回空分组，侧栏不显示。查明真正的来源是 Claude 界面的 localStorage（`Local Storage\leveldb`，键 `LSS-persisted.dframe-group-scopes`／`…dframe-code-sections`），配置文件只是副本。用户选择改写本地存储，要求纯本地、最小修改、官方优先、尽量隔离（2026-11-04）。第一版在账号 02 留下的 `claude_desktop_config.json.launcher-backup` 与当前配置相同，已删除。
- 第二版改写本地存储：新增 LevelDB 读写模块，只追加这两个键。用户实测：17:22:35 写入成功（序号 565／566，读回正确）；账号 02 于 17:20:39 已退出，17:30:02 全新启动，17:30:05 官方一次写入 14 个键，把分组和区块写回空，17:30:52 配置文件也写回空。两次结果相同，说明官方启动时不从本机这两处读分组，而以自己的来源为准（很可能随账号同步；官方日志无记录，未证实）。本地写入无效，按“只做本地、官方优先”原则放弃写入，用户同意（2026-11-04）。我们追加的记录已被官方新值覆盖，会在官方整理数据库时清掉，不留其他痕迹。
- 最终实现（只读）：`src/SidebarGroups.cs` 只从来源账号的 `claude_desktop_config.json` 读分组（官方同步出的副本，与界面本地存储一致）；删除 `LocalStorageDb.cs` 和全部写入代码。`SessionSync` 列表行带 `Group`／`GroupRank`；同步窗口项目下按分组分层并可整组勾选；`SessionSync.GroupTitle` 给副本标题加「【分组名】」前缀（不重复加），预览说明前缀并提示分组需用户在目标账号自己建立。AGENTS.md「侧栏分组例外」改为只读，SPEC、用户指南同步；`build.ps1` 离线断言加上 `SidebarGroups.cs`。调查用的查记录位置脚本已删除。
- 自检：`build.ps1 -Preview` 通过；SessionSyncTests 334 → 348（读分组与顺序、跳过非 code 分组、其他分区和无文件为空、列表带分组、窗口分层与整组勾选、无分组时不分层、预览文字、标题前缀不重复、副本标题和记录带一次前缀、无分组不加；英文词条），LauncherTests 354、SyncTests 154、TutorialTests 83、`--self-test` 248。离屏预览同步窗口分层显示正常。
- 本机只读实测：读账号 01 的配置副本，「测试1／2／3」三条会话带上分组，顺序与侧栏一致；读两个账号界面本地存储（调查时用独立探测程序）与配置副本一致。
- 讨论与验证（2026-11-04）：用户觉得标题前缀不是最终效果，要原生分组。另一 AI 的审查指出 localStorage 里还有 `dframe-store`（账号 01 有，含按分区的分组和侧栏区块；账号 02 没有），上次只写两个 `LSS-persisted.*` 键，不能完全排除本地来源；但同类工具记录外部加的分组会在官方协调同步时消失，补写成功可能性低，未再试。改走官方工具：用户同意后在账号 02 用官方侧栏工具建「测试2」「测试1」并各移入一条同步副本，官方当即写入配置；用户完全退出重启后分组仍在。只读查商店版 4.16336 程序包：官方支持 `claude://code/new?q=…&folder=…`（q 截断到 14336 字，不能以 `/` 开头），把链接作为参数随 `--user-data-dir` 交给账号 02，用户确认只在新会话输入框预填、没有发送，也没有新建会话。
- 第三版（预填，不代发）：用户要求“帮用户填好，弹出输入框，让他自己确认发送”。`SidebarGroups.Instruction`／`NewSessionLink`／`ValidLink` 生成指令和链接；`SessionSync.SidebarId` 写入后读回侧栏 ID；`Core.Launch`／`PrepareLaunch` 加可选链接参数（只放行启动器生成的格式）；`LauncherUI.FinishSessionSync`：完成窗口有分组时多“打开并建分组”，链接经 `Select → CheckAndOpen → Launch／Activate` 交给目标账号（运行中也转交，不只是切窗口）；太长时复制到剪贴板。标题前缀保留作为退路，预览文字改为提示可一键建分组。AGENTS.md 加「分组预填例外」，SPEC、用户指南同步。
- 自检（第三版）：`build.ps1` 通过；SessionSyncTests 348 → 369（指令顺序、去重、丢弃无效 ID、分组名 JSON 转义、链接往返、超长／斜杠／空文字不给链接、无项目时省略 folder、只放行启动器链接、链接作为一个带引号参数交给目标账号、01 只带链接、无效链接拒绝启动、完成提示文字、侧栏 ID 读回含官方异名记录、完成窗口按钮有／无分组；英文词条），SyncTests 154、TutorialTests 83（反射调用补上新参数）、LauncherTests 354、`--self-test` 248。
- 实测：用户在本机两个真实账号上用开发版走完完整流程（退出账号 02 → 从 01 同步带分组的会话 → 完成窗口“打开并建分组” → 目标账号冷启动预填 → 用户发送后 Claude 建组），回复“可以了没毛病”（2026-11-04）。
- 未验证：客户机；分组很多、会话很多时指令的稳定性和额度。macOS 未实现。
### 原生分组直接调用调查（2026-11-04）

- 用户要求尝试跳过模型消息直接建组。只读追踪 Claude 4.16336.0.0 的会话 SDK、Electron IPC、分组处理器和设置同步代码，尚未找到适合启动器的稳定外部调用入口。
- 新增开发探针 `scripts/check-sidebar-direct-research.cjs`，对官方代码做哈希校验后在隔离 context 内运行选定函数，11 项合成断言通过。实际捕获合成的分组变更统计事件，官方服务端序列化函数也包含分组名称和 ID，因此不能承诺严格零请求。
- 2026-11-05 用户澄清本机自动化边界，启动器模拟用户操作，联网保存和统计由官方客户端自行完成。窗口置前曾被自动审批拒绝；用户明确允许后，已在账号 02 通过官方菜单创建验证分组、移入一条同步会话、正常退出并重启，确认分组和归属均保留。全过程没有发送模型消息。测试会话已恢复原组；用户明确同意后，空验证分组已通过官方确认框删除，界面复核原组及会话仍在。
- 本次验证使用真实官方窗口，证明本机该版本的界面操作路线可用；没有抓取请求，不能声称零网络请求。启动器功能尚未改动，批量自动化和客户机行为未验证，完整证据与方案判断见 [直接调用调查](SIDEBAR-DIRECT-TOOL-RESEARCH.md)。
- 接入前补查：官方 `code/continue?session=<ID>` 的解析函数按完整 ID 选择未归档会话。新增同名标题、缺失 ID、归档及加载顺序检查，开发探针当时合计 15 项通过（合成依赖）。真实链接与后续菜单绑定未验证。
- 最终约束（2026-11-05）：用户明确要求“必须后台完成，不操作窗口”，因此不接入界面自动化。复查 SDK 后确认分组工具为进程内 SDK MCP 对象，经会话控制流传递 `mcp_message`；尚未找到启动器可连接的可靠外部入口。补充内部分派不需前台、renderer 销毁和连接缺失三项断言，共 18 项通过（合成依赖）。本轮未操作官方窗口、未启动 CLI、未读凭据或发送账号服务请求；产品代码未改，后台自动分组未实现。

## Windows 1.8.8：问题诊断（2026-11-04）

- 发布：用户看过本节未验证项后要求提交并发布 1.8.8（2026-11-04），发布说明见 [RELEASE-windows-1.8.8](RELEASE-windows-1.8.8.md)。已发布为 `windows-v1.8.8`（Latest），目标 `06f70e7`（dev 与 main 同一提交，快进推送）。先跑 `build.ps1`、`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun`，都通过；正式发布退出 2（未回滚）：草稿附件经 API 逐字节核对通过；GitHub latest/download 的两份清单、Setup、DMG 复核均 OK。
- 附件：`ClaudeLauncherSetup-1.8.8.exe` 3399961 字节，SHA-256 `649c3ec8e5e59b004b1f040b903caa4d44212fb0ca8d9083c4f02ad34b73d0b9`。原样带入 macOS 1.8.0：`ClaudeLauncher-1.8.0.dmg`（3939218 字节，SHA-256 `3a1700ab…ddac4`）和 `latest-macos.json`，未重签。
- 退出 2 的原因与 1.8.4～1.8.7 相同：自建更新服务未运行，连不上；`updates/public` 已切换到 1.8.8，服务恢复后需复核。
- 未验证：1.8.7 软件内更新到 1.8.8；GUI 里的诊断、复制、提交到 GitHub；客户机上的诊断结果。

- 背景：客户机用 1.8.7 把 01 同步到 02（之前同步乱了，02 里全部归档后重来），同步窗口只显示部分项目，1.8.6 时都有。本机（01、02 两个账号）多次同步都正常，复现不了。用户要求：在软件里加诊断，针对已知问题，结果保存在本地，用户授权后提交到 GitHub，诊断随更新扩充（AGENTS.md「问题诊断例外」、SPEC「问题诊断」）。
- 实现：新文件 `src/SupportReport.cs` 生成报告；`SessionSync.ListWith` 带 `SyncScan`，与同步窗口共用一段列表代码并记录跳过原因（`List` 保持原签名，旧的诊断脚本仍可反射调用）。入口在设置 → 关于、同步窗口左下角、“没有可同步的会话”提示。提交只打开浏览器的新建问题页（预填，超过 7500 字符只填结论并复制完整报告），启动器不联网、无令牌；`build.ps1` 的离线断言加上 `SupportReport.cs`。
- 列表行为的一处改动：`ActiveSessions` 里某个组织目录读取出错（`IOException`／无权限）时只跳过该目录；以前异常会冒到 `List` 外层，整个账号一条都不列。判为不安全（链接、非 GUID 文件夹、GUID 名文件）时整层跳过的规则不变，诊断会写出是哪个条目。
- 推测客户机最可能的原因：来源账号 01 里这些项目的会话已归档（Claude 自动归档），或 01 的记录目录某一层有启动器不认识的条目、整层被跳过。没有客户数据，未证实；诊断报告会直接给出。
- 自检：`build.ps1 -Preview` 通过；SessionSyncTests 308 → 334（合成“只显示部分项目”的账号：归档、正文在别的目录、不安全层、项目搬家、不可用和重复项目、坏记录、日志错误合并、打码、链接长度、保留 10 份、新界面文字的英文），LauncherTests 354、SyncTests 154、TutorialTests 83、`--self-test` 248；`test-install.ps1` 3 个场景通过。离屏预览：设置页、同步窗口（新按钮）、诊断窗口布局正常。
- 本机只读实测（反射调用 `SupportReport.Build`，账号 01、02）：结论“没有发现已知问题”，5 个项目都显示，与同步窗口一致；报告不含标题、中间目录和用户名，预填链接 1276 字符。
- 未验证：GUI 里实际点击诊断、复制、打开报告文件夹和提交到 GitHub（浏览器打开、预填、登录后提交）；客户机上的诊断结果；英文界面实际显示。macOS 未实现，SPEC 标 [macOS 待同步]。
- 另：`windows/scripts/diagnose-session-sync.ps1` 是同一检查的独立脚本版，给还在 1.8.7 的客户在升级前使用。

## Windows 1.8.7：同步会话列表以来源记录为准（2026-11-04）

- 发布：用户在看过本节未验证项后要求发布新版本（2026-11-04），版本号改为 1.8.7，发布说明见 [RELEASE-windows-1.8.7](RELEASE-windows-1.8.7.md)。已发布为 `windows-v1.8.7`（Latest），目标 `3e7c9c6`（dev 与 main 同一提交，快进推送；其中含 macOS 提交 `38c60e9`，macOS 未发布新版本）。发布前远端 dev 多出 `38c60e9`，本地两个提交变基到其上，STATUS 冲突两段都保留；变基后重跑 `build.ps1`、`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun`，都通过。正式发布退出 2（未回滚）：草稿附件经 API 逐字节核对通过；GitHub latest/download 的两份清单、Setup、DMG 复核均 OK。
- 附件：`ClaudeLauncherSetup-1.8.7.exe` 3389265 字节，SHA-256 `41ad16fb98576636ca6201d6a5526f9ee68987d4bf969c377f905593e8b0819f`。原样带入 macOS 1.8.0：`ClaudeLauncher-1.8.0.dmg`（SHA-256 `3a1700ab…ddac4`）和 `latest-macos.json`（SHA-256 `1f303a7e…7314`），未重签。
- 退出 2 的原因与 1.8.4～1.8.6 相同：自建更新服务未运行，连不上；`updates/public` 已切换到 1.8.7，服务恢复后需复核。
- 未验证：1.8.6 软件内更新到 1.8.7；同步窗口的分组显示；同步过去的会话在 Windows 客户端侧栏里是否按项目显示、能否续聊。

- 用户反馈：同步没有按项目分、归档的会话也同步了。原因：`SessionSync.List` 直接扫 `projects/<目录名>/*.jsonl`，不看官方记录。本机账号 01 核对：没有记录的 JSONL 都是同一会话改模型／回退前的旧段（出现在当前记录的 `priorCliSessionIds`），会被当成独立会话列出；`isArchived` 不检查；项目内 worktree 的会话目录名不同，完全漏掉。
- 修复：新增 `SessionSync.ActiveSessions`，读来源账号各账号／组织目录下 `local_*.json` 的 `cliSessionId`、`cwd`、`isArchived`（其余不保存），只列未归档记录对应的 JSONL，按记录 `cwd` 归到清单里最深的项目。AGENTS.md 会话同步例外、SPEC 同步；macOS 未改，SPEC 标 [macOS 待同步]。
- 自检：`build.ps1` 通过；SessionSyncTests 288（新增归档不列、无记录不列、worktree 归项目、嵌套项目归最深一层、其他项目为空），LauncherTests 354、SyncTests 154、TutorialTests 83、`--self-test` 248 全部通过。
- 本机只读实测（反射调用 `List`，账号 01，只输出数量和 ID 前缀）：ai-media 5 → 3（含 worktree 会话，去掉 3 条旧段），ConjoinedTwins 10 → 9，其余不变。本机没有 `isArchived=true` 的记录，归档排除只在合成数据上验证；GUI 和同步写入未测。

## macOS：同步会话改为格式兼容检查（2026-11-04，dev，未发布）

- 与 Windows 同一规则：去掉 `SessionSyncGuard` 里的 4.4212.0 版本检查；`PublishSyncedSession`／`ReplaceSyncedSession` 拿到目标记录目录后调用 `RecordFormatKnown`（已有 `local_*.json` 时至少一条前四个键依次为 `sessionId`、`cliSessionId`、`cwd`、`originCwd`；没有记录时按目录结构判断）。只看本人所有、单链接的普通文件，读前缀不超过 32 KB；打不开的记录（不属于本人、链接、硬链接）算未知格式，与 Windows 1.8.6 相同。
- 实现注意：扫描用 `dup` 后的目录流，与调用方共享读取位置，开头和结尾都 `rewinddir`，否则后面的 `RecordForSession` 读不到文件（自检“hard-linked record is refused”先失败过，已修）。
- 自检合成记录补上 `cwd`、`originCwd`（真实官方记录都有，见 2026-10-31、2026-11-04 只读调查），Windows 测试同样补上。新增 3 项格式兼容断言。
- 验证：`scripts/build.sh` 通过（编译无警告，`--self-test` 全部 PASS）。未生成 DMG、未安装；真实 Claude 新版本上的显示和续聊未验证。

## Windows 1.8.6：所有者接受 Administrators 组、同步会话改为格式兼容检查（2026-11-04）

- 发布：用户在看过本节未验证项后要求发布新版本（2026-11-04），版本号改为 1.8.6，发布说明见 [RELEASE-windows-1.8.6](RELEASE-windows-1.8.6.md)。已发布为 `windows-v1.8.6`（Latest），目标 `24ab85c`（dev 与 main 同一提交，快进推送）。先跑 `build.ps1`、`test-install.ps1`（3 个场景）、`publish-release.ps1 -DryRun`，都通过；正式发布退出 2（未回滚）：草稿附件经 API 逐字节核对通过；GitHub latest/download 的两份清单、Setup、DMG 复核均 OK。
- 附件：`ClaudeLauncherSetup-1.8.6.exe` 3388420 字节，SHA-256 `4884ec6001ebde44a8ebd148fb9f6b332dbb0e2e6ce7b08bfa1f776964197dfe`。原样带入 macOS 1.8.0：`ClaudeLauncher-1.8.0.dmg`（SHA-256 `3a1700ab…ddac4`）和 `latest-macos.json`（SHA-256 `1f303a7e…7314`），与 `macos-v1.8.0` 的附件哈希相同，未重签。
- 退出 2 的原因与 1.8.4、1.8.5 相同：自建更新服务未运行，连不上；`updates/public` 已切换到 1.8.6，服务恢复后需复核。
- 未验证：1.8.5 软件内更新到 1.8.6；客户机上同步到 02 是否不再报所有者和版本错误；同步会话的全部真实客户端行为。

- 客户机（1.8.5）同步到 02 报“存储项不属于当前用户：…\Claude-Second\Network”。`dir /q` 显示 10-28 首次运行建的目录（Network、Local State、claude-code-sessions 等）归 `BUILTIN\Administrators`，10-30 以后的新文件归本人：当时提权／关闭 UAC，之后不再提权，令牌默认所有者变回本人，1.8.3 的规则不再认旧目录。`Storage.OwnedByMe` 增加本机 Administrators 组；SYSTEM、其他用户仍拒绝。启动存储检查、同步、配置同步、交接、设置读取共用这一判断。
- 同一客户机随后报“只支持商店版 Claude 4.4212.0.0”。用户要求兼容即可、不写死版本：去掉版本白名单，`Publish`／`Replace` 在拿到目标记录目录后调用 `SessionSync.FormatKnown`（已有 `local_*.json` 时至少一条前四个键为已知顺序，否则拒绝；没有记录时按目录结构判断）。AGENTS.md、SPEC、Windows README／用户指南、英文词条同步。macOS 仍是 4.4212.0 白名单，未改。
- 自检：新增 Administrators 所有者 1 项、格式兼容 3 项，删除版本白名单 3 项。Mac 上写的提交 `efd313e`。
- Windows 构建与自检（2026-11-04，Windows 11，efd313e 原样、未改代码）：`build.ps1` 编译通过（只有原有的 CS0649／CS0219 警告）；LauncherTests 354、SyncTests 154、SessionSyncTests 282、TutorialTests 83、`--self-test` 248 全部通过。
- 格式正则：用反射取程序里的 `KnownRecord`，只读本机账号 01 每条 `local_*.json` 的前 4 KB 匹配，33 条全部命中，未输出内容。启动器自己写的记录键顺序与之相同，重复同步（`Replace`）在 SessionSyncTests 里通过。
- 所有者实测（本机只有账号 01，没有 02～10，所以**没有用真实账号目录、也没有经 GUI 测试，界面上的启动检查和同步会话仍未验证**）：在临时目录里建 4 份 `Roaming\Claude-Second` 结构（含 Network、Local State、ClaudeCodeConfig、claude-code-sessions 记录），用管理员 PowerShell 以 `icacls /setowner` 把所有者分别设为本人、Administrators、SYSTEM、本机 DefaultAccount，再以普通权限（未提权）通过反射调用程序里的 `Storage.Validate(2, …)`（递归与非递归，后者即 `SessionSyncGuard` 用的形式）和 `SessionSync.Publish`。结果：本人、Administrators 均通过且实际写入；SYSTEM、DefaultAccount 均报“存储项不属于当前用户，已停止”。测完用管理员把所有者改回本人并删除临时目录；未改 UAC 或其他系统设置，未碰账号 01。
- 实测发现三处原有问题，用户要求修复（2026-11-04）：
  - ① `Publish`／`Replace` 本身不查目标目录所有者，`claude-code-sessions` 又不在 `Storage.Items` 里，它单独归 SYSTEM 或其他用户时同步不会被拒。修复：新增 `SessionSync.TargetOwned`，在格式检查之前核对记录目录及其上两级、`projects` 和项目目录的所有者，不符报“目标账号的会话目录不属于当前用户，未写入。”（英文词条已加）。`Storage.Items` 未改，启动检查行为不变。
  - ② `FormatKnown` 把打不开的记录当作“没有记录”。修复：打不开的记录算未知格式，全部打不开时拒绝。
  - ③ 内嵌教程 `guide.zh.md`／`guide.en.md` 仍写只支持 4.4212.0.0。修复：改为与用户指南一致的“不限版本、格式变了会拒绝”。
  - 自检：SessionSyncTests 282 → 285（超限记录算未知格式、本人目录通过所有者检查、新提示有英文），LauncherTests 354、SyncTests 154、TutorialTests 83、`--self-test` 248 全部通过。
  - 实测（同样是临时目录加反射调用，不是 GUI）：只把 `claude-code-sessions` 子树的所有者改为 Administrators、SYSTEM、DefaultAccount，其他存储项仍归本人。同步前检查三种都通过（与修复前相同）；`Publish` 对 Administrators 写入成功，对 SYSTEM 和 DefaultAccount 报“会话目录不属于当前用户”并拒绝写入。修复前的那轮实测里，`Publish` 往属于 SYSTEM 和 DefaultAccount 的记录目录都写入成功了。测完已改回本人并删除临时目录。

## Windows 1.8.5 已发布（2026-11-04，windows-v1.8.5）

- 发布：用户在看过未验证项（真实客户端显示、续聊、替换后显示、真实 `lastActiveOrg` 读取均未验证）后要求发布，视为确认 4.4212.0.0 只到文件层面验证。目标 `1ac28de`（dev 与 main 同一提交，均为快进推送；功能分支也已推送）。`publish-release.ps1 -KeyFile <secrets\signing-key.dpapi>` 先 `-DryRun` 通过，正式发布退出 2（未回滚）：草稿附件经 API 逐字节核对通过，已转正式并为 Latest；GitHub latest/download 的两份清单、Setup、DMG 复核均 OK。
- 附件：`ClaudeLauncherSetup-1.8.5.exe` 3388257 字节，SHA-256 `78f819927ccc8358d42da32ce2fca146750f0e6f52b16775033a119947428142`。原样带入 macOS 1.8.0：`ClaudeLauncher-1.8.0.dmg` 3939218 字节，SHA-256 `3a1700ab81474906b03f01a3be25687c245e42b923e0ce71214e0a59414ddac4`，`latest-macos.json` 与 `macos-v1.8.0` 的附件逐字节相同，未重签。
- 退出 2 的原因：自建更新服务未运行（连接被关闭，本轮未启动），`updates/public` 已切换到 1.8.5，服务恢复后需复核。与 1.8.4 相同。
- 未验证：1.8.4 软件内更新到 1.8.5、真实安装后重开、首次打开教程；同步会话的全部真实客户端行为（见下节）。

## Windows 1.8.5：同步 macOS 1.7.21～1.8.0（2026-11-04，feature/windows-sync-macos-1.7.20，未发布）

- 起点：本机有 10-31 的 3 个未推送提交（同步会话第一版、教程、表格滚动和说明图标，版本已是 1.8.5）。`git fetch` 后把 `origin/dev`（`289ec92`）合入，合并提交 `ecb360a`，`STATUS.md` 和 `english.strings` 冲突都是两边新增，全部保留。合并后 macOS 改了同步日志的共享词条，Windows 自检有 1 项英文检查失败，已在 `b074c4c` 修好。没有 rebase，没有推送。
- 用户授权（2026-11-04）：Windows 上解密 `lastActiveOrg` 用于同步定位，AGENTS.md 已记录（`fdc57d7`）。用户没有多余账号，决定不在真实账号上实测，“先自行测试”；交接文档第 3 步（测试账号上的侧栏、历史、续聊、替换后显示）没有执行。为此做的合成会话探针只在临时目录试跑，没有写入任何账号；建了空目录 `D:\sync-test`，未使用。
- 只读调查（2026-11-04）：商店版仍只有 `Claude_4.4212.0.0_x64`；本机只有账号 01（02～10、`Claude-Second` 都不存在）。01 的 33 条记录前四个键顺序与 Mac 相同、8 个字段都在，目录名规则 33/33 吻合并都能找到 JSONL。01 有 3 个账号目录、各 1 个组织目录（记录数 33、0、0），作为目标须读组织。组织目录下另有 `deleted_<uuid>` 和 `scheduled-tasks.json`，不在检查范围内。官方包（静态读字符串）从默认会话 Cookie 取 `lastActiveOrg`。01 的 `Network\Cookies`、`Local State` 只看了是否存在和大小，没有打开。
- 实现：`b074c4c` 五小时 0% 估算（趋势和提醒改为只用本次读到的值）；`190538d` 最新版本替换、关联逐条保存、1.7.23 全部审查修复、新账号提示、多组织定位（`src/Organization.cs`）、教程和文档文案。与 macOS 的差异写在 SPEC「同步会话」【Windows 差异】：替换先在同目录留底、发布成功后才进回收站；版本精度 100 ns；关联和待询问账号存独立文件；组织读取不弹系统提示。
- 自检（已执行）：`build.ps1 -Preview` 通过：LauncherTests 354、SyncTests 154、SessionSyncTests 282（原 155，新增替换、关联、多组织、新账号判断、选择窗三种状态、组织读取共 127 项）、TutorialTests 83、`--self-test` 248（新增五小时 0% 三种情况）；`test-install.ps1` 3 个场景、`test-release-verification.ps1` 10 个场景通过。符号链接创建无权限，相关分支 SKIP；硬链接、目录链接用 `mklink /H`、`/J` 实测。组织读取用本次随机密钥：合成 Cookie 库（winsqlite3 建）、当前用户 DPAPI 保护的合成 `Local State`、BCrypt AES-GCM 加密的合成值，覆盖登录行不解密、过期、无密钥、活动日志、两组织歧义、版本不符、WAL、缺目录。构建脚本检查同步和组织读取源码里没有联网或启动进程的 API。
- 离屏（已查看）：同步选择窗（新增、有更新、已是最新）、预览（替换提示和“替换／新增”标题）、新账号提示，各有浅色、深色、英文；教程第 6 步文案。英文预览里报告行是演示数据里的中文，真实流程会翻译。深色下半选复选框标记看不清，属既有主题问题，未改。
- 未验证：
  - Windows 客户端能否显示、打开、续聊写入的会话，重启后是否保留，替换后显示是否更新，信任确认是否出现。这是最大风险。
  - 真实 `lastActiveOrg` 读取：没有对真实账号的 Cookie 库运行过（01 正在运行，且授权只在用户点击同步后）。Windows 版 Cookie 库是否为版本 24、值是否为 `v10` 都是按 macOS 和 Chromium 推定，不符时会拒绝并显示原因，不会写错位置。
  - `ShowSessionSync` 从点击到写入的完整界面流程、新账号提示的真实弹出时机、回收站真实操作（自检用替身目录）。
  - 真实鼠标键盘、高 DPI、升级用户首次打开；安装包未生成。
## macOS 1.8.0：会话同步支持多套账号／组织目录（2026-11-02）

- 发布：`macos-v1.8.0`（目标 `33123e7`，dev 与 main 同一提交），`scripts/publish-macos.sh` 退出 0，API 和 latest/download 复核通过。DMG `ClaudeLauncher-1.8.0.dmg`，3939218 字节，SHA-256 `3a1700ab81474906b03f01a3be25687c245e42b923e0ce71214e0a59414ddac4`。Windows 文件沿用 1.8.4。版本号自此按十进制进位。
- 问题：账号 01 有 3 套账号／组织目录，同步一律拒绝，并提示“正常创建一次本地会话”（这样做无效）；写入 0 条时还提示“会出现在侧栏”。
- 用户授权：目录有多套时，点击同步后解密目标账号的 `lastActiveOrg`，匹配同名组织目录；匹配不上就拒绝。AGENTS.md、SPEC 已同步。`UsageHistory.m` 重新编译以复用现有组织读取。
- 改动：检查提前到预览之前，整次同步只读一次；目录唯一或没有目录时不访问钥匙串；修正相关文案。
- 验证：`--self-test` 通过（新增多目录选择、组织不匹配、同组织跨账号、读不到组织、不触碰钥匙串的路径，并恢复运行 TestUsageHistory）。只读确认真实账号 01 的 3 个第二层目录名都出现在用量历史的组织字段中，Cookie 结构符合读取器要求（只查数量和长度）。
- 未验证：真实钥匙串提示与真实 `lastActiveOrg` 解密；真实同步到账号 01 后的侧栏显示；安装后的发布版运行（已固定签名构建并通过构建内自检，未安装到 /Applications，未跑 GUI）。
- 已知限制：组织只在预览前读一次；若预览期间用户打开目标账号切换组织再退出，副本会写到旧组织目录，不丢数据但当前侧栏看不到。

## macOS 1.7.23：会话同步审查修复（2026-11-01）

- 发布：`macos-v1.7.23`（目标 `2619baa`，dev 与 main 同一提交），`scripts/publish-macos.sh` 退出 0，API 和 latest/download 复核通过；发布后有一次读 latest/download 仍返回 1.7.22，随后 5 次带随机参数的读取和不带参数的跳转均指向 1.7.23，按 CDN 缓存记录。DMG `ClaudeLauncher-1.7.23.dmg`，3869963 字节，SHA-256 `626178c10787e29c28dd7c21e93ef3acf242e5557796fd64e7aaabb984127828`；Windows 沿用 `ClaudeLauncherSetup-1.8.4.exe`。版本 1.7.23 / build 30。固定证书构建、`--self-test`、`--ui-self-test <目录>`（13 张离屏图）通过，无编译警告。安装版未由本轮安装，软件内更新未验证。
- 外部审查 `487507c`（只读、合成数据）报告 10 项，全部处理：覆盖他人同名记录、硬链接记录和整读候选记录、最终检查未核对目标版本、记录失败后时间错位、同秒修改被判为最新、唯一存活的关联副本漏选、切换目标遗留自动勾选、回滚失败提示不准、关联只在批末保存、入口／教程仍写“原会话不变”。另修 `UsageInterface.m` 两处 `0%` 断言格式警告。
- 版本比较改为纳秒（`stamp`）；替换改为先发布记录再动正文，记录失败时什么都没变。若之后移废纸篓或发布失败，记录已改标题和时间，正文不变；这是接受的残留。
- 更正：1.7.22 发布时报告的“`--ui-self-test` 退出 0”不算数，当时没带输出目录参数，实际走了正常启动流程，没有执行 UI 自检。该版本发布前未跑过 UI 自检；外部审查后来带参数跑过 `487507c`，通过。
- 未解决：`--self-test` 里的配置同步测试会用真实废纸篓（既有行为）。真实 Claude 打开副本是否改写文件、侧栏和续聊仍未验证。Windows 未实现。

## macOS 1.7.22：会话同步改为最新版本替换（2026-11-01）

- 发布：`macos-v1.7.22`（目标 `47e3580`，dev 与 main 同一提交），`scripts/publish-macos.sh` 退出 0，API 和 latest/download 复核通过。DMG `ClaudeLauncher-1.7.22.dmg`，3851814 字节，SHA-256 `102ca9e8095a3f476e6043d98502b9c2ff602b6375232543e05fc7fa8b0aa3e0`；Windows 沿用 `ClaudeLauncherSetup-1.8.4.exe`。版本 1.7.22 / build 29。安装版未由本轮安装，软件内更新未验证。用户要求发布时，下方 GUI 未验证项仍未验证。
- 用户要求：两个账号已有同一会话时，一边更新后要能同步过去；以最新版本为准，直接替换，不做增量。此前每次同步都是新 ID 的新副本，旧副本不会更新。
- 实现：`sessionSyncLinks` 偏好记录关联（`LinkSessions`、`MergeLinkedSessions`，`src/SessionSync.m`）；`ReplaceSyncedSession`、`SetSyncedSessionDate`（`src/ProjectImport.m`）；窗口状态在 `targetChanged:`（`src/main.m`）。旧版本进废纸篓；目标记录只改标题和最后活动时间。来回同步不再叠加首条说明。AGENTS.md 增加替换例外。
- 未解决：更新前同步的旧副本没有关联，第一次再同步会多一份，需用户在 Claude 里自行处理。替换原始会话后，目标账号的那条也只剩清理内容。Claude 打开副本时如果自己改了文件，修改时间变新，那边会被判为最新；未实测。
- 未验证（GUI）：窗口状态显示、替换后在真实 Claude 的侧栏显示和续聊都没有实际操作。Windows 未实现。

## macOS 1.7.21：新账号同步提示（2026-11-01）

- 发布：`macos-v1.7.21`（目标 `a09aad2`，dev 与 main 同一提交），`scripts/publish-macos.sh` 退出 0，API 和 latest/download 复核通过。DMG `ClaudeLauncher-1.7.21.dmg`，3822278 字节，SHA-256 `f9738727a6c872e68beb41857c99dfba69f0309a510bbc097c997b33a614cfb1`；Windows 沿用 `ClaudeLauncherSetup-1.8.4.exe`。版本 1.7.21 / build 28，同时带上 `4bf9ea4` 的五小时 0% 显示。安装版未由本轮安装，软件内更新未验证。用户要求发布时，下方 GUI 未验证项仍未验证。

- 用户要求：去掉空会话建项目的逻辑，新建时直接同步项目和完整会话；空会话导致项目删不掉。
- 核对：空记录写入代码已在 1.7.19 删除，没有代码可删。本机账号 02 还留着 3 条旧空记录（01 没有），字段和规则完全吻合。
- 用户决定：账号就绪后弹窗确认，不在创建时直接写（那时写入目录还不存在）；内容用全部会话的清理副本，不做原始复制。AGENTS.md 增加对应例外。
- 空记录清理：先做了“清理空入口…”按钮，用户看后决定去掉（暂无外部用户，多一个按钮太闹心），代码已删。账号 02 的 3 条旧空记录仍在，对应项目仍删不掉。
- 实现：`offerInitialSyncIfReady`、`loadSessionsToSync:`（`src/main.m`）；`SyncTargetReady`（`src/ProjectImport.m`）；`SessionIsSyncCopy`（`src/SessionSync.m`）。
- 自检：`--self-test`、`--ui-self-test` 通过，新增 TestInitialSync，TestSessionSync 增加就绪判断和副本识别。
- 未验证（GUI）：新账号弹窗和默认勾选窗口都没有实际点过。Windows 未实现。

## 只读到周限额时五小时显示 0%（2026-11-01，macOS，未发布）

- 用户要求：账号 01 显示“尚未观察到”不符合直觉，接受不准确，要求显示 0%。
- 发现：本机 66 条 `usageTrend` 记录显示官方按钮显示两项中较高的一项，只显示周值不代表窗口未开始（如账号 02 五小时 24%、周 32% 时只显示周值）。规格原有说法已更正。
- 实现：`MergeUsageInterface`。同一进程身份下不足 5 小时的五小时值照旧保留；其余情况显示 0%，并进入趋势、提醒和账号推荐。
- 未改：Windows 仍保留上次观察值。

## Windows 1.8.5：同步 macOS 1.7.19～1.7.20（2026-10-31，feature/windows-sync-macos-1.7.20，未发布）

- 起点：把 `origin/dev` 的 `352b714` 快进合入工作分支，起点自检通过。已实现同步会话、新手教程和永久入口、账号表格去内部滚动、两个说明图标，版本号 1.8.5。规则和 Windows 差异见 SPEC「新手教程」「同步会话」。没有发布，没有推送。
- 用户决定（2026-10-31）：没有多余账号，不在真实账号上实测同步会话，改为校对文件；用户在 Mac 上测过。因此交接文档的第 3 步（测试账号上的显示、历史、重启续聊）没有执行，版本白名单放行的 4.4212.0.0 只到文件层面验证。AGENTS.md 要求“Claude 版本须已验证”，发布前须由用户确认这一点。
- 文件校对（只读，已执行）：
  - 本机商店版 4.4212.0.0。01 的记录和 JSONL 位置、目录名规则与 Mac 相同：24 条记录的目录名全部精确匹配，`cliSessionId` 都能找到 JSONL；`D:\Claude-MultiLauncher` → `D--Claude-MultiLauncher`。记录前四个键的顺序相同，Mac 写入的 8 个字段都在。
  - **Windows 官方包和 Mac 不是同一批文件**：`check-session-import-research.cjs` 固定的 6 个分块名在 Windows 的 `app.asar` 里都不存在，所以不能用哈希证明两端代码相同。改为直接读 Windows 包里的相关代码（只读，不执行）：目录名函数是 `replace(/[^a-zA-Z0-9]/g,"-")`，超过 200 改哈希；配置目录优先 `CLAUDE_CONFIG_DIR`，否则 `~/.claude`；记录加载逐字段容错；`local_*.json.tmp` 会被官方当孤儿恢复，因此临时文件换了名字。这些是静态观察，不等于客户端验收。
  - JSONL 结构：对 01 最近 6 个会话只统计键名和类型，不输出内容；`custom-title`、`parentUuid`、块类型、反斜杠 `cwd` 与清理逻辑的假设一致。样本里没有压缩边界（`logicalParentUuid` 为 0 次），这条分支只有合成数据。
  - 文件权限：`.claude` 下现有 JSONL 只有本人、SYSTEM、Administrators，没有商店应用能力项，说明官方读取不依赖那一项；写入的文件只给本人，是否可读仍未在客户端实测。
  - 真实数据试算（开发程序，只在内存里生成，不写入，只输出统计）：01 的 2 个项目 16 条会话全部能处理，342 MB 清理后约 1 MB，490 条消息，输出全部能解析，没有 `X:\Users` 路径残留。用户名字符串还出现 18 次：17 次是 GitHub 用户名 `wyl20020808`，1 次是普通文字，都不是路径。这属于“脱敏只认固定格式”的限制，预览时可见。
- 01 不能作为目标：本机 01 有 3 组账号／组织目录，按“不猜身份”会被拒绝（试算确认）。本机目前也没有 02～10。
- 待确认的旧痕迹：`.claude\projects` 里有一个 `Claude-Second` 工作区目录（10-26），说明 02 的 Code 会话曾写进 01 的配置目录，可能是旧版启动器没设 `CLAUDE_CONFIG_DIR`，原因未确认。现行启动器会设置，官方代码也优先用它；从其他入口打开目标账号时会话可能看不到，已写进使用说明。
- 自检（已执行）：`build.ps1 -Preview` 通过，LauncherTests 354 项、SyncTests 154 项、SessionSyncTests 155 项、TutorialTests 83 项、`--self-test` 245 项；`test-install.ps1` 3 个场景、`test-release-verification.ps1` 10 个场景通过。符号链接创建不可用，相关分支 SKIP。同步会话自检覆盖字段白名单、账号信息不残留、路径脱敏（大小写、正反斜杠、Git Bash、其他用户）、项目内外（`..`、相似前缀、目录链接）、不覆盖发布、记录失败回退、后缀替换不叠加、唯一目录、版本白名单。
- 屏外真实窗口（一次性脚本，已执行，不是人工操作，也不是真实鼠标键盘）：窗口放在屏幕外、不激活，临时设置、假扫描、关闭用量读取。首次打开自动播放并只在临时目录记录；8 步高亮处的输入命中都落在遮罩上；经窗口 PreviewKeyDown 的按键被吞掉或翻页；未启动任何账号；10 行账号时滚轮事件从表格一路滚到页底，共 8 格；选择窗和文档能作为真实窗口布局。过程中发现并修复：150% 缩放下行高取整成 53.33，10 行累计 3 像素超出表格卡片。这一项检查是一次性脚本，没有提交。
- 离屏（已查看）：教程 8 步中的第 1、4、6、7、8 步、选择窗、文档、同步选择窗和预览、项目页、账号页、配图。配图只用演示数据，生成时若文字含本机用户名会直接失败。
- 未验证：
  - Windows 客户端能否显示、打开、续聊写入的会话，重启后是否保留，信任确认是否出现。这是最大风险，用户知悉。
  - `ShowSessionSync` 从点击到写入的完整界面流程（路径固定指向真实账号目录，没有运行；选择窗、预览和发布各自有自检）。
  - 真实鼠标键盘：教程点击高亮、说明图标弹窗、Expander 折叠、下拉框、进度窗；高 DPI 下的视觉；系统关闭动画时的表现；升级用户首次打开。
  - 英文和深色只跑了离屏，已看教程第 6 步、选择窗、文档和同步选择窗；预览窗未看。
  - 已修复：英文翻译按字典顺序取第一个匹配的占位词条，`%@ %@` 这类宽泛词条会抢走“已选 2 条”，显示成中文。改为字面内容最长的优先，趋势区的建议条等旧有半翻译也随之修好。这是共用的翻译函数，会影响所有带占位符的英文文字，只跑了自检和上述离屏图。
  - 已知问题（未改）：英文界面账号页仍有未翻译文字（搜索框提示、“编号”“登录邮箱”“打开账号”“不读取”“共 N 个”），英文趋势配图里也能看到，来自更早的版本。“Detect & import”按钮英文被截断，也是旧问题。
  - 安装包未生成，`/SILENT` 升级和软件内更新未测。

## macOS 1.7.20：新手教程和同步标题（2026-10-31）

- 发布：`macos-v1.7.20`（目标 `6a09107`，dev 与 main 同一提交），`scripts/publish-macos.sh` 退出 0，草稿经 API 核对、latest/download 复核通过。DMG `ClaudeLauncher-1.7.20.dmg`，3804683 字节，SHA-256 `9d56dc7a485c054751e5337eebe6701817aceb833ef78d3297e4a41f6b7965ff`；Windows 沿用 `ClaudeLauncherSetup-1.8.4.exe`。安装版未由本轮安装，软件内更新未验证。
- 版本 1.7.20 / build 27。用户试用开发版后同意发布；教程会话列出的 6 个人工检查点（动画、点击、按键、页面恢复、永久入口、深色和英文）用户没有逐项回报，按未验证记录。
- 首次启动路径：开发版启动后 `tutorialSeen` 被写为 1，说明自动引导已走到。
- 文档配图是发布前用演示数据生成的，左上角版本显示 V1.7.19，未重新生成。
- Windows 交接：`docs/HANDOFF-windows-1.7.20.md`，未授权发布 Windows。

## 新手教程（2026-10-31，macOS）

- 用户要求：首次启动的互动引导，加上永久入口，可选软件内播放或文档教程。只讲账号、项目、同步会话、用量趋势。Windows 未做，见 SPEC `[Windows 待同步]`。
- 实现：`src/main.m` 的 `TutorialOverlay`、`TutorialCardFrame`、`TutorialDocumentText` 和 `tutorial*` 方法；入口在侧栏底部；文档在 `resources/tutorial/`（两种语言各 3 张配图，共约 1.3 MB）。`--snapshot` 新增 `--tutorial-demo <步骤|-1 选择窗|-2 文档|-3 纯页面>`，只用演示数据。
- 决定：升级用户也会自动看到一次。文档用原生文本窗口而不是浏览器或 WebView，避免任何联网入口。窗口当前固定 1080×720，尺寸变化只由自检模拟。
- 自检：`--self-test`、`--ui-self-test` 通过，新增 TestTutorial（只显示一次、登录保护推迟、步骤进退、跳过、Esc／方向键／回车、遮罩挡住控件和账号快捷键、定位、尺寸变化、选择窗、文档只含包内图片、不启动任何东西）。真实偏好未写入 `tutorialSeen`。
- 截图检查（离屏渲染）：浅色、深色、英文的全部 8 步和选择窗都看过，文档全文看过中文浅色、中文深色、英文浅色。过程中发现并修复：高亮偏到整个列表（`visibleRect` 超出控件自身）、账号页高亮偏 28pt（隐藏页面的滚动内边距在布局后才生效）、文档滚动范围过短（图片使懒布局算错长度）。
- 未验证：真实窗口上的鼠标点击和动画观感（本进程没有屏幕录制权限，开发版与安装版也不能同时运行）。点击拦截和按键只在自检中用命中测试和合成事件验证；动画只在真实运行循环中确认了结束状态正确。首次启动路径 `applicationDidFinishLaunching` 未实际走过（自检直接调用其中的 `startTutorialIfFirstRun`）。

## 同步会话标题后缀（2026-10-31）

- 用户要求：同步后的标题后缀从“（副本 MM/dd HH:mm）”改为“（同步 MM/dd HH:mm）”，英文为“(Synced MM/dd HH:mm)”。再次同步旧副本时，旧后缀同样被替换，不叠加。已写入账号的副本不改。

## macOS 1.7.19：同步会话（2026-10-31）

- 发布：`macos-v1.7.19`（目标 `689496b`，dev 与 main 同一提交），`scripts/publish-macos.sh` 退出 0，草稿经 API 核对、latest/download 复核通过。DMG `ClaudeLauncher-1.7.19.dmg`，2414234 字节，SHA-256 `7fbe4201babe3ed376087e140dd8e929d87fc445de779d811bb1cd73554a8394`；Windows 沿用 `ClaudeLauncherSetup-1.8.4.exe`。发布后短时间内 latest/download 在部分 CDN 节点仍跳转到 windows-v1.8.4（返回 1.7.18），API 的 Latest 已是 macos-v1.7.19。安装版未由本轮安装，软件内更新未验证。
- 用户要求启动器一键同步，不让用户去点官方 Help 菜单。因此路线从 A1（官方导入）改为启动器直接写 JSONL 和 8 字段记录；A1 保留为备选，不接入产品。规则见 AGENTS.md 会话同步例外和 SPEC「同步会话」。
- 实现：`src/SessionSync.{h,m}`（列表和清理）、`PublishSyncedSession`（写入）、项目页“同步会话…”按钮。只对 Claude 4.4212.0 开放。
- 自检：`--self-test` 通过，新增 TestSessionSync。
- 真实数据试跑（开发程序，只统计，不写入）：本机 01 账号 29 条会话全部能处理，清理后 3–241 KB。试跑时在地址检查下发现并修复标题悬空指针。用户操作时发现“你好”会话被拒（从临时工作区移入项目），工作目录规则改为看最后所在目录。
- 实验（账号 02，4.4212.0）：合成会话走直接写入，侧栏、历史、续聊通过，首次发送时官方弹信任确认。真实会话 c953976d 走官方导入，显示和续聊通过，用户确认。
- GUI 验收（开发版）：用户点“同步会话…”把 c5b2a068（51 KB，含一次压缩）同步到 02，确认同步正常。目标文件 28 条复制消息。
- 用户随后要求：改为按项目分组的批量勾选窗口（全选／项目全选／单选）；删除“同步到账号”及其代码和开发诊断（已写入账号的空记录不处理）；同步会话按钮用主色；同步会话和识别并导入旁加说明图标。之后又按用户反馈加了折叠（默认折叠）、进度条和“（副本 MM/dd HH:mm）”标题，去掉账号表格内部滚动。用户实际操作批量同步后确认可以提交；02 中共写入 50 条测试副本，核对时记录齐全、无临时文件；用户在客户端删除一部分，其余 23 条移到废纸篓。
- 未验证：真实会话走直接写入后的续聊（未确认有模型回复）、重复同步去重（当前每次新增一份）、其他 Claude 版本、后台网络行为。Windows 未实现。用户知悉续聊未闭环后决定发布。

## 路线 A1 单个真实会话导入／续聊回报（2026-10-30，研究阶段）

- 后续复核改为 A1 优先：启动器准备独立 JSONL，用户在官方界面确认批量导入，由官方生成目标桌面记录；A2 单会话接管与 B 暂存登记分开处理。文字和工具说明构成有明确丢弃报告的清理副本，不以所有多子节点作为拒绝理由；详细证据见[研究第四阶段](SIDEBAR-LOCAL-RESEARCH.md#session-import-a1)。下方初次研究记录保留历史结论，不作为最新设计。
- 执行方报告：Claude 4.4212.0，01 的样本 c953976d 导入 02；约 1.78 MB 变为 7 KB，4 条消息／41 条工具说明，丢弃 40 个工具结果、23 个思考块；主链外 20 行无文字。02 运行中写入，扫描 1 条、recovered=1，原 7026 字节前缀不变，末尾追加 atis-latch。用户确认续聊说对进度和下一步；回报称 3 次 Bash 未改文件。cache_creation=23727、cache_read=40733，不据此推导完整上下文或跨账号缓存。
- 证据等级：上述真实实验来自协作会话回报及其转述的用户确认，本次没有取得配套日志／产物，也没有独立复跑或读取真实正文。只支持该样本，不是覆盖率或发布验收。仍未验证长历史、压缩摘要转换、图片、其他版本、Windows、后台网络行为，以及并发发布／中断恢复等安全边界。
- cwd 修订：以所选主链第一个有效 cwd 为根，允许根及其子目录归并；根外拒绝。路径按实际解析后的组件校验，拒绝无效路径／链接逃逸，并保留相对路径对应的原目录语境。产品实现和 SPEC 待负责协作会话在用户确认后修改。
- 本批研究文档和脚本可以单独提交；探针已明确主要覆盖 B，六组研究检查及语法检查通过，不代表 A1 自动化验收。本轮未改 docs/SPEC.md、src/，未提交、启动 Claude、写入账号目录、构建或发布。

## 会话导入机制研究（2026-10-30，dev，未接入产品）

- 用户要求参考官方方式研究自有本地导入。只读审查本机 Claude 4.4212.0 的包内代码，确认桌面 JSON、JSONL 正文、imported-staging、新 ID、继续确认及恢复选择之间的关系；详细证据与限制追加在 [本地调查第三阶段](SIDEBAR-LOCAL-RESEARCH.md#第三阶段会话导入机制研究2026-10-30claude-442120)，旧版本报告保留。
- 新增开发探针 `scripts/check-session-import-research.cjs`，锁定六个资产哈希，运行四个纯函数的合成检查。验证不压缩正文时旧 session／agent 引用可移除且样例消息关系保留；反例证明官方 helper 不会完整脱敏；验证元数据重建、确认状态不继承及压缩段引用。六组研究检查通过，其中指纹／静态观察不算端到端验证。
- 推荐下一阶段用合成目录开发单向独立副本原型，保留用户确认，不继承来源权限，不直接调用内部接口，不覆盖已存在会话。尚未实现产品导入、未扩大正式读取范围，SPEC 不变。
- 没有访问真实聊天正文或凭据、写入账号目录、启动／激活 Claude 或发送网络请求；未构建、安装、发布。GUI、完整 JSONL 解析、底层 CLI／模型续聊、附件／分叉／回退、Windows 及其他客户端版本均未验证。
## Windows 1.8.4 已发布（2026-10-31，windows-v1.8.4）

- 发布：目标 `b1b5690`（dev 与 main 同一提交），已转正式并为 Latest。`publish-release.ps1 -KeyFile` 退出 2（未回滚），草稿附件经 API 逐字节核对通过。附件 `ClaudeLauncherSetup-1.8.4.exe` 2883484 字节，SHA-256 `bdee1f15a91ab5a893f4672382d4f07312c772c70f1a6f6bd214f1a444d1a516`。原样带入 macOS 1.7.18：`ClaudeLauncher-1.7.18.dmg` 2332693 字节，SHA-256 `b30e6b7f…c632`，清单与 DMG 和 `macos-v1.7.18` 逐字节相同，未重签。
- 发布后复核：从 latest/download 下载两份清单和两个文件，与发布暂存逐字节相同；两份清单验签通过，文件哈希与清单一致。这一步为手动执行。
- 退出 2 的原因：自建服务未运行（公网地址连接被关闭，本轮未启动），`updates/public` 已切换到 1.8.4，服务恢复后需复核；脚本的 GitHub 复核因 `$download` 变量与 `Get-ReleaseVerificationResult` 的 `$Download` 参数同名而未真正下载，只报待复核。
- 发布后修复该脚本缺陷：参数改名为 `-DownloadStep`／`-VerifyStep`，`test-release-verification.ps1` 增加调用方变量同名的回归场景（共 10 个）。用修复后的函数和发布脚本同样的表达式只读复核线上 1.8.4，四个文件均为 Verified，故意比对错误内容为 Mismatch。完整发布路径待下次发布实测。
- 其他验证：`test-install.ps1` 3 个场景、`test-release-verification.ps1` 9 个场景通过；LauncherTests 350 项、SyncTests 154 项、`--self-test` 245 项。
- 未验证：1.8.3 软件内更新到 1.8.4、真实安装后重开。

## Windows 1.8.4：同步 macOS 1.7.18（2026-10-31）

- 起点：把 `origin/dev` 的 `1ff3eae` 合入工作分支，起点自检通过。已实现隔离警告、同步链接目标判定、账号页趋势区，规则见 SPEC「存储校验」「用量趋势」。用户试用测试版后确认并授权发布。
- 自检：`build.ps1` 通过，LauncherTests 350 项、SyncTests 126 项、`--self-test` 245 项。开发者模式开启期间符号链接分支真实执行并通过（当时 128 项）；最后一次构建时本机又不能创建链接，这些分支 SKIP。
- 修复 1.7.17 同步遗留缺陷（未进入已发布的 1.8.3）：定时刷新在点击的扫描期间插队时，旧扫描判为失败且没有原因，弹出空白“暂时不能打开账号”，账号打不开。真实窗口中点击后复现一次。改为旧调用方等待最新扫描结果，补了自检；修复后在真实窗口点击 12 次，未再出现。
- 离屏：账号页顶部与趋势区已查看，无遮挡。
- 真实窗口（构建产物 + 假主目录 + 脚本驱动的真实鼠标键盘，不是人工操作）：干净账号不警告；junction 账号警告列出原因和风险；回车和鼠标取消都不启动并保留错误；再次点击重新警告；“仍然继续”后真实 Claude 从假目录启动；托盘实例重新打开时同样警告，继续后未中止也没有重复主进程；删除含链接账号被阻止，数据未动。
- 用户试用发现：删除要点“重试删除”。实测从 Claude 桌面版派生的会话启动启动器时，进程继承 MSIX 文件重定向，`%APPDATA%\X` 与 `LocalCache\Roaming\X` 是同一目录（文件 ID 相同），第一个候选移走后第二个报“找不到文件”；从资源管理器启动时不重定向。已修正：候选已不存在时不算失败，目录仍在时照常报错，补了自检。同次还出现一次“已处理 0/2、移入回收站失败或被取消”（账号 03，重试成功），具体原因未确认，未改动，待从资源管理器启动的版本复测。
- 用户试用发现：项目页“识别并导入”对商店版 Claude 永远为空（1.7.17 同步遗留，此前只用临时夹具测过）。真实会话目录权限含应用能力标识 `S-1-15-3-…`，被当成其他用户可写，整个目录被拒绝，真实扫描结果为记录 0、跳过 1。已放行 `S-1-15-3-*`，其他用户可写仍拒绝，补了自检；项目为空时显示“还没有项目”。
- 用户反馈 Windows 项目页与 Mac 差距大：按 macOS 结构重做（提示卡、名称／分组／路径／状态／上次账号／操作表格、打开按钮、页脚和提示）。Windows 不含“同步到账号”，该功能未获授权。
- 用户反馈 5 小时限额不更新：官方按钮平时只显示周限额，5 小时只能在手动展开弹窗时从面板读到。已加固展开读取（最多读三次、漏掉关闭通知后可再次触发、取整差不足 1 个百分点视为一致），并记录 `usage_popup_read` 诊断（只记状态与有无，不记数值）。用户复测确认可用；真实诊断日志显示展开后首次读取只有周限额，重读后两项都读到，与“面板晚到”一致。
- 同步链接（用户开启开发者模式后，真实窗口）：“同步配置”链接模式从 02 向 03 写入 2 个真实符号链接；点击 03 无隔离警告，确认后真实 Claude 从假目录启动。对照：指向上级目录的链接（账号 04）触发警告，取消后未启动。
- 未验证：路径不是文件夹的阻止只有自检；趋势区真实点击与滚轮滚动、英文界面及深色下的趋势区；上一轮人工验收项（登录启动、快捷键冲突、语言切换、系统主题切换、高 DPI、配置覆盖回收站、安装后重开）。
- 测试记录：首次运行时夹具设置缺 `version`，回落默认值，测试启动器对运行中的真实 01 做过一次只读界面用量读取，读取结果写在假目录，已随夹具删除。真实 01 未被点击或重启。

## macOS 1.7.18：隔离检查改为警告（2026-10-30）

- 用户决定：本地隔离检查未通过时警告风险，由用户决定是否继续，不再阻止启动。按钮“取消”（默认）／“仍然继续”，不记住选择；规则见 SPEC「存储校验」。删除账号、登记项目到账号仍然阻止；网络环境检测行为未改（无可用代理时默认取消，可点“仍然启动”）。
- 验证：固定证书构建、`--self-test` 通过。真实使用：用户在修复后的安装版上启动 02 成功（20:46:50 起主进程 `--user-data-dir=…/Claude-Second`）。
- 发布：`macos-v1.7.18`（目标 `4bba572`，dev 与 main 同一提交），`scripts/publish-macos.sh` 退出 0，草稿经 API 核对、latest/download 复核通过。DMG `ClaudeLauncher-1.7.18.dmg`，2332693 字节，SHA-256 `b30e6b7f…c632`；带入未改动的 Windows 1.8.3 清单与 Setup。`/Applications` 仍是修复链接的 1.7.17 本地安装版，未覆盖安装。
- 未验证：新警告弹窗的真实点击（假主目录测试副本的控制权限未获批准，未操作）；英文界面下弹窗布局；软件内更新到 1.7.18。Windows 待同步，见 `docs/HANDOFF-windows-1.7.18.md`。

## 修复配置同步链接导致 02 无法启动（2026-10-30，并入 macOS 1.7.18）

- 现象：02 启动时报“账号存储隔离检查未通过：路径是符号链接”。原因：配置同步链接模式放入 `ClaudeCodeConfig` 的 9 个链接被递归隔离检查拒绝；链接模式的 GUI 实测没有重启 02，自检也没有把同步和启动检查放在一起测。
- 修复（macOS）：隔离检查放行同步白名单位置的链接，并校验目标不进入账号数据、启动器数据或 `~/.claude.json`，规则见 SPEC「存储校验」。Windows 已有等价的 `SharedLinkAllowed`，未改动；两端细节不完全相同（Windows 另查目标内容树的硬链接与大小，macOS 只看链接目标元数据）。
- 验证：固定证书构建、`--self-test` 通过，新增允许／拒绝两组链接用例；用只读临时程序对真实 01、02 目录跑 `ValidateProfileAtPath`，结果都通过。
- 安装：按用户要求从 DMG 安装到 `/Applications`，版本号仍为 1.7.17 (24)，内容比已发布的 1.7.17 多出 dev 上未提交的全部改动（含趋势移到账号页）。发布前须升版本号。
- 未验证：在启动器中实际点击启动 02（避免操作真实账号）；Windows 未重新运行。

## 用量趋势移到账号页（2026-10-30，dev，未发布）

- 按用户反馈，删除实例页“用量趋势”按钮和弹窗，改为账号管理页表格下方的趋势区，账号页改为可纵向滚动的长页面。建议条可直接启动／打开建议账号（复用 selectAccount 流程）；每账号卡片含最新数值、更新时间、用完估算、近 7 天图；无记录显示空状态；关闭本地用量只显示提示。图表改为透明并使用启动器调色板（深浅主题一致），周限额加面积、5 小时线淡化、增加日期刻度。仅在显示内容变化或每 10 分钟时重建。数据来源与保存规则不变，无新增读取或网络。
- 本机开发版实测调整：账号表格卡片按账号数显示 3～6 行，趋势区紧跟表格；时间轴按已观察跨度自适应（24 小时～7 天，短跨度用小时刻度）；卡片估算改为“按当前速度：5 小时约… · 周约…”避免截断；每次进入账号页回到顶部。用开发版（已退出 /Applications 版本，未覆盖安装）查看真实 2 个账号的趋势显示正常，滚动正常。
- 检查：固定证书构建、`--self-test` 全部通过；`--ui-self-test` 通过，13 张离屏图（3 张深色），新增合成数据的趋势区浅色／深色截图并断言卡片生成、页面高度增长、关闭后只剩提示。新增英文词条 11 条。
- 未验证：账号超过 6 个时的嵌套表格滚动、英文界面布局、“打开账号 NN”按钮实际点击（未点，避免操作真实账号）。Windows 趋势仍为原样，需同步此布局。
- 补充：用户反馈的“项目管理为空”发生在 Windows；项目清单按规格只存本机、不跨电脑同步，Windows 需添加目录或用“识别并导入”；若导入后仍为空再按缺陷排查。

## Windows 复验 Mac 共用词条修正（2026-10-30，dev af848a2，未发布）

- 已按 `git pull --ff-only` 从 `8be8619` 快进至 `af848a2`；重新编译 Windows 成功。LauncherTests 350 项、SyncTests 56 项、`--self-test` 245 项通过，共 651 项。测试使用临时数据，WPF 加载未显示窗口，不代表真实 GUI 验收。
- 额外核对编译产物内嵌的 english.strings 与源码完全一致，766 个键无重复；将运行时语言设为英文后，`Handoff.WritePrompt` 与唯一的 Mac 原译文完全一致。以后新增共用词条前须检查同名键。
- 符号链接创建能力仍不可用，测试明确 SKIP；仅拷贝回退通过。未更改开发者模式或系统权限。
- 人工验收仍待完成：真实 GUI 点击、开发者模式机器上的符号链接共享、覆盖配置时旧内容进回收站、快捷键冲突、登录启动、语言切换后重新打开、系统主题切换、高 DPI、安装后重新打开。本轮未执行这些人工验收，不能标为通过。
- “同步到 Claude 侧栏”仍不写入，等待用户单独授权。版本号暂保留 1.8.3，验收完成后必须递增；发布前先取得用户确认。本轮未安装、未发布，也未改动 main。

## Mac 接手 Windows 1.7.17 同步（2026-10-30，dev 8be8619 之上，未发布）

- 本机 dev 原为 `ae65bbf`、无未推送提交和改动；fetch 后快进到 `origin/dev` 的 `8be8619`（Windows 合并提交，父提交 `498b726` + `ae65bbf`）。该提交未改动 `src/`、`scripts/`、`resources/update-helper.sh`，macOS 业务代码与 1.7.17 发布版一致。
- 共用词条：`english.strings` 新增 31 行，其中 1 条与 Mac 已有键“请把当前工作整理成交接文档…”重复且译文不同；两端解析器都取后者，会静默改变已发布 Mac 英文交接指令。已删除后加的重复项，两端统一使用 Mac 原译文；Windows 测试未断言该译文。其余新键与 Mac `L()` 调用的原文不完全相同（如“同步配置” vs “同步配置…”），不影响 Mac 界面；含 `{0}` 的 Windows 键与 Mac 的 `%@` 键互不冲突。`plutil -lint` 通过，Mac 解析得 766 条。
- 两端对照：Windows 已有账号页、提醒、趋势、项目清单与只读导入、本地交接、配置同步、主题、英文、登录开关、快捷键、设置导入。平台差异：符号链接不可用时退回拷贝；项目路径遇重解析点直接拒绝（Mac 解析真实路径）；“同步到 Claude 侧栏”Windows 只做只读调查，待单独授权，不算遗漏。Mac 侧未发现需补齐的功能。
- 文档：Windows 段落原插在本文件“# 项目状态”标题之前，已移到标题下；`WINDOWS-THEME-PLAN.md` 标注主题已在 1.7.17 同步中实现。SPEC 中 Windows 1.7.16 段落的旧描述（主题待确认、`settings.json.projects`、无项目识别）由顶部 1.7.17 补充节覆盖，未逐条改写。
- Mac 检查（固定证书 `ClaudeLauncher Local Signing`，designated requirement 为 identifier + leaf `5ce1d074…`）：构建通过，`--self-test` 全部 PASS（含 TestLocalization、TestConfigSync、TestUsageTrend、更新清单与源选择）；`--ui-self-test` 通过，11 张离屏图（2 张深色），抽查账号页与外观设置正常；`test-update-helper.sh` 4 个场景、`test-release-verification.sh` 9 个场景通过（zsh 运行，离线替身）。
- 未验证：Mac 英文界面离屏布局（UI 自检只覆盖中文）；真实鼠标键盘 GUI；/Applications 仍为 1.7.16，软件内更新到 1.7.17 未实测。Windows 的 651 项检查、3 项安装替身、9 项发布复核为 Windows 机器结果，不作为 Mac 验收。
- 发布条件：Mac 无新代码改动，无需发新版；若之后发布，须继续带入已发布 Windows 1.8.3 的签名清单与 Setup。Windows 不具备发布条件：版本号仍为 1.8.3，真实 GUI、符号链接共享、配置覆盖回收站、安装后重开等待人工验收，且未获发布授权。

## Windows 接手 macOS 1.7.17（2026-10-30，开发实现／未发布）

- 已读取最新交接并 fetch；保留本地 `498b726`，将远端 `origin/main`／`origin/dev` 的 `ae65bbf` 合入 dev。用户已授权提交并推送 dev；本轮不修改 main、不发布。远端接收结果以实际分支提交为准。
- 六批功能已接入：原有即时设置／代理／提醒／快捷键保留；新增趋势、配置同步、完整项目清单与只读导入、系统／浅／深主题、共享英文词条及语言重新打开；账号占用、扫描代次、更新取消隔离、日志写盘顺序与安全检查、安装重开失败提示、发布复核分类同步加固。详见 [接手回执](HANDOFF-windows-1.7.17-response.md)。
- 用户名读取改为定向流式提取 displayName；跳过其他值，不反序列化或保留；提取后立即停止。测试及预览不再依赖真实账号目录，测试诊断输出使用临时目录。
- Windows 编译无警告；`LauncherTests` 350 项、`SyncTests` 56 项、`--self-test` 245 项通过（共 651 项）。新测试覆盖扫描乱序、账号占用、更新旧回调、清空失败保留日志、父目录 junction、硬链接、配置白名单／凭据键／大小、项目格式／损坏保留／前缀停止、显示名读取停止、趋势／主题／翻译。
- `test-install.ps1` 3 个临时安装替身场景（成功／回退／篡改）通过；`test-release-verification.ps1` 9 个离线场景通过。PowerShell 语法检查、`git diff --check` 通过。
- 浅色、深色英文、系统主题分别生成离屏页面；检查了实例、项目和设置代表页面，修正深色下拉框、开机启动行布局及英文标题挤压。离屏图片不等于鼠标键盘 GUI 验收。
- Inno Setup 开发安装包编译通过，输出隔离在 `build/sync-1.7.17/setup/ClaudeLauncherSetup-dev-sync.exe`；未执行安装器，未改已安装启动器。包仍带开发源码的 1.8.3 版本，不能作为新正式版本分发。
- 本机不能创建符号链接，相关实际创建分支跳过，拷贝回退已验证。真实链接共享、配置覆盖回收站、真实账号／快捷键／登录项／语言重新打开／系统主题变化／高 DPI、真实更新及安装后重开未验证。Mac 本机构建未执行。Windows 原生侧栏只完成只读调查，未写空归档记录，仍需单独授权。
- 测试期间发现并修正：符号链接 API BOOLEAN 声明、趋势接收新鲜结果时尚无观察时间、WPF 共享画刷冻结、关闭更新进度窗时的重入、测试夹具误触发错误框等。最终结果不以早期失败运行代替。

## Windows macOS 1.7.16 同步待验收（2026-10-30）

- dev 已 pull --ff-only，基线 5ec0ae1；沿用 feature/windows-sync-macos-1.7.16，保留并继续既有修改。
- 已接入：即时保存、本机代理检测、用量提醒与推荐、上次用量保留、账号操作/排序/最近使用/详情、快捷键、设置导入、项目本地交接。
- 主题仅评估，见 WINDOWS-THEME-PLAN.md，尚未实现。
- 检查：build.ps1 -Preview 包含编译、LauncherTests 350 项、--self-test 245 项；最终回归结果以本次报告为准。第 1 项单独通过；后续功能迭代运行累计检查，并非每项独立提交或独立验收。
- 已补检查：严格回环解析、导入格式和大小、提醒去重/重启/重新启用、最近使用持久化、未运行记录、交接追加/去重/硬链接/非 UTF-8/超限/非普通文件、目录统计取消。
- 离屏预览已检查账号、实例、设置数据与存储、通知和项目页；合成预览不代表真实交互验收。
- 未验证：真实 GUI 点击、写入失败回退弹窗、代理真实环境与确认期间状态变化、全局快捷键冲突、真实 PID 激活、详情关闭竞态、剪贴板交接全流程、非当前用户/符号链接/并发替换攻击的完整测试矩阵、高 DPI。未运行安装测试脚本（会安装/操作程序），仅更新其编译源列表。
- 2026-10-30 用户授权提交并合并到本地 dev；不推送、不合并 main、不发布。上述 GUI 与安全测试缺口仍保留，合并不代表发布验收通过。

## macOS 1.7.17 已发布（2026-10-30，macos-v1.7.17）

- `scripts/publish-macos.sh` 退出 0：标签 macos-v1.7.17，目标 `3ec4b20`，已转正式并为 Latest（上一版 Latest 为 macos-v1.7.16）。附件 `ClaudeLauncher-1.7.17.dmg` 2283969 字节，SHA-256 `7b351bbc7bc229287b73437cd63bfb720e9e556fb4ad6fa8e8b994b83587fd15`；带入已签名的 `ClaudeLauncherSetup-1.8.3.exe`（2823828 字节）与 latest-windows.json，不重签。草稿附件经 API 逐字节核对，latest/download 复核通过。
- Windows 交接：[HANDOFF-windows-1.7.17.md](HANDOFF-windows-1.7.17.md)。
- 未验证：1.7.16 → 1.7.17 软件内更新；/Applications 中的日常版本尚未更新。

## macOS 1.7.17 发布准备（2026-10-30，dev）

- 内容：同步到账号（多选账号、兼容 Claude 4.4212.0）、用量读取稳定性与歧义收紧、账号配置同步（含链接模式）、用量趋势、登录启动开关、英文界面，以及 Astra 审查的 7 项修复（更新任务隔离、重开失败回滚、发布复核区分下载失败、日志存储防链接与写入失败提示、文档同步）。发布说明 [RELEASE-macos-1.7.17.md](RELEASE-macos-1.7.17.md)，使用说明已同步。
- 版本 1.7.17 / build 24。windows/ 与 origin/main 一致，Windows 安装包沿用 1.8.3。
- 未验证：见下方各节“未验证”项（真实联网更新与安装重开、设置下拉框本身、登录项注册、全局快捷键、交接与账号详情弹窗、Windows）。

## 审查问题修复（2026-10-30，dev，未发布，macOS）

- 第 7 条：README 的 Windows 当前发布版按最新发布记录改为 1.8.3；开发说明改为固定 GitHub Releases、默认关闭、开启后每次启动一次及手动检查，补齐两份离线脚本运行方式。SPEC 的恢复默认统一为确认后立即保存，禁止复制官方图标。已检查 `src/`、`scripts/`、`resources/`、`windows/`，没有 `UPDATE_BASE_URL`／`ClaudeLauncherUpdateBaseURL` 运行时代码残留；历史发布报告未改。
- 第 6 条：`saveLogs` 返回保存结果；追加失败保留内存记录，清空先写入空列表再清内存，失败则保留原列表。新增离屏 `TestLogWriteFailures`，缺失目录／只读目录下追加、清空失败保留记录，非递归提示只出现一次，以及正常清空写盘均通过；固定证书构建、自检、UI 自检通过。
- 第 5 条：日志初始化与读写逐级拒绝目录链接，使用 `openat`／`O_NOFOLLOW`；文件须为当前用户普通文件、单链接、≤16 MiB，0600 原子写入。一次性状态提示与日志页失败标记不再进入日志递归。新增 `TestLogStorage`，覆盖目录／上级链接、文件链接、硬链接目标不变、缺失文件、正常读写及大小限制。固定证书构建与自检通过；首轮测试发现 Foundation 标准化会改写 `/private/var`，改用逐组件校验后通过。
- 第 4 条：开始／取消更新递增任务编号，下载进度与结果、校验完成、延迟安装均拒绝过期任务。新增离屏 `TestUpdateGeneration`，模拟 A 取消、B 开始后 A 的失败、成功和安装回调晚到，验证 B 的窗口与进度不变且仅删除 A 的临时文件；固定证书构建、自检、UI 自检通过。未发网络请求或启动安装器。
- 第 3 条：发布后的三处附件复核分离下载失败与内容不符；下载失败保留发布、提示“待复核”并返回 2。新增 `scripts/test-release-verification.sh`，三类附件各覆盖超时、正确内容、错误内容，共 9 个离线场景；不实际发布。
- 第 2 条：更新辅助脚本检查 `open`，失败即恢复旧版并以新增退出码 6 退出。新增 `scripts/test-update-helper.sh`，临时签名夹具的替换失败、签名失败、open 失败、正常重开四种情况均通过；没有真正打开应用。
- 第 1 条：用量预算耗尽的例外限制为单窗口、单 Code 页面、URL 未变化、唯一完整结果，并拒绝尚有未遍历兄弟分支的情况；保留倒序遍历和长对话兼容。`TestUsageInterface` 新增同页冲突按钮＋2001 子节点、首窗口超预算＋第二窗口反例。固定证书 `scripts/build.sh`（含 `--self-test`）通过。
- 最终验证：`SIGN_IDENTITY='ClaudeLauncher Local Signing' /bin/zsh scripts/build.sh` 退出 0，16 组自检全部 PASS，无编译警告，通用二进制含 x86_64／arm64，证书未变；`build/Claude 启动器.app/Contents/MacOS/ClaudeLauncher --ui-self-test <随机临时目录>` 退出 0，新增 2 组测试和原有原生控件验收全部 PASS，生成 11 张离屏截图（其中 2 张深色）。两份 zsh 测试脚本重复运行仍分别 4/4、9/9 PASS；5 份相关 shell 脚本语法检查、严格签名验证及 `git diff --check` 均通过。完整输出保存在本机 `build/review-fixes-20261030/RESULTS.txt`；构建、自检、离屏控件验证与真实 GUI 实测分开记录。
- 本轮只使用合成数据；真实 Claude 界面读取、真实账号操作与 Windows 未验证，也未发布或安装到 `/Applications`。
- 未验证：真实网络更新／正式发布、真实安装后 LaunchServices 重开、人工 GUI 交互及新增提示的视觉排版。替身只验证 `open` 退出状态，无法证明应用启动后的健康状态；本轮无未完成修复项。首次日志自检的临时目录路径问题修正后复测通过，失败输出另存 `build-5-initial-failure.log` 与 `build-5-fixture-failure.log`。

## 新版 Claude 兼容、账号配置同步、用量趋势（2026-10-30，dev，未发布，macOS）

- 本机 Claude 已更新到 4.4212.0。用户在账号 02 侧栏确认 10-28 写入的空归档项目分组仍显示，“同步到账号”放行 4.29.0 与 4.4212.0（其他版本仍拒绝）。本轮没有对真实账号做新的侧栏写入。
- 用量读取：1.7.16 在账号 01（当前长对话所在账号）显示“界面读取未完成”。改为子节点倒序遍历，预算耗尽但已有唯一完整核验控件且页面未变时保留结果；新增长对话与页面切换的合成测试。开发版（固定证书，辅助功能授权沿用）两次启动均读出 01 的 5 小时与周用量，02 同样正常。
- 账号配置同步（账号页“同步配置…”）与用量趋势（实例页“用量趋势”）按 SPEC 新节实现，新增 `ConfigSync.m`、`UsageTrend.m` 及自检。
- GUI 实测（开发版，退出正式版期间两个 Claude 账号均未受影响）：01 用量读取；用量趋势弹窗（发现系统深色外观下配色不清、最新点贴边，已改为自带浅色底板并加右侧留白，复测正常）；同步配置两步弹窗，预览出 02 缺少 CLAUDE.md、RTK.md、settings.json 与 6 个 skills，当时点了取消；随后经用户同意，用开发版 GUI 把这 9 项从 01 同步到 02（结果“新增 9 项，替换 0 项，跳过 0 项”），核对三个文件与来源逐字节一致、6 个 skills 为指向原位置的链接、无临时文件残留，02 的 `.claude.json` 修改时间未变；通过偏好切到深色主题＋English 后重启，实例、账号、项目、日志页与设置六个分页均正常显示。测试后主题和语言已还原，正式版 1.7.16 已重新打开。
- 配置同步链接模式（用户要求“后续也能同步”）：默认以链接方式同步，目标放指向来源的符号链接；覆盖时“相同”的拷贝也改成链接；来源本身是链接（skills）或目标已链接时显示“已链接”。GUI 实测：用开发版把 02 的 CLAUDE.md、RTK.md、settings.json 由拷贝改成指向 `~/.claude` 的链接（结果“替换 3 项”），链接可读，旧拷贝移到废纸篓。
- 验证：`scripts/build.sh`（含 `--self-test`，新增 TestConfigSync、TestUsageTrend 及用量读取测试）、`--ui-self-test` 通过。
- 未验证：设置里的主题／语言下拉框本身（后台模式无法打开弹出菜单，全屏授权未获回应，改用写偏好后重启）；登录启动开关（会改系统登录项，未操作）；全局快捷键；导入设置对话框；项目与账号“···”菜单内的交接对话框和账号详情（同为弹出菜单）；用量提醒的实际触发；02 新开 Code 会话后是否加载这些配置；在 4.4212.0 上新写入侧栏记录（需先正常退出目标账号）。Windows 未改。

## 登录启动开关、英文界面（2026-10-30，dev，未发布，macOS）

- 登录时启动：设置页“管理登录启动…”按钮和确认弹窗改为开关，点击即注册／注销登录项；等待系统批准时打开登录项设置，开发副本仍提示并拒绝。macOS 12 保留系统设置入口。
- 界面语言：设置 → 外观新增“界面语言”（简体中文／English，`language` 默认 0）。界面文字统一经 `L()` 查 `resources/i18n/english.strings`（约 690 条）；切换后提示立即重新打开启动器（等进程退出后 `open` 同一应用包），不影响 Claude。日志级别／实例仍按中文代码保存、显示时翻译，日志级别关键词兼容英文。交接规则与交接指令随界面语言。
- 验证：`scripts/build.sh`（含 `--self-test`，新增 TestLocalization）、`--ui-self-test` 通过；英文离屏截图检查实例、账号、项目、日志、设置常规页，已缩短溢出文案。
- 未验证：GUI 实际操作（开关注册登录项、切换语言并重新打开、各弹窗英文排版、设置其他分类页英文排版）；Windows 未实现英文界面。

## macOS 1.7.16 已发布（2026-10-30，macos-v1.7.16）

- `scripts/publish-macos.sh` 退出 0：标签 macos-v1.7.16，目标 `03b6125`，已转正式并为 Latest（上一版 Latest 为 windows-v1.8.3）。附件 `ClaudeLauncher-1.7.16.dmg` 2308751 字节，SHA-256 `4ad880eec6349208eded2470d072559e9d84373863901725b5172263fd7b2fa7`；`latest-macos.json`；从 windows-v1.8.3 带入并核对的 Windows 清单与 `ClaudeLauncherSetup-1.8.3.exe`。草稿附件经 API 核对，latest/download 已复核。
- 未验证：1.7.15 → 1.7.16 软件内更新；/Applications 中的日常版本尚未更新。

## macOS 1.7.16 发布准备（2026-10-30，dev）

- 合并 origin/main（Windows 1.8.3）。windows/ 取 origin/main 已验证状态：dev 上未编译的 Windows 改动（设置即时保存、启动前网络检测与回环地址修正）未进入 main，交给 Windows 端按 e2f19f6、425a16e、8a569f7 移植。下方各节中的 Windows 部分因此不在 main。
- 版本 1.7.16 / build 23，发布说明 [RELEASE-macos-1.7.16.md](RELEASE-macos-1.7.16.md)。固定证书构建、`--self-test`、`--ui-self-test` 通过。
- 未验证：GUI 实际操作（见下方各节）。

## 新提交核验问题修正（2026-10-29，dev，未发布）

依据 `build/review-20261029/REVIEW.txt` 的 4 项：
- P1 用量提醒把 Code 用户名写入持久日志：提醒文本、状态栏与日志改为只用账号编号。UI 自检用合成别名断言日志与状态栏不含名称。
- P2 交接规则未拒绝硬链接：`lstat` 与打开后的 `fstat` 均要求链接数为 1；TestHandoff 新增硬链接拒绝。
- P2 用量提醒去重不可靠：改为按账号持久保存提醒时的重置说明（`usageAlertState`），观察到低于阈值才重新启用；重启后不重复，跨周相同文本在观察到回落后会再次提醒。UI 自检覆盖抑制、重启保留、回落重启用、相同文本再次提醒、文本变化提醒。
- P2 Windows 回环探测固定连 127.0.0.1：新增 `LoopbackAddress` 严格解析并连接实际配置地址，LauncherTests 覆盖 127.0.0.2／[::1]／localhost／非回环。
- 验证：`scripts/build.sh`（含 `--self-test`）、`--ui-self-test` 通过。未验证：Windows 编译与测试；GUI 实际操作。

## 本地交接（2026-10-29，dev，未发布，macOS）

- 用户最初要求脚本在客户端自动发消息完成交接；因违反 AGENTS.md“不得通过官方界面间接触发查询”且有无人值守切换账号风险，用户选择推荐方案：启动器只准备，消息由用户发送。
- 项目“···”菜单新增：写入交接规则到 CLAUDE.md（只追加、带标记、确认后写入）、复制“写交接文档”指令、交接给其他账号（复用打开流程，默认推荐用量最低的账号，复制接手指令）。项目行显示 HANDOFF.md 更新时间；用量提醒附带上次账号项目的交接状态。
- 验证：`scripts/build.sh`（含 `--self-test`，新增 TestHandoff：创建、去重、保留原内容、拒绝链接与非 UTF-8、时间文本）、`--ui-self-test` 通过；项目页离屏截图（含“交接 12 分钟前”）已查看。
- 未验证：GUI 中三个菜单项和交接对话框的实际操作、真实项目 CLAUDE.md 写入、AI 是否按规则维护 HANDOFF.md；Windows 未实现。

## 用量提醒、快捷键、代理软件识别、导入设置、深色主题（2026-10-29，dev，未发布，macOS）

- 用量提醒：`usageAlert`（默认 80%），当前读取到的五小时用量达阈值时提示并推荐观察到用量最低的账号，实例页“切换到账号 NN”按钮；每账号每重置周期提醒一次。
- 快捷键：“账号”菜单 ⌘1～⌘0（只打开已有账号）；`globalHotkeys` 全局 ⌃⌥1～⌃⌥0（Carbon，默认关）。
- 网络环境检测：列出正在运行的代理软件；无可用代理时默认按钮改为“取消”（Windows 同步此项，代理软件识别仅 macOS）。
- 设置：导入（version 1，逐项校验、确认变更后生效）；主题跟随系统／浅色（默认）／深色，深色调色板由明度翻转生成，插画降为 30%。
- 验证：`scripts/build.sh`（含 `--self-test`：导入校验、代理软件识别、推荐账号）与 `--ui-self-test`（用量提醒与去重、两张深色离屏截图、深色调色板断言）通过；浅色设置页与深色实例／外观页截图已查看。`--proxy-check` 本机识别到 Clash Verge。
- 未验证：真实 GUI 中全局快捷键注册与触发、导入对话框、用量提醒在真实读取时的触发、深色模式下所有页面（仅看了实例页和外观页）与系统切换时的即时刷新；Windows 未编译。

## 账号页完善与文案修正（2026-10-29，dev，未发布）

- macOS 账号表：“登录身份 · 不读取”改为显示 Code 用户名，去掉重复的“对应实例”列；每行加“创建／启动／打开”按钮，复用实例卡片的流程；“最近使用”优先使用启动器自己记录的启动／切换时间（`accountLastUsed`）；新增按编号／最近使用／状态排序（`accountSort`）；“···”新增“查看账号详情…”，目录大小在后台计算。
- Windows：本地使用帮助中“编辑后保存／撤销”的过时描述改为即时保存。
- 验证：`scripts/build.sh`（含 `--self-test`）、`--ui-self-test`（新增默认排序、最近使用排序与持久化、状态排序、记录校验断言）通过，账号页离屏截图已查看。离屏测试不调用 refresh，截图中运行中账号的行按钮仍显示“启动”，正式运行时与卡片一致。
- 未验证：GUI 中实际点击行按钮、详情对话框与目录大小计算、真实账号的 Code 用户名列；Windows 未编译。

## 启动前网络环境检测（2026-10-29，dev，未发布）

- 用户要求：点启动后先检测电脑网络环境，显示结果，确认后再启动。用户选择只做本地检测（不查公网 IP／地区，不新增网络入口），两端都做，每次启动新实例都检测。规则见 SPEC「启动与激活」。
- macOS：`src/ProxyCheck.m`，构建新增系统 SystemConfiguration.framework。`scripts/build.sh`（含 `--self-test`，新增 TestProxyCheck）通过；`--proxy-check` 在本机实测输出 HTTP／HTTPS／SOCKS 127.0.0.1:7897 可连接，与 `scutil --proxy` 一致。
- Windows：`src/ProxyCheck.cs`，接入 `CheckAndOpen`，`LauncherTests` 新增解析测试，csproj 与构建脚本已加入源文件。
- 未验证：Windows 未编译、未运行测试（本机无 .NET 工具链）；两端检测对话框的 GUI 实际点击、无代理与 TUN 模式的真实环境未验证。

## 系统设置即时保存（2026-10-29，dev，未发布）

- 用户要求：去掉“保存设置”与“撤销更改”按钮，每次切换／选择立即保存并生效；被拒绝（更新进行中改联网开关）或写入失败时弹出提示，控件回到已保存值。“恢复默认…”确认后立即保存。退出前不再有未保存提示，更新检查不再判断未保存设置。macOS 与 Windows 同步，SPEC、使用说明已更新。
- macOS 自检：`scripts/build.sh`（含 `--self-test`）、`--ui-self-test` 通过，设置页离屏截图已查看。
- Claude 退出后界面用量保留：账号无主进程时卡片显示该账号最后保存的观察值与原时间，标“Claude 未运行 · 上次记录”，不再变成“尚未观察到”。`--ui-self-test` 新增断言通过。Windows 尚无界面用量，不涉及。
- 未验证：Windows 未在本机编译或运行 LauncherTests（本机无 .NET 工具链）；两端 GUI 实际点击未验证。
## Windows 1.8.3 已发布（2026-10-29，windows-v1.8.3）

- 内容：客户机关闭 UAC（普通命令行为 High Mandatory Level），启动器与 Claude 新建文件所有者为 BUILTIN\Administrators，01、02 均报“存储项不属于当前用户”。所有者校验改为接受当前用户或启动器令牌默认所有者（`d1fda96`），SPEC 同步；发布说明 [RELEASE-windows-1.8.3.md](RELEASE-windows-1.8.3.md)。用户确认“发布 1.8.3”后：版本改为 1.8.3（`ccb8cd2`），build 通过（LauncherTests 315、自检 245），`-DryRun` 通过，推送 dev 并把 main 快进到 `ccb8cd2`。
- 标签 windows-v1.8.3，目标 `ccb8cd2`，已转正式并为 Latest（上一版 Latest 为 windows-v1.8.2）。附件：`ClaudeLauncherSetup-1.8.3.exe` 2823828 字节，SHA-256 `2b3149f5e74df72b4091544eeb2f166ea03e912316548172e921a34506b332c9`；`latest-windows.json`；从 windows-v1.8.2 带入的 `ClaudeLauncher-1.7.15.dmg` 与 `latest-macos.json`。
- 复核：草稿附件经 GitHub API 核对一致；GitHub latest/download 四个文件均为新版本。本机自建更新服务未运行，两份自建清单不可达，脚本按设计保留发布并以状态 2 退出。
- 未验证：客户机（关闭 UAC）上 01、02 实际启动；1.8.2 → 1.8.3 软件内更新过程。

## Windows 1.8.2 已发布（2026-10-29，windows-v1.8.2）

- 内容：手动展开官方用量弹窗时读取五小时与每周（D3，见下节），发布说明 [RELEASE-windows-1.8.2.md](RELEASE-windows-1.8.2.md)。用户确认“提交发布 1.8.2”后：feature/windows-usage-popup 提交（`3884ec0`）并合并到 dev，版本改为 1.8.2（`08ba175`），build 通过（LauncherTests 315、自检 244），`-DryRun` 通过，推送 dev 并把 main 快进到 `08ba175`。
- 标签 windows-v1.8.2，目标 `08ba175`，已转正式并为 Latest（上一版 Latest 为 windows-v1.8.1）。附件：`ClaudeLauncherSetup-1.8.2.exe` 2823667 字节，SHA-256 `504189973c721ad78f2ad8679f74080bc98c9e5ab7150231ffe3aafe71770824`；`latest-windows.json`；从 windows-v1.8.1 带入的 `ClaudeLauncher-1.7.15.dmg` 与 `latest-macos.json`。
- 复核：草稿附件经 GitHub API 核对一致；GitHub latest/download 四个文件均为新版本。本机自建更新服务仍未运行，两份自建清单不可达，脚本按设计保留发布并以状态 2 退出（本地 `updates/public` 已切换到 1.8.2）。
- 未验证：1.8.1 → 1.8.2 软件内更新的实际过程；安装后启动器界面中的弹窗读取；多账号同时运行。

## Windows 用量：手动展开弹窗时读取（D3）（2026-10-29，已随 Windows 1.8.2 发布）

- 起因：用户反馈 1.8.1 只显示周额度。只读核对：当时官方按钮本身显示「用量：每周 · 所有模型：…」（五小时窗口尚未开始，之后实测改为「用量：5 小时限额的 …」），而 Windows 版不读弹窗面板。用户授权 D3。
- 面板结构实测（用户手动展开）：Code 页内 Window「用量」→ 链接 `https://claude.ai/settings/usage` → Text「5 小时限额」「HH:MM 重置」+ ProgressBar「5 小时限额」（0～100），每周同理。展开通知实测：用户每次展开／关闭，按钮都发出 ExpandCollapseState 属性变化（1／0），与轮询对照一致。
- 实现：`Usage.cs` 面板解析（官方链接核实后才读文字与进度；只认五小时与“每周 · 所有模型”；与按钮同项一致才采用；重复、多面板、越界、无按钮均不采用）与 `PopupWatch`（只注册 ExpandCollapseState 通知；同一次展开只采集一次；Claude 在前台、按钮在官方 Code 页才回调）；`LauncherUI` 按身份注册／注销通知，回调 200 ms 后只读该账号，忙碌时排队。
- 自检：`--self-test` 244 项（新增 9 项：面板两项、与按钮不一致、非官方链接、重复指标、多面板、模型专属与上下文、无按钮、越界进度、展开去重）；LauncherTests 315 项。
- 真机（账号 01，用启动器自身代码的测试程序）：用户手动展开弹窗 → 收到通知 → 读取结果「界面已读取；5小时=已观察；每周=已观察」。`--usage-interface-check`（弹窗关闭）读到「5小时=已观察」。
- 隐私问题记录：调查面板结构时，临时诊断程序跳过了列表与输入框，但本版 Claude 的聊天消息不在列表中，又一次把本会话的几句正文（数字打码）输出到本机会话里；未保存、未发送。正式代码只在官方链接核实后的弹窗内读文字。
- 未验证：启动器 GUI 中整条流程（安装版正在运行）；多账号同时运行；Claude 不在前台时的展开（按规则不采集）。

## Windows 1.8.1 已发布（2026-10-29，windows-v1.8.1）

- 内容：本地界面用量（见下节），发布说明 [RELEASE-windows-1.8.1.md](RELEASE-windows-1.8.1.md)。用户确认“提交发布”后：feature/windows-usage 提交并合并到 dev，版本改为 1.8.1（`30aba6e`），`-DryRun` 通过，推送 dev 并把 main 快进到 `30aba6e`。
- 标签 windows-v1.8.1，目标 `30aba6e`，已转正式并为 Latest（上一版 Latest 为 windows-v1.8.0）。附件：`ClaudeLauncherSetup-1.8.1.exe` 2819973 字节，SHA-256 `fc8147d11917fd9a6fa32fe0688cda1cb07580cc90b8218e204a1620da72cfde`；`latest-windows.json`；从 windows-v1.8.0 带入并验签核对的 `ClaudeLauncher-1.7.15.dmg` 与 `latest-macos.json`。
- 复核：草稿附件经 GitHub API 核对一致；GitHub latest/download 四个文件第一轮即为新版本。本机自建更新服务仍未运行，两份自建清单不可达，脚本按设计保留发布并以状态 2 退出（本地 `updates/public` 已切换到 1.8.1）。
- 未验证：1.8.0 → 1.8.1 软件内更新的实际过程；安装后启动器界面中的用量读取与显示（见下节未验证项）。

## Windows 本地界面用量（2026-10-29，feature/windows-usage，已随 1.8.1 发布）

- 原因：1.8.0 及以前 Windows 版没有用量代码，设置页只显示“Windows 尚未接入”，卡片显示“未接入”。用户本轮授权 D1（只读 UIA 调查），D2 组织指纹不做，D3 展开事件未授权。
- D1 实测（账号 01）：首次连接后约 2.5 秒网页树可读；Code 页 Document 的 `ValuePattern` 给出地址；用量按钮为可展开 Button，`Name` 格式与 macOS 相同（实测周格式）。详见 [USAGE-RESEARCH-WINDOWS.md](USAGE-RESEARCH-WINDOWS.md) 顶部结果，含诊断程序输出了几句本会话正文的问题记录。
- 实现（SPEC「本地界面用量」[Windows]）：新增 `windows/src/Usage.cs`（按钮解析、Code 地址校验、有界遍历、合并、观察记录读写、`--usage-interface-check`），实例卡片两行百分比／进度条／观察时间／状态说明，「外观」新增「显示本地界面用量」开关（默认开）。只在实例页激活窗口、切到实例页或点击时读取一次；无定时器、无事件订阅；不解析展开面板。归属用编号 + PID + 进程启动时间 + 目录，无组织指纹，悬停提示说明限制。
- 自检：LauncherTests 315 项（新增卡片显示、关闭开关清空并删除记录）；`--self-test` 235 项（新增 25 项：两种中文格式与英文五小时格式、越界／上下文／模型专属排除、地址校验、非官方页／页外按钮／正文／嵌套网页／多按钮／超 40 层／预算耗尽、合并保留原时间与身份变化、记录往返与损坏丢弃）；`test-install.ps1` 3 个场景通过；离屏预览检查实例页与外观设置布局。
- 真机：`--usage-interface-check` 对账号 01 读到 `界面已读取；5小时=无；每周=已观察`，400～500 ms。
- 未验证：启动器 GUI 中的实际读取与卡片显示（本机正在运行已安装的 1.8.0，开发版无法同时打开）；五小时格式在 Windows 上的实测（本次五小时窗口未开始）；多账号同时运行；Claude 无响应时的超时路径；英文界面。

## Windows 1.8.0 已发布（2026-10-29，windows-v1.8.0）

- 用户确认后推送 dev、main（快进到 `3b73fa5`），运行加固后的 `publish-release.ps1` 只发布 Windows：标签 windows-v1.8.0，目标 `3b73fa5`，已转正式并为 Latest（上一版 Latest 为 macos-v1.7.15）。
- 附件：`ClaudeLauncherSetup-1.8.0.exe` 2810784 字节，SHA-256 `51e62f15e0ca3540a042c3e5efd4af702468d29b88e5fb53b80c0f6dab9b5d33`；`latest-windows.json`（1.8.0，共用密钥签名）；从 macos-v1.7.15 原样带入并验签核对的 `ClaudeLauncher-1.7.15.dmg`（1984327 字节）与 `latest-macos.json`，未重签。
- 复核：草稿附件经 GitHub API 下载逐字节核对通过；GitHub latest/download 四个文件与本地一致；另用 1.8.0 客户端自身的白名单下载路径取得并验签清单、Setup 哈希一致。
- 自建服务：本地 `updates/public` 已切换到 1.8.0（`latest-windows.json`、兼容 `latest.json` 与安装包就位），但本机更新服务（8080）未运行，公网地址连接被关闭，脚本按设计保留发布并以状态 2 退出。本轮未启动服务；服务恢复后需复核一次。1.7.3 客户端同时查自建与 GitHub 取较高版本，1.7.2 及更早在自建失败时回退 GitHub，因此仍可从 GitHub 获得 1.8.0（未实测）。
- 未验证：C1～C3 的桌面 GUI；1.7.3 → 1.8.0 软件内更新的实际过程；自建服务恢复后的复核；回滚与缓存超时分支（本次未触发）。

## Windows 1.8.0 发布准备（2026-10-29，dev）

- dev 依次快进到 C1～C5（`392db6b`），再合并 origin/main（macOS 1.7.15，无冲突）。版本改为 1.8.0（程序集 1.8.0.0）：`Updates.cs`、`installer/ClaudeLauncher.iss`、windows/README、使用说明；发布说明 [RELEASE-windows-1.8.0.md](RELEASE-windows-1.8.0.md)。
- 版本递增暴露 `tests/UpdateTests.cs` 把 1.8.0 写死为“更高版本”，已改为相对当前版本构造。
- 自检：LauncherTests 310 项、`--self-test` 210 项；`test-install.ps1` 成功／回滚／篡改 3 个场景通过；`publish-release.ps1 -DryRun` 使用正式发布私钥（仅内存解密）31 秒通过：私钥与客户端公钥一致，windows-v1.8.0 尚不存在，从 Latest `macos-v1.7.15` 带入 macOS 清单并验签、DMG 1984327 字节哈希一致，三份清单签名并本地验签。演练 Setup 2810807 字节、SHA-256 `88c45065cb0b2866b6f3bd67513d89f9a7053b740a878da016520ba18b92f8c7`（正式发布会重新构建，以发布记录为准）。
- 未验证：C1～C3 的桌面 GUI；真实发布路径（草稿 API 核对、转正式、缓存等待、回滚）；客户端 1.7.3 → 1.8.0 软件内更新（1.7.3 仍会先读自建服务，过渡期发布脚本同步自建）。
- 推送与正式发布结果见上节。

## Windows 发布脚本加固（2026-10-29，feature/windows-publish-hardening，未发布）

- `windows/scripts/publish-release.ps1` 按 `scripts/publish-macos.sh` 加固：上传后经 GitHub API 下载草稿附件核对清单与哈希（不经 latest/download），不符停在草稿，原 Latest 与自建服务不变；转正式前记下上一版 Latest；只有内容确认不符才回滚（恢复自建清单、改回草稿、显式恢复上一版 Latest）；latest/download 最多等 10 分钟，仅缓存未更新或自建服务暂时不可达时保留发布、列出未完成项并以状态 2 退出。`-DryRun` 遇同名 Release 只警告。过渡期仍同步自建服务。
- 验证：PowerShell 语法解析通过；`-DryRun`（一次性测试密钥，用后删除）38 秒通过：构建 Setup（含自动检查与自检）、从当前 Latest `macos-v1.7.15` 带入 macOS 清单并验签、DMG 1984327 字节哈希一致、三份清单签名与本地验签；测试签名的暂存目录已删除。
- 未验证：草稿上传、API 核对、转正式、等待缓存、回滚与状态 2 分支均需真实发布才能执行。

## Windows 本地界面用量调查报告（2026-10-29，feature/windows-usage-research，仅文档）

- 按交接 C4 只写调查报告 [USAGE-RESEARCH-WINDOWS.md](USAGE-RESEARCH-WINDOWS.md)，没有写代码。覆盖 Mac 踩过的 a～e（网页辅助功能树默认关闭、多账号按 PID 归属、两种 Code 页面、五小时重置后按钮改显示周额度、读取中不闪空与短超时），以及 Windows 上的 UIA 对应做法和需实测项。
- 待用户决定：D1 一次只读 UIA 调查；D2 是否需要组织指纹（涉及 DPAPI 保护的 Cookie，需单独授权）；D3 是否记录手动展开事件。
- 本轮没有用 UIA／MSAA 查询 Claude 窗口，没有读取 Cookies、`Local State` 或任何加密数据，没有启动或操作 Claude，没有联网。

## Windows 设置页分段布局（2026-10-29，feature/windows-settings-layout，基于 feature/windows-account-names，对应 macOS 1.7.14，未发布）

- 系统设置改为顶部分段标签（常规／启动行为／外观／数据与存储／通知／关于）+ 小标题分组的白色圆角卡片行（60 px：图标、标题、说明，右侧开关／下拉／按钮／只读值）+ 信息提示框；内容超出时在面板内滚动。草稿、保存、撤销、恢复默认与退出前提示行为不变；“显示本地界面用量”以只读值“Windows 尚未接入”展示。
- 自检：`build.ps1 -Preview` 通过，LauncherTests 310 项、`--self-test` 210 项；六个分类离屏图已人工查看，首轮发现的居中、偏移、换行压线、标签贴边已修正。
- 未验证：GUI 中的标签切换、滚动、键盘操作、高 DPI 显示。

## Windows 账号默认用户名与实例卡片精简（2026-10-29，feature/windows-account-names，基于 feature/windows-log-persist，对应 macOS 1.7.13，未发布）

- 按 AGENTS「账号显示名例外」与 SPEC：无别名时显示本地 Claude Code 用户名“用户名 · NN”，01 读 `%USERPROFILE%\.claude.json`，02～10 读数据目录（`%APPDATA%` 与 MSIX 虚拟化两处候选）下的 `ClaudeCodeConfig\.claude.json`；只取 `oauthAccount.displayName`，按别名规则校验，文件须为当前用户所有的普通文件、≤32 MB；只在内存缓存并按修改时间与大小重读，不保存、不记录、不导出、不进诊断。搜索也匹配该用户名。
- 位置核对只读元数据：本机只有 01 的文件存在；02～10 无此文件（03 的 `ClaudeCodeConfig` 为空），位置按 macOS 规则推定，未实测。
- 实例卡片只显示名称（上）和运行状态（左下），目录与 Code 配置状态移到卡片悬停提示；限额区仍为“未接入”占位。
- 自检：`build.ps1 -Preview` 通过，LauncherTests 310 项、`--self-test` 210 项、离屏预览；测试与预览不读取真实 `.claude.json`。
- 未验证：真实启动器中的用户名显示（01 及使用 Code 后的 02～10）、卡片悬停提示。

## Windows 日志持久化与日志页改版（2026-10-29，feature/windows-log-persist，对应 macOS 1.7.11，未发布）

- 1.7.10 交接第 1～3 项已于本日推送 dev／main（`37b5573`），Windows 未发布新版本，Release 仍为 windows-v1.7.3。第 4 项（项目管理）未做；第 5、6 项未调查，未读写 Claude 目录、Cookies 或加密数据。
- 日志写入 `%LOCALAPPDATA%\Claude-MultiLauncher\launcher-log.json`（与 macOS 同格式，最新在前，原子替换），启动时读取，类型／级别／实例不符的记录丢弃；超上限删最旧并写回；清空需确认，只清此文件与内存；写入失败不弹窗、不递归记日志。
- 日志页：最近 7 天（默认）／24 小时／1 小时／5 分钟／本次运行／全部时间，与实例、级别、全文搜索组合；白色圆角下拉（时间框日历图标）、表头底色、级别色块；左右箭头 + 数字页码（首页、末页、当前 ±1，… 省略）；右侧“共 N 条日志 · 每页显示 10 条”／“匹配 X 条 / 共 N 条…”。新增的下拉样式同时用于账号筛选和设置选项。
- 自检：`build.ps1 -Preview` 通过，LauncherTests 302 项、`--self-test` 198 项、离屏预览。
- 未验证：GUI 中的下拉与键盘操作、真实重启／更新后日志保留、清空确认、导出对话框。

## Windows 账号页与日志页交互（2026-10-29，feature/windows-accounts-logs，基于 feature/windows-settings，未发布）

- 按 SPEC「账号与日志交互」[Windows]：账号按别名／编号／目录搜索，状态筛选（运行中／未运行／处理中／异常，扫描失败显示“未知”），铅笔设置 ≤24 字本地别名（`account-names.json`，损坏时停止写入、保留原文件），卡片与表格显示“别名 · NN”；复选框全选当前结果／中间态，“复制选中路径”只复制可见选择，筛选隐藏时清除。没有批量删除或批量启动；删除账号流程未改。
- 日志：本次运行／5 分钟／1 小时、实例、级别、全文搜索组合筛选，每页 10 条，上一页／下一页启停，空结果说明，内容只读可选并有全文提示；导出全部筛选结果（时间正序）；清空需确认，只清内存。
- 自检：`build.ps1 -Preview` 通过，LauncherTests 295 项、`--self-test` 189 项、离屏预览。
- 未验证：GUI 中的实际输入、别名对话框、剪贴板、导出对话框、清空确认、键盘操作。版本仍为 1.7.3。

## Windows 系统设置六分类（2026-10-29，feature/windows-settings，基于 feature/windows-update-boundary，未发布）

- 按 SPEC「系统设置」[Windows] 接通六个分类：草稿 → 保存 → 撤销 → 恢复默认（只填草稿），跨分类保留草稿，退出启动器前提示未保存（安装程序请求退出和更新交接不阻拦）。11 项保存在 `settings.json`，逐项白名单校验，单项异常只回落该项。
- 常规：关闭窗口继续运行／托盘图标；启动行为：HKCU Run 开机启动（单独确认、立即生效、仅正式安装路径、只删除指向本程序的值）、恢复上次页面（`last-page`）、默认页面、刷新间隔 1／3／5 秒、恢复最小化窗口；外观：水墨插画开关，本地界面用量只作说明；数据与存储：显示／复制数据目录、导出 version 1、打开诊断日志、日志上限；消息通知：底部提示条、系统提示音、测试；关于：版本、更新开关与检查、离线帮助、基础诊断。移除默认浏览器、默认打开方式、启动间隔等虚假选项。
- [Windows 差异] 刷新间隔默认 3 秒：实测一次 WMI 进程扫描约 280 ms（6 次：472／280／272／275／284／285 ms），1 秒默认开销过大。卸载程序不清理开机启动项（升级会先运行旧卸载程序），用户需在卸载前自行关闭。
- 自检：`build.ps1 -Preview` 通过，LauncherTests 269 项、`--self-test` 179 项、离屏预览三页 + 设置六分类。界面测试与预览使用合成设置和临时路径，不读写真实设置。
- 未验证：GUI 中的实际点击与键盘操作、窗口关闭／托盘显隐、退出前未保存提示、开机启动真实写入与登录后打开、恢复上次页面跨重启、提示音、文件对话框与剪贴板。版本仍为 1.7.3。

## Windows 更新网络边界（2026-10-29，feature/windows-update-boundary，未发布）

- 按 SPEC「网络边界」改造 Windows 客户端：移除自建来源、`BaseUrl`、取较高版本、启动 8 秒／24 小时自动检查与 `last-update-check`。只取本项目 GitHub `latest-windows.json` 与同 Release 的 Setup。
- 新增 `allowUpdates`（默认关闭，`%LOCALAPPDATA%\Claude-MultiLauncher\settings.json`，异常回落关闭）。系统设置“检查启动器更新”为草稿开关，点“保存设置”生效；开启后每次打开启动器检查一次 + 手动／托盘检查；未开启时不联网。有未保存设置时不开始更新，下载期间设置被改则安装前取消并删除临时文件。替换了虚假的“默认浏览器”行；其余设置项仍为占位，留给第 2 项。
- URL 校验集中到 `Updates.UrlAllowed`，在创建请求前执行；跳转只允许同仓库 Release 下载路径与两个 GitHub 附件主机，HTTPS／443／无用户信息；请求不带凭据、无 Cookie、不缓存。
- `publish-release.ps1` 仅把自建服务地址从 `Updates.BaseUrl` 移到脚本内常量，发布行为不变；`updates/` 与 `sync.py` 未改。版本仍为 1.7.3。
- 自检：`build.ps1 -Preview` 通过，LauncherTests 246 项、`--self-test` 169 项、离屏预览。真实只读复核：GitHub 清单与 Setup 的实际跳转链通过白名单，验签与哈希一致。
- 未验证：GUI 中开关保存、启动检查提示、未开启／未保存拦截、下载安装全流程；`test-install.ps1` 未运行（`--apply-update` 未改动）。

## macOS 1.7.15 已发布（2026-10-29，build 22）

- 发布目标 40e0842（含下方五小时重置修复，并合入 Windows 端推送的 1.7.10 同步提交；Mac 源码与 7ee8aeb 相同），main 与 dev 已同步推送。
- DMG 1984327 字节，SHA-256 `f8eda1a14c208c0c55c52e405a2f284ae7ab66a2a4a74932b49fe05c6e340a43`；固定证书不变，Windows 1.7.3 清单与 Setup 原样带入。草稿附件经 API 核对后转正式，latest/download 复核通过。
- 发布前 arm64／x86_64 `--self-test` 各 10 组、`--ui-self-test` 通过。真实展开弹窗时以新构建命令行读取：账号 01 读到五小时 0%（“从您发送第一条消息时开始计算”）与周 11%，账号 02 不受影响。
- 未验证：安装版经软件内更新到 1.7.15、启动器 GUI 中手动展开后卡片自动更新。未覆盖 /Applications。

## 五小时额度重置后用量读取修复（2026-10-29，已随 1.7.15 发布）

- 现象：五小时窗口重置后，即使手动点开官方用量弹窗，启动器仍显示旧的五小时值。原因：发第一条消息前，官方按钮改显示周额度（`用量：每周 · 所有模型：11%周三19:00 重置`），解析器与展开检测只认五小时格式；另外 Code 首页 `https://claude.ai/epitaxy`（未进入对话）被地址校验拒绝。
- 修复：识别周额度按钮（按钮关闭时只更新周值，五小时保留上次观察，不推算 0%）；展开该按钮同样触发一次读取，面板周值须与按钮一致；接受 Code 首页；只有周值的记录可保存恢复。英文周按钮格式未实测，暂不识别。
- 验证：arm64／x86_64 自检通过（新增空闲窗口、首页、按钮面板不一致、只有周值的持久化用例）；以启动器身份真机读取，停在 Code 首页的账号 01 由“未观察到 Code 用量页面”变为读到周值。未验证：手动展开后五小时值更新的 GUI 流程、安装版。
- Windows 交接更新为 [HANDOFF-windows-1.7.14.md](HANDOFF-windows-1.7.14.md)：Windows 已在本机执行 1.7.10 交接但未推送，新文档要求先同步、核对，再补 1.7.11～1.7.14 增量。

## macOS 1.7.14 已发布（2026-10-29，build 21）

- 发布目标 6af3e8e，main 与 dev 已同步并推送。系统设置页改版：顶部分段标签，各分类按小标题分组为卡片行（图标、标题、说明，右侧开关／选项／按钮）与信息提示；勾选框换为基于原生开关的棕色开关，保存／撤销／恢复默认行为不变。
- DMG 1979106 字节，SHA-256 `5686f896bf0a8a4671262bdca6eaf9ad3f9860b7767c982d4458ba52c3646a9b`；固定证书不变，Windows 1.7.3 清单与 Setup 原样带入。草稿附件经 API 核对后转正式，latest/download 复核通过。
- 发布前 `--self-test`、`--ui-self-test` 通过，六个设置分类与实例页离屏截图已人工查看。
- 未验证：安装版真机显示、软件内更新到 1.7.14。未覆盖 /Applications。原 dev 所在的 Codex 工作树（~/.codex/worktrees/usage-limits）改为分离 HEAD，目录保留。

## macOS 1.7.13 已发布（2026-10-29，build 20）

- 发布目标 4fa09e3，已推送 main。实例卡片去掉目录与 Code 配置标签，运行状态移到左下角，Code 配置状态和目录移入悬停提示；无别名时显示本地 `.claude.json` 的 `oauthAccount.displayName`（只读该字段，不联网、不访问钥匙串或 `config.json`）。
- DMG 1968472 字节，SHA-256 `b78f68f6d339c88555ac49c1c590da8302d215210543cf05358e121084b6d0c8`；固定证书不变，Windows 1.7.3 清单与 Setup 原样带入。草稿附件经 API 核对后转正式，latest/download 复核四个文件一致。
- 发布前 `--self-test`、`--ui-self-test` 通过，实例页离屏截图已人工查看；名称读取用合成文件测试，本机两个真实配置文件只核对到 displayName 非空（未输出内容）。
- 未验证：安装版真机显示用户名与卡片布局、软件内更新到 1.7.13。dev 分支未同步。未覆盖 /Applications。

## 发布脚本复核修复与 README 改版（2026-10-29）

- 1.7.12 首次发布暴露两个问题：脚本只等 30 秒 latest/download 缓存，复核失败即退回草稿；退回后 GitHub 自动把 Latest 落到 1.7.9，latest-macos.json 返回 404，用户短暂无法检查更新。
- `scripts/publish-macos.sh` 改为：上传后先经 API 下载草稿附件逐字节核对（不经缓存），不符则停在草稿、原 Latest 不变；转正式前记下上一版 Latest；latest/download 最多等 10 分钟。只有内容确认不符才回滚，并显式把上一版设回 Latest；仅缓存未更新则保留发布，提示稍后复核并以状态 2 退出。
- 验证：`zsh -n` 语法检查与 `--dry-run` 通过；转正式、等待和回滚分支需真实发布才能执行，尚未验证。
- README 按标准结构重写（简介、功能、安装、使用、隐私边界、隔离、开发、结构、文档索引），删除过时分支说明；首页截图换为 1.7.12 离屏渲染的实例页 `docs/assets/screenshot-macos.png`（合成数据）。`docs/assets/界面.png` 为 Windows 设计参考图，保留。

## macOS 1.7.12 已发布（2026-10-29，build 19）

- 发布目标 dd67388（含 1.7.11 之后的用量卡片精简、读取闪空与辅助功能超时修复），已推送 dev、main。DMG 1966328 字节，SHA-256 `5f4b7ea939742530eece9d67c6c3767654ef3114b621eb7f6262c87348b45b5f`；固定证书不变，Windows 1.7.3 清单与 Setup 原样带入。
- 发布前对发布构建运行 arm64／x86_64 各 10 组自检与原生控件自检，均通过。
- 首次发布时 GitHub latest/download 在 30 秒复核窗口内仍返回旧清单，脚本保守退回草稿；期间 latest 曾指向 1.7.9、latest-macos.json 返回 404。随后下载草稿四个附件，验证 macOS 清单签名、DMG SHA-256 与本地一致、Windows 两个文件与 1.7.11 逐字节相同，再恢复正式 Latest。约 30 秒后 latest/download 返回 1.7.12，四个文件均与已验签文件逐字节一致。
- 未验证：安装版经软件内更新到 1.7.12 后的启动、日志保留及用量卡片真机表现。未覆盖 /Applications。

## 用量卡片文字精简（2026-10-29，分支 feature/usage-card-labels，已随 1.7.12 发布）

- 按用户要求去掉读取成功时的“Claude 界面 · 非服务器查询”，时间去掉“读取于／上次显示”前缀，只显示时间；异常状态（如需辅助功能权限、Claude 未运行）仍在原位置显示。悬停说明保留，说明时间为本机观察时间。读取策略未改动。
- 验证：`--self-test` 10 组、`--ui-self-test` 通过；新增实例页离屏截图（共 9 张）已人工查看。真机未验证。
- 审查读取策略：全程本机（辅助功能读取官方已有控件 + 只读 Cookies 中 lastActiveOrg 指纹），无网络、无钥匙串（`UsageHistory.m` 不参与编译）。修复两处：①主动读取开始时不再清空卡片，读取期间保留当前值，完成后逐账号替换，避免点击实例页时闪成“—”；②所有辅助功能元素查询设 0.1 秒本机超时（原仅应用元素有，其他元素默认约 6 秒），展开弹窗回调在主线程运行，Claude 卡顿时启动器不再跟着卡住。arm64／x86_64 自检通过；两处均未在真机验证。
- 未改动、待用户决定：读取前对官方进程开启 `AXManualAccessibility`，该进程退出前一直开着，可能增加 Claude 资源占用。

## 多账号用量与手动展开记录修复（2026-10-28，1.7.11 / build 18，已发布）

- 独立分支 `codex/usage-account-readability`，基于含日志持久化的 dev 93e923b。账号 02 原因已定位并真机验证：Electron 网页辅助功能树未启用，只有原生窗口外壳。仅在当前官方 PID 的 AXManualAccessibility 明确为 false 时启用本机树；不改系统权限、不导航、不点击用量、不联网。首次树构建使用本次查看内最多 2.5 秒的准备预算，之后仍只按聚焦／点击读取。
- 真机分别读到账号 01 与 02 自己的五小时值；账号 02 没有继承账号 01 的周值。周额度隐藏时无新节点，账号 01 暂只能保留原观察值，不能宣称已解决新周额度来源。用户随后确认“手动展开时记录一次”。已接入单一展开通知，普通变更和收起不采集；同一次展开通知去重，按 PID 排队，读取前后继续核对归属。
- 用户另行授权本次两个账号各展开一次作真机测试。账号 01 在官方展开后、未返回启动器的情况下，周值从旧记录更新为官方当前值，账号 02 未被改动。账号 02 由用户自行展开后，两项自动记入对应卡片，账号 01 的数值和时间不变；记录后静置数分钟，两账号时间均未自行刷新。电脑工具无法按 PID 选中第二个同名官方应用，因此没有重复操作账号 01。
- 最终 1.7.11 固定签名 universal 构建通过；arm64／x86_64 各 10 组自检、独立偏好的原生控件自检与 8 张离屏渲染通过，自检禁止网络及 Application Support 写入。覆盖展开／收起／重复通知、非用量按钮拒绝、账号与 PID 隔离、缓存往返及各字段独立时间。GUI 正常退出旧测试版并启动最终构建后，两账号两项仍分别读取正确；未覆盖 /Applications。安装版经软件更新后的启动未在本轮测试。诊断字段未进入发布版本，固定签名与安装版一致。
- 已发布 macos-v1.7.11，目标 aa77165，源码合入并推送 dev、main。DMG 1965496 字节，SHA-256 `c0f340379ccac0eeb34dc55b929d2d9551052b0881927819abc9ae3db0e21b41`；固定证书不变，Windows 1.7.3 附件原样带入，两端清单验签与 GitHub latest/download 四份附件复核通过。开发构建已正常退出，恢复日常 /Applications 中的 1.7.10，交由用户软件内自动更新；未直接替换安装版。

## 日志持久化与日志页改版（2026-10-28，分支 feature/log-persist-ui，未发布）

- 问题：日志只在内存，更新重启后丢失。现写入 `~/Library/Application Support/Claude Launcher/launcher-log.json`（0600，原子写入），启动时读取并校验；清空、上限裁剪同步写回。仅处理启动器自己的数据。
- 日志页按用户参考图改版：白色圆角筛选框（日历图标、下拉箭头）、圆角表格面板与表头底色、40pt 行高与横向分隔线、信息／警告／错误色块、数字页码与左右箭头、右侧“共 N 条日志 · 每页显示 10 条”。保留原有实例／级别／搜索筛选、导出全部匹配结果、确认清空、全文复制与提示。时间筛选新增最近 7 天（默认）、最近 24 小时、全部时间，保留最近 5 分钟、1 小时和本次运行。
- 验证：`--self-test`（含日志文件往返与损坏行拒绝）与 `--ui-self-test`（含页码、写文件后重新读取）通过，离屏截图已人工查看。未验证：真实安装版经软件更新后日志保留（需发布后目视）。

## 按需读取用量（2026-10-28，macOS 1.7.10 / build 17，已发布）

- 用户要求降低读取频率：仅在实例管理页重新获得焦点、返回该页或在该页点击时读取一次。删除 Claude 辅助功能通知监听、5 秒轮询及定时器中的组织指纹核对。后台不采集；连续停留不会刷新时间。1 秒内重复激活／点击仍合并。
- 保留按账号／进程／组织指纹校验、最近观察记录、独立时间和无查询边界。原进程监控继续运行，账号进程退出／变化时隐藏旧值；只有下一次主动查看才重新核对用量归属。周字段当次不可读时保留最近观察，不能捕获后台短暂弹窗。
- 验证：固定签名未变，arm64／x86_64 各 10 组自检及独立偏好的原生控件自检通过；二进制无 AXObserver／钥匙串读取符号。真机聚焦、点击返回实例页、页内空白处点击均触发读取；静置 44 秒时间不变。官方弹窗由用户关闭后，页内点击刷新五小时观察时间，周限额保留原值和原时间。账号 02 未继承数据。工具未操作官方界面。
- 已发布 macos-v1.7.10，目标 06bae41，源码已合入并推送 dev、main。DMG 1928113 字节，SHA-256 `393a5cf02ca284151eb0b6cfc740db3b0583cce2f1c76c7fcd7ce4bac64d01a0`。固定证书不变，Windows 1.7.3 附件原样带入；两端清单验签、GitHub latest/download 两端清单及安装包复核全部通过。未安装或覆盖 /Applications；按用户要求通过软件更新交付。

## macOS 1.7.9 已发布（2026-10-28）

- 发布目标 bdb3599，已合入并推送 dev、main；macos-v1.7.9 为正式 Latest。DMG 1937483 字节，SHA-256 `d9e27cf6955b4e8104679d4ce3e972693723abc17550f53a97d6180dd5f57304`，固定签名不变。
- 发布脚本完成两端清单验签、Windows 1.7.3 原样带入及 GitHub latest/download 四份附件复核。
- 用户再次自行展开后，最终指纹修复版两项均与官方一致。正常退出并启动实际发布构建，五小时／周限额均恢复为“上次显示”，保留原观察时间，未运行账号没有串值。没有由工具点击官方界面或发送 Claude 请求；未替换 /Applications。
- 以下为 1.7.9 过程记录，保留当时结论；1.7.10 按用户新要求改为主动查看时读取。

## 本地界面用量与观察记录（2026-10-28，macOS 1.7.9 / build 16，发布前）

- 独立分支 `codex/passive-code-usage`：替换运行时历史读取，原 `UsageHistory.m` 不再编译；用量不再读取历史或钥匙串；仅定向读取非登录 lastActiveOrg 的指纹以校验缓存归属。只复制官方 PID 内的 Code 用量控件，按主进程启动参数与固定账号目录归属；读取前后核对进程及目录／组织指纹。
- 用户澄清需要“最近已获取的数据，或某次正常查看后记录的结果”，无需每次打开官方弹窗。现实现自动记录已观察的五小时／周限额到启动器偏好，分别保存时间与重置说明；关闭弹窗或暂不可读时显示已验证归属的上次观察，重启启动器会校验并恢复。不同账号、PID 或组织指纹变化时不沿用；关闭显示设置清空缓存。不保存页面／会话标识，不包含任何账号数据到发布包。
- 辅助功能通知只安排被动读取，另有至少 5 秒的本地检查；不自动点击、激活 Claude、执行官方刷新 IPC 或发送 Claude 请求。批量读取结构属性并对重复节点去重，只支持 40 层内的用量布局；深层无关内容不再阻断合法控件。单次 1.5 秒预算，失败不伪造新观察时间。
- 构建：固定证书身份未变；arm64 和 x86_64 各 10 组自检、独立偏好 suite 的原生控件自检和 8 张离屏渲染通过。新增覆盖五小时／全模型周限额／重置、中英文、缺失、矛盾数值、嵌套网页排除、上下文与模型专属限额排除、深层节点、账号与 PID 隔离、独立时间、持久化往返、未来时间与错误记录拒绝。测试在禁止网络和 Application Support 写入沙箱中执行（构建自检为合成数据）。
- GUI：仅操作启动器，官方 Claude 不由工具点击。真机观察到正确账号的五小时值随既有界面更新，未运行账号不混入旧历史。用户自行展开并保持官方弹窗后，最终原生读取器的五小时／周限额均与独立只读工具核对一致；正常退出并重启启动器后，两项恢复为“上次显示”，时间保留。早期读取的深度限制与面板角色假设均已修正；面板通过官方用量设置链接及一致的五小时值确认。关闭弹窗后的合并保留使用合成控件验证，未为该项额外操作官方界面。
- 发布前补查发现 Cookies 普通写入会让初版元数据缓存失效；已停止打包（未创建 Release），改为定向只读非登录组织字段的 SHA-256 指纹，不解密、不访问钥匙串、不读取登录字段。普通写入保留缓存，组织改变才作废；暂时写入／不可核对则隐藏后重试，不销毁上次记录。新增合成数据库测试覆盖普通写入、组织改变、活动日志、恢复与重复选择拒绝。最终指纹版本的真机五小时读取通过；此前两项及重启 GUI 验证使用相同界面解析器，周限额关闭保留由合成测试验证。
- 真实组织指纹只读验证在拒绝网络和 Application Support 写入的沙箱运行两轮，各 30 秒／60 次。第二轮遇到一次真实 Cookies 文件写入，60 次均可读、组织指纹无变化，单次最大 1.70 ms；第一轮无文件写入，冷读最大 57.11 ms。没有输出指纹或原始字段，也未修改官方文件。
- 未安装到 /Applications；发布／更新下载验证结果待追加。旧版本与早期调查记录原样保留如下。

## Code 用量界面与后台查询调查（2026-10-28，未发布）

- 分支 `codex/passive-code-usage`。本轮发现 Code 用量按钮在关闭弹窗时可通过辅助功能读取五小时值；按用户本次明确授权展开一次，验证周限额、两项已使用数值及重置说明也暴露为控件。这纠正了只关注历史文件的调查范围，尚未接入启动器。
- 静态追踪到官方会话工具 `get_usage` → `readPlanUsage` → 缓存或 `/api/oauth/usage`，另有 `PlanUsage.nudgeRefresh` 内部桥接。没有执行这些后台入口、读取认证或注入客户端；不能据此承诺外部调用与人工点击等价或不可识别。该次授权点击是否新发请求未验证。
- 仅新增调查记录，没有更改运行逻辑、构建、合并、发布或安装；1.7.8 的历史文件限制仍存在。完整证据与实施边界见 [用量调查](USAGE-RESEARCH.md)。

## macOS 1.7.8 已发布（2026-10-28，Chicago）

- 本地用量历史显示及文件变化跟进已合入 dev 并推送，功能提交 e4f07ce，发布目标 5b9d468（已整合 dev 的本地设置和更新进度）。macos-v1.7.8 为正式 Latest；发布说明已同步。
- DMG 为 1900752 字节，SHA-256 `25fa98e564e1c630f6ce3a97e976fb9fad4102aa350a2feecdec679404315653`，固定证书未变。Windows 1.7.3 清单和安装包原样带入。
- 首次发布时 GitHub latest/download 仍返回旧版本，脚本保守退回草稿。随后重新下载全部草稿附件，验证两端签名、大小、SHA-256 及 DMG 与本地一致，恢复正式 Latest。等待缓存更新后，不带查询参数的 latest/download 已返回 1.7.8；两端清单及两份安装包均与已验签文件逐字节一致。
- 本轮没有安装到 /Applications，没有请求 Claude、触发官方刷新或修改真实账号文件。软件内检查更新可获取新包；官方未落盘的新额度仍不可得，旧记录明确显示“历史值／非实时”，不是实时额度恢复。真实 GUI 自动跟进时机及安装过程未在本轮操作。

## 本地用量历史显示与变更跟进（2026-10-28，macOS 1.7.8 / build 15，发布前验证）

- 新分支 codex/local-usage-freshness：修复超过 15 分钟直接隐藏数值及持续停留前台不跟进本地新写入的问题。保留对应组织最后一次真实数值，标注“历史值／非实时”和采样年龄；不改变组织匹配、格式与安全校验，重新核对期间清空旧显示。
- 前台实例页每 5 秒只检查文件元数据；目标变化才重读、解密。后台、最小化或其他页面不检查；无关文件变化和访问时间不触发读取。官方未保存的新数据仍不可得，不把显示历史值称为实时额度恢复。
- 官方源码显示历史只随其用量查询成功写入，受轮询／空闲／托盘交互条件限制。排查时两个历史文件约 26 分钟未写入；消耗额度不保证写入。没有修改官方文件或配置，没有触发查询。
- 固定签名构建通过；arm64 / x86_64 各 9 组自检通过。新增历史年龄标识、原子文件替换后的新数值、无关文件与 atime 不触发、journal 变更检测，原有组织隔离和安全测试保持通过。
- 沙箱禁止网络及整个 Application Support 写入的真实读取：01／02 均匹配并返回约 30.2／29.9 分钟前的记录；02 4.9 ms，01 18.4 秒含系统钥匙串授权等待。离屏合成图确认历史值标签、数值、较新记录均正常；真实 GUI 自动跟进及更新安装未验证。
- 发布结果另行追加；沿用用户要求的远端自动更新交付，不替换日常安装版。
- 发布前整合远端 dev b3a610e 的本地设置和更新进度功能，保留新版设置开关及仅 GitHub 的更新规则；关闭用量显示时连元数据检查也停止。Safe Storage 严格沿用本会话已经明确批准的组织标识解密例外，AGENTS 的概括性禁令已澄清，未扩大授权。
- 整合后固定签名构建、arm64／x86_64 各 10 组自检及原生控件 `--ui-self-test` 均通过。控件测试新增“历史值仍显示且含非实时标签”“登录保护仍隐藏”；使用独立偏好 suite、合成数据与离屏窗口，禁止网络及 Application Support 写入。真实 GUI 自动检查时机与更新安装仍未验证。

## macOS 更新进度窗口（2026-10-28，feature/update-progress，基于 feature/local-settings）

- 先把最新 dev（1.7.7）合并进本分支，冲突（build.sh、SPEC、STATUS）已解决：链接 ServiceManagement 与 sqlite3、编译 Settings.m。
- 按用户决定：更新只用 GitHub Releases（自建服务不再作为来源，1.7.6 的取较高版本随之停用）；开启更新后每次打开启动器检查一次，并可手动检查；默认关闭。AGENTS、SPEC、设置文案同步。
- 新增进度窗口：下载（真实进度、MB、百分比、来源）→ 校验（不定进度）→ 安装（提示启动器即将关闭，约 2 秒后退出，取消按钮禁用）。下载与校验阶段可取消，取消即中止请求、删除暂存与临时文件；关闭窗口等同取消。下载改为可取消、带进度的会话委托，仍保留跳转白名单与大小上限。
- 验证：自检 10 组通过（arm64 构建内运行）；进度窗口三个阶段离屏截图核对；端到端（1.7.6 测试副本）：下载中取消后版本不变、无暂存与临时文件；完整更新经 GitHub 到 1.7.7，跳转仅白名单主机。未验证：真实窗口中的点击与动画、启动时自动检查的实际弹窗。
- 风险提示（未改动）：dev 中 1.7.7 的用量功能读取钥匙串 Claude Safe Storage 并解密 Cookies 中的 lastActiveOrg；与本分支 AGENTS“不得读取凭据”存在冲突，需用户决定。

## 系统设置与本地安全（2026-10-28，feature/local-settings）

- 从干净的 `feature/project-registration`（`4fa0bb7`）创建新分支 `feature/local-settings`。保留本地用量、项目导入和已合并的目录登记；本轮只修改 macOS，Windows 未改。版本仍为 1.7.4 / build 11。
- 根目录 AGENTS.md 写入最高优先级规则：管理功能仅本地，不访问 Claude／Anthropic，不读取凭据、不间接刷新官方服务；设置不影响官方账号配置或运行状态。用户手动使用既有启动功能与官方自身联网分开表述。
- 六个设置分类接通：偏好草稿／保存／撤销／恢复默认、关闭行为、菜单栏、启动页、本地刷新频率、目标窗口恢复、插画和本地用量、日志保留、窗口内通知／提示音、管理器数据路径／设置导出、登录启动管理、本地帮助和基础诊断。语言／浅色主题以固定说明展示，移除默认浏览器与自动恢复 Claude 等虚假或不合边界的选项。
- 账号页：真实搜索／状态筛选、24 字本地别名、原生选择／全选／部分选择、复制当前选择目录；日志页：组合筛选／搜索／10 条分页／全文提示／导出当前全部结果／确认清空。主导航改为原生按钮目标／动作。
- 网络默认关闭，删除启动后的更新调度和任意自建更新源配置。开启更新后仍只接受主动点击，以及项目 GitHub 下载 URL 与 GitHub 下载主机的严格白名单；禁用 Cookie、凭据和缓存存储。CLI 更新测试也需显式 `--allow-updates`。新增安装前未保存草稿保护。

### 已验证

- 固定证书构建 `build/local-settings/Claude 启动器.app`，Apple Silicon + Intel 通用二进制；clang 无警告，plist、严格签名校验通过。证书指纹仍为 `5ce1d074d09ff41a6347a3bbcaff92c8fe25bda5`，没有换签名身份。
- 原生与 Rosetta x86_64 `--self-test`：各九组 PASS。包含新设置白名单、别名、日志组合筛选、URL 白名单，以及原有项目／隔离／用量／更新验签回归。
- `--ui-self-test`：独立随机偏好 suite 和合成账号／日志，通过六类按钮切换、保存重载、草稿撤销、默认值不清其他状态、关闭行为返回值、显示及通知、日志限制／筛选／分页、账号搜索／状态／全选／部分选中、隐藏选择清理、网络入口提前拒绝。测试曾发现全选 mixed 状态问题，已修复并回归通过。
- 六张设置页及账号／日志页共八张离屏截图已人工查看，未见文本遮挡和控件重叠。离屏不打开正常启动器生命周期，不创建真实账号或写入真实用户偏好。
- `--update-test` 不带授权参数时直接返回 2，并报告未发请求。网络拒绝测试在创建 NSURLSession 前返回；没有实际探测 Claude、Anthropic 或 GitHub。
- `git diff --check`、构建与发布脚本语法校验通过。

### 验证边界与交付

- 未进行真实系统登录项注册、登录后自动启动、辅助功能权限更改、菜单栏／Finder／系统文件选择器人工点选，以及真实 Claude 窗口恢复。现有集成路径编译通过；不以离屏与合成结果冒充这些实机验收。
- 未安装或覆盖 `/Applications`，未启动、退出、删除、登记或修改任何真实 Claude 账号；没有发布、推送或合并分支。固定证书开发包可供本机试用，试用前需退出旧启动器，避免单实例锁将操作转交旧版。退出启动器不会退出 Claude。
- 本轮交付仅 macOS。Windows 旧版自动更新行为不代表已符合本次新增网络规则，后续改造需单独完成；历史版本记录保留原结论。

## macOS 1.7.7 已发布（2026-10-28）

- 组织精确匹配修复已合入并推送 dev；发布目标 d5fd357，功能提交 f2e5726。GitHub macos-v1.7.7 已转正式并设为 Latest，发布流程完整通过。
- DMG：ClaudeLauncher-1.7.7.dmg，1800433 字节，SHA-256 `ddef1847e9b96747d74576bef49e10b707fef8090b43cc2ab1e8d29983f544e0`。固定证书签名未变，Mac 私钥签名清单并验签；GitHub latest/download 两端清单及安装文件哈希复核通过。
- Windows 1.7.3 的已签名清单与安装包原样带入。自建服务同步尚未验证，1.7.6 Mac 客户端可从 GitHub 选取较新版本，不依赖自建先同步。
- 已补充发布说明，可通过软件内“检查更新”获取。未替换 /Applications 日常版本；本轮 1.7.6 → 1.7.7 的 GUI 更新安装由用户操作，尚未验证。没有向 Claude 发请求，没有修改真实账号目录。

## 本地用量组织匹配修复（2026-10-28，macOS 1.7.7 / build 14，发布前验证）

- 用户否决“全历史取最新组织”后已撤回该试验；未发布该试验构建。经明确授权，仅用本机 Claude Safe Storage 解密 lastActiveOrg，先精确匹配组织，再取该组织最新历史。无对应记录不会借用其他组织数据；不读取登录 Token，不请求 Claude，不触发官方刷新，不修改账号文件。
- 普通回滚日志 SQLite 以只读 immutable 打开，固定查询选择行，拒绝 WAL／活动日志、未知格式、不安全路径和前后变化；域名哈希与 UUID 校验通过才匹配。密钥不输出、不落盘，用毕清除可控缓冲区。钥匙串失败不在本进程反复弹窗，重启可重试。
- 固定签名构建成功，证书保持 5ce1d074d09ff41a6347a3bbcaff92c8fe25bda5；arm64 / x86_64 各 9 组自检通过。加密向量由 Python hashlib 与 OpenSSL 独立生成，只含合成数据；测试包含组织混杂、其他组织更新、无匹配、密钥拒绝、过期、并发写入与 WAL／路径安全。
- 真实只读验证在沙箱禁止网络和 Application Support 写入下完成：01、02 均找到对应组织历史，记录分别约 36.8／48.2 分钟前，按现有 15 分钟阈值隐藏。02 约 21.9 ms；01 约 69.7 秒含人工钥匙串授权等待，不代表正常读取速度。未输出百分比、组织 UUID、登录信息或密钥。
- 离屏合成截图已检查，显示正常。新版本真实 GUI 激活、安装和软件内更新尚未验证；不替换日常应用，按用户要求发布后由其自动更新。发布结果另行追加，历史报告保留。

## Windows 1.7.3 发布（2026-10-29，windows-v1.7.3）

- 内容：下节“取较高版本”。版本号改为 1.7.3（`ebac307`），`build.ps1` 通过（LauncherTests 246 项、自检 140 项）。
- 首次运行 `publish-release.ps1` 在带入 Mac 文件时停止（未上传、未改动）：Mac 1.7.6 清单由 Mac 密钥签名，脚本只认共用公钥。修正为 Mac 清单接受共用公钥或 `resources/update-public-key-macos.xml`，发布后复核同样适用（`5beb06a`）。
- 只发布 Windows：标签 windows-v1.7.3（Latest，目标 `5beb06a`），含 `ClaudeLauncherSetup-1.7.3.exe`（2794723 字节）、`latest-windows.json`，以及从 macos-v1.7.6 原样带入并验签核对的 `ClaudeLauncher-1.7.6.dmg` 与 `latest-macos.json`。自建与 GitHub 复核：windows 1.7.3、macos 1.7.6 全部通过。
- 未验证：客户端 1.7.2 → 1.7.3 的实际更新（1.7.2 仍按旧逻辑先查自建，自建已是 1.7.3）；1.7.3 起的进度窗口来源显示与取较高版本的 GUI 表现。

## Windows 取较高版本（2026-10-29，feature/windows-higher-source，已随 1.7.3 发布）

- 对齐 SPEC“来源与回退·取较高版本”：`Updates.CheckAll` 并发向自建与 GitHub 取 `latest-windows.json` 并各自验签，失败原因逐来源记录；`Updates.Candidates` 在通过的清单中取最高版本，同版本按自建优先排列。界面先比较版本再询问，下载失败或大小/SHA-256 不符换同版本下一个来源；只有全部来源无有效清单才算失败，列出各来源原因并提供“前往 GitHub 下载”。进度窗口新增“来源：…”一行。版本号未改（仍 1.7.2），未发布。
- 自检（`--self-test` 140 项通过，新增 6 项）：自建落后选 GitHub；同版本自建优先、GitHub 备用；自建失败用 GitHub；全部失败为空；1.10.0 > 1.9.9；来源失败记录原因不抛出。`build.ps1`：LauncherTests 246 项、自检、离屏预览通过（下载状态截图含“来源：GitHub”）。
- 实测（构建产物代码，非 GUI）：并发取两个真实来源均为 1.7.2，候选顺序“自建服务、GitHub”。
- 未验证：桌面 GUI 中的实际更新流程（需发布新 Windows 版本后，从 1.7.2 以上版本触发）；自建落后场景的端到端更新。

## macOS 1.7.6 发布（2026-10-28）

- `publish-macos.sh` 发布 macos-v1.7.6（Latest，目标 b06530d）：DMG 1768902 字节，sha256 bd0d6424617a864db46a1d9d21313fda4748335ff76eb74e2ee053b69c1efa65，Mac 私钥签名；Windows 1.7.2 文件原样带入并核对。
- 自建落后真实场景（10:56:09，自建 1.7.5、GitHub 1.7.6）：1.7.5 测试副本（新逻辑）同时取两个来源，选 GitHub 的 1.7.6 并完成替换。此前未验证项通过。
- 自建服务 10:59:15 同步到 1.7.6（发布后约 4 分钟）。
- 已安装的 1.7.5 仍是旧逻辑（先查自建），需等同步后才看到 1.7.6；从 1.7.6 起不再受同步延迟影响。

## 更新来源取较高版本（2026-10-28，feature/update-best-source，macOS 1.7.6 / build 13，未发布）

- 客户端同时向自建服务与 GitHub 取 `latest-macos.json`，各自验签后取最高版本；同版本按自建优先下载，下载失败或哈希不符换下一个来源；全部来源无有效清单才失败。解决 1.7.5 发布时自建同步前客户端误判“已是最新”。
- 自检新增：自建落后时选 GitHub、同版本保留自建优先与 GitHub 备用、数值比较与空输入；arm64、x86_64 共 9 组通过。
- 端到端（1.7.4 测试副本，`--update-test`）：两个来源均为 1.7.5 时从自建下载并完成替换；自建不可达时由 GitHub 完成替换；无临时目录残留。
- 未验证：自建清单比 GitHub 旧的真实场景端到端（需在自建服务同步前测试，留待下次发布时观察）；GUI 点击。Windows 待同步。

## macOS 1.7.5 发布（2026-10-28）

- 内容：本地用量历史（被动读取官方 plan-usage-history.json）、项目目录登记到 Claude 侧栏（仅 Claude 4.29.0）。发布前审查通过，arm64 与 x86_64 自检 8 组通过。
- 首个由 Mac 发布私钥签名、用 `scripts/publish-macos.sh` 自行发布的版本（macos-v1.7.5），Windows 文件从当前 Latest 原样带入。用户确认现在发布：停在 1.7.3 及以下的客户端收不到此版本，需手动下载。
- 发布：`publish-macos.sh` 全流程通过（构建、Mac 私钥签名与验签、带入 Windows 1.7.2 文件并核对、草稿转正式并设为 Latest、latest/download 复核）。DMG 1761386 字节，sha256 a2b16a6770c363eebd46ca361a86db9de915dfd19142d7dfe279d8c678d4df2e，目标提交 9345c27。
- GitHub `latest/download` 发布后约 1 分钟内仍返回 1.7.4（CDN 缓存），10:33 起为 1.7.5。
- 自建服务 10:39:43 同步到 1.7.5（发布约 7 分钟后），Mac 密钥签名首次经同步上线；自建清单用 Mac 公钥验签通过，DMG 哈希一致。期间一次 SSL 连接超时，重试成功。
- 同步前客户端先查自建服务，拿到合法的 1.7.4 清单即判定“已是最新”，不回退 GitHub（符合当前规则）。待办建议：客户端同时取两个来源，取较高版本，避免自建落后时漏更新。
- 界面内更新 1.7.4 → 1.7.5（10:47，用户点击）：版本 1.7.5 / build 12，签名校验通过且证书不变，两把公钥均在包内，无备份或暂存残留，备份记录已清除，无临时目录残留，辅助功能 accessibility=yes。1.7.4 客户端接受 Mac 密钥签名的清单，首次真机验证通过。

## 项目目录登记与本地用量功能合并（2026-10-28）

- 按用户要求，将目录登记功能 `6c27ce1` 合入本地 dev，保留 dev `fdc46f2` 已有的本地用量显示；未修改 Windows。仅 `src/main.m` 自检入口发生文本冲突，保留 `TestProjectRegistration` 与 `TestUsageHistory` 两项调用。
- 固定证书构建 `SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh build/project-registration-merge` 成功，plist 与签名校验通过；原生和 x86_64 自检各八组 PASS，`git diff --check` 通过。
- GUI：本轮合并后未重新执行，标为未验证；合并前目录登记的真实 01 → 02 验收见下文。本轮未启动／退出 Claude，也未向真实账号写入记录。
- 仅本地合并与提交；未推送、发布、替换日常安装版。版本沿用 1.7.4 / build 11。下方各分支阶段报告保留当时结论。

## 原生侧栏目录登记已接入（2026-10-28，feature/project-registration）

用户明确授权保留空归档记录，并将 01 的真实项目目录登记到 02。本分支合并 origin/dev 后继续实现，保留既有手动添加、识别全部已创建账号（含未运行账号和历史记录）、公共清单及账号隔离流程。版本沿用 dev 的 1.7.4 / build 11；未新增版本号、打包、安装、合并回 dev 或推送。Windows 未修改。

### 实现

- 项目页新增“登记到账号…”：勾选公共清单中的目录并选择一个正常退出的账号，只为缺少的目录新建独立 UUID 的七字段空归档。
- `src/ProjectImport.m/.h`：只读前缀去重、唯一目标身份目录检查、目录锁、0600 独占临时写入和不覆盖原子发布；路径及目标进程在发布前复核。部分成功明确报告，重试跳过已有目录。
- `src/main.m`：目标版本限定 Claude 4.29.0，复用进程／登录保护／存储检查，增加 GUI 和同后端开发诊断命令。账号启动、隔离及删除流程保持原样。
- 来源只提供真实目录路径；空记录的 ID、标题、时间均重新生成，没有来源会话正文、旧 ID、Cookie、登录、MCP、权限或环境字段。不复制来源完整记录再删字段，不读取项目文件内容。

### 构建和合成自检

- `SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh build/project-registration`：成功，plist 与 codesign 严格校验通过，固定证书指纹 `5ce1d074d09ff41a6347a3bbcaff92c8fe25bda5`。未修改系统权限或签名身份。
- 原生与 `arch -x86_64 ... --self-test`：各七组 PASS。新增覆盖七字段／独立 UUID／0600、前缀兼容、无写入预览、批量往返与去重、部分失败重试、运行中拒绝、目录变化、多组织、未知前缀、链接与并行写入拒绝；随机合成目录均清理。
- 第 2 页离屏截图 `build/project-registration/projects-demo.png`：已查看，新增按钮与表格布局正常。离屏截图不替代下列真实 GUI 验收。

### 真实文件检查与 GUI 验收（Claude 4.29.0）

- 02 运行时预览被拒绝，未写入。正常退出后，01 识别到三个有效目录；预览 planned=3，正式执行 added=3，重复执行 added=0 / skipped=3。
- 在再次启动 Claude 前，仅检查本次新增文件：三个新 UUID、精确七字段、isArchived=true、0600、单硬链接；目标原有三个目录项的 inode／大小／mtime／ctime 等元数据均未改变。未读取原有文件正文或凭据。
- GUI 实际打开开发版项目页、登记弹窗、选择 02 和三个目录，完成重复登记；结果为新增 0、跳过 3。随后使用启动器既有流程启动 02，主进程诊断确认只运行 02。
- 开启官方“分组和排序 → 显示 → 空分组”后，02 左侧实际出现 `ClaudeLauncher`、`ConjoinedTwins`、`talk-like-human`，均为“无活跃会话”；原有“对话测试”仍显示。
- `ClaudeLauncher` 的“新建会话”打开空白草稿，路径为原目录。另两个入口分别进入对应路径的官方信任提示，均取消，没有授予新信任。未输入或发送消息，未连接 GitHub、未创建云端任务。
- 正常退出并再次用启动器启动 02 后，三个分组仍显示。最终保留这些真实目录的空归档及空分组显示设置，02 停在 `ClaudeLauncher` 空白草稿，01 保持未运行。测试使用开发构建；/Applications 中的日常 1.7.3 未替换。

### 未验证与使用边界

- 未验证：另外两个目录确认信任后的实际发送、长时间保留／官方自动清理、其他 Claude 版本、更多账号／组织组合、大量项目的真实 GUI 滚动。拒绝和竞争分支有合成自检覆盖，不等同于全部真实场景验收。
- 此登记代码只操作本机，不调用官方项目／会话 API；Claude 启动和后续正常使用仍有其自身联网行为，本轮未做网络抓包，也不据此承诺零封号风险。
- 空归档需保留，可能在归档列表可见；第一版不提供批量撤销。操作时目标必须退出，且不要从 Dock／终端另行启动它。启动器不能阻止外部启动与最后检查之间的极短竞争窗口。
- 当前实现与验收没有待用户决定的阻塞项；发布、安装及后续扩展另行进行。

## 原生侧栏本地项目调查（2026-10-28，feature/sidebar-local-research）

后续用户追加授权后，完成了“全新空归档记录”的单账号实验：开启空分组后，02 原生侧栏出现测试目录，显示“无活跃会话”；点击新建准确进入该目录的信任确认（已取消，未发送消息）。正常重启后保留；删除唯一实验记录并重启后消失。实验记录、目录已清理，显示设置及原目录选择已恢复。新增开发专用 `scripts/check-sidebar-seed.cjs`，字段白名单／独立 UUID／0600 往返及实际纯分组函数验证通过。批量产品功能未实现，真实发送、长期保留和未来版本兼容未验证。下列第一阶段记录保留历史结论，完整结果见调查报告第二阶段。

- 用户目标已明确为所有账号的 Claude 原生侧栏显示目录，现有公共清单导入不满足此目标；SPEC 已记录新的验收条件。
- Claude 4.29.0 GUI 实测：合成空目录保存为本地环境成功、落盘成功；按文件夹分组、显示空分组、按环境分组均没有生成该目录的侧栏入口。目标效果未通过，不作为已完成功能发布。
- 已定位 `ccd-session-presets.json`、渲染进程缓存和从会话生成分组的代码路径；未找到符合当前约束的可靠配置入口。测试环境及随机空目录已清理，显示设置已恢复。
- 本轮没有产品源码改动，未构建、未执行自检、未打包发布。批量配置和重启持久化未验证。详细证据和边界见 [本地侧栏调查](SIDEBAR-LOCAL-RESEARCH.md)。

整理日期：2026-10-28。源码与本机日常 build/：1.6 / build 7（未发布）；历史交付：1.5 / build 6。

## 本地用量读取合并到 dev（2026-10-28）

- 按用户要求，把 `codex/usage-limits-research` 的功能提交 `237ceef` 快进合并到本地 `dev`；从 `432d2d5` 前进，无冲突。原侧栏研究分支保持不变。
- 源码和构建脚本与上一轮已验证版本完全一致；沿用上一轮 arm64／x86_64 七组自检与 GUI 结果，本轮不重复构建或宣称新增 GUI 验证。合并后检查提交归属、源码一致性与工作区状态。
- 逻辑保持被动读取：启动器切前台时读取官方本地用量历史，不新增查询、不读取凭据、不触发官方刷新。同步 README、SPEC 与使用说明的合并状态，下方实验记录保留原结论。
- 同步合入远端 `14694e0` 的 1.7.4 发布记录；仅 STATUS 同位置插入冲突，双方记录完整保留，源码没有冲突。
- 版本号仍为 1.7.4 / build 11。本轮未推送、未合并 main、未发布、未替换 /Applications 中的日常安装版。

## 本地用量历史实验（2026-10-28，codex/usage-limits-research）

- 从本地 dev `432d2d5` 创建独立工作区 `/Users/apple/.codex/worktrees/usage-limits/ClaudeLauncher` 和分支，未影响原侧栏研究分支及未跟踪脚本。版本沿用 dev 的 1.7.4 / build 11，仅为开发构建，未打包、发布、安装、合并或推送。
- 按用户最终要求，采用被动读取官方已保存数据：切前台／回到实例页时后台读取各固定目录内 `plan-usage-history.json`，显示五小时／周已用百分比及“本地记录”时间。不发限额请求、不调用官方 IPC、不注入客户端、不读凭据、不改变官方轮询频率。详见 [调查与成本／风险结论](USAGE-RESEARCH.md)。
- 多组织／未知组织、15 分钟以上的旧记录、未来时间、缺失、未知格式或不安全路径不显示百分比；单组织记录也不能证明当前登录身份。没有重置时间数据，不编造。原有每秒进程刷新只更新过期显示，不读取用量文件。Windows 暂未接入。
- **构建／自检**：固定证书构建到 `build/usage-check/`；arm64、x86_64 七组自检通过，最终编译无警告。新增合成测试覆盖格式、零与缺失、非法百分比、过期／未来、多个组织、链接／硬链接／FIFO／权限／大小上限。随机合成目录已清理，`git diff --check` 通过。
- **本机只读诊断**：账号 01 多组织，显示“身份待核对”，1.931 毫秒；账号 02 有可读历史，0.310 毫秒。诊断只输出状态与耗时，不输出组织标识或百分比。未创建的账号返回“暂无本地记录”。
- **离屏渲染**：`build/usage-check/usage.png` 已查看，合成百分比、进度条、来源时间和身份待核对布局正常。
- **GUI**：官方 Code 用量弹窗点击到观察到结果约 919 毫秒，不能视为纯网络延迟。新启动器首次打开与实例页返回均显示真实本地记录／歧义状态，页面返回到观察结果约 501 毫秒（含自动化开销）。测试仅正常退出／重开启动器；结束后已恢复 `/Applications` 的 1.7.3。未退出、重启或启动 Claude，未提交聊天。
- **签名**：保持 `ClaudeLauncher Local Signing`，certificate leaf `5ce1d074d09ff41a6347a3bbcaff92c8fe25bda5`，未改变系统权限或官方应用签名。
- **限制／未验证**：后台静置和反复失焦的长期压力测试、真实登录身份与切换登录后的正确归属、其他 Claude 版本／所有订阅类型、Windows GUI 未验证。官方历史至少约 4.5 分钟才可能追加，并非实时数据；不保证切前台时能拿到新记录，不承诺账号零封禁风险。
## macOS 1.7.3 → 1.7.4 界面内更新实测（2026-10-28 10:20）

用户在 /Applications 的 1.7.3 中点击“检查更新”→“立即更新”，完成后核对：

- 版本 1.7.4 / build 11，`codesign --verify --strict` 通过，签名要求不变（certificate leaf 5ce1d074…），内置共用公钥与 `macos-publisher-key.xml` 均在，自建更新地址保留。
- 旧版备份已清理：/Applications 中无 `.Claude 启动器-backup-*` 或 `-update-*` 残留，`updateBackupPath` 偏好已清除（新版启动后把旧版移到废纸篓这一步此前未验证，本次通过；废纸篓内容受隐私保护未直接读取）。
- 本次更新未留下临时目录（替换脚本自清理生效）；发现的 05:35 遗留目录来自 1.7.0 的旧替换脚本（当时尚无清理），已删除。
- 辅助功能授权 accessibility=yes；新版从 /Applications 运行（10:20:13 启动）；Claude 01、02 进程启动于更新前，未受影响。
- 未验证：“日志记录”页中的“已更新到 1.7.4”记录（日志只在内存中，需用户目视）。

## macOS 1.7.4 发布（2026-10-28，macos-v1.7.4，Windows 发布机，最后一次由共用密钥签 Mac）

- 草稿目标 `d4cb8a6`；DMG 1686728 字节、SHA-256 与 Mac 端给出一致。Mac 公钥文件只含 Modulus/Exponent，RSA-3072，与共用公钥不同。
- 共用 DPAPI 密钥在内存中签名 `latest-macos.json`（原文逐字节核对）并验签；Windows 1.7.2 清单与 Setup 从当前 Latest（macos-v1.7.3）下载，验签并核对大小/哈希后原样上传。自建服务放入 DMG 并切换 macOS 清单（旧清单备份 `latest-macos.json.before-1.7.4`），Windows 文件未动。
- 转正式并设为 Latest；自建与 GitHub 两端清单和包复核：windows 1.7.2、macos 1.7.4 全部通过。之后手动运行一次 `sync.py`：两端均为最新，macOS 信任共用公钥与 `resources/update-public-key-macos.xml`；`tests/sync_test.py` 18 项通过。
- 此后 Mac 版本由 Mac 发布机用自己的密钥签名，自建服务自动同步。未验证：Mac 1.7.3 → 1.7.4 应用内更新；第一个 Mac 密钥签名版本经同步上线。

## macOS 独立签名（2026-10-28，feature/mac-signing-key，1.7.4 / build 11）

- 本机生成 Mac 发布私钥（RSA-3072，登录钥匙串，不可导出；用户选择不备份）。首次生成时“不可导出”参数位置错误，检查发现私钥实际可导出（仅在检查程序内存中，未输出或保存），该密钥从未用于签名，已删除并按正确参数重建，工具增加导出自检。公钥提交为 `resources/update-public-key-macos.xml`。
- 客户端接受共用公钥或 Mac 公钥任一验签；自检覆盖两把各自签名通过、未知密钥与空密钥拒绝、两把内置公钥均为 RSA-3072 且不同。自检发现 NSBundle 把 `*-macos.xml` 当作平台变体顶替共用公钥，包内改名为 `macos-publisher-key.xml`。arm64、x86_64 自检均通过。
- 新增 `scripts/release-key.m`、`scripts/publish-macos.sh`。
- 1.7.4 为过渡版，按 SPEC 由 Windows 发布机用共用密钥签名发布；1.7.5 起用 publish-macos.sh 自行发布。停留在 1.7.3 及以下的客户端不认 Mac 密钥，1.7.4 需先发布并保留一段时间。
- 未验证：GUI 点击更新到 1.7.4；publish-macos.sh 的正式发布路径（本轮只做 dry-run）。

## 两端独立发布：自建服务自动同步（2026-10-28，feature/self-hosted-sync）

- 用户同意按推荐方案解除 Mac 发布对 Windows 发布机的依赖：自建服务自动从 GitHub 同步；Mac 换独立签名密钥（过渡版由共用密钥签名）；Mac 发布脚本自行带入 Windows 文件。本分支只做 Windows 侧的同步；Mac 侧改动见交接，尚未实现。
- `windows/updates/sync.py`（仅标准库，纯 Python RSA PKCS#1 v1.5 验签），由 `server.py` 后台线程每 10 分钟运行。规则见 SPEC“来源与回退”和 `windows/updates/维护说明.md`。
- 检查：`python -I tests/sync_test.py` 18 项通过（测试密钥、file:// 来源：切换、重复、降级、错签、错误密钥、错平台、包不符、包过长、同名不同内容、`.previous`；正式公钥验证本机两份正式清单）。用 GitHub 实际数据在临时目录演练：旧 Mac 1.7.2 清单自动切到 1.7.3（DMG 下载核对），再次运行不重复下载，Windows 保持 1.7.2。
- Windows 客户端代码未改，未重新构建。

## macOS 1.7.3 发布（2026-10-28，macos-v1.7.3，Windows 发布机）

- 按 [RELEASE-macos-1.7.3.md](RELEASE-macos-1.7.3.md) 执行；Windows 保持 1.7.2，未改代码、未重新构建，只加载已有 1.7.2 构建中的验签代码。
- 草稿目标 `b6edb00`（含项目导入 `3a6b452` 与 1.7.3 构建 `b54a3e5`）。草稿 DMG 大小与 SHA-256 与交接一致；带入的 Windows 1.7.2 清单验签、Setup 大小与哈希一致。
- 用 DPAPI 发布密钥在内存中签名 `latest-macos.json`（签名原文与交接逐字节一致），用仓库公钥验签后上传；DMG 复制到自建 `public/`，原 macOS 清单备份为 `latest-macos.json.before-1.7.3`，原子切换。自建 Windows 清单、`latest.json` 和 Setup 未动。
- 转正式并设为 Latest。自建与 GitHub `releases/latest/download/` 分别取两端清单和安装包：windows 1.7.2、macos 1.7.3，验签、版本、大小、SHA-256 全部通过。
- 未验证：Mac 上 1.7.2 → 1.7.3 应用内更新、真实导入 GUI。

## macOS 1.7.3 发布准备（2026-10-28）

- 用户要求合并、推送并提供 Mac 应用内更新。本轮只更新 macOS 至 1.7.3 / build 10；Windows 保持 1.7.2，未改源码或重建安装包。合并 origin/dev 的 1.7.2 发布记录时，仅 STATUS 冲突，双方记录均保留。
- 构建：`SIGN_IDENTITY="ClaudeLauncher Local Signing" UPDATE_BASE_URL="https://www.u4139693.nyat.app:53569/claude-launcher/" /bin/zsh scripts/build.sh build/release-1.7.3`。签名、Info.plist 和 arm64／x86_64 六组自检通过；与 /Applications 已安装 1.7.2 同签名，未替换日常应用。
- `ClaudeLauncher-1.7.3.dmg`：1676413 字节，SHA-256 `55ecb85eb81d6deb2874413d49fad4a6cd210f6d4e11ad9e128450144a0682b0`。DMG 校验、只读挂载后的版本／更新地址／签名核对通过，1.7.3 项目页离屏截图已查看。
- 发布目标 `macos-v1.7.3`；原样带入的 Windows 1.7.2 清单和 Setup 已验签并核对大小及哈希。需要原 Windows 发布机签名 macOS 清单、切换自建服务并转正式；该机器无连接，本机无法代签，完成前保持草稿且旧 Latest 不变。交接见 [RELEASE-macos-1.7.3.md](RELEASE-macos-1.7.3.md)。
- 未验证：真实导入 GUI、完整导入弹窗、1.7.2 → 1.7.3 应用内自动更新。没有操作账号登录数据，没有退出或启动 Claude。

## macOS 项目识别与导入（2026-10-28，feature/project-import）

- 基于本地 dev `5cb6626` 新建分支。先更新 SPEC，保留已有手动添加／编辑／排序／移除／账号打开，新增“识别并导入”。本轮只改 src/、scripts/build.sh、README 和 docs；Windows、账号隔离和登录流程不变，版本保持 1.7.2 / build 9。不合并、不推送、不安装、不打包发布。
- 范围：全部已创建 01～10 账号，不依赖运行状态。只枚举固定三层的本地记录路径，支持仍留在本机的历史／归档记录。逐字节读取官方 4.29 格式的四个开头字段，路径结束后立即关闭；不读取后续正文、凭据、环境变量或项目内容，不复制／改写客户端数据，不请求官方接口。
- 可勾选的预览显示来源账号和逐账号统计，确认后复核路径并去重追加。保留已有名称、分组、顺序和上次账号；取消不写入，新项目上次账号为空。链接／权限／格式／扫描上限保守处理并报告。
- 限制：不是完整官方项目接口，无法覆盖已删除记录、未知／旧格式、额外工作目录或云端项目；本机同名远程路径需在预览核对。导入只更新启动器公共清单，不同步文件、会话或客户端侧边栏。根目录、主目录、临时目录走手动入口。
- 构建：`SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh build/project-import-check`，通用二进制；编译、Info.plist 和签名校验通过。证书 leaf 仍为 `5ce1d074d09ff41a6347a3bbcaff92c8fe25bda5`，不替换顶层 build/ 或 /Applications。
- **合成自检**：arm64、x86_64 六组通过。新增用例验证读取偏移恰好停在正文之前、未知字段的值不读取、多账号离线识别、原目录优先、路径转义、上限、链接／权限拒绝、跨账号去重、重复导入、取消不保存、路径失效复核、清单往返和移除不删文件。测试只使用随机假目录并清理。
- **本机只读兼容性检查**：`--project-import-check` 发现 2 个已创建账号、3 个去重候选；账号 01 有 18 份可用目录记录，账号 02 有 1 条受路径保护规则拒绝的记录；无未知格式、读取失败或上限截断。只输出计数，不输出路径和记录标识，不载入／写入真实 projects.json；这不是 GUI 导入成功证明。
- **离屏截图**：`build/project-import-check/projects.png` 已查看，五项导航、原表格与新增入口布局正常；`import.png` 的候选勾选、路径和账号统计区域已查看。NSAlert 部分原生标题／按钮未完整进入离屏缓存，完整弹窗外观仍**未验证**。
- **真实 GUI**：导入确认／取消、滚动长列表、已有清单保存、运行期间交互、Finder／剪贴板及账号启动／激活回归均**未验证**。未启动或退出 Claude，未修改真实登录数据。

## 1.7.2 联合发布（2026-10-28，v1.7.2）

- 按用户授权运行 `publish-release.ps1 -MacSize 1632956 -MacSha256 8ee751c3…771a`：Windows 1.7.2（更新进度窗口、中文安装进度、托盘图标、自有图标、长路径修复）与 macOS 1.7.2 一起发布：https://github.com/wyl20020808/ClaudeLauncher/releases/tag/v1.7.2 ，标签指向 dev `5cb6626`（包含两端改动）。
- 附件：`ClaudeLauncher-1.7.2.dmg`（1632956）、`ClaudeLauncherSetup-1.7.2.exe`（2793361）、两份清单。自建服务两份清单与 1.2.0 兼容 `latest.json` 已切到 1.7.2。
- 复核：脚本从自建服务与 GitHub 各下载两份清单和安装包验签核对通过；客户端代码从两个来源取到 Windows 1.7.2 并下载成功。
- 未验证：用户 1.7.1 → 1.7.2 应用内更新（1.7.1 仍用无界面的静默安装，新进度界面从 1.7.2 往后更新时才出现）、托盘实机行为、macOS 实机更新。

## macOS 1.7.2 发布准备（2026-10-28）

- 合并本地 dev（astra 项目管理 e1a44c4）与远端 Windows 托盘（66c3d96），STATUS 冲突保留双方记录。
- macOS 版本 1.7.2 / build 9，与 Windows 1.7.2 同版本联合发布（发布脚本联合模式按 Windows 版本打 v1.7.2 标签，DMG 文件名需同版本）。
- 内容：菜单栏常驻图标、自有图标、项目管理第一版。自检五组通过（arm64、x86_64）。
- DMG：ClaudeLauncher-1.7.2.dmg，size 1632956，sha256 8ee751c3741942cd8d9579fee490b93adbdaf5192511c6a3b6396a0b1aa4771a；签名 ClaudeLauncher Local Signing；自建更新地址已写入。已上传草稿 Release v1.7.2，等待 Windows 发布机签名并转正式。
- 计划由用户在 /Applications 的 1.7.0 中点击“检查更新”实测界面更新流程。

## 项目管理与菜单栏合并验证（2026-10-28）

- 按用户要求在 `feature/projects` 先合并 `origin/dev`（`001829f`）。解决 build.sh、main.m 启动初始化、STATUS 和使用说明的冲突：保留 Projects.m 编译、自有 AppIcon／菜单栏图标、构建前清空输出应用、菜单栏初始化以及项目清单损坏提示；双方历史记录保留。
- 独立验证构建：`SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh build/merge-projects-check`。编译、签名及 Info.plist 校验、arm64／x86_64 五组自检通过；证书要求保持不变，版本仍为 1.7.0 / build 8。没有重建顶层 build/ 中可能正在运行的应用，也没有替换 /Applications。
- 构建内 AppIcon.icns、menubar.png 与 resources/icon/ 源文件哈希一致，不含旧 Claude.icns。`build/merge-projects-check/projects.png` 离屏截图已查看，新 Logo、五项导航及项目表格正常。
- 相对 origin/dev 没有 Windows 文件变更；只纳入远端既有 Windows 更新。合成测试目录已清理。真实菜单栏点击、项目入口与 Finder／剪贴板／账号激活 GUI：**未验证**；未启动或退出真实 Claude，未操作登录数据。
- 本轮仅合并本地 dev，不推送、不打包、不发布。

## macOS 项目管理第一版（2026-10-28，feature/projects）

本节为当前开发状态；下方各轮记录及页首旧版汇总保留历史结论，不代表本轮重新验收。按用户要求先执行 `git pull origin dev`；远端已从用户提到的 `8952a13` 前进到 `604fe55`，从更新后的 dev 创建 `feature/projects`。先新增 SPEC“项目清单”，再实现。只修改 macOS 源码、构建脚本与文档，Windows 不动；版本仍为 1.7.0 / build 8，不打包、不发布、不安装到 /Applications。

### 实现

- 新增“项目管理”表格页，顺序为实例、账号、项目、日志、设置。支持添加已有目录、名称与分组、上移／下移排序、状态刷新、Finder 显示、复制路径、移除记录；长文本省略并提供完整提示。移除只删除清单记录，不删除项目文件。
- 清单全局共享，不绑定账号；上次账号仅作为选择默认值。选择任意 01～10 账号后复用 `selectAccount` 的 PID、保护、存储与启动检查，通过后复制路径并显示 Finder，再请求激活／启动，提示由用户在 Claude 中选择文件夹。取消或检查失败不交接项目。上次账号是通过检查后的请求记录，不是 Claude 加载成功状态。
- `src/Projects.h` / `src/Projects.m` 管理 `~/Library/Application Support/Claude Launcher/projects.json`，只保存目录入口；0600 临时文件写完后原子替换。损坏原文件改名保留并提示；未知版本、危险链接／权限或保留失败时停止写入。保存失败保持原清单和内存数据。
- 添加时规范化真实目录，拒绝账号目录、任何 ClaudeCodeConfig、启动器数据目录与应用包，拒绝链接绕过与重复目录。根目录／主目录需确认；路径失效只标记，不创建或重定向。不读取项目文件内容。
- SPEC、README、使用说明明确：项目本来就共享，本功能不复制／同步／合并内容，也不跨电脑同步；共享 CLAUDE.md、项目设置和 MCP 配置是用户选择的隔离取舍，同一项目请轮流使用，启动器不检测并发编辑。

### 构建与自检

- 已执行 `SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh`。通用二进制编译、Info.plist 校验、签名校验通过；arm64 与 Rosetta 下 x86_64 的五组自检均通过。
- 项目合成自检：受保护／普通／相对路径、别名与重复目录、JSON 往返与 0600 权限、名称／分组／排序／上次账号保存、写入失败保持原状态、损坏 JSON 与非法结构改名保留、未知版本不覆盖、链接／硬链接清单拒绝、无权限／失效路径、移除记录不删文件。只使用随机假主目录、假账号目录和假应用包，测试后清理。
- 原有账号隔离、参数／进程识别、保护互斥、并发存储检查及更新验签自检继续通过。`git diff --check` 通过。
- designated requirement 仍为 `identifier "local.claude.profile-launcher" and certificate leaf = H"5ce1d074d09ff41a6347a3bbcaff92c8fe25bda5"`，未换证书或改系统权限。没有更改版本号；构建仅增加 Projects.m 编译单元。未设置 UPDATE_BASE_URL，本轮 build/ 依现有脚本默认只用 GitHub 更新来源；已安装版本不受影响。

### 离屏截图核对

- 页码 2：`build/projects-empty.png`（空表）与 `build/projects-demo.png`（三行内存合成记录）已生成并人工查看。
- 已核对五项导航、共享取舍说明、六列表头、空状态、正常／不存在／无权限状态、上次账号、长名称／分组／路径截断和按钮禁用表现。图中均为演示路径，不读取／写入真实清单，不启动 Claude。图片位于 Git 忽略的 build/，不提交。

### GUI 与未验证项

- 实际 NSOpenPanel 选择、编辑／排序／移除菜单、主目录确认、剪贴板和 Finder 交接：**未验证**。
- 新入口对真实账号的激活／启动、最小化恢复、登录保护拒绝、检查期间路径变化与失败分支：**未验证**；自检不替代 GUI 验收。
- 重开图形应用后的清单恢复：**未验证**（独立存储对象读写往返已通过）。真实系统隐私拒绝提示、断开的网络卷及长期使用：**未验证**。
- 本轮未启动、退出、登出或删除真实 Claude 实例，未读凭据、进程环境或真实项目内容，未创建真实 projects.json；仅重建 build/，日常 /Applications 版本未替换。
- 当前功能没有待用户决定的阻塞项。后续 GUI 验收需正常退出旧启动器，再打开 build/ 中的开发版；不需要退出已运行的 Claude。Windows 项目管理留待后续按 SPEC 实现。
## Windows 托盘图标与自有图标（2026-10-28，feature/windows-tray）

- 托盘常驻：关闭主窗口只隐藏；左键单击/双击显示窗口，右键菜单（显示窗口 / 本机账号 / 检查更新… / 退出启动器）。菜单每次打开重新扫描进程，账号项与卡片主按钮同一流程；扫描失败时禁用并显示原因；不显示账号内容。安装程序改用专用退出消息（兼容旧版的 WM_CLOSE 仍保留），再次打开启动器用命名事件唤起已运行实例。
- 图标：`windows/assets/app.ico` 由用户图标 `resources/icon/icon_full_1024.png` 生成（8 个尺寸，16～24 为简化版）；exe、Setup、窗口、托盘统一使用。官方 `claude.ico` 与 `extract_icon.py` 已从 windows/ 删除（Git 历史中仍有）。
- 版本号未改（1.7.2，未发布）。
- 已执行：`build.ps1`（246 项断言，含托盘账号项）、`--self-test`（134 项）、`setup.ps1`、`test-install.ps1`（3 场景）；从 exe 与 Setup 提取图标核对为新图标。
- 未验证：托盘图标实际显示与清晰度、左键/双击/右键行为、菜单实时扫描与点击账号、关闭窗口后的提示、再次打开唤起窗口、安装程序通过专用消息关闭运行中的新版启动器、退出启动器。本会话未启动 GUI（用户已运行 1.7.1，启动新构建只会唤起旧实例）。

## 菜单栏常驻图标（2026-10-28，feature/menubar）

- SPEC 新增“常驻图标”（macOS 菜单栏、Windows 托盘，两端同一菜单）。
- macOS：NSStatusItem，占位图（SF Symbol，单色模板），菜单每次打开重新扫描：显示窗口、本机账号（与主按钮同一检查流程）、检查更新、退出启动器。保留程序坞图标。
- 构建与自检通过；新构建已运行。菜单栏图标是否可见、菜单点击：**未验证**（无截屏与界面操作权限，本机 macOS 27 的窗口列表中看不到状态栏窗口，需用户目视确认）。
- 图标：用户提供自有图标（源图背景已透明，无需抠图）。生成 AppIcon.icns（按 macOS 图标网格留白）、菜单栏单色模板图 menubar.png（36px，线条版：三层窗口 + 星芒）、Windows 用 icon_full_1024.png（无留白）；清除源图主体外的零散像素。构建改用自有图标，不再复制官方 Claude 图标，并在构建前清空输出应用。离屏截图确认侧栏 Logo 已更换。
- 待办：Windows 托盘与 .ico 由 Windows 端用 resources/icon/icon_full_1024.png 生成。

## Windows 1.7.1 发布（2026-10-28，windows-v1.7.1）

- 起因：用户在已安装的 1.7.0 中删除账号，报 PathTooLongException（Claude 缓存路径超过 260 字符）；删除在确认前的检查阶段停止，未移动任何数据。修复见 `a1e06f5`（声明 .NET 4.8 目标框架、longPathAware、遍历用 `\\?\` 前缀，不依赖系统长路径设置）。
- 用户决定两端版本不再要求一致（SPEC 已改）。每个正式 Release 仍须同时带两端清单与安装包；`publish-release.ps1` 不给 macOS 参数时只发布 Windows，从上一个最新 Release 验签带入 macOS 1.7.0 清单与 DMG。
- 已发布 https://github.com/wyl20020808/ClaudeLauncher/releases/tag/windows-v1.7.1 （目标 dev `57f6558`），自建服务 `latest-windows.json` 与 1.2.0 兼容 `latest.json` 切到 1.7.1，macOS 清单未动。脚本两来源复核通过；客户端代码从两个来源取到 1.7.1 并下载成功。
- 环境说明：Claude Code 运行在 Claude 桌面版（MSIX）中，本会话读到的 HKCU 卸载项被重定向，看不到用户真实安装（D:\Claude 多开启动器）的注册信息；此前的临时目录 Setup 测试也写在该重定向视图里。逻辑测试有效，但真实注册表下的覆盖安装需用户在已安装的 1.7.0 中点“检查更新”验证。
- 未验证：用户实机 1.7.0 → 1.7.1 应用内更新（下载、静默卸载旧版、安装到原目录、重新打开）；1.7.1 中实际删除长路径账号。

## macOS 1.7.0 端到端更新验证（2026-10-28，feature/mac-update-e2e）

用 `--update-test`（无对话框、自动接受，开发用）在临时目录的 1.6.0 测试副本上跑真实更新流程，未触碰日常应用：

| 项目 | 结果 |
|------|------|
| 自建服务取清单并验签 | 通过：HTTP 200，709 字节，验签通过，提示 1.7.0 |
| 自建服务下载与校验 | 通过：DMG 2412068 字节，大小与 SHA-256 一致 |
| 挂载、标识与版本核对、同证书检查、替换 | 通过：替换后 1.7.0，`codesign --verify --strict` 通过，签名要求不变 |
| 自建不可达回退 GitHub | 通过：自建地址改为不可达后回退 GitHub 并完成更新 |
| GitHub 跳转主机 | 仅 `github.com` → `release-assets.githubusercontent.com`，均在白名单 |
| 证书不一致拒绝 | 通过：ad-hoc 签名的 1.6.0 副本下载后被拒绝，保持 1.6.0，无暂存残留 |
| 临时文件 | 修复：成功更新后临时 DMG 未清理；替换脚本改为退出时删除自己的工作目录，复测无残留、无遗留挂载 |

- 替换后回滚（新版就位后校验失败）：真实发布包无法构造此失败，由此前替换脚本单测覆盖（签名损坏回滚），未做端到端。
- 新版启动后把旧版备份移到废纸篓：测试时日常启动器占用单实例锁，新副本启动即退出，备份未清理；真实场景下旧进程已退出，**未验证**。
- /Applications 已从 GitHub 正式 DMG 更新到 1.7.0：下载后 SHA-256 一致；`--check-signer` 同证书；签名身份 ClaudeLauncher Local Signing（leaf 5ce1d074…）；自建地址已写入；辅助功能 accessibility=yes；Claude 01（PID 99676）未受影响。旧 1.6 移到废纸篓。
- GUI 中点击“检查更新”未验证（无界面操作权限）；1.7.0 已是最新，下次发布 1.7.1 时可在界面实测。

## 1.7.0 发布（2026-10-28，Windows 发布机）

- Windows 已按 macOS 要求把 DMG 文件名改为 `ClaudeLauncher-x.y.z.dmg`（`550ff18`，自检 131 项通过）。
- 按用户授权运行 `windows/scripts/publish-release.ps1 -MacSize 2412068 -MacSha256 6fd16b9e…6280`：构建 Setup，从草稿下载并核对 DMG，签名 `latest-windows.json`、`latest-macos.json` 和 1.2.0 兼容 `latest.json`，上传自建服务与 GitHub，草稿转正式：https://github.com/wyl20020808/ClaudeLauncher/releases/tag/v1.7.0 （附件：DMG、`ClaudeLauncherSetup-1.7.0.exe`、两份清单）。
- 发布前经用户确认把草稿目标从 main（仍是 1.6 初始提交）改为 dev `5060f14`，标签 v1.7.0 指向该提交；未推送 main。
- 自建服务由旧项目 `D:\Claude-MultiLauncher\updates\server.py` 切换为 `windows/updates/server.py`，旧 `public/` 中的 1.2.0 文件已复制过来；隧道 kaskd 不变。
- 复核：脚本从自建服务与 GitHub 各下载两份清单和安装包，验签与哈希一致；另用客户端代码（含跳转白名单）从两个来源取清单并下载 Setup 成功；自建 `latest.json` 已指向 1.7.0.0，1.2.0 客户端可升级。
- 发布脚本修复（`bc8ecd6`）：包装函数 `Gh` 与 `gh` 同名导致递归，第一次运行在任何构建或上传前失败；改为直接调用 gh.exe 后重跑成功。
- 未验证：客户端实机点击“检查更新”并完成静默安装、1.2.0 客户端实际升级、macOS 客户端实际更新。Setup 与 exe 没有 Authenticode 签名。

## macOS 1.7.0 发布准备（2026-10-28，feature/mac-release-name）

- 草稿 Release v1.7.0 上传 DMG 时实测 GitHub 把附件名 `Claude多开启动器-1.7.0.dmg` 改成 `Claude.-1.7.0.dmg`：GitHub 回退下载会 404，Windows 发布脚本也取不到 DMG。macOS 发布文件名改为 ASCII `ClaudeLauncher-<版本>.dmg`（客户端校验、dmg.sh、SPEC 同步），已替换草稿附件。
- 正式 DMG：`ClaudeLauncher-1.7.0.dmg`，size 2412068，sha256 6fd16b9e8e252d9aa9febef88dc8f18df73c85e242bcf655406e8e9c8a3c6280；签名证书 ClaudeLauncher Local Signing（certificate leaf 5ce1d074…）；构建时设置自建更新地址（UPDATE_BASE_URL，与 Windows BaseUrl 相同）。从草稿回读下载，大小与 SHA-256 一致。
- 自检四组通过（arm64、x86_64）。
- 待 Windows：`Updates.FileName("macos")`、`updates/server.py` 白名单、`Storage.cs` 自检中的文件名改为 `ClaudeLauncher-x.y.z.dmg` 后再运行发布脚本。
- 未验证：真实端到端自动更新（等待 Windows 签名清单并转正式发布）；/Applications 仍为 1.6。

## Windows 1.7.0 更新协议（2026-10-28，feature/windows-sync）

上一轮交接内容（托盘重启动、递归后台存储检查、只显示已有账号、新建提醒、删除规则、Code 状态、登录保护、四页界面、Setup）已在 `ec71c69` 合入 dev，本轮在其上继续。只改 `windows/` 及 SPEC/STATUS。

- 版本 1.7.0（程序集 1.7.0.0）。
- `Updates.cs` 改为新协议：`latest-windows.json` 验签（RSA-3072 + SHA-256，沿用现有密钥）、自建 → GitHub 回退、“前往 GitHub 下载”、HTTPS 与跳转白名单、超时与大小上限、只升不降、`minimumOS`、下载核对失败即删除并换来源、运行前比对 Authenticode 签名者、静默运行 Setup；启动 8 秒后每 24 小时最多自动检查一次。保留 1.2.0 兼容的 `--apply-update`。
- Setup：`MinVersion=10.0.19041`；`/RELAUNCH=1` 时静默安装后重新打开启动器；先卸载再安装逻辑沿用上一轮。
- `updates/server.py`：白名单增加 `latest-windows.json`、`latest-macos.json`、`ClaudeLauncherSetup-x.y.z.exe`、`Claude多开启动器-x.y.z.dmg`，保留 `latest.json` 与 `ClaudeLauncher-x.x.x.x.exe`。
- 新增 `windows/scripts/publish-release.ps1`（取代 `publish-update.ps1`）：构建 Setup、下载并核对草稿中的 macOS DMG、签名两份清单与 1.2.0 兼容清单、上传自建服务与 GitHub 草稿、转正式、两来源复核，失败回滚。
- SPEC 标注【Windows 差异】：无代码签名时无法比对签名者；先卸载再安装导致新版安装失败时不能回滚旧版；`minimumOS` 每段 1～5 位。
- 已执行：`build.ps1`（241 项）、`--self-test`（130 项，含更新协议 32 项）、`test-install.ps1`（3 场景）、`setup.ps1` 及临时目录安装/覆盖/卸载、`publish-release.ps1 -DryRun`（测试密钥）、`server.py` 回环端口白名单测试、旧 `latest.json` 用仓库公钥验签通过。
- 未验证：真实公网更新端到端、正式发布路径（gh 上传/转正式/回滚）、启动器运行时 Setup 的关闭流程、`/RELAUNCH` 重新打开、有签名时的签名者比对、所有 GUI 点击。
- 发布前需要：发布私钥（本机 `%LOCALAPPDATA%\ClaudeLauncher-Publisher\signing-key.dpapi` 不存在）；自建服务恢复运行并确定地址（当前 502）；macOS 端上传 1.7.0 DMG 到草稿 Release 并给出 size/sha256。gh 已登录（wyl20020808）。

## Windows 同步到 1.6（2026-10-28，feature/windows-sync）

从 dev `5ccb1fc` 创建分支，只改 `windows/` 及 SPEC/STATUS 记录，未改 `src/`、`scripts/` 等 macOS 文件。详细对应与差异见 `windows/README.md`。

- 托盘重启动（使用该 PID 自身程序、5 秒后复查第二个主进程）已在 `c00dc9a` 完成，本轮保留。
- 存储校验递归到存储项内部（链接、硬链接、所有者），在后台执行；卡片显示“检查中”，完成后重新扫描并核对 PID 与保护状态，原 PID 退出/替换时不自动重启。
- 只显示本机已有账号、空状态、新建取最小未用编号；新建提醒三选项；“···”菜单（资源管理器显示、复制路径、登录保护、删除/重试删除）；回收站删除按 SPEC 收紧；保守 Code 标签；登录保护（持久化、准入、结束确认）。
- 界面按 `docs/assets/界面.png` 与 macOS 四页改为水墨浅色：实例管理、账号管理、日志记录（导出/清空可用）、系统设置（日志目录、数据目录、检查更新可用，其余静态占位）。插画构建时由 WebP 转 JPEG 内嵌。
- 版本 1.6.0（1.6.0.0）。新增 Inno Setup 安装包 `ClaudeLauncherSetup-1.6.0.exe`，按用户安装到 `%LOCALAPPDATA%\Programs`，已安装时先正常关闭启动器并静默卸载旧版再安装（SPEC 更新与安装），卸载不删账号数据；未做代码签名（无证书，SmartScreen 会提示）。
- Windows 待同步（SPEC 更新与安装）：应用内更新仍是 1.2.0 协议（自建 `latest.json`、单 exe 原地替换）。`latest-windows.json`、RSA-3072 公钥、GitHub Releases 回退、下载并静默运行 Setup 尚未实现，需与发布机密钥和发布脚本一起做。
- 已执行：`build.ps1 -Preview`（241 项断言、`--self-test` 98 项、四页离屏渲染）、`test-install.ps1`（成功/回退/篡改 3 个场景）、`setup.ps1` 及临时目录静默安装、覆盖安装（先卸载旧版）、卸载。
- 未验证：实际 GUI 点击与菜单、登录保护全流程、删除、托盘恢复、真实实例递归检查耗时、“Code 已指定”在真实 MSIX 启动时的表现、Code 实际写入、双账号登录、安装包快捷方式与交互向导、SmartScreen 实际提示。
- 待用户决定：代码签名证书；公开仓库中的自建更新服务器地址（`windows/src/Updates.cs`）；`windows/assets/claude.ico` 为官方图标，已在公开仓库并用作安装包图标。

## macOS 隔离加固（2026-10-28，feature/isolation-hardening）

本节是本轮最新状态；下方旧记录按其版本和测试日期解读，不代表本轮重新验证。已执行 `git pull origin dev`，从 `ad91581` 创建 `feature/isolation-hardening`。按用户要求只修改 `src/main.m`、`docs/`、`README.md`，不修改 Windows、构建脚本或 dev/main。版本号仍是 1.6 / build 7，不以版本号区分此次加固。

### 实现

- Code 状态改为“默认 / 待启动 / 未确认 / 已指定”。仅记录本次启动器向核实的新主进程指定独立配置的事实，不把目录存在或旧进程当成已隔离证据，不读取进程环境变量。重开启动器后已有进程保守显示“未确认”。
- 恢复“··· → 登录 / 重新登录保护…”；新建账号弹出提醒，可选“直接创建”或“进入登录保护”（2026-10-28 按用户要求由强制保护改为可选）。确认前后检查其他运行中、未管理、启动中或检查中的实例。保护持久化到启动器偏好；退出保护需要用户确认，受保护账号不能删除。不能拦截外部启动或系统登录回调。
- 存储递归检查移到后台，各账号独立等待、记录错误。同账号检查中禁止重复打开和删除；完成后重新核对进程、保护状态与根路径。原本要打开的 PID 在检查期间退出或更换时，不自动重启、不静默切换。扫描身份不明时仍全局暂停，以防重复启动。
- LaunchServices 请求超过 35 秒仍未回调时报告超时，但保留启动中占用，不允许重复启动或进入其他账号的登录保护，直到系统返回结果，避免迟到的启动请求干扰保护流程。
- 账号管理页增加登录和隔离说明，并补上原页面未加入窗口的问题；离屏截图改为建窗时选择目标页面，避免截图前切页造成不完整渲染。
- 固定账号目录、01 默认 Code 配置、既有登录数据保持原样。没有读取或修改凭据、读取进程环境变量、退出/登出/强杀 Claude、修改系统权限或迁移账号数据。

### 自检与构建（已执行）

- 使用 `SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh build/isolation-hardening-check`：编译、Info.plist 校验、签名校验与合成自检通过。
- 自检覆盖：原有路径/参数/删除规则，以及登录保护准入、未管理进程与重复主进程、其他账号进行中操作、受保护账号删除拦截、检查期间保护变化和 PID 退出/替换、保守 Code 状态、两个合成账号并发元数据检查及主线程回调、深层 Code 存储链接拒绝。随机测试目录已清理；没有创建真实账号。
- `git diff --check` 通过。

### 界面检查与 GUI 验收

- 离屏渲染：实例页、账号管理说明页已生成并人工核对，文字未被裁切。这只是渲染检查，不是实际点击或登录测试。图片位于 `build/isolation-hardening-check/`，未提交。
- 实际 GUI 点击、登录保护确认/取消与重开保留、检查中连点及删除菜单互斥、正常激活/最小化恢复：**未验证**。
- 新 Claude 进程的 Code 实际写入、真实双账号登录/重新登录、回调归属及彼此登出影响：**未验证**。本轮没有启动或退出真实 Claude 实例，也没有调用真实删除流程。

### 签名与交付

- 已执行用户指定命令 `SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh` 重建日常 `build/Claude 启动器.app`；最终源码编译、Info.plist 校验、签名校验和全部合成自检通过。
- 独立验证构建与重建前日常应用的 designated requirement 相同：`identifier "local.claude.profile-launcher" and certificate leaf = H"5ce1d074d09ff41a6347a3bbcaff92c8fe25bda5"`，使用用户指定固定证书，不使用 ad-hoc。代码哈希会变化；本轮没有重新操作辅助功能授权，授权实效仍需 GUI 验证。
- 不发布、不合并 dev/main。需要用户退出并重新打开启动器才能使用新代码，已有 Claude 实例不会随启动器重建自动重启。

## 1.6 变更（2026-10-28）

- 02～10 启动时设置 `CLAUDE_CONFIG_DIR=<账号目录>/ClaudeCodeConfig`（不存在时以 0700 创建），隔离 Code 标签页的 `~/.claude` 与 `~/.claude.json`。01 不变。依据：官方 4.29.0 程序包只读检查显示桌面端读取 `process.env.CLAUDE_CONFIG_DIR`，并提示可在桌面设置中配置该变量。
- `ClaudeCodeConfig` 纳入存储元数据校验（拒绝链接、硬链接、非本人所有）。
- 删除状态文本中两分支相同的多余三元表达式。
- 构建与内置自检通过（新增配置目录映射断言）。未发布到 releases，未替换日常应用。
- 未验证：真实实例是否把该变量传给 Code 标签页（需重启已登录账号实例，未执行，未触碰登录数据）。已运行实例需正常退出后从启动器重新启动才生效；该账号此前在共享 `~/.claude` 中的 Code 记录不迁移、不删除，仍留在原处。
- 签名：初次为 ad-hoc；后续改用固定证书，见下方第 0 项。

## Windows 整合（2026-10-28，windows-merge）

- 原独立 Windows 启动器（发布版 1.2.0，C# WPF）源码并入 `windows/`，按 SPEC 补齐：`CLAUDE_CONFIG_DIR`、严格参数解析、同账号多主进程报错、35 秒启动超时、存储元数据校验、`--self-test`；删除入口隐藏。
- 构建、自动检查（241 项）和 `--self-test`（60 项）在 Windows 11 实机通过。GUI 与真实实例未验证。实测差异见 `windows/README.md` 和 SPEC 中的 [Windows 差异] 标注。
- 2026-10-28 规格定稿：6 项差异按 SPEC 当前文字确认。Windows 待适配：托盘重启动须使用该 PID 自身的可执行文件（当前用扫描到的首个实例路径），并在重启动后重新扫描，同账号出现第二个主进程时报错（当前未单独检查）。（已在 `c00dc9a` 完成，见上方 Windows 同步记录。）
- 待用户决定：公开仓库含自建更新服务地址（Updates.cs、updates/维护说明.md）和官方图标 windows/assets/claude.ico。

## 界面改版（2026-10-28，feature/ui）

- 按用户参考图改为水墨风：左侧导航四项（去掉参考图中的“5小时限额”“周限额”导航），账号卡片含编号圆标、状态点、目录与 Code 配置标签、插画、主按钮和“···”菜单。
- 卡片右侧限额区域按用户要求保留为空占位并标“未接入”：数据需读取账号凭据，项目约束禁止；参考图中的地区标签未实现。
- 新增“+ 新建实例”、日志记录页（记录底部提示）、系统设置页、`--snapshot` 开发截图参数。界面固定浅色。
- 用户手动实测（01:15 起）：导航、滚动、更多菜单、打开 01 基本正常；01 未重复启动；从新版启动 02 正常，ClaudeCodeConfig 以 0700 创建；“+ 新建实例”创建了 05。复制路径一项未确认。
- 改为只显示本机已有账号，摘要显示“本机 N 个账号 · M 个运行中”。
- 2026-10-28 按用户明确要求清理（均移到废纸篓，可恢复）：旧启动器副本 5 个（Documents/Codex 下 4 个、releases/1.5）；账号目录 Claude-Profile-03、04、05（无运行实例）。保留 01、02 和 build/ 中的当前版本。releases/ 目前为空，日常请用 build/Claude 启动器.app。

## 页面视觉改版（2026-10-28，feature/ui-pages）

- 全部页面使用水墨樱花背景（resources/ui/background.webp），左侧淡化以保证可读性。侧栏增加版本行。
- 账号管理：统计卡（账号总数、运行中、需要处理，均为真实本地状态）、搜索与状态筛选（静态占位）、刷新状态、账号表格（对应实例、运行状态、目录修改时间作为最近使用、“···”菜单可用；编辑按钮为占位）。登录邮箱列显示“不读取”：启动器不读取凭据或账号信息。
- 日志记录：记录本次运行的提示，自动分信息/警告/错误并识别账号；导出日志（保存为文本）与清空日志可用；时间、实例、级别筛选、搜索和翻页为静态占位，只显示最新 10 条；日志不持久化。
- 系统设置：分类导航与各开关、下拉为静态占位；“关闭窗口后继续运行”反映实际行为；辅助功能权限状态与“打开设置”、数据存储路径（点击在 Finder 中显示）可用。
- 构建、自检通过；四个页面离屏截图核对。真实点击未验证。

## 安装包（2026-10-28，feature/dmg）

- 新增 scripts/dmg.sh，生成 build/Claude多开启动器-1.6.dmg（约 1.9 MB，签名、hdiutil verify 通过）。
- 构建改为通用二进制（arm64 + x86_64）；两种架构自检通过（x86_64 经 Rosetta）。
- 已从 DMG 安装到 /Applications/Claude 启动器.app 并启动；辅助功能授权保留（accessibility=yes）。
- 未做 Apple 公证：客户首次打开需手动放行。图标与名称对外分发的许可待用户确认。
- Windows Setup 安装程序列为 Windows 端待办（见 windows/README.md）。

## 更新与安装规格（2026-10-28，feature/update-spec）

- SPEC 新增“更新与安装”：自建服务优先，失败回退 GitHub Releases，两处都失败引导手动下载；按平台签名清单（RSA-3072 + SHA-256，同一把密钥）；只升不降；安装前先卸载旧版（只卸程序，不动账号数据），失败回滚；新旧版本须同一证书。
- 待办 Windows：服务端与清单改为多平台并保留旧 latest.json 兼容；发布脚本（签名、上传自建服务与 GitHub Release、回读校验）；Inno Setup 先卸载再安装；Updates.cs 对齐新协议与回退。
- 待办 macOS：应用内检查更新、验签、DMG 下载安装与回滚、签名要求一致性检查、回退与手动下载入口。尚未实现。

## macOS 自动更新（2026-10-28，feature/mac-update，版本 1.7.0 / build 8）

- 实现 SPEC“更新与安装”的 macOS 客户端：自建服务（可选，构建时配置）→ GitHub Releases → 手动下载；签名清单校验、下载校验、同证书检查、退出后替换与失败回滚、旧版移到废纸篓。
- 自检新增：临时密钥签名与篡改拒绝、XML 公钥导入、版本比较、跳转白名单、安装位置、内置公钥为 RSA-3072；arm64 与 x86_64 均通过。
- 实测：替换脚本在临时目录用假应用包验证了成功、签名损坏回滚、越界路径拒绝；`--check-signer` 接受同证书版本，拒绝系统应用和 ad-hoc 重签副本。
- 未验证：真实端到端更新（需要 Windows 发布机用私钥签出 latest-macos.json 并发布到 GitHub Release；目前尚无 Release，GitHub 回退会得到 404 并提示手动下载）；自建服务地址尚未配置。
- 构建版本升到 1.7.0，DMG 为 build/Claude多开启动器-1.7.0.dmg；/Applications 中仍是 1.6，未替换。

## 已实现

- 10 个固定账号目录；01 沿用原默认目录。
- 官方主进程与目录识别、PID 定向激活、启动防重入、启动器单实例。
- 路径与核心存储元数据校验，不读取登录凭据。
- 原生精简界面、三种按钮配色、官方原版图标。
- 构建及内置自检；中文使用说明和历史实测记录。

## 未解决或未验证

0. 稳定签名（2026-10-28，feature/stable-signing）：build.sh 支持 `SIGN_IDENTITY`。用临时钥匙串中的一次性自签名测试证书实测：两次构建 requirement 均为 `certificate leaf = H"…"`，不含 cdhash，codesign 校验与自检通过；测试钥匙串已删除，用户钥匙串搜索列表未变。同日用户创建正式证书「ClaudeLauncher Local Signing」并为 build/ 中的 1.6 授权辅助功能后实测：临时修改代码重建，CDHash 由 a9fcb638… 变为 be38fd1e…，授权仍为 yes；还原代码重建后仍为 yes。授权身份稳定问题已解决。最小化窗口恢复的 GUI 实测仍未执行（需退出旧版启动器后运行 1.6）。
1. （1.5 ad-hoc 版本，已由第 0 项的证书签名解决，保留原记录）辅助功能授权不生效：2026-10-28 重启 1.5 后仍报告未授权。当前签名按代码哈希识别，前几轮重建使身份变化；尚未读取系统授权数据库确认旧条目具体匹配关系。最新版本的最小化恢复仍未通过实测。
2. （已由第 0 项解决）没有稳定开发签名身份。需要解决后续 UI 重建导致重新授权的问题，再完成窗口恢复验收。
3. 两个真实账号登录、回调归属及相互登出影响未验证。不能保证完全隔离。仍共享应用级加密设施、`claude://` 登录回调、~/Library/Logs/Claude、用户项目文件、网络出口等。不能仅因系统钥匙串共用就推断账号令牌相同；Code 的独立配置需实际验证。目录分离不是安全沙箱，独立系统用户也不等于完全独立的电脑。
4. 深色模式、完整键盘操作及旧版登录保护状态迁移界面未实测。
5. 删除账号：2026-10-28 按用户要求实现（移到废纸篓，01 与运行中账号不可删，二次确认）。自检覆盖删除拦截条件。用户实测删除账号 03：目录已从 Application Support 移除，界面回到“本机 2 个账号”，启动器与 01 进程不受影响；废纸篓内容受系统隐私保护无法从终端核对，由用户在 Finder 确认。

## 兼容行为

1.3 至本轮加固前已移除“单独登录”入口，仅保留旧保护的退出路径。本轮已恢复显式保护入口并沿用同一偏好键，详见最新记录。

## 后续顺序

签名身份稳定性已解决；下一步在用户配合下验证本轮 GUI、登录保护与准确 PID 激活，再验证真实双账号及 Code 实际写入。删除已按用户要求实现，本轮只增加检查和保护互斥，不自动删除数据。后续修改日常 build/ 必须提前提醒，并继续使用固定证书。

历史记录保留原样，其中 1.1 的登录保护入口等描述不代表 1.5 界面。项目整理不声称新增通过任何 GUI 或真实登录测试。

## 项目整理验证

2026-10-28：在新的项目结构内实际运行 build.sh，编译、内置合成自检、Info.plist 和签名校验通过；package.sh 生成 ZIP 并通过完整性检查。发布副本与原 outputs 应用可执行文件相同，原应用未重建。此轮未重新运行 GUI 恢复或登录测试。

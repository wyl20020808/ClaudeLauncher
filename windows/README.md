## Windows 2.0.5 · 主动刷新，启动须确认（本地候选，未发布）

在左侧「网络检测」页点「开始检测」，直接查看本机 DNS、IPv6、默认路由、代理例外、PAC 和本地监听风险。单次快照不保存，不联网、不拦截。要核对按账号归属的连接，请单独手动开始「网络记录」，在详情里点「隐私检测」。[如何解读结果](../docs/CLAUDE-MASTER.md#隐私检测)。

打开后，先点「刷新状态」。页面只显示上次核对的结果和时间。后台不轮询、不监听退出、不读取 Claude 界面。旧用量只作历史参考。看到 01 只表示默认目录，不能证明登录身份或启动来源。

启动未运行的账号时，先核对编号，再确认。离开 Master、隐藏或最小化会撤销尚未发出的请求。切换到其他账号、恢复窗口和退出 Claude 都由用户自行操作。启动检查只核对本机配置和监听状态，不测试连接。

「网络记录」需每次手动开始。切离 Master、最小化或关闭详情即停止，返回后不会续录。更新也需手动检查。装新版前请自行退出旧版 Master，安装器不会替你关闭任何窗口。

下方各节保留历史版本行为。以 [当前规格](../docs/SPEC.md) 和 [事件核对](../docs/STATUS.md) 为准。

## Windows 2.0.4 · 会话同步与进程复核

如果 `ClaudeCodeConfig\skills` 本身是目录链接，同步会话只核对该链接本身。无需删除技能或移动账号目录。启动时仍会单独检查隔离风险。同步目标仍须正常退出，项目和侧栏记录不能经链接写入。

点选账号后，若其他实例在首次扫描或存储检查期间消失，Master 会取消尚未发出的启动请求。若扫描漏掉的原进程还在运行，Master 会保留上次完整清单并等待刷新。

查看「日志记录」时，先按时间核对账号、PID 和创建时间，再看启动回执、父 PID、包版本和退出码。进程先于回执出现时，还需核对后续的「启动调用返回」。这些线索本身无法判定退出原因。Master 不会关闭外部启动的默认实例，也不会自动补开其他账号。

## Windows 2.0.3 · 启动确认与日志

点主窗口的关闭按钮或最小化，会取消还在检查、尚未通过最后启动确认的请求。已经发出的请求不撤回，运行中的 Claude 不受关闭操作影响。从托盘重新点选未运行账号时，仍要单独确认。要退出 Claude，请使用它自己的窗口或托盘菜单。

Master 默认会在后台刷新状态。显示名和项目识别允许 Claude 同时写入或替换相应文件。用量提醒保存失败只记在 Master 内。需要停用用量读取，可在系统设置关闭「显示本地界面用量」。

创建和启动时先看账号编号，直接按回车会取消。确认期间如果 Claude 主进程发生变化或扫描失败，Master 会停止这次启动。请核对正在运行的账号，需要时重新点击。

排查 02、03 消失后出现 01 时，在「日志记录」导出覆盖事发时段的全部实例。按 PID 和创建时间比较「扫描发现」「本轮未见原进程」和「启动调用返回」。01 未指定账号目录时表示按默认目录识别。出现更新后重开标记只能说明进程带有该参数。

## Windows 2.0.2 · 已运行账号只显示状态

02、03 运行时，Master 不会把 Claude 窗口切到前台、还原窗口、再次启动托盘中的实例或请求关闭。请从任务栏或 Claude 托盘图标自行打开窗口。窗口内和全局账号快捷键均已停用，旧设置不会重新启用它们。

只有明确确认后才能启动已停止的账号。进程信息不完整、确认已过期或目标已经运行时停止。无法核实窗口时会提示，不会重试或改为打开 01。
## Windows 2.0.1 · 启动隔离检查

Claude Code 的 `ClaudeCodeConfig\debug\latest` 指向同目录的会话调试文件时通过检查。若索引指向其他账号、文件缺失或目标仍是链接，启动器会显示具体原因。取消打开后，卡片保留该原因供悬停查看。

## Windows 2.0.0 · 启动状态与会话同步

Windows 暂时读不到 Claude 进程路径时，启动器按 PID 和创建时间补查。等待确认期间会阻止重复启动，识别到窗口后显示“已打开”。

会话同步兼容 Claude Desktop 18.57950.1.0 的 Code 记录和旧格式。替换按会话 UUID 匹配，大小写均可，保留原记录文件、字段和侧栏 ID，仅更新标题和最后活动时间。目标记录类型未知或同一 UUID 有多条记录时停止替换。

## Windows 1.9.9 · Claude Master 网络记录

只核查美国代理时，选择实际 Clash 日志，填写 `US=实际节点名`。显式代理另填本机入口，TUN 模式留空。先开始记录，再冷启动 Claude，预览首页可看当时入口是否监听、首批连接选择及证据不足之处。无需选择具体账号。[启动核验说明](../docs/CLAUDE-MASTER.md)

运行 `scripts/build.ps1` 需要 Go 1.24 或更新版本。脚本构建并校验原生 WPF 主程序和配套的 `ClaudeNetworkObserver.exe`，并执行网络监测测试。便携使用时两个文件须位于同一目录。可在「启动行为」开启自动记录，在「网络记录」选账号和时段预览，再用「定位运行」核对启动来源、覆盖时段和该次运行的网络事件。[网络记录说明](../docs/CLAUDE-MASTER.md)

在「系统设置 → 启动行为」可查看当前记录状态、暂停本次记录或打开详情。手动开始后也可关闭详情继续记录。选择时段和账号、点击「预览报告」，开头显示本期见过几次运行、哪些有 Master 创建证据、多少次在 Master 开着时仍有采样缺口。用「定位运行」按 PID 和系统创建时间跳到明细。导出包含整个已预览的范围。[查看双账号实际报告](../docs/examples/claude-master-windows-summary.txt)

冷启动回执取自原有手动流程返回的 Windows 进程句柄。Master 比对句柄创建时间、WMI 主进程 PID、已知安装目录和账号参数，再核对该进程确实拥有可见窗口。实际窗口出现在另一个 PID、多个主进程竞争，或仅有单实例转交调用返回时，保留来源未知。这里核对的是安装位置与系统进程身份。报告不提供 Authenticode 签名鉴定。

开发者可从仓库根目录运行 `windows/scripts/build.ps1 -OutputDirectory build/windows-master` 执行 Windows 隔离测试，随后运行 `build/windows-master/LauncherTests.exe --monitor-ui-load` 复测同一合成日志输入下的采集器 CPU、工作集、写入和 WPF 队列响应。写入计数包含管道，另列实际记录文件增长。测试辅助进程只使用临时目录。

Master 用受限令牌启动采集器。采集器在读取命令前核实自身令牌，并请求和回读禁止创建子进程的 Windows 策略。启动会话或明确保存预览时，宿主在专属目录新建一个文件，采集器只获该文件的追加句柄。只读预览已有记录无需写句柄。若采集器不能核实所需限制，实时记录及导出显示不可用。具体实测和权限适用范围见[验收记录](../docs/CLAUDE-MASTER-VERIFICATION.md)。Windows 安装包最低支持 10.0.19041。[Microsoft 子进程策略说明](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/ntddk/ns-ntddk-_process_mitigation_child_process_policy)

采集器沿用当前用户令牌。临时文件实测表明，普通同级配置允许取得写句柄，带拒绝写入 DACL 的夹具返回 Win32 5。记录目录之外的写入由程序固定路径、逐级校验和独占新建规则约束。另一个实验使用仅限制写入的令牌并加入独立限制 SID，既有记录目录也拒绝新增文件。产品保留原有目录权限。进程身份无法复核时，相应实例的连接与覆盖时长保留未知。[Microsoft 限制令牌说明](https://learn.microsoft.com/en-us/windows/win32/api/securitybaseapi/nf-securitybaseapi-createrestrictedtoken)

`windows/scripts/test-master-package.ps1 -Package <便携 ZIP 或构建目录>` 用交付文件执行独立验收。测试将主程序与采集器复制到临时目录，核验两个测试进程的冷启动及运行中账号的无操作结果回执、后台计时、关闭采集器后重新预览与导出、实际令牌的文件访问，以及配置和输入的前后内容。测试模拟窗口与焦点，并把主程序诊断和采集器记录分别定向到临时目录。

## Windows 1.9.8（2026-11-18）

同一会话在两个账号间来回同步时，即使追加消息后文件修改时间没变，“同步会话”和“最近会话”也能识别有更新的一端。若两个账号都在相同时间修改了会话，启动器会提示无法判定先后，并保留两份内容。升级前已有的关联会在下一次成功同步后启用这项判断。

## Windows 1.9.7（2026-11-17）

跟上 macOS 1.8.7：同步副本的标题不再加「【分组名】」，只有带同步后缀的旧副本在再次同步时去掉同组前缀（去掉后为空或全是空白则保留；来源未分组时借用关联里唯一的分组，冲突或未知不动）；每条副本写入成功后在设置目录的 `session-plain-titles.json` 里记「账号号:会话ID」（不存标题），有记录的不再去前缀，恢复默认设置不清除。“打开并建分组”的指令与 macOS 逐字相同：工具不限，查全分页列表、无法确认所在分组的先不移动、不直接读写 Claude 的本地账号文件、授权确认由用户完成。

## Windows 1.9.6（2026-11-17）

侧栏“用量趋势”页换成“最近会话”（与 macOS 1.8.6 相同）：各账号的会话按修改时间排在一起，每页 10 条可显示全部，行内“同步到…”选目标后进入同步窗口同一预览和确认。只在点进页面、点“刷新”或从这一页同步完成后读取，启动恢复到这一页不读取；结果只在内存。用量趋势停止记录，旧的 `settings.json.usageTrend` 不读不写不清除。见 [发布说明](../docs/RELEASE-windows-1.9.6.md)。

## Windows 1.9.5（2026-11-16）

修复账号目录里有链接（如 `ClaudeCodeConfigskills` 的目录联接）时删除账号报“账号内容含链接”：内部链接不再跟随、随账号一起移入回收站，链接指向的内容不动。见 [发布说明](../docs/RELEASE-windows-1.9.5.md)。

## Windows 1.9.4（2026-11-13）

修复 `ClaudeCodeConfig\skills` 里用目录联接（`mklink /J`）安装的 skill 让账号启动时报“仅支持普通符号链接”：同步白名单位置的联接按符号链接同样判定（目标须为盘符路径，仍查目标位置和内容），提示带出路径。见 [发布说明](../docs/RELEASE-windows-1.9.4.md)。

## Windows 1.9.3（2026-11-08）

修复打开账号时子代理记录误报硬链接，并收紧硬链接检查；建分组指令建好后去掉副本标题的「【分组名】」前缀。见 [发布说明](../docs/RELEASE-windows-1.9.3.md)。

放行子代理记录与同会话、同代理的临时任务输出硬链接；账号内硬链接只允许 `ClaudeCodeConfig/file-history` 及明确形状的 `projects` 会话／子代理记录。敏感配置、缓存或其他位置的名字混入也拒绝。临时目录规范化并逐级检查重解析点和所有者，枚举失败或文件身份／链接数不稳定时最多检查两次，仍无法确认就警告。启动时选择“仍然继续”仅适用于本次启动；同步实际读写仍要求单链接，不能借此绕过。真实账号与 GUI 尚未验收，见 [状态记录](../docs/STATUS.md)。

## Windows 1.9.2（2026-11-06）

跟上 macOS 1.8.1～1.8.3：用量提醒只提示、趋势图长空档断线、页面去说明文字且项目页按钮移到标题行、建分组复用同名分组、预填分组指令同时复制到剪贴板。见 [发布说明](../docs/RELEASE-windows-1.9.2.md)。

## Windows 1.9.1（2026-11-06）

修复同步会话和启动时误报“存储项是硬链接”：Claude Code 在 `file-history` 里会在会话之间硬链接备份，现在只要硬链接都在同一账号目录内就放行，与账号外或其他账号共用的仍拒绝。见 [发布说明](../docs/RELEASE-windows-1.9.1.md)。

## Windows 1.9.0（2026-11-06）

界面改版：整张卡片点击启动、名字旁的额度圆环和倒计时、高清卡片背景、用量趋势页、标题栏跟随主题；修复用量读取缺项（立即读取并短时补读，缺失项显示占位和原因）。真实窗口交互未实测，见 [STATUS](../docs/STATUS.md) 与 [发布说明](../docs/RELEASE-windows-1.9.0.md)。

## Windows 1.8.9（2026-11-04）

同步会话支持按侧栏分组：同步窗口在项目下按来源账号的侧栏分组分层（副本标题不加分组名）；同步完成后可选“打开并建分组”，启动器在目标账号新建会话并预填整理分组的指令，用户检查后自己发送，由 Claude 用官方侧栏工具建原生分组。启动器不写官方分组数据、不代发。见 [STATUS](../docs/STATUS.md) 与 [发布说明](../docs/RELEASE-windows-1.8.9.md)。

## Windows 1.8.8（2026-11-04）

新增问题诊断：只读检查同步会话、项目清单和账号目录的已知问题，报告先给用户看，保存在本机，由用户选择复制或在浏览器里提交到本项目 GitHub。某个记录目录读取出错时只跳过该目录。GUI 点击和提交流程未实测，见 [STATUS](../docs/STATUS.md) 与 [发布说明](../docs/RELEASE-windows-1.8.8.md)。

## Windows 1.8.7（2026-11-04）

同步会话列表改为以来源账号的官方记录为准：归档的会话、改模型或回退留下的旧段不再列出；会话按记录的工作目录归到项目，项目内 worktree 的会话也归到该项目。真实账号和客户端仍未实测，见 [STATUS](../docs/STATUS.md) 与 [发布说明](../docs/RELEASE-windows-1.8.7.md)。

## Windows 1.8.6（2026-11-04）

同步会话的客户机修复：接受 Administrators 组所有的账号目录；不再写死 Claude 版本，改为检查记录格式；同步前检查会话目录所有者。所有者规则只在临时目录实测，真实账号和客户端未验证，见 [STATUS](../docs/STATUS.md) 与 [发布说明](../docs/RELEASE-windows-1.8.6.md)。

## Windows 1.8.5（2026-11-04，同步 macOS 1.7.19～1.8.0）

同步会话（含最新版本替换、新账号提示、多组织目录定位）、新手教程和永久入口、账号表格去内部滚动、两个说明图标、五小时 0% 估算。同步会话没有在真实账号和 Claude 客户端上实测，只做了文件校对和合成数据自检，详情和未验证项见 [STATUS](../docs/STATUS.md) 与 [发布说明](../docs/RELEASE-windows-1.8.5.md)。

- 同步会话逻辑在 `src/SessionSync.cs`（列表、清理、关联、发布、替换、目录定位），组织读取在 `src/Organization.cs`（winsqlite3 只读、DPAPI、BCrypt AES-GCM），自检在 `tests/SessionSyncTests.cs`；不限 Claude 版本，写入前检查目标记录格式是否兼容。`build.ps1` 会拒绝这两个源文件里出现联网或启动进程的 API。
- 启动器自己的记录：`session-links.json`（同步关联）、`initial-sync.json`（待询问的新账号），都在 `%LOCALAPPDATA%\Claude-MultiLauncher`，恢复默认不清除。
- 教程在 `src/Tutorial.cs` 和 `src/LauncherUI.cs`，文档和配图在 `assets/tutorial/`，构建时内嵌。重新生成配图：编译 `tests/UiPreview.cs` 后运行 `UiPreview.exe --guide assets/tutorial`，只用演示数据。
## Windows 1.8.4（2026-10-31，同步 macOS 1.7.18）

隔离检查未通过改为警告，同步链接目标判定对齐 macOS，用量趋势移到账号页，项目页按 macOS 结构重做。验证结果与未验证项见 [STATUS](../docs/STATUS.md)。

## 迁移状态（2026-10-30）

Windows 1.8.4 已包含 macOS 1.7.17 的六批同步：趋势、配置同步、完整项目清单与导入、主题、英文及可靠性修复，详情与未验证项见 [交接回执](../docs/HANDOFF-windows-1.7.17-response.md)。

`scripts/build.ps1 -Preview` 运行旧有检查、新增 `SyncTests` 与离屏预览；`scripts/test-release-verification.ps1` 仅测试发布复核分类，不联网。符号链接无权限时自动使用拷贝；真实链接、真实 GUI 与原生侧栏写入不属于已验证结果。

设置页保留分段布局，更改即时保存并生效。取消保存／撤销按钮和退出前未保存提醒；恢复默认确认后立即保存。更新期间联网开关修改被拒绝或写入失败时弹窗，控件回到已保存值。下方历史验证中的草稿行为已被本节替代。

# Windows 版

按 [跨平台行为规格](../docs/SPEC.md) 实现原生 WPF 界面，两端共用 observer/ 中的监测与报告逻辑。由此前独立维护的 Windows 启动器（发布版 1.2.0）整合而来，2026-10-28 对齐 macOS 1.6，随后升级到 1.7.0 并实现新的更新协议（feature/windows-sync）。Windows 官方版本以本项目 GitHub Releases 中的安装程序为准。

## 技术栈

C# 5 / .NET Framework 4.8 WPF（系统自带），无 NuGet 依赖。构建脚本直接调用系统 `csc.exe`，日常运行与构建都不需要 Python、Node.js 或额外运行时。`scripts/*.py` 和 `updates/server.py` 只供维护者打包和运行自建更新服务。安装包用 Inno Setup 6 生成（仅打包时需要）。

| 功能 | 实现 |
|------|------|
| 枚举进程、主程序路径、命令行、启动时间 | WMI `Win32_Process`（只取 PID、ExecutablePath、CommandLine、CreationDate，限当前会话） |
| 参数解析 | `CommandLineToArgvW` |
| 只读识别窗口 | 按账号、PID 和创建时间核对窗口，用户自己打开已运行的账号 |
| 启动实例 | `ProcessStartInfo`（`UseShellExecute=false`，设置 `CLAUDE_CONFIG_DIR`），返回新进程 PID |
| 单实例 | 按用户 SID 命名的 Mutex，重复打开时激活已有窗口 |
| 存储校验 | `FileAttributes.ReparsePoint`、ACL 所有者、`GetFileInformationByHandle` 链接数（只读属性，不打开内容），存储项内部递归，在后台线程执行 |
| 界面 | WPF 代码构建，水墨五页（实例、账号、项目、日志、系统设置六分类），支持系统／浅／深主题与中文／English |
| 设置 | `%LOCALAPPDATA%\Claude-MultiLauncher\settings.json`（`src/Settings.cs`）；开机启动为 HKCU Run 的 `ClaudeMultiLauncher` 值 |

目录：`src/` 生产源码（`ClaudeLauncher.cs` 核心逻辑，`LauncherUI.cs` 界面与流程，`Storage.cs` 存储校验，`SelfTest.cs` 内置自检），`tests/` 自动检查，`scripts/` 构建、安装包与发布工具，`installer/` Inno Setup 脚本，`assets/` 图标与更新验签公钥，`updates/` 自建更新服务，`docs/` 开发、设计和用户说明。界面插画取自仓库根目录 `resources/ui/*.webp`，构建时转为 JPEG 内嵌，客户电脑不需要 WebP 解码器。

## 构建与自检

在 `windows/` 目录下运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build.ps1
```

该脚本编译 `artifacts/bin/ClaudeLauncher.exe` 和 `LauncherTests.exe`，先跑自动检查，再跑内置自检。加 `-Preview`（或运行 `scripts/preview-ui.ps1`）还会离屏渲染实例、账号、日志三页及系统设置六个分类到 `artifacts/previews/`。单独运行自检（GUI 程序需经管道才会等待退出并输出结果）：

```powershell
artifacts\bin\ClaudeLauncher.exe --self-test | Write-Output
```

自检只使用 `%TEMP%\claude-selftest-*` 随机目录，结束后清理。覆盖范围：

- 账号映射，Code 配置目录映射唯一；
- 参数解析：`=` 和空格两种形式；排除 Helper/GPU/renderer；按路径排除 Claude Code CLI；拒绝重复、相对路径和缺值；
- 01 不传参数，也不继承 `CLAUDE_CONFIG_DIR`；02 正确设置 `CLAUDE_CONFIG_DIR`；
- 存储校验：账号目录及内部深层 junction 拒绝；硬链接逐一核对全部名字，只允许本账号 `file-history`、明确形状的会话／子代理记录，以及对应的 `%TEMP%\claude\<一层>\<会话>\tasks\<代理>.output`。敏感、缓存、未知或其他账号名字混入拒绝；验证临时目录规范化、各级重解析点与所有者，枚举或身份／链接数不稳定不能判通过；非递归复核只看顶层。合成自检也覆盖持续变化、有限重试、原路径被替换，以及启动允许硬链接但同步仍拒绝多链接读写；
- 同账号主进程唯一性；托盘重启动使用该 PID 自身的程序；
- 只显示已有账号、新建取最小未用编号；
- 保守 Code 状态（默认 / 待启动 / 未确认 / 已指定，含 PID 变化、早于请求、重复主进程）；
- 删除准入（01、运行中、启动或检查中、登录保护中均拒绝）；
- 登录保护准入（其他账号、未管理实例、目标重复主进程、其他账号进行中均拒绝）、保护期间只能打开目标、持久化与清除；
- 检查期间原 PID 退出或被替换时不自动重启、不切换；
- 更新协议（一次性 RSA-3072 测试密钥）：`latest-windows.json` 验签与签名原文格式、篡改哈希/大小拒绝、其他密钥拒绝、平台/文件名/版本格式/大小上限/哈希格式/minimumOS 不符拒绝（即使签名正确）、非 Base64 签名与超大清单拒绝、`latest-macos.json` 验签；版本比较只升不降；系统版本比较；Authenticode 签名者规则与未签名文件识别；内置公钥为 RSA-3072。
- 网络边界：`UrlAllowed` 允许本项目清单／Setup 首次请求、同仓库标签下载路径及两个 GitHub 附件主机作跳转；拒绝 HTTP、非 443、用户信息、其他仓库、任意路径、查询串、其他清单、相似域名、自建服务、claude.ai、anthropic.com 等（每个地址首次与跳转两种情形）；未开启更新时检查与下载在创建任何请求前拒绝（请求计数不变）。设置文件默认关闭、保存往返、覆盖不残留临时文件、损坏／未知版本／类型不符回落关闭。
- 系统设置：11 项默认值与 SPEC 一致；单项异常（越界、类型不符、路径当页面名）只回落该项；全部字段往返；导出为 version 1 且不含账号数据；上次页面白名单；开机启动只接受正式安装路径、值比较规则（不读写真实注册表）。
- 账号别名与搜索：≤24 字、去首尾空白、拒绝控制字符；往返；无效条目跳过；损坏／未知版本报错且保留原文件；越界编号拒绝；别名、“账号 NN”、编号、目录均可匹配。
- 账号页与日志页（LauncherTests）：按编号与别名搜索、状态筛选、全选当前结果、部分选中中间态、隐藏选择清除、复制路径只含可见选择；别名写入启动器自己的文件、卡片与表格同步、无效别名不改动、留空恢复默认、不进入设置导出；日志分页（10 条、上／下一页启停）、搜索回到第一页、级别／实例／时间筛选、空结果说明、导出为全部筛选结果且按时间正序、内容只读可选并有全文提示。
- 界面（LauncherTests，合成设置 + 临时路径）：六个分类按钮、假选项已移除；开关即时保存并生效、切换分类保留已保存值；恢复上次页面时默认页面禁用；保存后日志上限截断内存日志、插画隐藏、窗口内提示关闭；恢复默认确认后立即保存；更新检查在未开启时不创建请求；诊断只含版本、系统版本与联网开关。

1.2.0 兼容的 `--apply-update` 原地替换改动后，另运行 `scripts/test-install.ps1`。

## 安装包（Setup）

更新与安装的完整规则（来源回退、清单签名、先卸载再安装、回滚）见 [SPEC 更新与安装](../docs/SPEC.md#更新与安装)，以此为准。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/setup.ps1
```

先执行 `build.ps1`（含自动检查与自检），再调用 Inno Setup 6（`ISCC.exe`，可用 `winget install JRSoftware.InnoSetup --scope user` 安装）生成 `artifacts/setup/ClaudeLauncherSetup-<版本>.exe`（SPEC 文件名）。要求 Windows 10.0.19041 及以上（与清单 `minimumOS` 一致）。产物不提交到 Git。

- 按当前用户安装到 `%LOCALAPPDATA%\Programs\Claude 多开启动器`，不需要管理员权限；创建开始菜单快捷方式，桌面快捷方式可选；“应用和功能”中可卸载。
- 先卸载再安装（SPEC）：用固定 AppId 查当前用户的卸载项；已安装时提示“检测到已安装 x.y.z，将先卸载再安装新版”。随后按 PID 核对、对旧安装目录中运行的启动器窗口发送正常关闭（WM_CLOSE，不结束进程，不涉及 Claude），等待退出；再静默运行旧版卸载程序，等卸载项和旧卸载程序都消失后才安装新版。启动器无法正常关闭（如删除未完成）或旧版卸载失败、超时，都中止安装并提示原因。
- 卸载只删除安装的 `ClaudeLauncher.exe`、`ClaudeNetworkObserver.exe`、卸载程序以及自建更新在安装目录内留下的 `.previous-*`、`.new-*`、`.failed-*` 文件。**不删除任何账号数据目录**（`%APPDATA%\Claude-*`、`%LOCALAPPDATA%\Claude-Data`、商店版 `Packages\Claude_*`），也不删除启动器日志、登录保护和删除状态目录 `%LOCALAPPDATA%\Claude-MultiLauncher`。
- 升级覆盖安装时，Inno Setup 只会请求关闭占用本程序文件的进程（启动器本身），不涉及 Claude。
- 版本号 1.9.9（程序集 1.9.9.0，见 `src/Updates.cs`）；与 macOS 各自递增，不要求一致。
- 安装向导为简体中文：`installer/ChineseSimplified.isl` 取自 Inno Setup 官方源码 `Files/Languages/ChineseSimplified.isl`（6.5.0+；6.7.3 安装包未自带）。
- **代码签名：未签名。** 本机没有代码签名证书，安装程序和 `ClaudeLauncher.exe` 都没有 Authenticode 签名。客户首次运行会看到 SmartScreen“Windows 已保护你的电脑”，需点“更多信息 → 仍要运行”；部分杀毒软件可能更谨慎。需要正式证书（OV/EV）后在打包时对 exe 和 setup.exe 签名，此项待用户决定。
- 应用内更新运行 Setup 的参数 `/SILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH=1`：只显示中文进度窗口（“正在卸载旧版… / 正在安装”），不显示向导页和确认框；`/RELAUNCH=1` 仅在静默模式下让 Setup 装好后重新打开启动器。1.7.1 及更早版本用 `/VERYSILENT`，不显示任何窗口。

## 应用内更新（SPEC 更新与安装）

- 开关（feature/windows-update-boundary 起）：`allowUpdates` 默认关闭，保存在 `%LOCALAPPDATA%\Claude-MultiLauncher\settings.json`；系统设置“关于 → 允许检查 GitHub 更新”切换后需点“保存设置”。未开启时设置页“检查更新”与托盘“检查更新…”都不联网，只提示开启；有未保存设置时不开始；下载期间设置被改则安装前取消并删除临时文件。
- 时机：开启后每次打开启动器检查一次（只在有新版时提示，失败只记日志）+ 手动检查；没有定时或后台重复检查，已删除 8 秒／24 小时自动检查及 `last-update-check`。
- 来源：只用 `https://github.com/wyl20020808/ClaudeLauncher/releases/latest/download/latest-windows.json` 与同 Release 的 Setup；失败时显示原因并提供“前往 GitHub 下载”（打开 Releases 页面）。自建服务与“取较高版本”已从客户端移除（发布脚本过渡期仍为旧客户端同步自建服务）。
- 清单：`platform=windows`、`version` x.y.z、`file=ClaudeLauncherSetup-<版本>.exe`、`size`（1 KB～50 MB）、小写 `sha256`、`minimumOS`、`signature`；签名原文为 platform、version、file、size、sha256 各一行（`\n` 结尾），RSA-3072 + SHA-256（PKCS#1 v1.5），公钥 `assets/update-public-key.xml`（与 macOS 同一把）。清单上限 16 KB。
- 网络：只走 HTTPS（TLS 1.2，证书校验保持系统默认）；所有地址经 `Updates.UrlAllowed` 在创建请求前校验：首次请求只允许上面的清单与严格版本文件名 Setup；不自动跳转，跳转只允许同仓库 `releases/download/<标签>/` 下的同类文件及 `objects.githubusercontent.com`、`release-assets.githubusercontent.com`；一律 443、无用户信息，最多 5 跳。请求不带凭据、不预认证、无 Cookie、不缓存；每次请求 15 秒超时，清单 30 秒、安装包 300 秒总时限，并按清单 `size` 限制下载字节数。
- 只升级不降级；系统低于 `minimumOS` 时只提示不安装。下载到 `%LOCALAPPDATA%\Claude-MultiLauncher\updates\<随机>\`，大小或 SHA-256 不符即删除。
- 运行前再次核对哈希，并比对 Authenticode 签名者：当前程序已签名时，Setup 必须由同一证书签名且签名有效。**当前程序与 Setup 都没有签名，无法比对签名者，只依赖清单签名与 SHA-256**（SPEC【Windows 差异】）。
- 进度窗口（1.7.2 起）：确认“立即更新”后显示“下载 → 校验 → 安装”三步；下载有真实进度（MB 与百分比、来源 GitHub），可取消（取消即删除临时文件，不做任何改动），关闭窗口视为取消；校验时为不定进度；校验通过后提示“启动器即将关闭…完成后会自动重新打开”，2 秒后启动器关闭，Setup 接着显示中文安装进度。不退出、不结束任何 Claude。
- 1.2.0 兼容：程序保留 `--apply-update`（旧清单 `latest.json` + 单个 exe 原地替换），供仍在 1.2.0 的客户端升级到 1.7.0 单 exe。

## 发布（发布机）

两种方式：只发布 Windows 时直接运行 `scripts/publish-release.ps1`（标签 `windows-v<版本>`，从当前最新 Release 带入已签名的 macOS 清单与 DMG，验签核对后一并放进新 Release，自建服务的 macOS 清单不动）；两端同时发布时运行 `scripts/publish-release.ps1 -MacSize <字节> -MacSha256 <哈希>`（标签 `v<版本>`）：构建 Setup → 从草稿 Release `v<版本>` 下载 macOS DMG 并核对 macOS 给出的 size/sha256 → 内存中解密 DPAPI 私钥，签名 `latest-windows.json`、`latest-macos.json`（首行 `macos`、`ClaudeLauncher-<版本>.dmg`、`minimumOS=12.0`）和 1.2.0 兼容 `latest.json`，并本地验签 → 安装包复制到 `updates/public/` → Setup 与两份清单上传到草稿 → 原子切换自建服务清单 → 草稿转正式 → 从自建服务与 GitHub 各下载一次清单和安装包验签核对。上传后先经 GitHub API 下载草稿附件逐字节核对（不符则停在草稿、原 Latest 与自建服务不变），转正式前记下上一版 Latest；只有内容确认不符才回滚（恢复自建清单、改回草稿并显式恢复上一版 Latest），latest/download 最多等 10 分钟，仅缓存未更新或自建服务暂时不可达时保留发布并以状态 2 退出。`-DryRun` 只构建、签名和本地校验，不上传（可用测试密钥）。私钥不落盘、不输出。服务端白名单与维护步骤见 `updates/维护说明.md`。

## 常驻图标（通知区域）

- 启动器运行期间托盘常驻（可在设置“常规”中关闭图标）；关闭主窗口只隐藏（首次弹一次提示），程序和图标继续运行；“关闭窗口后继续运行”关闭时，关闭窗口即退出启动器。左键单击或双击显示主窗口，右键弹出菜单。
- 菜单：显示启动器窗口 / 本机账号（“账号 NN · 运行中/未运行”，进行中时显示检查中、启动中、删除未完成；点击与卡片主按钮走同一流程：PID 核对、登录保护、存储检查）/ 检查更新… / 退出启动器（只退出启动器，不退出任何 Claude；删除进行中时不允许）。
- 每次打开菜单同步重新扫描进程；扫描失败时账号项禁用并显示原因。菜单不显示任何账号内容。
- 安装程序请求退出时发送专用消息 `ClaudeMultiLauncher.Exit`（WM_CLOSE 只会隐藏）；再次打开启动器时用命名事件让已运行实例显示窗口。
- 图标 `assets/app.ico` 由 `scripts/make-icon.ps1` 从 `resources/icon/icon_full_1024.png` 生成（16、20、24、32、40、48、64、256）；16～24 为简化图形。官方 `claude.ico` 与提取脚本已移除。

## 与 SPEC 的对应

- 01 不传覆盖参数，并从子进程环境中移除 `CLAUDE_CONFIG_DIR`；02 为 `%APPDATA%\Claude-Second`；03～10 为 `%APPDATA%\Claude-Profile-NN`。02～10 传 `--user-data-dir`，并设置 `CLAUDE_CONFIG_DIR=<数据目录>\ClaudeCodeConfig`（不存在时创建）。
- 只认官方安装路径：MSIX `WindowsApps\Claude_*\app`、`AnthropicClaude`、`Programs\Claude`、`Program Files`。参数含 `--type=` 的进程排除；Claude Code CLI 虽然也叫 `claude.exe`，按路径排除。未管理目录的官方主进程计入扫描（用于登录保护准入），但不显示为账号。
- `--user-data-dir` 重复、缺值或为相对路径时拒绝识别。任一官方进程无法读取命令行时整体暂停，不启动、不结束进程。不读取进程环境变量。
- 启动时若显示“启动状态待确认”，请等待自动刷新。Windows 有时只能先提供部分进程信息。启动器会按 PID 和创建时间补查映像路径，必要时重读一次进程清单；在等待期内核实唯一主进程和窗口与本次启动回执匹配后显示已打开。若持续提示信息不完整，再核对 Claude 和启动器是否均以普通用户身份运行。
- 同一账号存在多个主进程时报错，不激活、不结束。
- 界面只显示本机已有账号（任一候选目录存在、运行中、启动中或检查中），紧凑排列；无账号时显示空状态；“新建实例”取 01～10 中最小的未使用编号。
- 打开账号：先在后台递归检查存储（卡片显示“检查中”，同账号禁止重复打开/删除），完成后重新扫描，核对原 PID、登录保护状态；原 PID 退出或被替换时报错，不自动重启、不切换 PID。启动前再快速复查目录链与顶层存储项。启动中禁用按钮，35 秒内未出现主进程窗口则报告。
- 新建账号弹出提醒：直接创建（其他 Claude 保持运行）/ 进入登录保护 / 取消，不强制保护。
- “···”菜单：在资源管理器中显示目录、复制目录路径、登录 / 重新登录保护、删除该实例（或“重试删除”）。
- 删除：01 不可删；运行中、启动中、检查中、登录保护中不可删。二次确认后重新扫描、校验路径，把该账号所有候选目录（含 MSIX 虚拟化目录）移到回收站；删除前任一会话中该目录的 Claude 进程（含辅助进程）都会阻止。保留“删除未完成”的重试。
- Code 标签：01“Code 默认”；未运行“Code 待启动”；只有启动器本次 `Process.Start` 返回的 PID、扫描到该账号唯一主进程且启动时间不早于请求时间时显示“Code 已指定”；外部或旧进程、PID 变化、重复主进程均为“Code 未确认”。记录只在内存中，不读取进程环境变量。
- 登录保护：准入前、确认后各扫描一次；其他账号或未管理主进程、目标重复主进程、其他账号检查/启动中都阻止。保护账号保存在 `%LOCALAPPDATA%\Claude-MultiLauncher\login-protection`，重开保留。保护期间只能打开目标账号（仍要求其他 Claude 已退出），不能新建实例、不能删除受保护账号；结束保护需用户确认，有检查或启动操作时暂不允许结束。不自动退出、登出或结束任何实例。
- 不强杀 Claude。

## Windows 实测（2026-10-28，本机 Windows 11，Claude MSIX 4.29.0.0）

以下均为只读检查，未启动新的 Claude 实例，未触碰登录数据：

- 安装位置：`C:\Program Files\WindowsApps\Claude_4.29.0.0_x64__pzs8sxrjxfjjc\app\claude.exe`（文件名小写）；执行别名 `%LOCALAPPDATA%\Microsoft\WindowsApps\claude-desktop.exe` 存在。
- 01 主进程命令行没有参数，而它的 Helper 带 `--user-data-dir=%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc`。也就是说，MSIX 版默认 userData 在 `%LOCALAPPDATA%`，不在 `%APPDATA%`。
- 已有的 02、03 数据位于 `%APPDATA%\Claude-Second`、`%APPDATA%\Claude-Profile-03`；`Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\` 下也有同名的虚拟化目录。
- Helper 均带 `--type=`（gpu-process、renderer、utility、crashpad-handler）；crashpad 的 `--user-data-dir` 值不带引号。
- Claude Code CLI 位于 `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc\claude-code\<版本>\<哈希>\claude.exe`，与桌面版同名。
- 只读检索 4.29.0 的 `app.asar`：包含 `process.env.CLAUDE_CONFIG_DIR`（与 macOS 1.6 的依据一致），也包含 `requestSingleInstanceLock` / `second-instance`。

## 与 SPEC 的差异

1. **01 数据目录**：MSIX 版为 `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc`，旧安装可能是 `%APPDATA%\Claude`。02～10 的基础目录为 `%APPDATA%`，沿用已有数据。商店版可能把目录虚拟化到 `Packages\…\LocalCache\Roaming\`，识别、校验、显示和删除都同时覆盖这两处。（SPEC 已确认）
2. **托盘中没有可见窗口的实例**：只显示运行状态，由用户从 Claude 托盘图标打开。Master 不再次启动程序。
3. **新目录权限**：不修改 ACL，继承 `%APPDATA%` 的默认权限（本人、SYSTEM、Administrators），不等同于 macOS 的 0700。（SPEC 已确认）
4. **所有者校验**：接受当前用户、启动器令牌默认所有者或本机 Administrators 组（提权／关闭 UAC 时建的目录归该组）；其他所有者拒绝（失败即停止）。（SPEC 已确认）
5. **进程范围**：只扫描当前登录会话中的进程。（SPEC 已确认）
6. **额外功能**：本地诊断日志（设置页“本地诊断日志 → 打开”）；1.2.0 兼容的 `--apply-update`。
10. **更新签名者比对**：程序与 Setup 尚无 Authenticode 签名，当前无法执行“同一证书”检查，只依赖清单 RSA 签名与 SHA-256；签名后自动生效。
11. **更新回滚**：Setup 先卸载旧版再安装；新版安装失败时旧版已卸载，不能自动回滚（账号数据不受影响）。
12. **minimumOS 格式**：每段允许 1～5 位数字，以容纳 Windows 构建号（10.0.19041）。
7. **启动请求超时**：`Process.Start` 是同步调用，立即返回 PID 或失败，不存在 macOS LaunchServices“请求超过 35 秒仍未回调”的悬挂状态；35 秒超时只用于等待主进程窗口出现。
8. **Code 已指定的依据**：用 `Process.Start` 返回的 PID 与 WMI `CreationDate`（不早于请求时间）认定“本次启动的新进程”，对应 macOS 的 `NSRunningApplication` 与 `launchDate`。若官方程序启动时转交给其他进程，PID 不匹配，保守显示“Code 未确认”。
9. **1.2.0 遗留的 01 删除标记**：01 不可删，因此 1.2.0 中对 01 发起且未完成的删除无法在启动器内重试，01 会一直提示“删除未完成”。需用户手动处理该标记（`%LOCALAPPDATA%\Claude-MultiLauncher\pending-01`），启动器不自动清除。

## 验证记录

### 设置页分段布局（2026-10-29，feature/windows-settings-layout，对应 macOS 1.7.14）

- 自检（已执行）：`build.ps1 -Preview` 通过，LauncherTests 310 项、`--self-test` 210 项（草稿／保存／撤销／恢复默认等原有设置检查全部沿用并通过，标签名改为短名）。六个分类离屏图已人工查看：首轮发现内容垂直居中、无滚动条时横向偏移、开机启动说明换行压到分隔线、最后一个标签贴边，均已修正。
- GUI（**未验证**）：桌面中的标签切换、滚动、开关与下拉的键盘操作、高 DPI 显示。

### 账号默认用户名与实例卡片精简（2026-10-29，feature/windows-account-names，对应 macOS 1.7.13）

- 位置核对（已执行，只读元数据，未读内容）：本机只有 01 的 `%USERPROFILE%\.claude.json`（当前用户所有、非链接）；02～10 的 `ClaudeCodeConfig\.claude.json` 都不存在，03 的 `ClaudeCodeConfig` 为空目录。02～10 的位置按 macOS 规则推定，**未实测**。
- 自检（已执行）：`build.ps1 -Preview` 通过，LauncherTests 310 项、`--self-test` 210 项。新增：合成文件读取与去空白、控制字符／超长／非字符串／坏 JSON／缺失／目录回落、修改戳变化、候选路径；界面中默认名显示、别名优先与清除后回落、文件变化重读、缺失回落、按用户名搜索、不进入诊断和导出、卡片不再显示目录与 Code 标签、悬停提示包含两者。测试与离屏预览均不读取真实 `.claude.json`。
- GUI（**未验证**）：真实启动器中 01 是否显示本机 Code 用户名、02～10 在使用 Claude Code 后的显示、卡片悬停提示。

### 日志持久化与日志页改版（2026-10-29，feature/windows-log-persist，对应 macOS 1.7.11）

- 自检（已执行）：`build.ps1 -Preview` 通过，LauncherTests 302 项、`--self-test` 198 项。新增：日志文件与 macOS 同格式往返、坏记录与整体损坏处理、数字页码规则；界面中 6 个时间选项与 7 天默认、页码导航、汇总文字、写入文件、重启后恢复、“本次运行”只含新进程记录。日志页与设置页离屏图已人工查看；预览与测试的日志文件写在临时目录并清理。
- GUI（**未验证**）：桌面中的下拉弹出与键盘操作、真实重启／软件更新后日志保留、清空确认、导出对话框。

### 账号页与日志页交互（2026-10-29，feature/windows-accounts-logs）

- 自检（已执行）：`build.ps1 -Preview` 通过，LauncherTests 295 项（新增 26 项账号／日志检查）、`--self-test` 189 项（新增 10 项别名检查）。账号页与日志页离屏图已人工查看，搜索框、筛选、复选框、铅笔按钮、分页无遮挡。
- GUI（**未验证**）：桌面中的实际输入、别名对话框、剪贴板内容、导出文件对话框、清空确认、键盘操作。账号页离屏图中的 03 来自本机已有目录（预览读取目录是否存在，不读取内容）。

### 系统设置六分类（2026-10-29，feature/windows-settings）

- 自检（已执行）：`build.ps1 -Preview` 通过，LauncherTests 269 项（新增 23 项设置界面检查）、`--self-test` 179 项（新增 10 项设置模型检查）。系统设置六个分类的离屏图已人工查看，开关、下拉、按钮无遮挡；首轮发现开关文字缩进 14 px，已修正。
- GUI（**未验证**）：桌面窗口中的实际点击与键盘操作；关闭窗口退出／隐藏、托盘图标显隐、退出前未保存提示；开机启动的确认与真实注册表写入（本轮未在真实 HKCU 中写入）及登录后自动打开；恢复上次页面跨重启；最小化窗口不恢复；提示音；导出文件对话框；复制到剪贴板。

### 网络边界（2026-10-29，feature/windows-update-boundary）

- 自检（已执行）：`build.ps1 -Preview` 通过，LauncherTests 246 项、`--self-test` 169 项（删去取较高版本 6 项，新增 URL 白名单、离线拒绝与设置文件检查）、离屏预览四页与两种更新状态。设置页离屏图已人工查看，新开关默认关闭、无遮挡。
- 真实网络只读复核（已执行，构建产物代码经反射调用内部下载函数，不写日志、不落盘）：GitHub `latest-windows.json` 与 `ClaudeLauncherSetup-1.7.3.exe` 的实际跳转链（latest → 标签路径 → 附件主机）均通过白名单，清单验签通过，Setup 2794723 字节、SHA-256 一致；非白名单首次地址在请求前拒绝。
- GUI（**未验证**）：桌面窗口中切换开关并保存、重开后保持、启动时自动检查的实际提示、未开启时手动／托盘检查的提示、有未保存设置时的拦截、下载与安装流程。

### 自检与自动检查（2026-10-28，feature/windows-sync，已执行）

- `scripts/build.ps1 -Preview`：编译通过。`LauncherTests` 241 项断言通过（含四个页面以合成状态布局、删除确认框默认取消、启动探针验证参数和 `CLAUDE_CONFIG_DIR`）。
- `ClaudeLauncher.exe --self-test | Write-Output`：98 项通过，临时目录已清理。
- 离屏渲染四个页面（合成进程状态，不扫描或启动 Claude），人工比对 `docs/assets/界面.png` 与 macOS 四页：布局、插画、文字无裁切。图片在 `artifacts/previews/`，未提交。离屏渲染不代表桌面输入。
- `scripts/setup.ps1`：生成 `ClaudeLauncherSetup-1.6.0.exe`（约 2.9 MB）。静默安装到 `%TEMP%` 随机目录（`/NOICONS`，不运行程序）：文件版本 1.6.0.0；放入一个模拟的 `.previous-*` 更新备份后静默卸载：安装目录被完整移除，`%APPDATA%\Claude-Second`、`Claude-Profile-03`、`%LOCALAPPDATA%\Claude-Data`、`Claude-MultiLauncher` 均保留，卸载注册表项已清除。随后测试覆盖安装：先装到随机目录并放入模拟 `.previous-*` 备份，再静默运行同一 Setup——旧版先被静默卸载（备份被移除），新版装回同一目录，卸载程序仍为 `unins000`；最后卸载，目录与注册表项清除，账号目录保留。启动器运行中时的关闭流程未测（未启动启动器）。
- `scripts/test-install.ps1`：1.2.0 兼容 `--apply-update` 的成功、回退、篡改 3 个场景通过。

#### 1.7.0 更新协议（2026-10-28，已执行）

- `build.ps1`：241 项断言通过；`ClaudeLauncher.exe --self-test | Write-Output`：130 项通过（新增 32 项更新协议检查，见“构建与自检”）。
- `setup.ps1` 生成 `ClaudeLauncherSetup-1.7.0.exe`；临时目录静默安装（版本 1.7.0 / 1.7.0.0）→ 覆盖安装（先卸载旧版、模拟更新备份被清除）→ 卸载（目录与注册表项清除，账号目录、`Claude-Data`、`Claude-MultiLauncher` 保留）；不带 `/RELAUNCH=1` 的静默安装不会启动启动器。
- `test-install.ps1`：3 个场景通过。
- `publish-release.ps1 -DryRun`（一次性测试密钥、4 KB 假 DMG）：构建、签名三份清单并本地验签通过；DMG 哈希不符时中止。测试密钥与暂存目录已删除。
- `updates/server.py`：把 dry-run 产物放进临时目录、回环随机端口启动，六类文件 200 且字节数一致、Content-Type 正确；路径穿越、`server.py`、`latest-linux.json`、错误版本格式均 404。
- 用仓库公钥校验旧服务目录中 1.2.0 的 `latest.json`：通过，确认这把 RSA-3072 密钥就是 1.2.0 客户端信任的发布密钥。

### GUI / 真实实例（本轮未执行）

- 实际窗口中的点击、页面切换、“···”菜单、新建提醒三选项、登录保护进入/结束/重开保留、检查中连点、删除确认与回收站、导出/清空日志、检查更新：**未验证**。
- PID 激活、托盘恢复（用 PID 自身程序重启动、5 秒复查）：**未验证**。
- 真实 Claude 4.29 实例的递归存储检查耗时（Cache 文件较多时）、“Code 已指定”是否在真实 MSIX 启动时出现：**未验证**。
- Code 标签页是否实际使用 `CLAUDE_CONFIG_DIR`、双账号登录隔离、登录回调归属：**未验证**。
- 安装包：开始菜单与桌面快捷方式、交互式向导、启动器运行中时的正常关闭、`/RELAUNCH=1` 重新打开、SmartScreen 实际提示：**未验证**。
- 应用内更新端到端（真实 HTTPS 自建服务与 GitHub 下载、跳转实际路径、下载后运行 Setup、“前往 GitHub 下载”按钮）：**未验证**。自建服务当前 502，GitHub 上尚无 1.7.0 Release。
- 发布脚本正式发布路径（gh 上传草稿、转正式、两来源复核、失败回滚）：**未验证**，本机没有发布私钥，也没有 macOS 草稿 Release。
- 有 Authenticode 签名时的签名者比对：**未验证**（无证书）。


[Windows] 启动前本机环境检查（2026-10-30）：仅新实例启动前执行；只读系统代理、网卡和常见代理软件进程名，仅连接实际配置的回环地址。列出 Clash Verge、v2rayN、Clash for Windows、Mihomo Party、FlClash、sing-box、Hiddify 等已运行软件。无可用代理时建议在对应软件启用系统代理或 TUN，按钮为“取消／仍然启动”，默认取消；有代理时为“确认启动／取消”。不下载 PAC，不查公网 IP，不验证外网连通性。确认后再次检查存储、扫描进程并核对登录保护状态。


## Windows 1.7.16 功能同步待验收版

设置切换立即保存。通知分类可选择五小时用量提醒（关闭／70／80／90，默认 80）。用量只来自你主动查看时已显示的本地界面；推荐账号依据上次观察，不代表实时剩余额度。
点击实例卡片可确认启动或查看状态。三个点菜单提供启动、查看状态及删除入口。名字右侧偏中间的用量为两个圆环，显示百分比及重置倒计时，缺失项显示 `—` 和“待展开／待读取／未运行”，悬停可看原因及独立标记的历史参考；小于 60% 绿色、60%～80% 黄色、大于 80% 红色。无法解析的重置说明仅在悬停时显示。Claude 关闭窗口后若留在托盘，须从托盘退出。 圆环标题与倒计时固定使用英文，不随界面语言切换。标题为 `5-hour`、`weekly`，时间为 `2h 30m`、`3d 5h` 等简写。

原账号管理改为独立“用量趋势”页，仅保留趋势图、观察值与轮换建议（2026-11-16 已被“最近会话”页取代，见 [SPEC](../docs/SPEC.md) 文首）。账号表、搜索排序、别名编辑及配置同步入口移除，已有别名继续展示。教程入口位于“系统设置 → 关于 → 查看教程”。Windows 2.0.2 已停用账号快捷键。
数据与存储的「导入设置」先显示变化，确认才生效；无效项保留当前设置，不导入账号或凭据。
项目管理可添加本地项目目录。「···」提供追加 CLAUDE.md 交接规则、复制写 HANDOFF.md 指令、交接给其他账号。只追加规则；已有标记不重复写入。接手指令只复制到剪贴板，请自行粘贴发送。同一项目请轮流使用，启动器不负责文件冲突或自动发送消息。
关闭 Claude 后卡片保留上次用量并标注「Claude 未运行 · 上次记录」。提醒按账号持久去重，重启不会重复；看到低于阈值后重新启用。
主题仍为浅色；深色及跟随系统尚未实施。此版本未合并、未发布；真实 GUI 操作尚未验收。

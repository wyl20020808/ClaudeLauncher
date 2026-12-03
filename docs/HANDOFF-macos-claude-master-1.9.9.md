# 给 Mac 端的交接提示词

请在 Mac 的 ClaudeLauncher 仓库同步 Windows 1.9.9 对应的 Claude Master（Claude 大师）监测功能，完成真机验证并修复实际差异。先保存现有工作，获取远端 `dev`、`main` 与标签 `windows-v1.9.9`。在项目开发分支整合代码。先读 `AGENTS.md`、`docs/SPEC.md` 的「Claude Master 网络检测与记录」、`docs/CLAUDE-MASTER.md` 和 `docs/CLAUDE-MASTER-VERIFICATION.md`。对照 `docs/examples/claude-master-us-startup.txt` 查看 Windows 实包脱敏报告。

仓库已有 AppKit 实现 `src/NetworkMonitor.m`、`src/main.m`、`src/Settings.m`，以及共用的 `observer/`，Mac 应复用。Windows 标签里的 Mac 正式附件仍是 1.8.7，交叉构建只核对了两种架构及人工启动输入，新的监测功能尚待真机验证。

## 在隔离 Mac 上执行

1. 在专用测试用户或虚拟机中，用临时 HOME、主目录和合成实例及日志。先核实 Foundation 的应用支持、偏好、日志和临时目录实际指向夹具。保留原来的登录、代理及系统安全设置。采集全程被动，避免测试触及真实 Claude 账号、对话或 Clash 配置。
2. 运行 `(cd observer && go test ./... && go vet ./...)` 与 `python3 scripts/check-macos-manual-open.py`。用项目原有签名身份，执行 `SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh`，随后运行 `"build/Claude 启动器.app/Contents/MacOS/ClaudeLauncher" --manual-open-self-test`。核实 AppKit 宿主及 `Contents/Helpers/ClaudeNetworkObserver` 的签名、架构、系统最低版本、实际权限和启动。记录 macOS 版本、CPU 及 Intel 是原生还是 Rosetta。
3. 先写独立操作台账，再运行下表。产品只能采用自己被动取得的证据。主窗口、菜单栏、默认和多开账号都要覆盖。启用与关闭记录时，传给官方客户端的参数、环境及调用次数应一致。

| 操作 | 报告期望 |
| --- | --- |
| 先开测试桌面实例，十分钟后开大师并开启记录，再激活原实例 | 保留原创建时间，指出大师证据从何时开始，激活单列。早期代理路径和是否存在过另一代大师保留未知。 |
| 先录制，由大师冷启动并再次点击；再模拟 Finder 与大师同时发起 | 只算一个新运行。LaunchServices 仅有请求与回调时写「Master 发起过请求，创建来源未知」。旧进程和 PID 重用不得继承新启动结论。 |
| 明确指定本地入口和美国节点，分别制造匹配、DIRECT、清单外、无日志、仅入口和无监听 | 有实例与逐流证据才能判断路径。同名 CLI、浏览器域名、端口重用不能冒认。macOS 的进程和连接快照若不能完整列出监听端口，必须保留未知。 |
| 共享节点双实例、选录 A 后预览 B、轮换日志、暂停、休眠唤醒、采集器意外退出 | 实例独立归属，并发时长取并集。回看 B 时实时采样继续。不得把 A 的历史可读性算给 B，不能把空档补成连续覆盖。 |
| 只读预览、明确导出、记录目录拒写 | 未授权预览不建记录，显式导出与该次预览逐字节一致，写失败显示原因。比较夹具源文件及普通同级配置前后哈希。核对实际助手的文件写入、文件读取、网络及创建子进程能力，逐项区分系统强制与程序约束。 |

交回系统与签名信息、预期／实际／仍未知对照、测试命令和一份实际脱敏导出。真实公网出口只有独立末跳凭据才可核实。最有价值的补充样本是同一测试机上「启动前显式代理未开」与「代理开启且命中指定节点」两次已知操作，附启动时间、被动采样与脱敏日志。若需要确认公网 IP，再提供可匹配的脱敏末跳记录。没有某种硬件或证据时，明确列出未验证项。

Mac 发行版本沿 macOS 自己的版本序列递增。真机验收完成后按本项目既有授权和发布流程处理 DMG、签名清单和两端附件，保留 Windows 已发布的安装包与清单。

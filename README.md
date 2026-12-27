# Claude Master

[![macOS release](https://img.shields.io/github/v/release/wyl20020808/ClaudeLauncher?filter=macos-v*&sort=semver&label=macOS&color=a8765a)](https://github.com/wyl20020808/ClaudeLauncher/releases/latest)
![platform](https://img.shields.io/badge/macOS-12%2B-lightgrey)
![platform](https://img.shields.io/badge/Windows-10%202004%2B-lightgrey)
![language](https://img.shields.io/badge/Objective--C-AppKit-blue)

**Claude Master**（中文名「Claude 大师」）面向 Windows 和 macOS，提供 Claude 桌面多账号管理、只读网络检测、连接记录和异常提醒。

关心启动时的美国代理时，在网络记录中填写 `US=实际节点名`、选择 Clash 日志并先开始记录。默认预览按整台电脑列出 Claude 冷启动时的代理监听状态、首批连接决策和缺失证据。独立末跳记录可另外核对指定的美国出口 IP。[设置和报告读法](docs/CLAUDE-MASTER.md)

每个账号使用独立数据目录。多个已登录的账号可以同时工作。macOS 和 Windows 2.0.4 及以前可在 **系统设置 → 启动行为** 开启「打开 Claude Master 时自动记录」。从 **日志记录 → 网络记录…** 选择账号和时段，报告开头显示看见几次运行、几次能核实由 Master 创建、几次有采样缺口。按创建时间可定位单次运行、核对 Clash 证据并导出当前预览。收到平台停用通知时，也可以标记收到时间。网络记录从 Windows 1.9.9、macOS 1.8.8 起提供。macOS 版已在 Apple M4 上用合成桌面实例核对。[macOS 验收范围与实际导出](docs/ACCEPTANCE-macos-claude-master-1.9.9-baseline.md) [使用方法与证据判读](docs/CLAUDE-MASTER.md)

> **Windows 2.0.5 本地候选，未发布**　点「刷新状态」查看快照。后台不查账号、窗口或用量，不自动记录或检查更新。仅手动选择并确认后才能启动未运行的目标。[事件核对与验证范围](docs/STATUS.md)

> **Windows 2.0.4（2026-12-17）** 修复 `skills` 目录链接阻止会话同步的问题。点选账号后如果进程发生变化，Master 会取消尚未发出的启动请求。日志补充了进程退出和启动回执信息。[更新说明](docs/RELEASE-windows-2.0.4.md)

> **macOS 1.9.5（构建 46，2026-12-12）** 手动启动时，所有存储隔离检查失败都提供「继续启动」。风险提示列出具体问题，授权只对本次启动有效。修复两类账号内部链接误报。[更新说明](docs/RELEASE-macos-1.9.5.md)

> 非官方工具，与 Anthropic 无关联。所有管理功能只在本机执行，不向 Claude／Anthropic 发送任何请求。

![Claude 启动器 macOS 实例管理页](docs/assets/screenshot-macos.png)

<sub>截图为离屏渲染，账号与用量均为合成数据。</sub>

## 目录

开发交接见 [macOS 网络检测](docs/HANDOFF-macos-network-check.md)。当前优先完成 Mac 端，Windows 2.0.5 暂不发布。

- [功能](#功能)
- [安装](#安装)
- [使用](#使用)
- [隐私与本地边界](#隐私与本地边界)
- [账号隔离说明](#账号隔离说明)
- [开发](#开发)
- [项目结构](#项目结构)
- [文档](#文档)

## 功能

| 模块 | 说明 |
|------|------|
| 实例管理 | 最多 10 个账号（01～10）。点未运行的卡片，核对编号并确认启动。从 Windows 2.0.2 和 macOS 1.9.2 起，运行中的账号只显示状态。删除已退出账号需确认并移到回收站或废纸篓。 |
| 本地用量 | Windows 2.0.5 只显示 Master 保存的历史记录。macOS 可读取本地官方界面已有的限额控件。 |
| 最近会话 | 公共清单项目下的未归档会话按时间排序。主动进入、刷新或从本页完成同步时读取列表，只保存在内存中。 |
| 项目管理 | 各账号共用项目目录清单。可识别并导入本机目录，手动复制路径或选择未运行的账号并确认启动。 |
| 同步会话 | 把一个账号的本地会话清理后放到另一个账号继续工作，不带账号信息，只在本机读写，第一条消息由你发送（不限 Claude 版本，写入前检查目标记录格式） |
| 网络检测 | Windows 2.0.5 本地候选版新增左侧入口。点「开始检测」查看本机 DNS、IPv6、路由和代理风险。网络记录需单独手动开启。 |
| 日志记录 | 启动器自身日志持久保存，按时间／实例／级别筛选、搜索、分页、导出。 |
| 系统设置 | 关闭行为、菜单栏、启动页、刷新频率（Windows 2.0.5 改为手动）、插画、通知、日志上限、登录启动（开关）、界面语言（简体中文／English，macOS）、手动更新。 |
| 软件更新 | 默认关闭。Windows 2.0.5 开启后仅供手动检查。macOS 可在启动时检查。只使用本项目 GitHub Releases，下载后验签再安装，仅替换 Master。 |

## 安装

### macOS

1. 从 [Releases](https://github.com/wyl20020808/ClaudeLauncher/releases/latest) 下载 `ClaudeLauncher-1.9.5.dmg`。
2. 打开 DMG，把「Claude 启动器」拖到「应用程序」。
3. 首次打开若提示无法验证开发者：在 Finder 中右键应用选「打开」，或到「系统设置 → 隐私与安全性」点「仍要打开」。

支持 macOS 12 及以上的 Apple 芯片和 Intel Mac（通用二进制），本机需已安装官方 Claude 桌面版。读取本地用量需要在「隐私与安全性 → 辅助功能」中自行允许本应用，程序不会自动修改权限。

> 应用使用固定的自签名证书签名，未经 Apple 公证。辅助功能授权由 macOS 管理，签名身份改变时可能需要重新授权。

### Windows

Windows 版为独立的原生实现（C# / WPF），安装包 `ClaudeLauncherSetup-<版本>.exe` 发布在 Releases 中，需要 Windows 10 2004（19041）及以上。构建与验证见 [Windows 开发说明](windows/README.md)，发布记录见 [项目状态](docs/STATUS.md)。

## 使用

- Windows 2.0.5 先点「刷新状态」。点未运行的账号卡片，或用「+ 新建实例」选择第一个空闲编号。核对编号后确认启动，默认取消。Windows 2.0.3 和 macOS 1.9.2 遇到进程变化或扫描中断会取消尚未发出的请求。恢复后请重新选择。
- 已登录的账号可以并行使用。请从 Dock、任务栏或 Claude 自己的窗口切换、恢复和退出。收起或退出 Master 不会关闭 Claude。
- **macOS 登录保护可选。** 新建时选择保护，已有账号用「··· → 登录 / 重新登录保护」。其他实例仍在工作时可稍后再登录。若要进入保护，请保存工作并自行正常退出其他实例。进入保护不会启动账号，如有需要请再点目标卡片并确认。保护期间仅目标账号可启动，项目打开、交接及会话同步暂停。发现冲突请暂停登录。完成登录并核对身份，或取消浏览器登录后，手动结束保护。保护只约束 Master，无法指定浏览器回调落在哪个窗口。
- 以下用量读取仅适用于 macOS 及 Windows 旧版。聚焦或点击实例管理页时尝试读取一次本地用量。手动展开官方 Code 用量弹窗且收到有效通知时，也会为该账号尝试读取一次。登录保护期间隐藏用量。观察值和倒计时不能代表服务器实时额度。
- 在「项目管理」中添加目录或识别并导入。选择未运行的目标并确认启动后，在 Claude 中选择该文件夹。目标已在运行时可以单独复制路径。

完整说明见 [使用说明](docs/使用说明.txt)。

## 隐私与本地边界

- 设置、账号、项目、日志和用量功能只读写本机数据，不向 Claude、Anthropic 或其遥测／登录服务发送请求，也不通过 CLI、浏览器或代理间接触发查询。
- 不读取、复制或打印登录凭据。Windows 2.0.5 不再为用量读取 Cookie。旧版用量归属只对 Cookies 中的非登录字段 `lastActiveOrg` 计算本地指纹，不解密，不访问钥匙串。唯一例外：会话同步的目标账号有多套账号／组织目录时，点击同步后解密这一个字段以确定写入目录，可能弹出钥匙串提示。
- macOS 用量只复制官方界面已提供的辅助功能属性，不轮询、不代点、不打开弹窗。未公开相应控件的实例可能读不到新用量。
- macOS 启动确认只查看本机代理配置、主网络接口和常见代理软件。不探测端口，不显示代理或 PAC 地址，不能据此判断实际出口。
- 问题诊断的“提交到 GitHub”只是用浏览器打开本项目的新建问题页（报告已预填），由你自己检查和提交；启动器不上传、不带令牌。
- 唯一的联网功能是软件更新：默认关闭，固定只访问本项目 GitHub Releases，清单经 RSA-3072 签名校验。
- 启动器数据保存在 `~/Library/Application Support/Claude Launcher`（项目清单、日志、运行锁），偏好与别名保存在本机用户偏好中。

完整规则见 [SPEC](docs/SPEC.md) 与 [AGENTS.md](AGENTS.md)。

## 账号隔离说明

| 账号 | 数据目录（`~/Library/Application Support/` 下） | Claude Code 配置 |
|------|------|------|
| 01 | Claude（官方默认目录） | 默认 `~/.claude` |
| 02 | Claude-Second | `<账号目录>/ClaudeCodeConfig` |
| 03～10 | Claude-Profile-03 ～ Claude-Profile-10 | `<账号目录>/ClaudeCodeConfig` |

- 已有目录直接复用，固定编号不迁移、不合并。删除仅通过「···」菜单二次确认后移到废纸篓；01、运行中或启动中的账号不可删除。
- 独立目录**不是安全沙箱**：系统权限、钥匙串加密设施、浏览器登录回调、`~/Library/Logs/Claude`、网络与本地服务仍可能共享。
- 项目文件由同一 macOS 用户下的所有账号共享，包括 `CLAUDE.md`、`.claude/settings*.json`、`.mcp.json`。同一项目请轮流使用，启动器无法检测同时编辑。

## 开发

构建需要 macOS、Xcode Command Line Tools 和 Go（网络观察助手使用 Go 1.24～1.26）。日常运行与构建不依赖 Python 或 Node.js。冷启动只支持 `/Applications/Claude.app` 或 `~/Applications/Claude.app`。隔离自检使用合成数据，无需启动官方客户端。

```bash
SIGN_IDENTITY="ClaudeLauncher Local Signing" /bin/zsh scripts/build.sh
```

构建输出到 `build/Claude 启动器.app`，并自动运行内置自检。复测 macOS 登录及启动保护时，在已有本地工具链和固定签名证书的环境中运行以下两条命令。

```bash
python3 scripts/check-macos-manual-open.py
/bin/zsh scripts/test-macos-isolated.sh
```

| 命令 | 用途 |
|------|------|
| `scripts/build.sh [输出目录]` | 构建通用二进制并运行 `--self-test` |
| `python3 scripts/check-macos-manual-open.py` | 检查启动入口和禁止的窗口操作，仅开发验证使用 Python |
| `/bin/zsh scripts/test-macos-isolated.sh` | 核验隔离目录，在 `build/mac-login-qa` 独立构建、验签，运行内置自检、手动启动替身测试和离屏 UI 自检 |
| `/bin/zsh scripts/test-macos-isolated.sh --manual-open-self-test` | 用上述已构建的测试包复测手动启动，替身不操作真实账号 |
| `/bin/zsh scripts/test-macos-isolated.sh --ui-self-test` | 用同一测试包复测原生控件，离屏截图保存在 `build/mac-ui.*`。真实窗口和登录结果需要单独验证 |
| `scripts/dmg.sh` | 生成拖拽安装的 `build/ClaudeLauncher-<版本>.dmg` |
| `scripts/publish-macos.sh [--dry-run]` | 构建、签名清单并发布到 GitHub Releases |

重新构建不会更新 `/Applications` 中的已安装版本。日常开发在 `dev` 分支，验证后合并到 `main`；发布需手动运行发布脚本。签名、发布与验证流程见 [开发流程](docs/DEVELOPMENT.md)。

## 项目结构

```text
src/
  main.m                  应用界面、进程管理与内置自检
  Settings.h / .m         设置校验、日志筛选与持久化、更新地址白名单
  Projects.h / .m         项目清单与路径校验
  ProjectImport.h / .m    本机目录识别与批量导入
  UsageInterface.h / .m   只读 Code 用量控件与账号归属校验
  UsageHistory.h / .m     旧用量读取已停用，保留会话同步所需的组织目录匹配
resources/                图标、界面插画、更新公钥与安装辅助脚本
scripts/                  构建、打包、DMG 与发布脚本
windows/                  Windows 原生实现
docs/                     规格、状态、使用说明与研究记录
AGENTS.md                 开发约束
```

## 文档

| 文档 | 内容 |
|------|------|
| [Claude Master 产品定义](docs/CLAUDE-MASTER.md) | 品牌定位、多开与网络环境防护、双端首版验收场景 |
| [docs/SPEC.md](docs/SPEC.md) | 两端共同遵循的行为规格 |
| [docs/STATUS.md](docs/STATUS.md) | 版本、发布记录、验证结果与已知问题 |
| [docs/使用说明.txt](docs/使用说明.txt) | 日常使用说明 |
| [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) | 开发、签名与发布流程 |
| [docs/USAGE-RESEARCH.md](docs/USAGE-RESEARCH.md) | 本地用量读取的调查与边界 |
| [AGENTS.md](AGENTS.md) | 本地优先与安全约束 |

应用图标为项目自有图标；名称中的“Claude”仅用于说明用途，对外分发前请自行确认商标使用许可。

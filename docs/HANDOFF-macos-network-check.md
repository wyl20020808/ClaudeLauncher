# Mac 端接力开发「网络检测」

2026-12-27 · Windows 参考提交 `96773fd` · 目标分支 `dev` · macOS 待实现

## 给 Mac 端的任务

> 请先保留本机未提交的工作，获取 `origin/dev` 最新版本，确认包含 `96773fd`。阅读 `AGENTS.md`、本文和 [行为规格](SPEC.md)。在原生 Objective-C / AppKit 界面加入「网络检测」一级页，完成只读检查、合成测试和 Mac 验收。先在 Mac 上解决体验和证据判读问题，把通过验证的改动及测试结果同步回 `dev`，供 Windows 下一轮对齐。暂缓 Windows 开发和发布。本轮不改 `main`、不打标签、不发布安装包。

如果本地 `dev` 与远端分叉，先核对差异，保留 Mac 未推送的提交和工作区改动。禁止用整目录覆盖或强推。若本地 `dev` 干净且能快进，可执行以下命令。

```sh
git fetch origin dev
git switch dev
git merge --ff-only origin/dev
git merge-base --is-ancestor 96773fd HEAD
```

## 页面与行为

[Windows 检测前](assets/windows-network-check.png) · [检测结果示例](assets/windows-network-results.png) · [判读说明](CLAUDE-MASTER.md#隐私检测)

两张图均为离屏合成示例。请按 Mac 现有界面风格实现。

1. 左栏顺序为实例管理、最近会话、项目管理、**网络检测**、日志记录、系统设置。支持设置为启动页及恢复上次页面。旧设置仍要打开原页面。
2. 初始页列出 DNS、IPv6 与路由、系统代理与端口、账号连接与出口。点「开始检测」读取一次，结果在原页显示时间、覆盖范围与风险。点「重新检测」再读一次。切页、启动恢复、激活或更换主题均不触发检测。结果不落盘。
3. 「网络记录…」是独立入口。检测不能创建或启动记录、读取历史日志、授权自动记录或改变已有设置。Mac 现有授权与窗口关闭行为独立于 Windows，保留当前 Mac 规则。若已有获授权记录，只使用这一轮已归属的信号。新一轮清空旧摘要，明确显示中断和缺失证据。
4. 仅查本机已有配置和系统表。禁止解析域名、执行 PAC、连接代理或回环端口、外部查 IP、模拟断线、熔断、安装组件、改动网络或操作 Claude。检测页不显示或保存地址、域名、节点名、凭据、原始日志或会话内容。无法被动确认的项目显示「未知」。

## 代码入口和平台差异

| 入口 | 需要核对的内容 |
|---|---|
| [src/main.m](../src/main.m) | 侧栏 `nav`、`navItem:symbol:index:`、`self.pages`、`showPage:`、`navigate:`、启动页选项、引导定位及离屏测试。Mac 已保存的 0–4 分别指实例、最近、项目、日志、设置。建议新页用 5，视觉顺序用 0、1、2、5、3、4。核对选中条位置和按钮 tag。 |
| [src/Settings.m](../src/Settings.m) | 普通设置和导入设置两处 `startPage` 白名单均需支持新页。验证 `lastLauncherPage` 旧值 3 和 4 不变。 |
| [src/ProxyCheck.m](../src/ProxyCheck.m) | 复用系统代理读取和 `ProxyFindings`。分别判断 DNS 来源、地址范围、IPv4 和 IPv6 默认及分段路由、代理例外、PAC 与本机监听。不可读取或不支持时给出缺口，不能用已配置代理推断可用。 |
| [src/NetworkMonitor.m](../src/NetworkMonitor.m) | 在 `consume:` 中处理已授权记录的消息。只读结构化字段，不解析展示文本。Mac 已有用户授权的自动记录，关详情后仍可能继续。按记录轮次区分与清理，不能因进入检测页改变录制状态。 |
| [共享采集器](../observer/model.go) | `privacySignals` 生成分类，[消息输出](../observer/main.go) 在现有 `event` 和 `alert` 上附加可选的 `signals` 数组。沿用同一份代码，缺失或无法识别的字段不能升级成确定结论。 |
| Windows 参考 | [检测判定](../windows/src/PrivacyCheck.cs)、[结果布局](../windows/src/PrivacyView.cs)、[主界面入口](../windows/src/LauncherUI.cs)、[会话归属](../windows/src/NetworkMonitorWindow.cs)、[中英文词条](../resources/i18n/english.strings)。 |

### 信号判读

仅汇总有效账号 1–10 的已知信号，按账号去重。全局「监测空档」「监测覆盖不足」及消息中断单独展示。风险、匹配和缺口可同时存在。

| 信号 | 含义与限制 |
|---|---|
| `direct`、`bypass`、`failed`、`node-other` | 直连规则、跳过指定入口、代理失败、节点不符。不能据此认定最终公网出口或发生回退。 |
| `dns`、`dns853`、`ipv6`、`udp443`、`stun` | 出站端口或地址线索。不能据此确认协议、实际解析器、WebRTC 泄露或本机对外 IP。 |
| `proxy`、`exit`、`exit-match`、`exit-other`、`exit-multiple` | 代理逐流记录、匹配末跳、清单内、清单外、同账号同轮多出口。双栈和分流也可能出现多个地址。没有末跳证据时公网出口未知。 |

## Mac 验收与回传

- 先运行 [Go 夹具](../observer/privacy_test.go) 和只读能力测试。按仓库的隔离流程执行 `/bin/zsh scripts/test-macos-isolated.sh --all`，补充网络页的自检与离屏截图。使用本机合成数据，不接触客户机和真实登录数据。
- 复测旧页恢复、手动一次检测、空闲零检测、无网络记录、采集缺口、多网卡、链路本地 IPv6、缺少监听证据、DIRECT 和出口不符。核对账号之间不串线，旧轮次不会进入新结果，切页和主题变化不触发重查。
- 将 Mac 的提交号、实测系统和芯片、通过与未验证项、脱敏截图、两端差异及 Windows 待同步事项写入 [项目状态](STATUS.md)。共享行为变化同步更新规格和说明。把已验证改动推到 `dev` 后，Windows 再从远端获取该提交对齐。
- Windows 侧已验证 632 项主测试及 250 项打包检查，并以 Go 1.26.11 为 Darwin arm64、amd64 分别交叉编译采集器和测试程序。尚未在 Mac 上运行这些程序，AppKit 页面、签名构建、真实桌面操作与系统读取均待 Mac 端验证。

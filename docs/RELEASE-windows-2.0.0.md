# Windows 2.0.0 · 启动状态与会话同步

- 启动 Claude 后，Windows 偶尔会延迟提供进程路径。启动器现在按 PID 和创建时间补查，等待确认期间阻止重复启动，确认窗口后显示“已打开”。
- 会话同步支持 Claude Desktop 18.57950.1.0 的新版 Code 记录和旧记录。即使目标文件名与会话 UUID 不同、UUID 含大写字母，也能保留原记录和侧栏 ID。替换仅更新标题和最后活动时间。若目标记录类型未知或同一 UUID 对应多条记录，会在写入前停止。

Windows 安装包为 `ClaudeLauncherSetup-2.0.0.exe`，包含启动器和采集器。更新清单使用项目原有 RSA 密钥签名，安装程序未做 Authenticode 签名。本次发行沿用 macOS 1.8.8 的 DMG 和更新清单。

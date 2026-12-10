# macOS 1.9.1 预览分区缓存修复

此前，账号的顶层缓存可以通过检查，但点击账号时仍可能在 `Partitions/launch-preview-static/Cache` 遇到“路径是符号链接”。新版能识别同一账号、同一预览分区的专属缓存，以及直接指向系统空设备的 HTTP 缓存。遇到共享、断开或无法确认的缓存链接，弹窗会显示原因及读到的链接目标。

**客户测试**　打开「系统设置 → 关于」检查更新，安装后确认版本为 **1.9.1**，再点击此前打不开的账号。如果仍弹窗，请选「取消」并截取完整提示，保留“链接指向”一行。私人目录名可以打码。

[下载 macOS 1.9.1 安装包](https://github.com/wyl20020808/ClaudeLauncher/releases/download/macos-v1.9.1/ClaudeLauncher-1.9.1.dmg)

Windows 正式更新沿用 2.0.0。

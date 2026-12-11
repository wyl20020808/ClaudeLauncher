param([switch]$Preview, [switch]$CompileOnly, [string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$bin = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) } else { Join-Path $projectRoot 'artifacts/bin' }
[IO.Directory]::CreateDirectory($bin) | Out-Null
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path (Join-Path $framework 'csc.exe'))) { $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$compiler = Join-Path $framework 'csc.exe'
$references = @('System.dll', 'System.Core.dll', 'System.Management.dll', 'System.Xaml.dll', 'System.Web.Extensions.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll')
foreach ($name in @('WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll', 'UIAutomationClient.dll', 'UIAutomationTypes.dll')) { $references += Join-Path $framework ('WPF\' + $name) }
$arguments = @('/nologo', '/optimize+', '/platform:anycpu', '/utf8output')
foreach ($reference in $references) { $arguments += '/reference:' + $reference }
$icon = Join-Path $projectRoot 'assets/app.ico'
if (-not (Test-Path -LiteralPath $icon)) { throw 'Missing assets/app.ico. Run scripts/make-icon.ps1.' }
$arguments += '/resource:' + $icon + ',ClaudeLauncher.Icon'
$arguments += '/resource:' + (Join-Path (Split-Path $projectRoot -Parent) 'resources/i18n/english.strings') + ',ClaudeLauncher.English'
$arguments += '/resource:' + (Join-Path $projectRoot 'assets/update-public-key.xml') + ',ClaudeLauncher.UpdateKey'
# 界面插画：仓库中的 WebP 在构建时转为 JPEG 内嵌，客户电脑无需 WebP 解码器。
Add-Type -AssemblyName PresentationCore
$art = Join-Path (Split-Path $projectRoot -Parent) 'resources/ui'
$ui = Join-Path $projectRoot 'artifacts/ui'
[IO.Directory]::CreateDirectory($ui) | Out-Null
$widths = [ordered]@{ 'background' = 1254; 'sidebar' = 544 }
foreach ($name in $widths.Keys) {
    $source = Join-Path $art ($name + '.webp'); $target = Join-Path $ui ($name + '.jpg')
    if (-not (Test-Path -LiteralPath $source)) { throw ('Missing UI artwork: ' + $source) }
    if (-not (Test-Path -LiteralPath $target) -or (Get-Item -LiteralPath $target).LastWriteTimeUtc -lt (Get-Item -LiteralPath $source).LastWriteTimeUtc -or (Get-Item -LiteralPath $target).LastWriteTimeUtc -lt (Get-Item -LiteralPath $PSCommandPath).LastWriteTimeUtc) {
        $stream = [IO.File]::OpenRead($source)
        try { $frame = [Windows.Media.Imaging.BitmapDecoder]::Create($stream, 'None', 'OnLoad').Frames[0] } finally { $stream.Close() }
        $scale = [Math]::Min(1.0, $widths[$name] / $frame.PixelWidth)
        $encoder = New-Object Windows.Media.Imaging.JpegBitmapEncoder
        $encoder.QualityLevel = 90
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create((New-Object Windows.Media.Imaging.TransformedBitmap($frame, (New-Object Windows.Media.ScaleTransform($scale, $scale))))))
        $file = [IO.File]::Create($target)
        try { $encoder.Save($file) } finally { $file.Close() }
    }
    $arguments += '/resource:' + $target + ',ClaudeLauncher.UI.' + $name
}
foreach ($number in 1..4) {
    $source = Join-Path $art ('card-' + $number + '-hd.png')
    if (-not (Test-Path -LiteralPath $source)) { throw ('Missing card artwork: ' + $source) }
    $arguments += '/resource:' + $source + ',ClaudeLauncher.UI.card-' + $number
}
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'assets/tutorial')) { $arguments += '/resource:' + $file.FullName + ',ClaudeLauncher.Tutorial.' + $file.Name }
# 离线断言（AGENTS.md）：同步会话、组织读取与问题诊断不得联网、不得启动进程（CLI、浏览器）。
foreach ($name in @('src/SessionSync.cs', 'src/Organization.cs', 'src/SupportReport.cs', 'src/SidebarGroups.cs')) {
    $hit = Select-String -LiteralPath (Join-Path $projectRoot $name) -Pattern 'System\.Net|WebRequest|HttpClient|WebClient|Socket|Process\.Start|ProcessStartInfo' | Select-Object -First 1
    if ($hit) { throw ('Network or process API in ' + $name + ':' + $hit.LineNumber) }
}
# 已发布的 Windows 主程序不应含控制外部窗口、关闭客户端或注册账号热键的入口。
$windowControl = Select-String -Path (Join-Path $projectRoot 'src/*.cs') -Pattern '\b(SetForegroundWindow|ShowWindow(?:Async)?|SwitchToThisWindow|BringWindowToTop|CloseMainWindow|RegisterHotKey|UnregisterHotKey)\s*\(' | Select-Object -First 1
if ($windowControl) { throw ('Unexpected window control in ' + $windowControl.Path + ':' + $windowControl.LineNumber) }
$output = Join-Path $bin 'ClaudeLauncher.exe'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-observer.ps1') -OutputDirectory $bin -Test
if ($LASTEXITCODE -ne 0) { throw 'Observer build failed.' }
$arguments += '/resource:' + (Join-Path $bin 'observer.sha256') + ',ClaudeMaster.ObserverHash'
$sources = @((Join-Path $projectRoot 'src/ClaudeLauncher.cs'), (Join-Path $projectRoot 'src/ProfileDeletion.cs'), (Join-Path $projectRoot 'src/Diagnostics.cs'), (Join-Path $projectRoot 'src/Updates.cs'), (Join-Path $projectRoot 'src/Usage.cs'), (Join-Path $projectRoot 'src/Settings.cs'), (Join-Path $projectRoot 'src/LocalFiles.cs'), (Join-Path $projectRoot 'src/ConfigSync.cs'), (Join-Path $projectRoot 'src/Projects.cs'), (Join-Path $projectRoot 'src/Appearance.cs'), (Join-Path $projectRoot 'src/DisplayNameReader.cs'), (Join-Path $projectRoot 'src/Handoff.cs'), (Join-Path $projectRoot 'src/ProxyCheck.cs'), (Join-Path $projectRoot 'src/SessionSync.cs'), (Join-Path $projectRoot 'src/Organization.cs'), (Join-Path $projectRoot 'src/SupportReport.cs'), (Join-Path $projectRoot 'src/SidebarGroups.cs'), (Join-Path $projectRoot 'src/Tutorial.cs'), (Join-Path $projectRoot 'src/Storage.cs'), (Join-Path $projectRoot 'src/LauncherUI.cs'))
$sources += Join-Path $projectRoot 'src/NetworkMonitorWindow.cs'
$sources += Join-Path $projectRoot 'src/ObserverRecordFile.cs'
$sources += Join-Path $projectRoot 'src/RestrictedObserverProcess.cs'
& $compiler @arguments /target:winexe ('/win32icon:' + $icon) ('/win32manifest:' + (Join-Path $projectRoot 'src/app.manifest')) ('/out:' + $output) @sources
if ($LASTEXITCODE -ne 0) { throw 'GUI build failed.' }
$test = Join-Path $bin 'LauncherTests.exe'
& $compiler @arguments /target:exe /main:LauncherTests ('/out:' + $test) @sources (Join-Path $projectRoot 'tests/LauncherTests.cs') (Join-Path $projectRoot 'tests/MonitorBench.cs') (Join-Path $projectRoot 'tests/ObserverPermissions.cs') (Join-Path $projectRoot 'tests/SyncTests.cs') (Join-Path $projectRoot 'tests/SessionSyncTests.cs') (Join-Path $projectRoot 'tests/TutorialTests.cs') (Join-Path $projectRoot 'tests/DeletionTests.cs') (Join-Path $projectRoot 'tests/UpdateTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
if ($CompileOnly) { Write-Output $output; return }
& $test
if ($LASTEXITCODE -ne 0) { throw 'Launcher tests failed.' }
# GUI 子系统程序经管道才会等待退出并返回输出。
& $output --self-test | Write-Output
if ($LASTEXITCODE -ne 0) { throw 'Self-test failed.' }
if ($Preview) {
    # 离屏渲染四个页面到 artifacts/previews，不打开桌面窗口、不启动 Claude。
    $previewExe = Join-Path $bin 'UiPreview.exe'
    & $compiler @arguments /target:exe /main:UiPreview ('/out:' + $previewExe) @sources (Join-Path $projectRoot 'tests/UiPreview.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Preview build failed.' }
    & $previewExe (Join-Path $projectRoot 'artifacts/previews')
    if ($LASTEXITCODE -ne 0) { throw 'Preview failed.' }
}
Write-Output $output

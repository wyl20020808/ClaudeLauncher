using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using IOPath = System.IO.Path;

namespace ClaudeLauncher {
    sealed class LogEntry { public string Time, Level, Instance, Text; public DateTime At; }

    // 水墨浅色界面，布局坐标与 macOS 1.6 四个页面一致（主区域 808×720，侧栏 272）。
    public sealed class LauncherUI {
        public const string Title = "Claude Master";
        NetworkMonitorWindow networkMonitor;
        sealed class ManualOpen {
            readonly Action<string,Instance,DateTimeOffset> publish;
            readonly NetworkMonitorWindow monitor;
            readonly int session;
            public LaunchRecord Receipt;
            public string Stage;
            public ManualOpen(NetworkMonitorWindow monitor,int account,string point) {
                this.monitor=monitor;
                if(monitor!=null) {
                    session=monitor.LaunchSession;
                    publish=monitor.LaunchEvents(account,point);
                }
                Note("click");
            }
            public void Note(string stage, Instance instance=null, DateTimeOffset? observed=null) {
                Stage=stage;
                if(publish!=null)publish(stage,instance,observed??DateTimeOffset.UtcNow);
            }
            public bool Recording { get { return publish!=null && monitor.LaunchSession==session; } }
        }
        readonly Dictionary<int,ManualOpen> awaitingWindow = new Dictionary<int,ManualOpen>();
        DateTime networkScanUtc;
        readonly Dictionary<int,string> networkPaths = new Dictionary<int,string>();
        const string Paper = "#FAF6F0", Ink = "#2B2622", Muted = "#6E655C", Faint = "#A59B90", Brown = "#A8765A";
        static readonly string[][] Palette = { new[] { "#FCE7D4", "#C0743A" }, new[] { "#E9E3FA", "#6A55C8" }, new[] { "#DDF0E6", "#3C8A68" }, new[] { "#FCE3DD", "#C75F47" } };
        static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        sealed class Card { public Border Root, Artwork; public Ellipse Dot; public TextBlock Title, Status; public Button Action; public Canvas[] Quotas = new Canvas[2]; public UsageMetric[] Metrics = new UsageMetric[2]; public System.Windows.Shapes.Path[] Rings = new System.Windows.Shapes.Path[2]; public TextBlock[] Values = new TextBlock[2], Times = new TextBlock[2]; }


        // 兼容既有本地别名，用于实例卡片及用量趋势名称。
        Dictionary<int, string> accountNames = new Dictionary<int, string>();
        string namesError;
        readonly string namesPath;
        // 日志页：组合筛选与分页。
        TextBox logSearch; ComboBox logTime, logInstance, logLevel; Button logPrev, logNext; StackPanel logPager;
        int logPageIndex;
        // 日志文件（SPEC 账号与日志交互 [Windows]）与本次运行起点。
        readonly string logPath;
        readonly DateTime startedAt = DateTime.Now;

        readonly Window window;
        readonly Grid[] pages = new Grid[5];
        readonly Button[] nav = new Button[5];
        readonly Border indicator;
        readonly TextBlock summary, message, emptyHint, logSummary;
        readonly Button create, endLogin;
        Button update;
        // 已保存的设置与编辑副本；每次更改即时保存，失败时副本回到已保存值（SPEC 系统设置）。
        LauncherSettings settings, draft;
        readonly string settingsPath, lastPagePath;
        // 水墨插画元素（侧栏、背景、卡片），按“显示水墨插画”切换。
        readonly List<UIElement> artwork = new List<UIElement>();
        Border toast; TextBlock toastText;
        readonly DispatcherTimer toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        readonly StackPanel cardList;
        // 最近会话页（SPEC 最近会话）：结果只在内存，第一次由用户点侧栏进入时才读取。
        List<SyncSessionRow> recentSessions; int[] recentAccounts = new int[0]; DateTime recentLoadedAt; int recentPageIndex; bool recentAll, recentLoading;
        ListBox recentList; Border recentPanel; TextBlock recentEmpty, recentSummary; StackPanel recentPager; Button recentRefresh, recentLoad, recentDiagnose, recentAllButton, recentPrev, recentNext;
        readonly Canvas logRows;
        readonly Dictionary<int, Card> cards = new Dictionary<int, Card>();
        readonly List<LogEntry> logs = new List<LogEntry>();

        readonly Dictionary<int, DateTime> pending = new Dictionary<int, DateTime>();
        readonly HashSet<int> checking = new HashSet<int>();
        readonly HashSet<int> cancelledStorageChecks = new HashSet<int>();
        readonly Dictionary<int, string> errors = new Dictionary<int, string>();
        readonly Dictionary<int, LaunchRecord> launched = new Dictionary<int, LaunchRecord>();
        readonly HashSet<int> incompleteDeletes = new HashSet<int>();
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly DispatcherTimer countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        readonly ProcessWatch processWatch = new ProcessWatch();
        List<Instance> instances = new List<Instance>();
        // SPEC 本地界面用量 [Windows]：本次读取结果与已保存的观察记录（按账号编号）。
        readonly Dictionary<int, UsageRecord> usage = new Dictionary<int, UsageRecord>();
        Dictionary<int, DateTime> accountLastUsed = new Dictionary<int, DateTime>();
        Dictionary<int, string> usageAlertState = new Dictionary<int, string>();
        Dictionary<int, UsageRecord> savedUsage = new Dictionary<int, UsageRecord>();
        readonly string usagePath;
        int usageGeneration;
        readonly Dictionary<string, PopupWatch> popupWatches = new Dictionary<string, PopupWatch>(); // 身份 → 展开通知（null：注册中或失败，不重试）
        readonly HashSet<int> readingPopups = new HashSet<int>();
        readonly System.Threading.SemaphoreSlim usageReadGate = new System.Threading.SemaphoreSlim(1, 1);
        bool readingUsage;
        DateTime lastUsageRead = DateTime.MinValue;
        int loginAccount, page;
        string executable, scanError, lastProcessState = "", lastRefreshError = "", lastLogged;
        bool scanning, closed, healthy, deleting, updating;
        int scanGeneration, updateGeneration;
        internal Func<int,bool> HasData;
        internal Func<int,Task> ValidateStorage = number => Task.Run(() => Storage.Validate(number,Core.Root,ProfileDeletion.Local));
        internal Func<int,string,bool,string,Action,LaunchRecord> LaunchProvider = Core.LaunchWithReceipt;
        internal Func<int,IntPtr> WindowFor = Native.WindowFor;
        internal Func<IntPtr,bool> FocusWindow = Native.Focus;
        internal Func<int> ForegroundProcess = Native.ForegroundProcess;
        readonly Func<int,string> displayFolder;
        readonly bool localProxyCheck;
        internal Func<int,string,UsageRecord> UsageReader = UsageInterface.ReadProcess;
        // 仅供测试：替代模态对话框，返回按钮序号。
        internal Func<string,string,string[],int,int,int> AskOverride = null;
        internal Func<Task<List<Instance>>> ScanProvider;
        DateTime nextHeartbeat = DateTime.MinValue;

        static SolidColorBrush B(string hex) { return Appearance.Brush(hex); }
        static string Two(int number) { return number.ToString("00"); }
        static TextBlock T(string text, double size, string color, FontWeight weight) {
            return new TextBlock { Text = text, FontSize = size, Foreground = B(color), FontWeight = weight, TextTrimming = TextTrimming.CharacterEllipsis };
        }
        static TextBlock Glyph(string code, double size, string color) {
            return new TextBlock { Text = code, FontFamily = Icons, FontSize = size, Foreground = B(color), VerticalAlignment = VerticalAlignment.Center };
        }
        static T At<T>(Canvas canvas, T element, double x, double y, double width = Double.NaN, double height = Double.NaN) where T : FrameworkElement {
            Canvas.SetLeft(element, x); Canvas.SetTop(element, y);
            if (!Double.IsNaN(width)) element.Width = width;
            if (!Double.IsNaN(height)) element.Height = height;
            canvas.Children.Add(element); return element;
        }
        // 圆角半透明面板：表格、统计卡、设置组共用，透出页面背景。
        static Border Panel(double radius, string fill) {
            return new Border { CornerRadius = new CornerRadius(radius), Background = B(fill), BorderBrush = B("#EDE4D8"), BorderThickness = new Thickness(1) };
        }
        // 静态占位输入框：只做外观，不可交互。
        static Border Field(Canvas canvas, double x, double y, double width, double height, string icon, string text, string color, bool chevron) {
            var grid = new Grid { Margin = new Thickness(14, 0, 12, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (icon != null) { var glyph = Glyph(icon, 13, Muted); glyph.Margin = new Thickness(0, 0, 10, 0); grid.Children.Add(glyph); }
            var label = T(text, 13, color, FontWeights.Normal); label.VerticalAlignment = VerticalAlignment.Center; label.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(label, 1); grid.Children.Add(label);
            if (chevron) { var down = Glyph("", 10, Muted); Grid.SetColumn(down, 2); grid.Children.Add(down); }
            var box = Panel(10, "#EBFFFDFA"); box.Child = grid; box.IsHitTestVisible = false;
            return At(canvas, box, x, y, width, height);
        }
        // i 图标：悬停显示说明，点击弹出同样的文字，点别处关闭。
        Button InfoButton(string text, string color = Muted) {
            var button = new Button { Style = (Style)window.FindResource("Icon"), Content = Glyph("", 14, color), ToolTip = text };
            AutomationProperties.SetName(button, Appearance.Text(text));
            var label = new TextBlock { FontSize = 12, Foreground = B(Ink), TextWrapping = TextWrapping.Wrap, Width = 256 };
            var popup = new System.Windows.Controls.Primitives.Popup { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, Child = new Border { Background = B("#FFFDFA"), BorderBrush = B("#EDE4D8"), BorderThickness = new Thickness(1), Padding = new Thickness(12, 10, 12, 10), Child = label } };
            button.Click += delegate { label.Text = Appearance.Text(text); popup.IsOpen = true; };
            return button;
        }
        Button Action(string text, string style, string icon, double size) {
            var button = new Button { Style = (Style)window.FindResource(style), FontSize = size };
            if (icon == null) button.Content = text;
            else {
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                var glyph = Glyph(icon, size - 1, Ink); glyph.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
                glyph.Margin = new Thickness(0, 0, 8, 0);
                content.Children.Add(glyph); content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
                button.Content = content;
            }
            AutomationProperties.SetName(button, text.Replace("+", "").Trim());
            return button;
        }
        Button MoreButton(int number) {
            var more = new Button { Style = (Style)window.FindResource("Icon"), Content = Glyph("", 14, Faint), ToolTip = "更多" };
            AutomationProperties.SetName(more, "账号 " + Two(number) + " 更多操作");
            more.Click += delegate { ShowMore(number, more); };
            return more;
        }
        static ImageSource Art(string name) {
            try {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ClaudeLauncher.UI." + name)) {
                    if (stream == null) return null;
                    var image = new BitmapImage();
                    image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = stream; image.EndInit(); image.Freeze();
                    return image;
                }
            } catch (Exception error) { Diagnostics.Error("ui_art_error", error); return null; }
        }

        public LauncherUI() : this(LauncherSettings.Load(LauncherSettings.DefaultPath), LauncherSettings.DefaultPath, true) {
            string profile = KnownFolderPaths.Get(Environment.SpecialFolder.UserProfile);
            CodeNameFiles = n => CodeUserName.Candidates(n, profile, Core.Root, ProfileDeletion.Local);
            Render();
        }
        // 默认用户名的候选文件；测试与离屏预览不读取真实文件（默认无候选，可注入合成文件）。
        internal Func<int, string[]> CodeNameFiles = n => new string[0];
        // 内存缓存：账号 → (文件, 修改时间.大小, 用户名)。不持久化。
        readonly Dictionary<int, Tuple<string, string, string>> codeNames = new Dictionary<int, Tuple<string, string, string>>();
        string CodeName(int n) {
            foreach (string file in CodeNameFiles(n)) {
                string stamp = CodeUserName.Stamp(file);
                if (stamp == null) continue;
                Tuple<string, string, string> cached;
                if (codeNames.TryGetValue(n, out cached) && cached.Item1 == file && cached.Item2 == stamp) return cached.Item3;
                string name = CodeUserName.Read(file);
                codeNames[n] = Tuple.Create(file, stamp, name);
                return name;
            }
            codeNames.Remove(n);
            return null;
        }
        // 测试与离屏预览传入合成设置和临时路径，不读写用户的真实设置。
        internal LauncherUI(LauncherSettings initial, string path, bool realData = false) {
            ScanProvider=()=>{
                var monitor=networkMonitor;
                bool children=monitor!=null && monitor.Recording;
                return Task.Run(()=>Core.Scan(children));
            };
            localProxyCheck=realData;
            displayFolder=realData ? (Func<int,string>)Core.DisplayFolder : number=>IOPath.Combine(IOPath.GetDirectoryName(path),"slot-"+Two(number));
            HasData = realData ? (Func<int,bool>)Core.HasData : n => false;
            settings = initial; draft = initial.Clone(); settingsPath = path; Appearance.Theme=initial.Theme; Appearance.Language=initial.Language; Appearance.Refresh();
            try { if (File.Exists(path + ".accountLastUsed")) accountLastUsed = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, DateTime>>(File.ReadAllText(path + ".accountLastUsed")).ToDictionary(p => int.Parse(p.Key), p => p.Value) ?? new Dictionary<int, DateTime>(); } catch { }
            lastPagePath = IOPath.Combine(IOPath.GetDirectoryName(path), IOPath.GetFileName(LauncherSettings.LastPagePath));
            namesPath = IOPath.Combine(IOPath.GetDirectoryName(path), IOPath.GetFileName(AccountNames.DefaultPath));
            try { accountNames = AccountNames.Load(namesPath); } catch (Exception error) { namesError = error.Message; }
            logPath = IOPath.Combine(IOPath.GetDirectoryName(path), IOPath.GetFileName(LogStore.DefaultPath));
            logs.AddRange(LogStore.Load(logPath));
            if (logs.Count > settings.LogLimit) { logs.RemoveRange(settings.LogLimit, logs.Count - settings.LogLimit); SaveLogs(); }
            usagePath = IOPath.Combine(IOPath.GetDirectoryName(path), IOPath.GetFileName(UsageInterface.DefaultPath));
            if (settings.ShowUsage) savedUsage = UsageInterface.Load(usagePath, DateTime.Now);
            try { if (File.Exists(usagePath + ".usageAlertState")) usageAlertState = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(usagePath + ".usageAlertState")).ToDictionary(p => int.Parse(p.Key), p => p.Value) ?? new Dictionary<int, string>(); } catch { }
            if(realData) {
                for (int i = 1; i <= 10; i++) if (DeletionJournal.IsPending(i, ProfileDeletion.Local)) incompleteDeletes.Add(i);
                loginAccount = LoginProtection.Read(ProfileDeletion.Local);
            }
            window = new Window {
                Title = Title, Background = B(Paper), FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"), FontSize = 13, Foreground = B(Ink),
                WindowStartupLocation = WindowStartupLocation.CenterScreen, UseLayoutRounding = true, SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.CanMinimize, MaxWidth = SystemParameters.WorkArea.Width, MaxHeight = SystemParameters.WorkArea.Height
            };
            var themeResources=new ResourceDictionary();
            window.Resources = (ResourceDictionary)XamlReader.Parse(Appearance.PrepareStyles(Styles,themeResources));
            foreach(System.Collections.DictionaryEntry entry in themeResources) window.Resources[entry.Key]=entry.Value;
            EventHandler translate = delegate { if(Appearance.Language==1) Appearance.TranslateTree(window); };
            window.LayoutUpdated += translate;
            Microsoft.Win32.UserPreferenceChangedEventHandler themeChanged = delegate { window.Dispatcher.BeginInvoke(new Action(()=> { Appearance.Refresh(); Appearance.ApplyWindowFrame(window); foreach(var art in artwork) art.Opacity=Appearance.Dark?0.3:1.0; })); };
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += themeChanged;
            window.Closed += delegate { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= themeChanged; window.LayoutUpdated -= translate; };
            TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);
            using (Stream icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("ClaudeLauncher.Icon")) {
                if (icon == null) throw new InvalidOperationException("启动器缺少内嵌图标。");
                var decoder = new IconBitmapDecoder(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                window.Icon = decoder.Frames[0];
                logo = decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
            }
            var root = new Grid { Width = 1080, Height = 720, ClipToBounds = true }; tutorialHost = root;
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(272) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            window.Content = new ScrollViewer { Content = root, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

            // 侧栏
            var sidebar = new Canvas { Background = B("#F3ECE2") };
            root.Children.Add(sidebar);
            ImageSource mountains = Art("sidebar");
            if (mountains != null) {
                double height = 272 * mountains.Height / mountains.Width;
                var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                mask.GradientStops.Add(new GradientStop(Colors.Transparent, 0)); mask.GradientStops.Add(new GradientStop(Colors.Black, Math.Min(1, 180 / height)));
                artwork.Add(At(sidebar, new Image { Source = mountains, Stretch = Stretch.Fill, OpacityMask = mask, IsHitTestVisible = false }, 0, 720 - height, 272, height));
            }
            At(sidebar, new Rectangle { Fill = B("#E6DCCF") }, 271, 0, 1, 720);
            At(sidebar, new Image { Source = logo }, 32, 54, 58, 58);
            var brand = At(sidebar, T("Claude", 40, Ink, FontWeights.Normal), 98, 42);
            brand.FontFamily = new FontFamily("Georgia, Cambria, Times New Roman");
            At(sidebar, T("Master", 17, Ink, FontWeights.Medium), 100, 96);
            At(sidebar, T("DESKTOP · V" + Updates.DisplayVersion, 9, Muted, FontWeights.Normal), 101, 126);
            string[][] items = { new[] { "实例管理", "" }, new[] { "最近会话", "" }, new[] { "日志记录", "" }, new[] { "系统设置", "" }, new[] { "项目管理", "" } };
            for (int i = 0; i < 5; i++) {
                int index = i;
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                var glyph = Glyph(items[i][1], 19, "#3A332D"); glyph.Width = 36; content.Children.Add(glyph);
                content.Children.Add(T(items[i][0], 16, Ink, FontWeights.Medium));
                nav[i] = At(sidebar, new Button { Style = (Style)window.FindResource("Nav"), Content = content }, 20, 176 + (i == 4 ? 2 : i >= 2 ? i + 1 : i) * 56, 232, 48);
                AutomationProperties.SetName(nav[i], items[i][0]);
                nav[i].Click += async delegate { ShowPage(index); RememberPage(); if (index == 0) await ReadUsage(); if (index == 1) await LoadRecent(); }; // 只有用户点侧栏才读取最近会话。
            }
            indicator = At(sidebar, new Border { Background = B("#B9825F"), CornerRadius = new CornerRadius(2) }, 6, 188, 4, 24);
            // 主区域背景：画面靠右，左侧洗白以保证文字可读。
            var main = new Grid { ClipToBounds = true };
            Grid.SetColumn(main, 1); root.Children.Add(main);
            ImageSource backdrop = Art("background");
            if (backdrop != null) {
                var image = new Image { Source = backdrop, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
                main.Children.Add(image); artwork.Add(image);
            }
            var wash = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            wash.GradientStops.Add(Appearance.Stop("#EDFAF6F0", 0));
            wash.GradientStops.Add(Appearance.Stop("#B8FAF6F0", 1));
            main.Children.Add(new Rectangle { Fill = wash, IsHitTestVisible = false });
            for (int i = 0; i < 5; i++) { pages[i] = new Grid(); main.Children.Add(pages[i]); }
            // 窗口内提示条（SPEC 消息通知 [Windows]）：主区底部，约 5 秒后隐藏，不拦截点击。
            toastText = new TextBlock { FontSize = 13, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, MaxWidth = 640 };
            toast = new Border { Child = toastText, Background = B("#E62B2622"), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 9, 16, 9),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 22), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            AutomationProperties.SetAutomationId(toast, "LauncherToast");
            main.Children.Add(toast);
            toastTimer.Tick += delegate { toastTimer.Stop(); toast.Visibility = Visibility.Collapsed; };

            // 实例管理
            var instancesPage = new Canvas(); pages[0].Children.Add(instancesPage);
            var slogan = At(instancesPage, T("让多个 Claude，服务你的不同灵感", 28, "#3A332D", FontWeights.Normal), 40, 54);
            slogan.FontFamily = new FontFamily("KaiTi, STKaiti, Microsoft YaHei UI");
            if(initial.Language==1) { slogan.FontFamily=new FontFamily("Segoe UI"); slogan.FontSize=22; }
            At(instancesPage, new System.Windows.Shapes.Path { Data = Geometry.Parse("M196,106 C260,102 330,94 388,96"), Stroke = B("#D9EE9A63"), StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }, 0, 0);
            At(instancesPage, new System.Windows.Shapes.Path { Data = Geometry.Parse("M232,110 C280,106 320,103 360,103"), Stroke = B("#80EE9A63"), StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }, 0, 0);
            summary = At(instancesPage, T("正在读取状态", 12, Muted, FontWeights.Normal), 44, 116, 400);
            create = At(instancesPage, Action("+  新建实例", "Pill", null, 16), 612, 52, 160, 48);
            AutomationProperties.SetAutomationId(create, "NewInstance");
            create.Click += async delegate { await NewInstance(); };
            cardList = new StackPanel();
            At(instancesPage, new ScrollViewer { Content = cardList, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 0, 0) }, 8, 140, 800, 528);
            emptyHint = At(instancesPage, T("本机还没有 Claude 账号目录。点击右上角「+ 新建实例」创建第一个。", 15, Muted, FontWeights.Normal), 40, 180, 700);
            message = At(instancesPage, new TextBlock { FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis }, 24, 674, 600, 36);
            AutomationProperties.SetAutomationId(message, "LauncherFeedback");
            endLogin = At(instancesPage, Action("结束登录保护", "Btn", null, 13), 640, 676, 140, 30);
            endLogin.Click += async delegate { await EndLogin(); };
            for (int n = 1; n <= 10; n++) { cards[n] = BuildCard(n); cardList.Children.Add(cards[n].Root); }

            // 最近会话：页面序号 1 沿用原“用量趋势”的 accounts 键，旧的启动页和上次页面记录自然进入这里。
            BuildRecent(PageTitled(1, "最近会话"));

            // 日志记录
            var logsPage = PageTitled(2, "日志记录");
            var network = At(logsPage, Action("网络记录…", "Btn", null, 14), 357, 56, 133, 44);
            network.Click += delegate { ShowNetworkMonitor(); };
            var export = At(logsPage, Action("导出日志", "Btn", "", 14), 502, 56, 128, 44);
            export.Click += delegate { ExportLogs(); };
            var clear = At(logsPage, Action("清空日志", "Btn", "", 14), 640, 56, 132, 44);
            clear.Click += delegate {
                if (logs.Count > 0 && Ask("清空启动器日志？", "只清空启动器自己保存的记录（Claude-MultiLauncher 目录中的 launcher-log.json），不读取或删除 Claude 日志，也不影响本地诊断日志。", new[] { "取消", "清空" }, 0, 0) == 1) { ClearStoredLogs(); }
            };
            logTime = Choice(logsPage, 36, 124, 170, 40, new[] { "最近 7 天", "最近 24 小时", "最近 1 小时", "最近 5 分钟", "本次运行", "全部时间" }, "日志时间范围");
            logTime.Padding = new Thickness(38, 0, 30, 0);
            At(logsPage, Glyph("", 14, Muted), 50, 136).IsHitTestVisible = false;
            logInstance = Choice(logsPage, 216, 124, 150, 40, new[] { "全部实例", "系统" }.Concat(Enumerable.Range(1, 10).Select(n => "Claude " + n)).ToArray(), "日志实例筛选");
            logLevel = Choice(logsPage, 376, 124, 150, 40, new[] { "全部级别", "信息", "警告", "错误" }, "日志级别筛选");
            logSearch = SearchBox(logsPage, 552, 124, 220, 40, "搜索日志内容…", "搜索日志");
            foreach (ComboBox box in new[] { logTime, logInstance, logLevel }) box.SelectionChanged += delegate { logPageIndex = 0; RenderLogs(); };
            logSearch.TextChanged += delegate { logPageIndex = 0; RenderLogs(); };
            At(logsPage, Panel(16, "#DBFFFDFA"), 36, 180, 736, 494);
            At(logsPage, new Border { CornerRadius = new CornerRadius(15, 15, 0, 0), Background = B("#B3F6EEE4"), IsHitTestVisible = false }, 37, 181, 734, 43);
            string[] logHeads = { "时间", "级别", "实例", "事件内容" };
            double[] logOffsets = { 24, 196, 290, 404 };
            for (int i = 0; i < 4; i++) At(logsPage, T(logHeads[i], 13, "#7A6F64", FontWeights.SemiBold), 36 + logOffsets[i], 193);
            At(logsPage, new Rectangle { Fill = B("#EFE7DC") }, 37, 224, 734, 1);
            At(logsPage, new Rectangle { Fill = B("#EFE7DC") }, 37, 624, 734, 1);
            logRows = At(logsPage, new Canvas(), 36, 225, 736, 399);
            // 分页：上一页、数字页码（首页、末页、当前页 ±1，中间省略）、下一页；页码在 RenderLogs 中重建。
            logPager = At(logsPage, new StackPanel { Orientation = Orientation.Horizontal }, 57, 636);
            logPrev = PagerButton("", "上一页", "LogPrevious");
            logPrev.Click += delegate { logPageIndex--; RenderLogs(); };
            logNext = PagerButton("", "下一页", "LogNext");
            logNext.Click += delegate { logPageIndex++; RenderLogs(); };
            logSummary = At(logsPage, T("", 13, "#8A8178", FontWeights.Normal), 400, 643, 352);
            logSummary.TextAlignment = TextAlignment.Right;

            // 系统设置：六个分类，更改即时写入启动器自己的 settings.json（SPEC 系统设置 [Windows]）。
            BuildProjects(PageTitled(4, "项目管理"));
            BuildSettings(PageTitled(3, "系统设置"));

            // SPEC 启动行为：只恢复启动器自己的页面，不启动或激活任何 Claude。
            string first = settings.RememberPage ? LauncherSettings.ReadLastPage(lastPagePath) ?? settings.StartPage : settings.StartPage;
            ShowPage(Array.IndexOf(LauncherSettings.Pages, first));
            AddLog("启动器已完成初始化");
            if (namesError != null) AddLog("账号别名文件无法读取，已停止写入别名：" + namesError);
            if (settings.LoadError != null) { Diagnostics.Write("settings_load_error", settings.LoadError); AddLog("设置文件无法读取，已按默认设置运行：" + settings.LoadError); }
            ApplySettings();
            timer.Tick += async delegate { await Refresh(); };
            countdownTimer.Tick += delegate {
                foreach (var pair in cards) {
                    for (int i = 0; i < 2; i++) if (pair.Value.Quotas[i].Visibility == Visibility.Visible && pair.Value.Metrics[i] != null && pair.Value.Metrics[i].Reset != UsageInterface.FiveHourEstimate)
                        pair.Value.Times[i].Text = UsageInterface.ResetCountdown(pair.Value.Metrics[i], DateTime.Now);
                }
            };
            window.Loaded += delegate { countdownTimer.Start(); };
            window.Closed += delegate { countdownTimer.Stop(); };
            // 用量只在主动查看实例页时读取一次：激活窗口、切到实例页、在实例页点击（SPEC 本地界面用量 [Windows]）。
            window.Activated += async delegate { OfferInitialSyncIfReady(); await ReadUsage(); };
            pages[0].PreviewMouseLeftButtonUp += async delegate { await ReadUsage(); };
            window.Loaded += async delegate {
                await Refresh(); timer.Start();
                if (!closed && tray!=null) ApplyRecordingPreference();
                if (!closed) StartTutorialIfFirstRun();
                await ReadUsage();
                // SPEC 网络边界：已保存开启时，每次打开启动器检查一次；只在有新版时提示，失败只记日志。
                if (!closed && settings.AllowUpdates) await CheckUpdate(false);
            };
            window.Closed += delegate { ReleaseHotkeys(); closed = true; timer.Stop(); processWatch.Dispose(); SyncPopupWatches(); Diagnostics.Write("window_closed", "正常关闭启动器"); };
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (deleting) { e.Cancel = true; Message("请先完成或取消当前删除操作。", true); return; }
                // 正式运行（Show 建立托盘后）：开启“关闭窗口后继续运行”时只隐藏；关闭该设置时关闭窗口即退出启动器（走统一的退出流程）。不退出 Claude。
                if (tray == null || exiting) return;
                e.Cancel = true;
                if (!settings.CloseToBackground) { window.Dispatcher.BeginInvoke(new Action(() => ExitLauncher())); return; }
                window.Hide();
                if (!trayHintShown && tray.Visible) {
                    trayHintShown = true;
                    tray.ShowBalloonTip(4000, Title, "启动器仍在通知区域运行。左键单击图标打开窗口，右键可退出。", System.Windows.Forms.ToolTipIcon.Info);
                }
            };
            window.SourceInitialized += delegate {
                var source = System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(window).Handle);
                source.AddHook(ExitHook);
                ApplyHotkeys();
                Appearance.ApplyWindowFrame(window);
            };
            window.PreviewKeyDown += async delegate(object sender, KeyEventArgs e) {
                if (TutorialKey(e.Key)) { e.Handled = true; return; }
                int n = e.Key >= Key.D0 && e.Key <= Key.D9 ? (int)e.Key - (int)Key.D0 : -1;
                if (n >= 0 && Keyboard.Modifiers == ModifierKeys.Control) { if (n == 0) n = 10; if (HasData(n)) { e.Handled = true; await Select(n,null,"hotkey"); } }
            };
            Application.Current.SessionEnding += delegate { exiting = true; };
        }

        readonly HashSet<int> registeredHotkeys = new HashSet<int>();
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        void ReleaseHotkeys() {
            IntPtr handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            foreach (int n in registeredHotkeys) UnregisterHotKey(handle, 7100 + n);
            registeredHotkeys.Clear();
        }
        void ApplyHotkeys() {
            IntPtr handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero || snapshotMode) return;
            if (!settings.GlobalHotkeys) { ReleaseHotkeys(); return; }
            if (registeredHotkeys.Count == 10) return;
            ReleaseHotkeys();
            for (int n = 1; n <= 10; n++) {
                if (!RegisterHotKey(handle, 7100 + n, 0x4003, (uint)(0x30 + n % 10))) { ReleaseHotkeys(); Alert("快捷键注册失败", "Ctrl+Alt+" + (n % 10) + " 无法注册，可能已被其他软件占用。未启用任何全局快捷键。"); return; }
                registeredHotkeys.Add(n);
            }
        }

        // ---- 常驻图标（通知区域） ----
        System.Windows.Forms.NotifyIcon tray;
        bool exiting, trayHintShown;
        // 安装程序用此消息请求启动器退出（WM_CLOSE 现在只是隐藏到通知区域）。
        public static readonly int ExitMessage = Native.RegisterWindowMessage("ClaudeMultiLauncher.Exit");
        IntPtr ExitHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) {
            if (msg == 0x0312 && wParam.ToInt32() >= 7101 && wParam.ToInt32() <= 7110) {
                int number = wParam.ToInt32() - 7100; handled = true;
                if (HasData(number)) window.Dispatcher.BeginInvoke(new Action(async () => await Select(number,null,"hotkey")));
            }
            if (msg == ExitMessage) { handled = true; if (!deleting) ExitLauncher(); }
            return IntPtr.Zero;
        }
        void CreateTray() {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ClaudeLauncher.Icon"))
                tray = new System.Windows.Forms.NotifyIcon { Icon = new System.Drawing.Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize), Text = Title, Visible = settings.ShowTray };
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Opening += delegate { BuildTrayMenu(menu); };
            menu.Items.Add("…");
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, System.Windows.Forms.MouseEventArgs e) { if (e.Button == System.Windows.Forms.MouseButtons.Left) ShowMain(); };
            tray.DoubleClick += delegate { ShowMain(); };
        }
        NetworkMonitorWindow EnsureNetworkMonitor() {
            if (networkMonitor != null) return networkMonitor;
            networkMonitor = new NetworkMonitorWindow(window, () => {
                var age=DateTime.UtcNow-networkScanUtc;
                return healthy && age>=TimeSpan.Zero && age<=TimeSpan.FromSeconds(15) ? instances : null;
            }, (number, text, alert) => {
                if (number > 0 && cards.ContainsKey(number)) {
                    networkPaths[number] = text;
                    cards[number].Dot.ToolTip = text;
                }
                if (alert && settings.LocalNotifications && tray != null && tray.Visible)
                    tray.ShowBalloonTip(4000, Title, text.Length > 240 ? text.Substring(0,240) : text, System.Windows.Forms.ToolTipIcon.Warning);
            },settingsPath+".network-recording");
            networkMonitor.RecordingStateChanged+=SyncRecordingStatus;
            networkMonitor.Closed += delegate { networkMonitor = null;SyncRecordingStatus(); };
            return networkMonitor;
        }
        void ShowNetworkMonitor() { EnsureNetworkMonitor().Present(window); }
        void SyncRecordingStatus() {
            if(recordingStatus==null)return;
            recordingStatus.Text=networkMonitor==null ? Appearance.Text("尚未记录。") : networkMonitor.Status;
            recordingStatus.ToolTip=recordingStatus.Text;
            pauseRecording.IsEnabled=networkMonitor!=null && networkMonitor.Recording;
        }
        internal void ApplyRecordingPreference() {
            if(settings.AutoNetworkRecording)EnsureNetworkMonitor().SetAutomatic(true);
            else if(networkMonitor!=null)networkMonitor.SetAutomatic(false);
        }
        void ShowMain() {
            if (closed) return;
            window.Show();
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        }
        // 菜单每次打开都重新扫描进程；扫描失败时账号项禁用并显示原因。不显示任何账号内容。
        void BuildTrayMenu(System.Windows.Forms.ContextMenuStrip menu) {
            string failure = null;
            try { Apply(Core.Scan()); healthy = true; scanError = null; }
            catch (Exception error) { failure = error.Message; healthy = false; scanError = error.Message; }
            Render();
            menu.Items.Clear();
            var show = new System.Windows.Forms.ToolStripMenuItem("显示启动器窗口");
            show.Font = new System.Drawing.Font(show.Font, System.Drawing.FontStyle.Bold);
            show.Click += delegate { ShowMain(); };
            menu.Items.Add(show);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            if (failure != null) {
                menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem("无法读取账号状态：" + (failure.Length > 60 ? failure.Substring(0, 60) + "…" : failure)) { Enabled = false, ToolTipText = failure });
            } else {
                var entries = TrayAccounts();
                if (entries.Count == 0) menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem("本机还没有账号") { Enabled = false });
                foreach (var entry in entries) {
                    int number = entry.Item1;
                    var item = new System.Windows.Forms.ToolStripMenuItem(entry.Item2 + (registeredHotkeys.Contains(number) ? "  Ctrl+Alt+" + (number % 10) : "")) { Enabled = entry.Item3 };
                    item.Click += async delegate { if (incompleteDeletes.Contains(number)) await Delete(number); else await Select(number,null,"tray"); };
                    menu.Items.Add(item);
                }
            }
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            var check = new System.Windows.Forms.ToolStripMenuItem("检查更新…") { Enabled = !updating };
            menu.Items.Add(Appearance.Text(networkMonitor!=null && networkMonitor.Recording?"网络记录中…":"网络记录…"), null, delegate { ShowNetworkMonitor(); });
            check.Click += async delegate { ShowMain(); await CheckUpdate(true); };
            menu.Items.Add(check);
            var exit = new System.Windows.Forms.ToolStripMenuItem("退出启动器");
            exit.ToolTipText = "只退出启动器，不退出任何 Claude。";
            exit.Click += delegate { ExitLauncher(); };
            menu.Items.Add(exit);
        }
        // 托盘中的账号项：与主界面卡片同一份可见性与可用状态（编号、标签、是否可点）。
        internal List<Tuple<int, string, bool>> TrayAccounts() {
            var result = new List<Tuple<int, string, bool>>();
            for (int n = 1; n <= 10; n++) {
                if (cards[n].Root.Visibility != Visibility.Visible) continue;
                string state = incompleteDeletes.Contains(n) ? "删除未完成" : checking.Contains(n) ? "检查中" : pending.ContainsKey(n) ? "启动中" : Core.Running(n, instances) ? "运行中" : "未运行";
                result.Add(Tuple.Create(n, "账号 " + Two(n) + " · " + state, cards[n].Action.IsEnabled));
            }
            return result;
        }
        void ExitLauncher() {
            if (deleting) { ShowMain(); Message("请先完成或取消当前删除操作。", true); return; }
            exiting = true;
            if(networkMonitor!=null)networkMonitor.Finish();
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            window.Close();
            Application.Current.Shutdown();
        }
        readonly BitmapFrame logo;

        // 页面只有标题，不再显示副标题（SPEC 2026-11-05 精简）。内容从 y=124 开始，各页对齐。
        Canvas PageTitled(int index, string title) {
            var canvas = new Canvas(); pages[index].Children.Add(canvas);
            var heading = At(canvas, T(title, 32, Ink, FontWeights.Bold), 36, 50);
            heading.FontFamily = new FontFamily("Source Han Serif SC, Noto Serif SC, SimSun, Microsoft YaHei UI");
            return canvas;
        }
        Card BuildCard(int n) {
            var card = new Card();
            var canvas = new Canvas { Width = 784, Height = 124, Background = Brushes.Transparent };
            var layers = new Grid();
            card.Root = new Border { Width = 784, Height = 124, Margin = new Thickness(0, 0, 0, 10), CornerRadius = new CornerRadius(14), Child = layers, HorizontalAlignment = HorizontalAlignment.Left };
            ImageSource art = Art("card-" + ((n - 1) % 4 + 1));
            if (art != null) {
                var wash = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
                wash.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
                wash.GradientStops.Add(new GradientStop(Color.FromArgb(10, 0, 0, 0), 0.27));
                wash.GradientStops.Add(new GradientStop(Color.FromArgb(45, 0, 0, 0), 0.55));
                wash.GradientStops.Add(new GradientStop(Colors.Black, 0.82));
                var illustration = new Image { Source = art, Stretch = Stretch.Uniform, OpacityMask = wash, IsHitTestVisible = false };
                RenderOptions.SetBitmapScalingMode(illustration, BitmapScalingMode.HighQuality);
                card.Artwork = At(canvas, new Border { Child = illustration, Clip = new RectangleGeometry(new Rect(0, 0, 784, 124), 14, 14), IsHitTestVisible = false }, 0, 0, 784, 124);
                artwork.Add(illustration);
            }
            string[] palette = Palette[(n - 1) % 4];
            var badge = At(canvas, new Grid(), 22, 39, 44, 44);
            badge.Children.Add(new Ellipse { Fill = B(palette[0]), Stroke = B("#40" + palette[1].Substring(1)), StrokeThickness = 1 });
            badge.Children.Add(new TextBlock { Text = n.ToString(), FontSize = 20, FontWeight = FontWeights.Medium, Foreground = B(palette[1]), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            // SPEC 实例卡片：只显示名称（上）与运行状态（左下）；目录与 Code 配置状态在悬停提示中。
            card.Title = At(canvas, T(DisplayName(n), 18, Ink, FontWeights.SemiBold), 84, 26, 140);
            card.Dot = At(canvas, new Ellipse { Fill = B("#B9B1A7") }, 86, 81, 9, 9);
            card.Status = At(canvas, T("读取状态…", 13, Muted, FontWeights.Normal), 102, 74, 122);
            // One native button owns the whole card. Secondary actions live in a sibling layer.
            card.Action = new Button { Content = canvas, Style = (Style)window.FindResource("InstanceCard"), Width = 784, Height = 124 };
            layers.Children.Add(card.Action);
            AutomationProperties.SetAutomationId(card.Action, "Profile" + n);
            int number = n;
            card.Action.Click += async delegate { await Select(number); };
            string[] quota = { "5-hour", "weekly" };
            for (int row = 0; row < 2; row++) {
                var area = card.Quotas[row] = At(canvas, new Canvas(), 212 + row * 112, 10, 112, 114);
                var heading = At(area, new Grid(), 0, 0, 112);
                var headingContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                heading.Children.Add(headingContent);
                var icon = Glyph(row == 0 ? "\uE823" : "\uE787", 12, Muted); icon.Margin = new Thickness(0, 2, 5, 0); headingContent.Children.Add(icon);
                headingContent.Children.Add(T(quota[row], 12, Ink, FontWeights.Medium));
                At(area, new Ellipse { Stroke = B("#DCD2C6"), StrokeThickness = 5 }, 27, 23, 58, 58);
                card.Rings[row] = At(area, new System.Windows.Shapes.Path { StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }, 27, 23, 58, 58);
                card.Values[row] = At(area, T("", 16, Ink, FontWeights.SemiBold), 23, 40, 66); card.Values[row].TextAlignment = TextAlignment.Center;
                card.Times[row] = At(area, T("", 11, Ink, FontWeights.Normal), 0, 90, 112); card.Times[row].TextAlignment = TextAlignment.Center;
            }
            var actions = new Canvas(); layers.Children.Add(actions);
            var more = At(actions, MoreButton(n), 738, 47, 30, 30);
            more.Background = B("#E6FFFCF7");
            return card;
        }
        public sealed class LocalProject { public string Id = Guid.NewGuid().ToString(), Name = "", Group = "", Path; public int LastAccount; }
        List<LocalProject> projects = new List<LocalProject>();
        bool projectsUnreadable;
        StackPanel projectRows;
        TextBlock projectFooter;
        string ProjectsPath { get { return IOPath.Combine(IOPath.GetDirectoryName(settingsPath),"projects.json"); } }
        static bool LocalProjectPath(string path) {
            try { return !string.IsNullOrWhiteSpace(path) && IOPath.IsPathRooted(path) && !path.StartsWith(@"\\") && new DriveInfo(IOPath.GetPathRoot(path)).DriveType != DriveType.Network; } catch { return false; }
        }
        void SaveProjects() { if (projectsUnreadable) throw new IOException("项目清单无法读取，已停止写入以保留原文件。"); Projects.Save(ProjectsPath, projects); }
        void BuildProjects(Canvas canvas) {
            try {
                if (File.Exists(ProjectsPath)) { projects = Projects.Load(ProjectsPath); if(Projects.LoadWarning!=null) Alert("项目清单已恢复",Projects.LoadWarning); }
                else if (File.Exists(settingsPath + ".projects")) {
                    projects = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<List<LocalProject>>(LocalFiles.Read(settingsPath + ".projects",1024*1024)) ?? new List<LocalProject>();
                    foreach(var item in projects) { item.Name=IOPath.GetFileName(item.Path); item.Id=Guid.NewGuid().ToString(); }
                    SaveProjects();
                }
            } catch (Exception error) { projectsUnreadable = true; Alert("项目清单读取失败", error.Message); }
            // 布局与 macOS 项目页相同（docs/SPEC.md 项目清单）：四个按钮与标题同一行，说明在按钮里的 i 图标。
            At(canvas, Panel(16, "#DBFFFDFA"), 36, 124, 736, 516);
            string[] projectHeads = { "名称", "分组", "路径", "状态", "上次账号", "操作" }; double[] projectOffsets = { 18, 140, 224, 442, 508, 610 };
            for (int i = 0; i < projectHeads.Length; i++) At(canvas, T(projectHeads[i], 12, "#7A6F64", FontWeights.SemiBold), 36 + projectOffsets[i], 139);
            At(canvas, new Rectangle { Fill = B("#EFE7DC") }, 37, 168, 734, 1);
            At(canvas, new Rectangle { Fill = B("#EFE7DC") }, 37, 600, 734, 1);
            projectFooter = At(canvas, T("", 12, Muted, FontWeights.Normal), 54, 612, 690);
            var projectHint = At(canvas, T("", 12, "#795539", FontWeights.Normal), 38, 656, 734, 42);
            projectHint.TextWrapping = TextWrapping.Wrap;
            var refreshProjects = new Button { Style = (Style)window.FindResource("Btn"), Content = Glyph("", 14, Ink), ToolTip = "刷新状态" };
            AutomationProperties.SetName(refreshProjects, "刷新状态");
            refreshProjects.Click += delegate { RenderProjects(); };
            var import = Action("识别并导入", "Btn", "", 14);
            import.IsEnabled = !projectsUnreadable;
            import.Click += async delegate {
                import.IsEnabled=false;
                try {
                    var found=await Task.Run(()=>Projects.Discover(Enumerable.Range(1,10).SelectMany(n=>ProfileDeletion.Candidates(n,Core.Root,ProfileDeletion.Local)).Select(p=>IOPath.Combine(p,"claude-code-sessions"))));
                    var review=Dialog("导入项目预览"); if(window.IsVisible) review.Owner=window;
                    var panel=(StackPanel)((ScrollViewer)review.Content).Content;
                    panel.Children.Add(new TextBlock { Text="记录 "+found.Records+"；跳过 "+found.Rejected+(found.Limited?"；达到扫描上限，结果不完整":""),TextWrapping=TextWrapping.Wrap });
                    var choices=new Dictionary<string,CheckBox>();
                    foreach(string path in found.Paths.Where(p=>!projects.Any(x=>String.Equals(x.Path,p,StringComparison.OrdinalIgnoreCase)))) { var check=new CheckBox { Content=path,IsChecked=true,Margin=new Thickness(0,5,0,5) }; panel.Children.Add(check); choices[path]=check; }
                    var apply=Action("导入选中项目", "Primary", null,14); panel.Children.Add(apply);
                    apply.Click+=delegate {
                        var before=projects.ToList();
                        try { foreach(var pair in choices.Where(p=>p.Value.IsChecked==true)) { string path=Projects.ValidatePath(pair.Key); if(!projects.Any(p=>String.Equals(p.Path,path,StringComparison.OrdinalIgnoreCase))) projects.Add(new LocalProject { Path=path,Name=IOPath.GetFileName(path) }); } SaveProjects(); review.Close(); RenderProjects(); }
                        catch(Exception error) { projects=before; Alert("导入失败",error.Message); }
                    };
                    review.ShowDialog();
                } catch(Exception error) { Alert("识别失败",error.Message); } finally { import.IsEnabled=true; }
            };
            importButton = import;
            var add = Action("添加目录", "Btn", "", 14);
            addProjectButton = add;
            add.IsEnabled = !projectsUnreadable;
            add.Click += delegate {
                using (var picker = new System.Windows.Forms.FolderBrowserDialog()) {
                    if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                    if (picker.SelectedPath.StartsWith(@"\\") || new DriveInfo(IOPath.GetPathRoot(picker.SelectedPath)).DriveType == DriveType.Network) { Alert("无法添加项目", "仅支持本地目录。"); return; }
                    if (projects.Any(p => string.Equals(p.Path, picker.SelectedPath, StringComparison.OrdinalIgnoreCase))) return;
                    string path;
                    try { path=Projects.ValidatePath(picker.SelectedPath); } catch(Exception error) { Alert("无法添加项目",error.Message); return; }
                    if(Projects.SensitiveRoot(path) && Ask("添加主目录或根目录？",path,new[]{"取消","添加"},0,0)!=1) return;
                    var project = new LocalProject { Path = path, Name=IOPath.GetFileName(path) }; projects.Add(project);
                    try { SaveProjects(); } catch (Exception error) { projects.Remove(project); Alert("保存失败", error.Message); }
                    RenderProjects();
                }
            };
            syncSessionsButton = Action("同步会话…", "Primary", "\uE8AB", 14);
            AutomationProperties.SetAutomationId(syncSessionsButton, "SyncSessions");
            syncSessionsButton.IsEnabled = !projectsUnreadable;
            syncSessionsButton.Click += async delegate { await ShowSessionSync(); };
            // 从右往左排，宽度按（译后）文字计算；带说明的按钮右侧留出 i 图标的位置。
            var infos = new Dictionary<Button, string> {
                { syncSessionsButton, "把会话清理后同步到另一个账号接着聊。不带账号信息，不合并；同步过的会话以最新版本为准，直接替换另一边的旧版本。" },
                { import, "从各账号本机记录里找出用过的项目目录，加到下方清单。不读对话，不改账号数据。" } };
            var labels = new Dictionary<Button, string> { { syncSessionsButton, "同步会话…" }, { import, "识别并导入" }, { add, "添加目录" } };
            double right = 772;
            foreach (Button button in new[] { refreshProjects, add, import, syncSessionsButton }) {
                string info; bool hasInfo = infos.TryGetValue(button, out info);
                double width = 44;
                if (labels.ContainsKey(button)) {
                    var probe = new TextBlock { Text = Appearance.Text(labels[button]), FontSize = 14, FontWeight = FontWeights.Medium, FontFamily = window.FontFamily };
                    probe.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
                    width = Math.Ceiling(probe.DesiredSize.Width) + 54 + (hasInfo ? 26 : 0);
                }
                At(canvas, button, right - width, 56, width, 44);
                if (hasInfo) {
                    button.Padding = new Thickness(10, 4, 30, 4);
                    At(canvas, InfoButton(info, button == syncSessionsButton ? "#D9FFFFFF" : Muted), right - 30, 66, 24, 24);
                }
                right -= width + 10;
            }
            projectRows = new StackPanel();
            At(canvas, new ScrollViewer { Content = projectRows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, 37, 169, 734, 431);
            RenderProjects();
        }
        // ---- 同步会话（SPEC 同步会话）：用户点击、预览确认后才写入；目标须已正常退出 ----
        Button syncSessionsButton;
        bool syncingSessions, offeringInitialSync;
        static string SessionSyncGuard(int to) {
            if (to < 1 || to > 10) return "目标账号编号无效。";
            if (LoginProtection.Read(ProfileDeletion.Local) != 0) return "登录保护期间不能同步会话，请先完成登录并结束保护。";
            try {
                if (Core.Scan().Any(x => x.Number == to)) return "请保存工作并正常退出目标账号后重试；同步期间不要从其他入口启动它。启动器不会替你退出。";
                Storage.Validate(to, Core.Root, ProfileDeletion.Local, false);
            } catch (Exception error) { return error.Message; }
            return null;
        }
        static string CodeConfigFolder(int number) { return SessionSync.ConfigFolder(number, KnownFolderPaths.Get(Environment.SpecialFolder.UserProfile), Core.Root, ProfileDeletion.Local); }
        static string[] SyncProfiles(int number) { return ProfileDeletion.Candidates(number, Core.Root, ProfileDeletion.Local); }
        // 启动器自己的文件，恢复默认不清除（SPEC 版本判断、新账号提示）。
        string LinksPath { get { return IOPath.Combine(IOPath.GetDirectoryName(settingsPath), "session-links.json"); } }
        // 新版副本标记（只存「账号号:会话ID」），同样恢复默认不清除。
        string PlainTitlesPath { get { return IOPath.Combine(IOPath.GetDirectoryName(settingsPath), "session-plain-titles.json"); } }
        string InitialSyncPath { get { return IOPath.Combine(IOPath.GetDirectoryName(settingsPath), "initial-sync.json"); } }
        internal sealed class SessionPicker {
            public Window Dialog; public ComboBox Target; public CheckBox All; public TextBlock Count; public Button Confirm, Diagnose; public bool WantsDiagnosis;
            public List<SyncSessionRow> Sessions = new List<SyncSessionRow>(); public List<CheckBox> Rows = new List<CheckBox>(), Groups = new List<CheckBox>(); public List<List<int>> Members = new List<List<int>>(); public List<Expander> Expanders = new List<Expander>();
            public List<TextBlock> Details = new List<TextBlock>(); public HashSet<int> AutoTicked = new HashSet<int>();
            public List<SyncSessionRow> Selected() { return Rows.Select((r, i) => new { r, i }).Where(x => x.r.IsEnabled && x.r.IsChecked == true).Select(x => Sessions[x.i]).ToList(); }
            public int TargetNumber { get { var item = Target.SelectedItem as ComboBoxItem; return item != null && item.IsEnabled ? (int)item.Tag : 0; } }
            bool? StateOf(IEnumerable<int> indices) {
                var usable = indices.Where(i => Rows[i].IsEnabled).ToList(); int on = usable.Count(i => Rows[i].IsChecked == true);
                return on == 0 ? false : on == usable.Count ? (bool?)true : null;
            }
            public void Update() {
                for (int i = 0; i < Groups.Count; i++) { Groups[i].IsChecked = StateOf(Members[i]); Groups[i].IsEnabled = Members[i].Any(m => Rows[m].IsEnabled); }
                All.IsChecked = StateOf(Enumerable.Range(0, Rows.Count));
                int count = Selected().Count; Count.Text = "已选 " + count + " 条"; Confirm.IsEnabled = count > 0 && TargetNumber != 0;
            }
            // 目标已有最新版本的不可勾选；目标较旧的自动勾选。切换目标只撤销这里自动勾选的行，不动用户手动勾选。
            public void TargetChanged() {
                int to = TargetNumber;
                for (int i = 0; i < Rows.Count; i++) {
                    var session = Sessions[i]; int state = SessionSync.VersionAt(session, to);
                    bool current = state == 2, update = state == 1;
                    Rows[i].IsEnabled = state < 2;
                    if (update) { Rows[i].IsChecked = true; AutoTicked.Add(i); }
                    else { if (state >= 2 || AutoTicked.Contains(i)) Rows[i].IsChecked = false; AutoTicked.Remove(i); }
                    Details[i].Text = Appearance.Text("账号 " + Two(session.Account) + " · " + session.Modified.ToString("MM/dd HH:mm")) + " · " + Appearance.Text(session.Conflict ? SessionSync.ConflictText : current ? "已是最新" : update ? "有更新" : "新增");
                }
                Update();
            }
            // 未关联的同步副本不勾选：它的原始会话也在列表里，否则会重复写入；有关联的副本代表整组，照常勾选。
            public void SelectOriginals() {
                for (int i = 0; i < Rows.Count; i++) if (Rows[i].IsEnabled && (!SessionSync.IsSyncCopy(Sessions[i].Title) || Sessions[i].Linked)) Rows[i].IsChecked = true;
                Update();
            }
            // 由当前勾选决定，不看控件点击后的状态：半选框点一下应当全选。
            public void Toggle(IEnumerable<int> indices) {
                var list = indices.ToList(); bool on = StateOf(list) != true;
                foreach (int i in list) if (Rows[i].IsEnabled) Rows[i].IsChecked = on;
                Update();
            }
        }
        internal SessionPicker BuildSessionPicker(List<SyncSessionRow> sessions, int[] accounts, ICollection<int> running, int preferred = 0) {
            var picker = new SessionPicker { Sessions = sessions, Dialog = Dialog("同步会话到其他账号") };
            picker.Dialog.Width = 700; picker.Dialog.SizeToContent = SizeToContent.Manual; picker.Dialog.Height = Math.Min(640, SystemParameters.WorkArea.Height - 60);
            var root = new DockPanel { Margin = new Thickness(26, 22, 26, 22) }; picker.Dialog.Content = root;
            var head = new StackPanel(); DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);
            head.Children.Add(new TextBlock { Text = "为勾选的会话各生成一份清理副本放到目标账号：只保留对话文字和工具请求说明，不带账号信息、权限、工具结果和图片。同步过的会话按最新版本为准：有变动时直接替换目标里的旧版本（旧版本移到回收站），没变动的不可勾选。写入前可以预览。", TextWrapping = TextWrapping.Wrap, Foreground = B(Muted), FontSize = 13 });
            var line = new DockPanel { Margin = new Thickness(0, 14, 0, 10) }; head.Children.Add(line);
            var label = new TextBlock { Text = "目标账号（须已正常退出）", Foreground = B(Ink), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }; DockPanel.SetDock(label, Dock.Left); line.Children.Add(label);
            picker.Target = new ComboBox { Width = 200, HorizontalAlignment = HorizontalAlignment.Left }; AutomationProperties.SetName(picker.Target, "目标账号"); line.Children.Add(picker.Target);
            foreach (int n in accounts) picker.Target.Items.Add(new ComboBoxItem { Content = "账号 " + Two(n) + (running.Contains(n) ? "（运行中）" : ""), Tag = n, IsEnabled = !running.Contains(n) });
            var selectLine = new DockPanel { Margin = new Thickness(0, 0, 0, 6) }; DockPanel.SetDock(selectLine, Dock.Top); head.Children.Add(selectLine);
            picker.Count = new TextBlock { Foreground = B(Muted), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(picker.Count, Dock.Right); selectLine.Children.Add(picker.Count);
            picker.All = new CheckBox { Content = "全选", Foreground = B(Ink) }; selectLine.Children.Add(picker.All);
            var bottom = new DockPanel { Margin = new Thickness(0, 14, 0, 0), LastChildFill = false }; DockPanel.SetDock(bottom, Dock.Bottom); root.Children.Add(bottom);
            picker.Diagnose = Action("列表不全？问题诊断…", "Btn", null, 13); picker.Diagnose.Padding = new Thickness(12, 7, 12, 7); DockPanel.SetDock(picker.Diagnose, Dock.Left); bottom.Children.Add(picker.Diagnose);
            picker.Diagnose.Click += delegate { picker.WantsDiagnosis = true; picker.Dialog.DialogResult = false; };
            var actions = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(actions, Dock.Right); bottom.Children.Add(actions);
            var cancel = Action("取消", "Btn", null, 14); cancel.IsCancel = true; cancel.Margin = new Thickness(0, 0, 10, 0); cancel.Padding = new Thickness(16, 7, 16, 7); actions.Children.Add(cancel);
            picker.Confirm = Action("生成预览", "Primary", null, 14); picker.Confirm.Padding = new Thickness(16, 7, 16, 7); picker.Confirm.Click += delegate { picker.Dialog.DialogResult = true; }; actions.Children.Add(picker.Confirm);
            var list = new StackPanel { Margin = new Thickness(4) };
            root.Children.Add(new Border { BorderBrush = B("#EDE4D8"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
            foreach (var group in sessions.Select((s, i) => new { s, i }).GroupBy(x => x.s.ProjectPath, StringComparer.OrdinalIgnoreCase)) {
                var members = group.Select(x => x.i).ToList(); int groupIndex = picker.Groups.Count; string name = group.First().s.ProjectName;
                var check = new CheckBox { Content = name + "（" + members.Count + "）", Foreground = B(Ink), ToolTip = group.Key, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                check.Click += delegate { picker.Toggle(picker.Members[groupIndex]); };
                var projectRows = new StackPanel { Margin = new Thickness(24, 2, 0, 6) };
                var expander = new Expander { Header = check, Content = projectRows, IsExpanded = false, Foreground = B(Ink), Margin = new Thickness(4, 3, 4, 3) };
                AutomationProperties.SetName(expander, Appearance.Text("展开或折叠：" + name));
                picker.Members.Add(members); picker.Groups.Add(check); picker.Expanders.Add(expander); list.Children.Add(expander);
                // 第二层：来源侧栏的分组（按来源侧栏顺序，未分组放最后）；项目里没有分组时不显示这一层。
                bool grouped = members.Any(i => sessions[i].Group != null);
                var sidebarGroups = members.GroupBy(i => sessions[i].Group ?? "", StringComparer.Ordinal).OrderBy(g => g.Key == "" ? 1 : 0).ThenBy(g => g.Min(i => sessions[i].GroupRank)).ThenBy(g => g.Key, StringComparer.CurrentCulture).ToList();
                foreach (var sidebarGroup in sidebarGroups) {
                var rows = projectRows;
                if (grouped) {
                    var subMembers = sidebarGroup.ToList(); int subIndex = picker.Groups.Count;
                    string groupLabel = sidebarGroup.Key == "" ? Appearance.Text("未分组") : sidebarGroup.Key;
                    var sub = new CheckBox { Content = groupLabel + "（" + subMembers.Count + "）", Foreground = B(Muted), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 2), ToolTip = sidebarGroup.Key == "" ? Appearance.Text("来源侧栏里不在任何分组") : Appearance.Text("来源侧栏分组") };
                    sub.Click += delegate { picker.Toggle(picker.Members[subIndex]); };
                    picker.Members.Add(subMembers); picker.Groups.Add(sub); projectRows.Children.Add(sub);
                    rows = new StackPanel { Margin = new Thickness(22, 0, 0, 2) }; projectRows.Children.Add(rows);
                }
                foreach (int index in sidebarGroup) {
                    var session = sessions[index]; var content = new DockPanel { LastChildFill = true };
                    var detail = new TextBlock { FontSize = 11, Foreground = B(Muted), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Width = 210, TextTrimming = TextTrimming.CharacterEllipsis }; DockPanel.SetDock(detail, Dock.Right); content.Children.Add(detail);
                    content.Children.Add(new TextBlock { Text = session.Title, Foreground = B(Ink), TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13, Width = 330 });
                    var row = new CheckBox { Content = content, ToolTip = session.Title, Margin = new Thickness(0, 2, 0, 2) }; AutomationProperties.SetName(row, session.Title);
                    row.Click += delegate { picker.AutoTicked.Remove(index); picker.Update(); };
                    // 行序号必须和 Sessions 下标一致；分组后乱序时按下标放回。
                    while (picker.Rows.Count <= index) { picker.Rows.Add(null); picker.Details.Add(null); }
                    picker.Rows[index] = row; picker.Details[index] = detail; rows.Children.Add(row);
                }
                }
            }
            picker.All.Click += delegate { picker.Toggle(Enumerable.Range(0, picker.Rows.Count)); };
            var items = picker.Target.Items.Cast<ComboBoxItem>().ToList();
            int preferredIndex = items.FindIndex(i => i.IsEnabled && (int)i.Tag == preferred);
            picker.Target.SelectedIndex = preferredIndex >= 0 ? preferredIndex : items.FindIndex(i => i.IsEnabled);
            picker.Target.SelectionChanged += delegate { picker.TargetChanged(); };
            picker.TargetChanged();
            return picker;
        }
        internal Window BuildSessionPreview(List<CleanedSession> cleans, List<string> failures, int to, Action confirmed) {
            var dialog = Dialog("预览：同步 " + cleans.Count + " 条会话到账号 " + Two(to)); dialog.Width = 700;
            var panel = (StackPanel)((ScrollViewer)dialog.Content).Content;
            int bytes = cleans.Sum(c => c.Jsonl.Length), replacing = cleans.Count(c => c.Replaces);
            panel.Children.Add(new TextBlock { Text = "共 " + bytes / 1000 + " KB。脱敏只认固定格式，其他私人信息请自己看一遍。", Foreground = B(Ink), TextWrapping = TextWrapping.Wrap });
            if (replacing > 0) panel.Children.Add(new TextBlock { Text = "其中 " + replacing + " 条会替换账号 " + Two(to) + " 里的旧版本，旧版本移到回收站。替换后那边也只剩清理内容，没有工具结果和图片。", TextWrapping = TextWrapping.Wrap, Foreground = B("#B46A45"), Margin = new Thickness(0, 4, 0, 0) });
            if (bytes > 100 * 1000) panel.Children.Add(new TextBlock { Text = "历史较长的会话会占用目标账号较多额度；启动器不会自动截断。", TextWrapping = TextWrapping.Wrap, Foreground = B(Muted), Margin = new Thickness(0, 4, 0, 0) });
            var groupNames = cleans.Where(c => c.Group != null).Select(c => c.Group).Distinct(StringComparer.Ordinal).ToList();
            if (groupNames.Count > 0) panel.Children.Add(new TextBlock { Text = Appearance.Text(cleans.Count(c => c.Group != null) + " 条副本在来源侧栏有分组：" + String.Join("、", groupNames) + "。同步完成后可以选“打开并建分组”，在账号 " + Two(to) + " 里建同名的原生分组（要你自己按发送）。"), TextWrapping = TextWrapping.Wrap, Foreground = B(Muted), Margin = new Thickness(0, 4, 0, 0) });
            if (cleans.Any(c => c.Images > 0)) panel.Children.Add(new TextBlock { Text = "部分会话含图片，同步后 AI 看不到它们。", TextWrapping = TextWrapping.Wrap, Foreground = B(Muted), Margin = new Thickness(0, 4, 0, 0) });
            if (failures.Count > 0) {
                panel.Children.Add(new TextBlock { Text = failures.Count + " 条无法处理，不会同步：", TextWrapping = TextWrapping.Wrap, Foreground = B("#B46A45"), Margin = new Thickness(0, 8, 0, 0) });
                panel.Children.Add(new TextBox { Text = String.Join("\n", failures), IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 90, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = B(Muted) });
            }
            var text = new StringBuilder();
            foreach (var clean in cleans) text.Append(Appearance.Language == 1 ? "═══ " + (clean.Replaces ? "Replace" : "New") + " “" + clean.Title + "” from account " + Two(clean.From) + " ═══\n" : "═══ " + (clean.Replaces ? "替换" : "新增") + "「" + clean.Title + "」来自账号 " + Two(clean.From) + " ═══\n").Append(clean.Report).Append("\n\n").Append(clean.Preview).Append('\n');
            var preview = new TextBox { Text = text.ToString(), IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Height = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 12, 0, 14), FontSize = 12, Background = B("#FFFDFA"), Foreground = B(Ink), BorderBrush = B("#EDE4D8") };
            AutomationProperties.SetName(preview, Appearance.Text("将写入的对话")); panel.Children.Add(preview);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; panel.Children.Add(actions);
            var cancel = Action("取消", "Btn", null, 14); cancel.IsCancel = true; cancel.IsDefault = true; cancel.Margin = new Thickness(0, 0, 10, 0); cancel.Padding = new Thickness(16, 7, 16, 7); actions.Children.Add(cancel);
            var accept = Action("同步", "Primary", null, 14); accept.Padding = new Thickness(16, 7, 16, 7); accept.Click += delegate { confirmed(); dialog.DialogResult = true; }; actions.Children.Add(accept);
            dialog.Loaded += delegate { cancel.Focus(); };
            return dialog;
        }
        async Task<T> WithSyncProgress<T>(string title, int total, Func<Action<int>, T> work) {
            var dialog = Dialog(title); if (window.IsVisible) dialog.Owner = window;
            var panel = (StackPanel)((ScrollViewer)dialog.Content).Content;
            var label = new TextBlock { Text = title, Margin = new Thickness(0, 0, 0, 10) }; panel.Children.Add(label);
            var bar = new ProgressBar { Maximum = Math.Max(1, total), Height = 14 }; AutomationProperties.SetName(bar, Appearance.Text(title)); panel.Children.Add(bar);
            bool finished = false; dialog.Closing += (sender, e) => { e.Cancel = !finished; };
            var progress = new Progress<int>(done => { bar.Value = done; label.Text = title + " " + done + "/" + total; });
            window.IsEnabled = false; dialog.Show();
            try { return await Task.Run(() => work(((IProgress<int>)progress).Report)); }
            finally { finished = true; dialog.Close(); window.IsEnabled = true; }
        }
        // 关联读取失败时当作没有关联，并且本次不写，免得覆盖损坏的原文件。
        List<Dictionary<int, string>> LoadSessionLinks(out bool writable, Dictionary<string, SyncBaseline> baselines) {
            writable = true;
            try { return SessionSync.LoadLinks(LinksPath, baselines); }
            catch (Exception error) {
                writable = false; AddLog("会话关联记录无法读取，本次不保存关联：" + error.Message);
                // 只有版本元数据损坏时，仍可用原来的账号和会话 ID 匹配已有副本。
                try { return SessionSync.LoadLinks(LinksPath); } catch (Exception) { return new List<Dictionary<int, string>>(); }
            }
        }
        // ---- 新账号提示（SPEC 新手账号提示）：只看目录名和进程状态，不读会话；只问一次 ----
        internal static int InitialSyncAccount(IEnumerable<int> waiting, List<int> gone, Func<int, bool> exists, Func<int, bool> busy, Func<int, bool> ready) {
            foreach (int account in waiting) {
                if (account < 1 || account > 10 || !exists(account)) { gone.Add(account); continue; }
                if (!busy(account) && ready(account)) return account;
            }
            return 0;
        }
        List<int> InitialSyncAccounts() {
            try {
                if (!File.Exists(InitialSyncPath)) return new List<int>();
                var root = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(LocalFiles.Read(InitialSyncPath, 64 * 1024)) as Dictionary<string, object>;
                object version, raw;
                if (root == null || !root.TryGetValue("version", out version) || !(version is int) || (int)version != 1 || !root.TryGetValue("accounts", out raw) || !(raw is object[])) return new List<int>();
                return ((object[])raw).OfType<int>().Where(n => n >= 1 && n <= 10).Distinct().ToList();
            } catch (Exception error) { Diagnostics.Error("initial_sync_read", error); return new List<int>(); }
        }
        internal void SetInitialSync(int account, bool waiting) {
            var accounts = InitialSyncAccounts(); accounts.Remove(account);
            if (waiting) accounts.Add(account);
            try { LocalFiles.Write(InitialSyncPath, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "version", 1 }, { "accounts", accounts } })); }
            catch (Exception error) { Diagnostics.Error("initial_sync_write", error); }
        }
        internal Func<int, bool> SyncTargetReady = n => SessionSync.TargetReady(SyncProfiles(n));
        void OfferInitialSyncIfReady() {
            if (snapshotMode || closed || offeringInitialSync || !healthy || loginAccount != 0 || syncingSessions || deleting || updating || tutorialOverlay != null || !window.IsActive || window.OwnedWindows.Count > 0) return;
            var waiting = InitialSyncAccounts();
            if (waiting.Count == 0) return;
            var gone = new List<int>();
            int account = InitialSyncAccount(waiting, gone, HasData, n => instances.Any(x => x.Number == n) || IsBusy(n), SyncTargetReady);
            foreach (int n in gone) SetInitialSync(n, false);
            if (account == 0) return;
            offeringInitialSync = true; // 扫描在其他流程里也会触发，等这一轮结束再弹窗。
            window.Dispatcher.BeginInvoke(new Action(async () => {
                try { if (!closed && window.OwnedWindows.Count == 0 && !syncingSessions) await OfferInitialSync(account); }
                finally { offeringInitialSync = false; }
            }));
        }
        internal const string InitialSyncOffer = "要把其他账号的项目和会话同步过来吗？默认勾选全部原始会话，之前同步过的副本不勾选；可以调整，写入前还会预览。\n\n写入的是清理副本：只保留对话文字和工具请求说明。\n\n选“以后再说”不再提示，之后可以在项目页点“同步会话…”。";
        async Task OfferInitialSync(int account) {
            SetInitialSync(account, false); // 只问一次，“以后再说”不再出现。
            if (!Enumerable.Range(1, 10).Any(n => n != account && HasData(n))) return;
            if (Ask("账号 " + Two(account) + " 已准备好", InitialSyncOffer, new[] { "选择并同步…", "以后再说" }, 1, 0) != 0) return;
            string failure = await Task.Run(() => SessionSyncGuard(account));
            if (failure != null) { Alert("暂时不能同步", failure); return; }
            await ShowSessionSync(account);
        }
        // newAccount：0 是项目页按钮；否则还用“识别并导入”的只读扫描找未加入清单的项目（不写清单），并为该目标预选。
        async Task ShowSessionSync(int newAccount = 0) {
            if (syncingSessions || snapshotMode) return;
            syncingSessions = true; syncSessionsButton.IsEnabled = false;
            try {
                Message("正在查找各账号的本地会话…", false);
                int[] accounts = Enumerable.Range(1, 10).Where(HasData).ToArray();
                var sessions = await ReadSessions(newAccount != 0, accounts);
                if (sessions.Count == 0) { if (Ask("没有可同步的会话", NoSessionsDetail, new[] { "知道了", "问题诊断…" }, 0, 0) == 1) diagnoseAfterSync = true; return; }
                if (!await ScanNow()) { if (!closed) Alert("实例或保护状态已变化", scanError); return; }
                var picker = BuildSessionPicker(sessions, accounts, new HashSet<int>(instances.Select(x => x.Number)), newAccount);
                if (newAccount != 0) picker.SelectOriginals();
                if (window.IsVisible) picker.Dialog.Owner = window;
                if (picker.Dialog.ShowDialog() != true) { diagnoseAfterSync = picker.WantsDiagnosis; return; }
                int to = picker.TargetNumber; var selected = picker.Selected();
                if (to == 0) { Alert("目标账号正在运行", "请先在该账号中正常退出，再同步。启动器不会替你退出。"); return; }
                await SyncSelected(selected, to);
            } catch (Exception error) { Alert("无法同步所选会话", error.Message); }
            finally { syncingSessions = false; syncSessionsButton.IsEnabled = !projectsUnreadable; }
            if (diagnoseAfterSync) { diagnoseAfterSync = false; await RunSupportDiagnosis(); }
        }
        // 各账号在清单项目下的会话（discover：再加“识别并导入”找到的未列入项目），新的在前，关联副本合并为一行。
        // 同步窗口和最近会话页共用（SPEC 同步会话、最近会话）；读取在后台线程。
        async Task<List<SyncSessionRow>> ReadSessions(bool discover, int[] accounts) {
            var valid = new List<LocalProject>();
            foreach (var project in projects) { try { if (project != null && LocalProjectPath(project.Path)) { Projects.ValidatePath(project.Path); valid.Add(project); } } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            var sessions = await Task.Run(() => {
                if (discover) {
                    var found = Projects.Discover(Enumerable.Range(1, 10).SelectMany(n => SyncProfiles(n)).Select(p => IOPath.Combine(p, "claude-code-sessions")));
                    foreach (string path in found.Paths) {
                        if (valid.Any(p => String.Equals(p.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
                        try { string checkedPath = Projects.ValidatePath(path); valid.Add(new LocalProject { Path = checkedPath, Name = IOPath.GetFileName(checkedPath) }); } catch (Exception) { }
                    }
                }
                var rows = new List<SyncSessionRow>();
                foreach (int n in accounts) {
                    string config; try { config = CodeConfigFolder(n); } catch (IOException) { continue; }
                    if (config == null) continue;
                    foreach (var row in SessionSync.List(config, SyncProfiles(n), valid.Select(p => p.Path).ToList())) {
                        var project = valid.First(p => p.Path == row.ProjectPath);
                        row.Account = n; row.ProjectName = String.IsNullOrEmpty(project.Name) ? IOPath.GetFileName(project.Path) : project.Name; rows.Add(row);
                    }
                }
                return rows;
            });
            var baselines = new Dictionary<string, SyncBaseline>();
            bool linksWritable; return SessionSync.Merge(sessions, LoadSessionLinks(out linksWritable, baselines), baselines);
        }
        // 确定写入位置、生成清理副本、预览，确认后写入；同步窗口和最近会话页共用。返回是否写入了会话。
        async Task<bool> SyncSelected(List<SyncSessionRow> selected, int to) {
            var baselines = new Dictionary<string, SyncBaseline>();
            bool linksWritable; var links = LoadSessionLinks(out linksWritable, baselines);
            // 标记读取失败时当作没有标记，本次不写，免得覆盖原文件。
            bool plainWritable = true; HashSet<string> plainTitles;
            try { plainTitles = SessionSync.LoadPlainTitles(PlainTitlesPath); }
            catch (Exception error) { plainWritable = false; plainTitles = new HashSet<string>(StringComparer.Ordinal); AddLog("新版副本标记无法读取，本次不保存标记：" + error.Message); }
            // 预览前确定写入位置：多套目录时只在这里读一次当前组织；之后预览期间切换组织不会被发现，和 macOS 相同。
            string[] profiles = SyncProfiles(to); string organization = null, problem = null;
            bool located = await Task.Run(() => SessionSync.ResolveTarget(profiles, Organization.Read, out organization, out problem));
            if (!located) { Message("没有确定写入位置，未写入。", true); Alert("无法同步到这个账号", problem); return false; }
            var failures = new List<string>(); string home = KnownFolderPaths.Get(Environment.SpecialFolder.UserProfile);
            var cleans = await WithSyncProgress("正在生成清理副本", selected.Count, report => {
                var result = new List<CleanedSession>(); int done = 0;
                foreach (var session in selected) {
                    SyncVersion existing; session.Versions.TryGetValue(to, out existing);
                    CleanedSession clean;
                    try { clean = SessionSync.Clean(session.Path, session.ProjectPath, home, existing == null ? null : existing.Id, SessionSync.LegacyTitleGroup(session, plainTitles)); } catch (Exception error) { clean = new CleanedSession { Error = error.Message }; }
                    report(++done);
                    if (clean.Error != null) failures.Add("「" + session.Title + "」：" + Appearance.Text(clean.Error));
                    else { clean.From = session.Account; clean.FromId = session.Id; clean.Group = session.Group; clean.Project = session.ProjectPath; clean.TargetVersion = existing; result.Add(clean); }
                }
                return result;
            });
            if (cleans.Count == 0) { Message("没有生成清理副本，未写入。", true); Alert("无法同步所选会话", String.Join("\n", failures)); return false; }
            bool confirmed = false;
            var review = BuildSessionPreview(cleans, failures, to, () => confirmed = true); if (window.IsVisible) review.Owner = window;
            review.ShowDialog();
            if (!confirmed) return false;
            if (loginAccount != 0 || deleting || updating || IsBusy(to)) { Alert("账号正在处理中", "请先结束登录保护或等待检查／启动完成。"); return false; }
            checking.Add(to); Render();
            int written = 0, replaced = 0; string failure = null;
            var grouped = new List<KeyValuePair<string, string>>(); string groupFolder = null; // 分组指令：(分组名, 目标侧栏 ID)
            try {
                try { await ValidateStorage(to); } catch (Exception error) { failure = error.Message; }
                if (failure == null) failure = await WithSyncProgress("正在写入目标账号", cleans.Count, report => {
                    string config = CodeConfigFolder(to); Func<string> guard = () => SessionSyncGuard(to);
                    Func<string, bool> recycle = path => { try { RecycleBin.Move(path); return true; } catch (Exception error) { Diagnostics.Error("session_sync_recycle", error); return false; } };
                    foreach (var clean in cleans) {
                        string problemText = clean.Replaces ? SessionSync.Replace(profiles, organization, config, clean.Slug, clean.SessionId, clean.Jsonl, clean.Record, clean.Stamp, recycle, guard, clean.TargetVersion)
                            : SessionSync.Publish(profiles, organization, config, clean.Slug, clean.SessionId, clean.Jsonl, clean.Record, guard, clean.Stamp);
                        if (problemText != null) return problemText;
                        // 只给成功写入的副本记标记，以后再同步时不会把你自己起的标题当成旧前缀。
                        if (plainTitles.Add(to + ":" + clean.SessionId) && plainWritable) try { SessionSync.SavePlainTitles(PlainTitlesPath, plainTitles); } catch (Exception error) { plainWritable = false; Diagnostics.Error("session_plain_titles_write", error); }
                        // 逐条保存：中途退出时已写入的副本仍有关联。
                        links = SessionSync.Link(links, clean.From, clean.FromId, to, clean.SessionId);
                        if (clean.Replaces) replaced++;
                        report(++written);
                        SessionSync.RecordSync(baselines, clean, to);
                        if (linksWritable) try { SessionSync.SaveLinks(LinksPath, links, baselines); } catch (Exception error) {
                            Diagnostics.Error("session_links_write", error); linksWritable = false;
                        }
                        if (clean.Group != null) {
                            string sidebarId = SessionSync.SidebarId(profiles, organization, clean.SessionId);
                            if (sidebarId != null) { grouped.Add(new KeyValuePair<string, string>(clean.Group, sidebarId)); if (groupFolder == null) groupFolder = clean.Project; }
                        }
                    }
                    return linksWritable ? null : "副本已写入，但会话关联保存失败。";
                });
            } finally { checking.Remove(to); Render(); }
            string log = "会话同步：账号 " + Two(to) + " 新增 " + (written - replaced) + " 条，替换 " + replaced + " 条，共选择 " + (cleans.Count + failures.Count) + " 条";
            AddLog(log); Message(failure ?? log, failure != null);
            string info = written > 0 ? Appearance.Text("已写入 " + written + " 条。打开账号 " + Two(to) + " 后，它们会出现在侧栏，标题后带“同步”和时间。第一条消息由你发送；如果项目还没被该账号信任，发送时官方会请你确认。") : Appearance.Text("已写入 0 条。");
            if (failure != null) info += "\n\n" + Appearance.Text(failure);
            if (failures.Count > 0) info += "\n\n" + Appearance.Text(failures.Count + " 条无法处理，没有同步。");
            string title = failure == null && written == cleans.Count ? "会话已同步" : written > 0 ? "同步未全部完成" : "没有写入会话";
            if (written > 0) await FinishSessionSync(to, title, info, grouped, groupFolder);
            else Alert(title, info);
            return written > 0;
        }
        // 有分组时多一个选项：打开目标账号的新会话并预填分组指令，由用户检查后自己发送（SPEC 同步会话 · 侧栏分组）。
        internal const string GroupOfferText = "其中 %@ 条在来源侧栏有分组（%@）。选“打开并建分组”，启动器会在账号 %@ 新建一个会话，输入框里填好整理分组的指令；你检查后按发送，由 Claude 用官方工具建分组，会用掉一条消息的额度。启动器不会替你发送。";
        internal static string GroupOffer(int count, IEnumerable<string> names, int to) {
            string[] parts = Appearance.Text(GroupOfferText).Split(new[] { "%@" }, StringSplitOptions.None), values = { count.ToString(), String.Join("、", names), Two(to) };
            var text = new StringBuilder(parts[0]);
            for (int i = 1; i < parts.Length; i++) text.Append(i <= values.Length ? values[i - 1] : "").Append(parts[i]);
            return text.ToString();
        }
        internal const string PasteHint = "指令同时会复制到剪贴板。账号启动较慢时输入框可能是空的，粘贴即可。";
        async Task FinishSessionSync(int to, string title, string info, List<KeyValuePair<string, string>> grouped, string folder) {
            string instruction = SidebarGroups.Instruction(grouped);
            if (instruction == null) { if (Ask(title, info, new[] { "打开账号 " + Two(to), "完成" }, 1, 0) == 0) await Select(to,null,"sync"); return; }
            var names = grouped.Select(p => p.Key.Trim()).Distinct(StringComparer.Ordinal).ToList();
            int choice = Ask(title, info + "\n\n" + GroupOffer(grouped.Select(p => p.Value).Distinct().Count(), names, to) + "\n\n" + Appearance.Text(PasteHint), new[] { "打开并建分组", "只打开账号 " + Two(to), "完成" }, 2, 0);
            if (choice == 1) { await Select(to,null,"sync"); return; }
            if (choice != 0) return;
            string link = SidebarGroups.NewSessionLink(instruction, folder);
            Diagnostics.Write("session_sync_group_prompt", "groups=" + names.Count + "; sessions=" + grouped.Count + "; prefill=" + (link != null));
            if (link == null) {
                bool copied = false; try { ClipboardWriter(instruction); copied = true; } catch (Exception error) { Diagnostics.Error("session_sync_group_clipboard", error); }
                Alert("指令太长，不能自动填入", copied ? "分组指令已复制到剪贴板。打开账号后，新建一个 Code 会话，粘贴、检查后自己发送。" : "无法复制到剪贴板。请减少一次同步的会话数量后再试。");
                if (copied) await Select(to,null,"sync");
                return;
            }
            // 冷启动较慢时 Claude 可能丢掉预填的 q，启动时同时把指令复制到剪贴板（见 CopyLinkPrompt）。
            linkPrompt = instruction;
            try { await Select(to, link,"sync"); } finally { linkPrompt = null; }
        }
        // 预填链接真正交给目标账号时才复制；复制失败只记日志，不阻止打开。
        internal Action<string> ClipboardWriter = text => Clipboard.SetText(text);
        string linkPrompt;
        void CopyLinkPrompt(string link) {
            if (link == null || linkPrompt == null) return;
            try { ClipboardWriter(linkPrompt); } catch (Exception error) { Diagnostics.Error("session_sync_group_clipboard", error); }
        }
        bool diagnoseAfterSync, diagnosing;
        // ---- 问题诊断（SPEC 问题诊断）：只读，结果先给用户看；保存在本机，复制或提交到 GitHub 由用户自己操作 ----
        internal SupportInput SupportInputNow() {
            return new SupportInput {
                Version = Updates.DisplayVersion, Windows = Environment.OSVersion.Version.ToString(), UpdatesEnabled = settings.AllowUpdates, ProjectsUnreadable = projectsUnreadable,
                Projects = projects.Where(p => p != null).ToList(),
                ProjectProblem = path => {
                    if (!LocalProjectPath(path)) return "不是本机磁盘上的目录（网络盘或路径不完整）";
                    try { Projects.ValidatePath(path); return null; } catch (IOException error) { return error.Message; } catch (UnauthorizedAccessException error) { return error.Message; }
                },
                Accounts = Enumerable.Range(1, 10).Where(HasData).ToArray(), Config = CodeConfigFolder, Profiles = SyncProfiles, TargetGuard = SessionSyncGuard,
                LinksPath = LinksPath, LogDirectory = Diagnostics.DirectoryPath, Now = DateTime.Now
            };
        }
        async Task RunSupportDiagnosis() {
            if (diagnosing || snapshotMode) return;
            diagnosing = true;
            try {
                Message("正在诊断…", false);
                var input = SupportInputNow();
                var result = await Task.Run(() => SupportReport.Build(input));
                string saved = null;
                try { saved = SupportReport.Save(Diagnostics.DirectoryPath, result.Text, input.Now); } catch (Exception error) { Diagnostics.Error("support_report_save_error", error); }
                Diagnostics.Write("support_report", "problems=" + result.Problems + "; notices=" + result.Notices);
                Message(Appearance.Text("诊断完成：%@").Replace("%@", Appearance.Text(result.Summary)), false);
                var dialog = BuildSupportDialog(result, saved);
                if (window.IsVisible) dialog.Owner = window;
                dialog.ShowDialog();
            } catch (Exception error) { Diagnostics.Error("support_report_error", error); Alert("诊断没有完成", error.Message); }
            finally { diagnosing = false; }
        }
        internal const string SupportSubmitNote = "会用浏览器打开本项目 GitHub 的“新建问题”页面，报告已经填好。需要登录你自己的 GitHub 账号，检查内容后点“Create”才会提交；提交后所有人都能看到。\n\n没有 GitHub 账号的话，可以点“复制报告”或“打开报告文件夹”，用其他方式发给开发者。";
        internal const string SupportSavedNote = "报告已保存在本机。只读检查，不含对话内容、会话标题和凭据，路径只保留盘符和最后一级目录名。提交到 GitHub 前请看一遍，提交后公开可见。";
        internal const string SupportUnsavedNote = "报告没能保存到本机，可以复制。只读检查，不含对话内容、会话标题和凭据，路径只保留盘符和最后一级目录名。提交到 GitHub 前请看一遍，提交后公开可见。";
        internal const string NoSessionsDetail = "公共清单里的项目在各账号下都没有可同步的本地会话（已归档的会话不列出）。\n\n如果你确定有，可以运行问题诊断查看原因。";
        internal Window BuildSupportDialog(SupportResult result, string saved) {
            var dialog = Dialog("问题诊断"); dialog.Width = 720;
            var panel = (StackPanel)((ScrollViewer)dialog.Content).Content;
            panel.Children.Add(new TextBlock { Text = result.Summary, FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(new TextBlock { Text = saved != null ? SupportSavedNote : SupportUnsavedNote, TextWrapping = TextWrapping.Wrap, Foreground = B(Muted), FontSize = 13, Margin = new Thickness(0, 8, 0, 0) });
            var report = new TextBox { Text = result.Text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Height = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 12, 0, 8), FontSize = 12, Background = B("#FFFDFA"), Foreground = B(Ink), BorderBrush = B("#EDE4D8") };
            AutomationProperties.SetName(report, Appearance.Text("诊断报告")); panel.Children.Add(report);
            var feedback = new TextBlock { Foreground = B(Muted), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) }; panel.Children.Add(feedback);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; panel.Children.Add(actions);
            Func<string, string, Button> add = (text, style) => { var b = Action(text, style, null, 14); b.Padding = new Thickness(16, 7, 16, 7); b.Margin = new Thickness(10, 0, 0, 0); actions.Children.Add(b); return b; };
            if (saved != null) add("打开报告文件夹", "Btn").Click += delegate { OpenFolder(IOPath.GetDirectoryName(saved)); };
            add("复制报告", "Btn").Click += delegate {
                try { Clipboard.SetText(result.Text); feedback.Text = Appearance.Text("报告已复制，可以粘贴发给开发者。"); } catch (Exception error) { feedback.Text = Appearance.Text("复制失败：" + error.Message); }
            };
            var submit = add("提交到 GitHub…", "Primary");
            submit.Click += delegate {
                if (Ask("提交诊断到 GitHub？", SupportSubmitNote, new[] { "取消", "打开 GitHub" }, 0, 1) != 1) return;
                bool complete; string url = SupportReport.IssueUrl(result, out complete);
                if (!complete) try { Clipboard.SetText(result.Text); } catch (Exception error) { feedback.Text = Appearance.Text("报告太长，页面里只填了结论，而且没能复制完整报告（" + error.Message + "）。请点“复制报告”后粘贴到页面里。"); }
                try {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    Diagnostics.Write("support_report_submit_opened", "complete=" + complete);
                    if (complete) feedback.Text = Appearance.Text("已在浏览器打开，报告已填好。检查后点“Create”提交。");
                    else if (String.IsNullOrEmpty(feedback.Text)) feedback.Text = Appearance.Text("报告较长：页面里只填了结论，完整报告已复制。请在页面里按 Ctrl+V 粘贴后再提交。");
                } catch (Exception error) { feedback.Text = Appearance.Text("无法打开浏览器：" + error.Message + "。可以复制报告用其他方式发送。"); }
            };
            var close = add("关闭", "Btn"); close.IsCancel = true; close.Click += delegate { dialog.DialogResult = false; };
            dialog.Loaded += delegate { close.Focus(); };
            return dialog;
        }
        // ---- 新手教程（SPEC 新手教程）：遮罩接管全部点击和按键，不启动账号、不写账号数据、不联网 ----
        sealed class TutorialStep { public string Title, Body; public int Page; public FrameworkElement[] Targets; }
        Grid tutorialHost; Canvas tutorialOverlay; Border tutorialCard, tutorialRing; System.Windows.Shapes.Path tutorialShade;
        List<TutorialStep> tutorialSteps; int tutorialIndex = -1, tutorialReturnPage, tutorialReturnSettingsSection; Button tutorialEntry, importButton, addProjectButton; Window tutorialDocument;
        string TutorialSeenPath { get { return settingsPath + ".tutorialSeen"; } }
        // 只自动播放一次：开始时立刻记录，跳过或中途退出都不再出现；登录保护时推迟，不占用这一次。
        internal bool StartTutorialIfFirstRun() {
            if (File.Exists(TutorialSeenPath) || loginAccount != 0 || tutorialOverlay != null) return false;
            try { LauncherSettings.WriteAtomic(TutorialSeenPath, "1"); } catch (Exception error) { Diagnostics.Error("tutorial_seen_write", error); }
            StartTutorial(); return true;
        }
        List<TutorialStep> TutorialStepList() {
            var steps = new List<TutorialStep> { new TutorialStep { Title = "欢迎使用 Claude Master", Body = "用 1 分钟认识账号、项目、同步会话和最近会话。引导期间不会启动账号，也不会改动任何数据。", Targets = new FrameworkElement[0] } };
            int first = Enumerable.Range(1, 10).FirstOrDefault(n => cards[n].Root.Visibility == Visibility.Visible);
            if (first != 0) steps.Add(new TutorialStep { Title = "启动或切换账号", Body = "点击整张卡片，未运行时启动，运行中打开窗口。三个点菜单可以启动、打开、关闭或删除实例。", Targets = new FrameworkElement[] { cards[first].Action } });
            steps.Add(new TutorialStep { Title = "新建账号", Body = "点这里创建下一个空闲账号，然后在打开的 Claude 里登录。最多 10 个。", Targets = new FrameworkElement[] { create } });
            steps.Add(new TutorialStep { Title = "项目管理", Body = "添加常用目录，或从各账号的本机记录里识别导入。所有账号共用这份清单。", Page = 4, Targets = new FrameworkElement[] { importButton, addProjectButton } });
            steps.Add(new TutorialStep { Title = "同步会话", Body = "把会话同步到另一个账号接着聊。同步过的会话以最新版本为准，直接替换旧版本，不合并。目标账号要先正常退出；有项目后才能用。", Page = 4, Targets = new FrameworkElement[] { syncSessionsButton } });
            steps.Add(new TutorialStep { Title = "最近会话", Body = "各账号的会话按修改时间排在一起，最新的在最上面。点一行的“同步到…”，选目标账号，就能预览并同步。进入这一页时才读取会话列表。", Page = 1, Targets = new FrameworkElement[] { nav[1] } });
            steps.Add(new TutorialStep { Title = "随时回看", Body = "在系统设置的关于页，可以重新播放引导，或查看文档教程。", Page = 3, Targets = new FrameworkElement[] { tutorialEntry } });
            return steps;
        }
        void OpenTutorialOverlay() {
            if (tutorialOverlay != null) return;
            tutorialReturnPage = page; tutorialReturnSettingsSection = settingsSection;
            tutorialOverlay = new Canvas { Width = 1080, Height = 720, Background = Brushes.Transparent, Focusable = true };
            Grid.SetColumnSpan(tutorialOverlay, 2); System.Windows.Controls.Panel.SetZIndex(tutorialOverlay, 1000);
            tutorialShade = At(tutorialOverlay, new System.Windows.Shapes.Path { Fill = new SolidColorBrush(Color.FromArgb(0x8C, 0x1E, 0x19, 0x14)), IsHitTestVisible = false }, 0, 0);
            tutorialRing = At(tutorialOverlay, new Border { BorderBrush = B("#E8B48C"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(12), IsHitTestVisible = false }, 0, 0);
            tutorialOverlay.MouseDown += (sender, e) => {
                e.Handled = true;
                if (e.ChangedButton == MouseButton.Left && e.OriginalSource == tutorialOverlay && tutorialSteps != null && TutorialSpot().Contains(e.GetPosition(tutorialOverlay))) TutorialAdvance();
            };
            tutorialOverlay.PreviewMouseWheel += (sender, e) => { e.Handled = true; };
            tutorialHost.Children.Add(tutorialOverlay);
        }
        internal void StartTutorial() {
            OpenTutorialOverlay();
            tutorialSteps = TutorialStepList();
            ShowTutorialStep(0);
        }
        void TutorialButton(System.Windows.Controls.Panel parent, string text, string style, Action action) {
            var button = Action(text, style, null, 13); button.Padding = new Thickness(14, 6, 14, 6); button.MinWidth = 64; button.Margin = new Thickness(8, 0, 0, 0);
            button.Click += delegate { action(); }; parent.Children.Add(button);
        }
        void SetTutorialCard(Border card) {
            if (tutorialCard != null) tutorialOverlay.Children.Remove(tutorialCard);
            tutorialCard = card; tutorialOverlay.Children.Add(card);
            if (Appearance.Language == 1) Appearance.TranslateTree(card);
            card.Measure(new Size(card.Width, Double.PositiveInfinity));
            // 系统关闭动画时不播放淡入。
            if (SystemParameters.ClientAreaAnimation && window.IsLoaded) card.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            LayoutTutorial();
            tutorialOverlay.Focus();
        }
        void ShowTutorialStep(int index) {
            tutorialIndex = index; var step = tutorialSteps[index];
            ShowPage(step.Page);
            if (step.Page == 3) { ShowSettingsSection(5); ((ScrollViewer)settingsSections[5].Parent).ScrollToTop(); }
            bool welcome = index == 0, last = index == tutorialSteps.Count - 1;
            var card = new Border { Width = 400, Background = B("#FFFCF7"), BorderBrush = B("#EDE4D8"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(24, 20, 24, 18) };
            AutomationProperties.SetName(card, Appearance.Text(step.Title) + ". " + Appearance.Text(step.Body)); AutomationProperties.SetLiveSetting(card, System.Windows.Automation.AutomationLiveSetting.Polite);
            var panel = new StackPanel(); card.Child = panel;
            panel.Children.Add(new TextBlock { Text = (index + 1) + " / " + tutorialSteps.Count, FontSize = 12, Foreground = B(Muted) });
            panel.Children.Add(new TextBlock { Text = step.Title, FontSize = welcome ? 24 : 20, FontWeight = FontWeights.SemiBold, Foreground = B(Ink), Margin = new Thickness(0, 8, 0, 6), TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(new TextBlock { Text = step.Body, FontSize = 13, Foreground = B("#5A524A"), LineHeight = 21, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
            var actions = new DockPanel(); panel.Children.Add(actions);
            if (!last) { var skip = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(skip, Dock.Left); TutorialButton(skip, "跳过", "Icon", CloseTutorial); ((Button)skip.Children[0]).Margin = new Thickness(0); actions.Children.Add(skip); }
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; actions.Children.Add(right);
            if (!welcome) TutorialButton(right, "上一步", "Btn", TutorialBack);
            TutorialButton(right, welcome ? "开始" : last ? "完成" : "下一步", "Primary", TutorialAdvance);
            SetTutorialCard(card);
        }
        void TutorialAdvance() { if (tutorialSteps == null) return; if (tutorialIndex + 1 < tutorialSteps.Count) ShowTutorialStep(tutorialIndex + 1); else CloseTutorial(); }
        void TutorialBack() { if (tutorialSteps != null && tutorialIndex > 0) ShowTutorialStep(tutorialIndex - 1); }
        internal void CloseTutorial() {
            if (tutorialOverlay == null) return;
            tutorialHost.Children.Remove(tutorialOverlay); tutorialOverlay = null; tutorialCard = null; tutorialSteps = null; tutorialIndex = -1;
            ShowPage(tutorialReturnPage);
            ShowSettingsSection(tutorialReturnSettingsSection);
        }
        internal bool TutorialKey(Key key) {
            if (tutorialOverlay == null) return false;
            if (key == Key.System) return false; // Alt+F4 等系统组合键保留。
            if (key == Key.Return || key == Key.Right) TutorialAdvance();
            else if (key == Key.Left) TutorialBack();
            else if (key == Key.Escape) CloseTutorial();
            return true;
        }
        static bool ShownOnPage(FrameworkElement element) {
            for (DependencyObject at = element; at != null; at = System.Windows.Media.VisualTreeHelper.GetParent(at)) { var item = at as UIElement; if (item != null && item.Visibility != Visibility.Visible) return false; }
            return element.ActualWidth > 0 && element.ActualHeight > 0;
        }
        Rect TutorialSpot() {
            if (tutorialSteps == null || tutorialIndex < 0) return Rect.Empty;
            var step = tutorialSteps[tutorialIndex]; Rect spot = Rect.Empty;
            foreach (var target in step.Targets) { if (!ShownOnPage(target)) continue; var box = target.TransformToAncestor(tutorialHost).TransformBounds(new Rect(0, 0, target.ActualWidth, target.ActualHeight)); spot.Union(box); }
            if (spot.IsEmpty) return spot;
            spot.Inflate(6, 6); spot.Intersect(new Rect(0, 0, 1080, 720));
            return spot;
        }
        // 按控件当前位置计算；账号出现或退出、状态刷新时都会重新算。
        void LayoutTutorial() {
            if (tutorialOverlay == null) return;
            if (!window.IsLoaded) { tutorialHost.Measure(new Size(1080, 720)); tutorialHost.Arrange(new Rect(0, 0, 1080, 720)); }
            tutorialHost.UpdateLayout();
            var step = tutorialSteps != null && tutorialIndex >= 0 ? tutorialSteps[tutorialIndex] : null;
            Rect spot = TutorialSpot(); var geometry = new GeometryGroup { FillRule = FillRule.EvenOdd };
            geometry.Children.Add(new RectangleGeometry(new Rect(0, 0, 1080, 720)));
            bool any = !spot.IsEmpty && spot.Width > 0;
            if (any) geometry.Children.Add(new RectangleGeometry(spot, 12, 12));
            tutorialShade.Data = geometry;
            tutorialRing.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            if (any) { Canvas.SetLeft(tutorialRing, spot.X); Canvas.SetTop(tutorialRing, spot.Y); tutorialRing.Width = spot.Width; tutorialRing.Height = spot.Height; }
            if (tutorialCard == null) return;
            int side; var frame = Tutorial.CardRect(new Rect(0, 0, 1080, 720), any ? spot : Rect.Empty, tutorialCard.DesiredSize, out side);
            Canvas.SetLeft(tutorialCard, frame.X); Canvas.SetTop(tutorialCard, frame.Y);
        }
        Button TutorialTile(string glyph, string title, string detail, Action action) {
            var content = new StackPanel { Width = 170, MinHeight = 150 };
            content.Children.Add(new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(11), Background = B("#F3E3D2"), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = glyph, FontFamily = Icons, FontSize = 18, Foreground = B("#9A6447"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            content.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = B(Ink), Margin = new Thickness(0, 12, 0, 4), TextWrapping = TextWrapping.Wrap });
            content.Children.Add(new TextBlock { Text = detail, FontSize = 12, Foreground = B(Muted), LineHeight = 18, TextWrapping = TextWrapping.Wrap });
            var tile = new Button { Style = (Style)window.FindResource("Btn"), Content = content, Padding = new Thickness(16), Width = 214, Margin = new Thickness(0, 0, 12, 0), HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top };
            AutomationProperties.SetName(tile, Appearance.Text(title) + ". " + Appearance.Text(detail));
            tile.Click += delegate { action(); };
            return tile;
        }
        internal void ShowTutorialPicker() {
            OpenTutorialOverlay();
            tutorialSteps = null; tutorialIndex = -1;
            var card = new Border { Width = 488, Background = B("#FFFCF7"), BorderBrush = B("#EDE4D8"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(24, 20, 12, 22) };
            var panel = new StackPanel(); card.Child = panel;
            var head = new DockPanel(); panel.Children.Add(head);
            var close = new Button { Style = (Style)window.FindResource("Icon"), Content = Glyph("\uE711", 12, Muted), Width = 28, Height = 28, Margin = new Thickness(0, 0, 4, 0) }; AutomationProperties.SetName(close, Appearance.Text("关闭")); close.Click += delegate { CloseTutorial(); };
            DockPanel.SetDock(close, Dock.Right); head.Children.Add(close);
            head.Children.Add(new TextBlock { Text = "使用教程", FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = B(Ink) });
            panel.Children.Add(new TextBlock { Text = "选一种方式了解核心功能。", FontSize = 13, Foreground = B(Muted), Margin = new Thickness(0, 4, 0, 16) });
            var tiles = new StackPanel { Orientation = Orientation.Horizontal }; panel.Children.Add(tiles);
            tiles.Children.Add(TutorialTile("\uE768", "软件内播放", "在真实界面上一步步演示，约 1 分钟，不会启动账号。", StartTutorial));
            tiles.Children.Add(TutorialTile("\uE736", "查看文档教程", "图文说明，随时翻阅。文档在本机打开，不联网。", OpenTutorialDocument));
            SetTutorialCard(card);
        }
        internal Window BuildTutorialDocument() {
            string markdown = Tutorial.Guide(Appearance.Language == 1);
            if (markdown == null) return null;
            var viewer = new FlowDocumentScrollViewer { Document = Tutorial.Document(markdown), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsToolBarVisible = false };
            return new Window { Title = Appearance.Text("文档教程"), Width = 760, Height = 720, MinHeight = 420, MinWidth = 760, Background = B("#FAF6F0"), Icon = window.Icon, WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = viewer };
        }
        void OpenTutorialDocument() {
            CloseTutorial();
            if (tutorialDocument != null) { tutorialDocument.Activate(); return; }
            tutorialDocument = BuildTutorialDocument();
            if (tutorialDocument == null) { Alert("无法打开文档教程", "程序里缺少文档内容，请重新安装启动器。"); return; }
            tutorialDocument.Closed += delegate { tutorialDocument = null; };
            tutorialDocument.Show();
        }
        // 路径两端最有辨识度，超长时省略中间。
        static string MiddleTrim(string text, int limit) {
            return text.Length <= limit ? text : text.Substring(0, limit / 2 - 1) + "…" + text.Substring(text.Length - (limit - limit / 2));
        }
        void RenderProjects() {
            if (projectRows == null) return;
            projectRows.Children.Clear();
            projectFooter.Text = "共 " + projects.Count + " 个项目";
            if (projects.Count == 0) {
                projectRows.Children.Add(new TextBlock { Text = "还没有项目", FontSize = 20, FontWeight = FontWeights.Medium, Foreground = B(Muted), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 86, 0, 0) });
            }
            foreach (var project in projects) {
                if (project == null || !LocalProjectPath(project.Path)) continue;
                var canvas = new Canvas { Width = 734, Height = 64 };
                var row = new Border { Child = canvas, BorderBrush = B("#EFE7DC"), BorderThickness = new Thickness(0, 0, 0, 1) };
                string name = String.IsNullOrEmpty(project.Name) ? IOPath.GetFileName(project.Path) : project.Name, problem = null;
                try { Projects.ValidatePath(project.Path); } catch (Exception error) { problem = error.Message; }
                string age = problem == null ? Handoff.Age(project.Path) : null;
                var title = At(canvas, T(name, 13, Muted, FontWeights.Normal), 18, age != null ? 14 : 22, 112); title.ToolTip = name;
                if (age != null) At(canvas, T(age, 11, "#9A6447", FontWeights.Normal), 18, 36, 112);
                string group = String.IsNullOrEmpty(project.Group) ? "未分组" : project.Group;
                var groupText = At(canvas, T(group, 12, Muted, FontWeights.Normal), 140, 22, 74); groupText.ToolTip = group;
                var pathText = At(canvas, T(MiddleTrim(project.Path, 34), 12, Muted, FontWeights.Normal), 224, 22, 204); pathText.ToolTip = project.Path;
                var state = At(canvas, T(problem == null ? "正常" : "不可用", 12, problem == null ? "#3C8A68" : "#B46A45", FontWeights.Normal), 442, 22, 58); state.ToolTip = problem ?? project.Path;
                At(canvas, T(project.LastAccount > 0 ? "账号 " + Two(project.LastAccount) : "未使用", 12, Muted, FontWeights.Normal), 508, 22, 88);
                var open = At(canvas, Action("打开", "Primary", null, 12), 608, 16, 62, 32);
                open.IsEnabled = problem == null; AutomationProperties.SetName(open, "选择账号打开项目：" + name);
                open.Click += async delegate { await HandoffProject(project, false); };
                var more = At(canvas, new Button { Style = (Style)window.FindResource("Icon"), Content = Glyph("", 14, Faint), ToolTip = "项目操作", BorderBrush = B("#E6DCCF"), BorderThickness = new Thickness(1), Background = B("White") }, 678, 16, 32, 32);
                AutomationProperties.SetName(more, "更多项目操作：" + name);
                var menu = new ContextMenu { PlacementTarget = more };
                more.Click += delegate { menu.IsOpen = true; };
                Action<string, Action> button = (label, action) => { var item = new MenuItem { Header = label }; item.Click += delegate { action(); }; menu.Items.Add(item); };
                button("打开文件夹并复制路径", () => { try { string path=Projects.ValidatePath(project.Path); Clipboard.SetText(path); OpenFolder(path); } catch(Exception error) { Alert("项目不可用",error.Message); } });
                button("用账号打开…", async () => await HandoffProject(project, false));
                button("修改名称与分组…", () => EditProject(project));
                button("上移", () => MoveProject(project,-1));
                button("下移", () => MoveProject(project,1));
                button("写入交接规则到 CLAUDE.md…", async () => {
                    if (Ask("追加交接规则？", Handoff.Rule, new[] { "取消", "追加" }, 0, 0) != 1) return;
                    try { string safePath=Projects.ValidatePath(project.Path); bool added = await Task.Run(() => Handoff.Append(safePath)); Alert("交接规则", added ? "已追加。" : "标记已存在，未重复写入。"); } catch (Exception error) { Alert("未写入交接规则", error.Message); }
                });
                button("复制‘写交接文档’指令", () => CopyHandoff(Handoff.WritePrompt));
                button("交接给其他账号…", async () => await HandoffProject(project));
                button("移除记录", () => { if (Ask("移除项目记录？", "不删除目录和文件。", new[] { "取消", "移除" }, 0, 0) != 1) return; int index = projects.IndexOf(project); projects.Remove(project); try { SaveProjects(); } catch (Exception error) { projects.Insert(index, project); Alert("保存失败", error.Message); } RenderProjects(); });
                projectRows.Children.Add(row);
            }
        }
        void MoveProject(LocalProject project,int offset) {
            int old=projects.IndexOf(project), next=old+offset; if(next<0||next>=projects.Count) return;
            projects.RemoveAt(old); projects.Insert(next,project);
            try { SaveProjects(); } catch(Exception error) { projects.RemoveAt(next); projects.Insert(old,project); Alert("保存失败",error.Message); } RenderProjects();
        }
        void EditProject(LocalProject project) {
            var dialog=Dialog("修改名称与分组"); if(window.IsVisible) dialog.Owner=window;
            var panel=(StackPanel)((ScrollViewer)dialog.Content).Content;
            var name=new TextBox { Text=project.Name,MaxLength=80,Margin=new Thickness(0,8,0,8) };
            var group=new TextBox { Text=project.Group,MaxLength=80,Margin=new Thickness(0,8,0,8) };
            panel.Children.Add(new TextBlock { Text="名称" }); panel.Children.Add(name); panel.Children.Add(new TextBlock { Text="分组" }); panel.Children.Add(group);
            var save=Action("保存", "Primary",null,14); panel.Children.Add(save);
            save.Click+=delegate { if(String.IsNullOrWhiteSpace(name.Text)||name.Text.Any(Char.IsControl)||group.Text.Any(Char.IsControl)) return; string oldName=project.Name,oldGroup=project.Group; project.Name=name.Text.Trim();project.Group=group.Text.Trim(); try { SaveProjects(); dialog.Close(); RenderProjects(); } catch(Exception error) { project.Name=oldName;project.Group=oldGroup;Alert("保存失败",error.Message); } };
            dialog.ShowDialog();
        }
        void CopyHandoff(string text) { try { Clipboard.SetText(text); Message("交接指令已复制，请自行粘贴发送。", false); } catch (Exception error) { Alert("复制失败", error.Message); } }
        int ChooseHandoffAccount(int[] accounts, int recommended) {
            var dialog = Dialog("选择接手账号"); if (window.IsVisible) dialog.Owner = window;
            var panel = (StackPanel)((ScrollViewer)dialog.Content).Content;
            panel.Children.Add(new TextBlock { Text = "优先推荐已观察到五小时用量最低的其他账号。指令由你粘贴发送。", TextWrapping = TextWrapping.Wrap });
            var choice = new ComboBox { Margin = new Thickness(0, 16, 0, 16), ItemsSource = accounts.Select(n => "账号 " + Two(n) + (n == recommended ? "（推荐）" : "")).ToArray(), SelectedIndex = 0 };
            panel.Children.Add(choice);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = Action("取消", "Btn", null, 14); cancel.IsCancel = true; cancel.IsDefault = true;
            var accept = Action("交接", "Primary", null, 14); int result = 0;
            accept.Click += delegate { result = accounts[choice.SelectedIndex]; dialog.DialogResult = true; };
            actions.Children.Add(cancel); actions.Children.Add(accept); panel.Children.Add(actions); dialog.ShowDialog(); return result;
        }
        async Task HandoffProject(LocalProject project, bool handoff = true) {
            try { Projects.ValidatePath(project.Path); } catch(Exception error) { Alert("项目不可用",error.Message); return; }
            if (!LocalProjectPath(project.Path) || !Directory.Exists(project.Path)) { Alert("项目不可用", "目录不存在或无权限。"); return; }
            if (handoff && Handoff.Age(project.Path) == null) {
                int choice = Ask("尚无 HANDOFF.md", "可先让原会话写交接文档。", new[] { "取消", "复制写交接指令", "仍然交接" }, 0, 0);
                if (choice == 1) CopyHandoff(Handoff.WritePrompt);
                if (choice != 2) return;
            }
            int recommended = RecommendedAccount(project.LastAccount);
            int[] accounts = Enumerable.Range(1, 10).Where(n => (!handoff || n != project.LastAccount) && HasData(n)).OrderBy(n => n == recommended ? 0 : 1).ThenBy(n => n).ToArray();
            if (accounts.Length == 0) { Alert("没有其他账号", "请先创建其他账号。"); return; }
            int target = ChooseHandoffAccount(accounts, recommended);
            if (target == 0) return; DateTime before; accountLastUsed.TryGetValue(target, out before);
            await Select(target);
            DateTime after; if (!accountLastUsed.TryGetValue(target, out after) || after == before) return;
            project.LastAccount = target;
            try { SaveProjects(); OpenFolder(project.Path); if(handoff) CopyHandoff(Handoff.ContinuePrompt(project.Path)); else { Clipboard.SetText(project.Path); Message("请在 Claude 中选择此文件夹。",false); } } catch (Exception error) { Alert("交接未完成", error.Message); }
            RenderProjects();
        }

        // ---- 系统设置（SPEC 系统设置 [Windows]，布局对应 macOS 1.7.14：顶部分段标签 + 分组卡片行） ----
        readonly Canvas[] settingsSections = new Canvas[6];
        readonly Button[] settingsTabs = new Button[6];
        readonly List<Action> settingsSync = new List<Action>();
        TextBlock settingsFeedback, autoStartStatus, recordingStatus;
        Button pauseRecording;
        int settingsSection;
        bool syncingSettings;
        // 布局游标：当前分类画布、纵向位置、当前分组卡片。
        Canvas settingsCanvas; double settingsY; Border settingsGroup;
        const double SettingsWidth = 696, SettingsRow = 60;

        void BuildSettings(Canvas page) {
            At(page, Panel(12, "#BFFFFDFA"), 36, 124, 736, 40);
            At(page, Panel(16, "#DBFFFDFA"), 36, 176, 736, 520);
            string[] tabs = { "常规", "启动行为", "外观", "数据与存储", "通知", "关于" };
            double width = 724.0 / tabs.Length;
            for (int i = 0; i < tabs.Length; i++) {
                int index = i;
                settingsTabs[i] = At(page, new Button { Content = tabs[i], FontSize = 13, Padding = new Thickness(0), Tag = new CornerRadius(9) }, 42 + i * width, 128, width, 32);
                AutomationProperties.SetName(settingsTabs[i], tabs[i]);
                settingsTabs[i].Click += delegate { ShowSettingsSection(index); };
                settingsSections[i] = new Canvas { Width = SettingsWidth, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
                At(page, new ScrollViewer { Content = settingsSections[i], VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Visibility = Visibility.Collapsed }, 56, 192, SettingsWidth + 18, 444);
            }
            string data = LauncherSettings.DataDirectory;
            TextBlock unused;

            SettingsSection(0);
            SettingsHeader("窗口与启动");
            ToggleRow("", "关闭窗口后继续运行", null, () => draft.CloseToBackground, v => draft.CloseToBackground = v);
            ToggleRow("", "显示通知区域图标", null, () => draft.ShowTray, v => draft.ShowTray = v);

            SettingsSection(1);
            SettingsHeader("启动与刷新");
            double autoY=SettingsRowBase("","开机时启动",AutoStartStatus(),out autoStartStatus);
            var autoToggle=At(settingsCanvas,new CheckBox { Style=(Style)window.FindResource("Switch"),IsChecked=AutoStart.PointsTo(AutoStart.Current(),Assembly.GetExecutingAssembly().Location) },SettingsWidth-58,autoY+18,42,24);
            AutomationProperties.SetName(autoToggle,"开机时启动");
            autoToggle.Click+=delegate { ManageAutoStart(); autoToggle.IsChecked=AutoStart.PointsTo(AutoStart.Current(),Assembly.GetExecutingAssembly().Location); };
            ToggleRow("","打开 Claude Master 时自动记录","开启后立即记录，关闭详情后继续。",()=>draft.AutoNetworkRecording,v=>draft.AutoNetworkRecording=v);
            double recordingY=SettingsRowBase("","本次网络记录","尚未记录。",out recordingStatus);
            recordingStatus.Width=405;
            pauseRecording=At(settingsCanvas,Action("暂停本次","Btn",null,13),SettingsWidth-212,recordingY+14,92,32);
            pauseRecording.Click+=delegate { if(networkMonitor!=null)networkMonitor.Pause(); };
            var recordingDetails=At(settingsCanvas,Action("记录详情","Btn",null,13),SettingsWidth-110,recordingY+14,94,32);
            recordingDetails.Click+=delegate { ShowNetworkMonitor(); };
            SyncRecordingStatus();
            ToggleRow("", "恢复启动器上次页面", null, () => draft.RememberPage, v => draft.RememberPage = v);
            ChoiceRow("", "未恢复时的启动页面", new[] { "实例管理", "最近会话", "日志记录", "系统设置", "项目管理" }, LauncherSettings.Pages.Cast<object>().ToArray(), () => draft.StartPage, v => draft.StartPage = (string)v, () => !draft.RememberPage);
            ChoiceRow("", "本地进程状态刷新间隔", new[] { "1 秒", "3 秒", "5 秒" }, LauncherSettings.Intervals.Cast<object>().ToArray(), () => draft.RefreshInterval, v => draft.RefreshInterval = (int)v, null);
            ToggleRow("", "点击账号时恢复最小化窗口", null, () => draft.RestoreMinimized, v => draft.RestoreMinimized = v);

            SettingsSection(2);
            SettingsHeader("显示");
            ToggleRow("", "显示水墨插画", null, () => draft.ShowArtwork, v => draft.ShowArtwork = v);
            ToggleRow("", "显示本地界面用量", null, () => draft.ShowUsage, v => draft.ShowUsage = v);
            SettingsHeader("样式");
            ChoiceRow("", "界面语言", new[]{"简体中文","English"},new object[]{0,1},()=>draft.Language,v=>draft.Language=(int)v,null);
            ChoiceRow("", "主题",new[]{"跟随系统","浅色水墨","深色水墨"},new object[]{0,1,2},()=>draft.Theme,v=>draft.Theme=(int)v,null);

            SettingsSection(3);
            SettingsHeader("启动器数据");
            ButtonRow("", "设置、日志、别名与登录保护", Diagnostics.Redact(data), "在资源管理器中显示", () => OpenFolder(data), out unused);
            ButtonRow("", "复制数据目录路径", null, "复制路径", () => {
                try { Clipboard.SetText(data); settingsFeedback.Text = "启动器数据目录路径已复制"; } catch (Exception error) { Alert("无法复制路径", error.Message); }
            }, out unused);
            ButtonRow("", "导入设置", null, "导入…", ImportSettings, out unused);
            ButtonRow("", "导出已保存的设置", null, "导出…", ExportSettings, out unused);
            SettingsHeader("日志");
            ChoiceRow("", "启动器日志保留上限", new[] { "100 条", "500 条", "1000 条" }, LauncherSettings.LogLimits.Cast<object>().ToArray(), () => draft.LogLimit, v => draft.LogLimit = (int)v, null);
            ButtonRow("", "本地诊断日志", null, "打开", () => {
                try { Diagnostics.OpenFolder(); } catch (Exception error) { Diagnostics.Error("open_logs_error", error); Alert("无法打开日志目录", error.Message); }
            }, out unused);

            SettingsSection(4);
            SettingsHeader("窗口内提示");
            ToggleRow("", "全局账号快捷键", null, () => draft.GlobalHotkeys, v => draft.GlobalHotkeys = v);
            ChoiceRow("", "五小时用量提醒", new[] { "关闭", "70%", "80%", "90%" }, new object[] { 0, 70, 80, 90 }, () => draft.UsageAlert, v => draft.UsageAlert = (int)v, null);
            ToggleRow("", "显示窗口内提示", null, () => draft.LocalNotifications, v => draft.LocalNotifications = v);
            ToggleRow("", "警告时播放提示音", null, () => draft.NotificationSound, v => draft.NotificationSound = v);
            ButtonRow("", "测试已保存的通知设置", null, "测试", () => {
                settingsFeedback.Text = Notify("本地通知测试：设置已生效，没有发送网络请求。") ? "已按保存的设置显示提示" : "窗口内提示已关闭；开启并保存后可测试";
            }, out unused);

            SettingsSection(5);
            SettingsHeader("使用教程");
            tutorialEntry = ButtonRow("\uE897", "使用教程", null, "查看教程", ShowTutorialPicker, out unused);
            AutomationProperties.SetName(tutorialEntry, Appearance.Text("使用教程"));
            SettingsHeader("版本与更新");
            ValueRow("", "Claude Master", Updates.DisplayVersion);
            ToggleRow("", "允许检查 GitHub 更新", null, () => draft.AllowUpdates, v => draft.AllowUpdates = v);
            update = ButtonRow("", "检查启动器更新", null, "检查更新…", async () => await CheckUpdate(true), out unused);
            SettingsHeader("帮助与诊断");
            ButtonRow("", "问题诊断", null, "开始诊断…", async () => await RunSupportDiagnosis(), out unused);
            ButtonRow("", "基础诊断信息", null, "复制", CopyDiagnostics, out unused);
            SettingsSection(-1);

            // 底部：保存结果反馈与恢复默认
            settingsFeedback = At(page, new TextBlock { Text = "", FontSize = 12, Foreground = B(Muted), TextTrimming = TextTrimming.CharacterEllipsis }, 58, 656, 350);
            AutomationProperties.SetAutomationId(settingsFeedback, "SettingsFeedback");
            var reset = At(page, Action("恢复默认…", "Btn", null, 13), 424, 648, 104, 34);
            reset.Click += delegate {
                if (Ask("恢复启动器默认设置？", "立即保存并生效。不会移除账号、日志、别名、登录保护、开机启动项或任何 Claude 数据。", new[] { "取消", "恢复默认" }, 0, 1) == 1) ResetSettings();
            };
            ShowSettingsSection(0);
            SyncSettings();
        }
        // 结束上一分类（定高以便滚动）并开始下一分类；-1 只结束。
        void SettingsSection(int index) {
            if (settingsCanvas != null) settingsCanvas.Height = settingsY;
            settingsCanvas = index < 0 ? null : settingsSections[index];
            settingsY = 0; settingsGroup = null;
        }
        // 小标题 + 白色圆角分组卡片；随后每行使卡片增高 60。
        void SettingsHeader(string title) {
            if (settingsY > 0) settingsY += 16;
            At(settingsCanvas, T(title, 13, Ink, FontWeights.SemiBold), 2, settingsY, 400);
            settingsY += 26;
            settingsGroup = At(settingsCanvas, new Border { Background = B("White"), BorderBrush = B("#EDE4D8"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12) }, 0, settingsY, SettingsWidth, 0);
        }
        // 一行的图标、标题与说明（说明最多两行，悬停显示全文）；返回行顶部，控件由调用方放在右侧。
        double SettingsRowBase(string icon, string title, string detail, out TextBlock detailLabel) {
            double y = settingsY;
            if (settingsGroup.Height > 0) At(settingsCanvas, new Rectangle { Fill = B("#F1EAE1") }, 48, y, SettingsWidth - 64, 1);
            At(settingsCanvas, Glyph(icon, 16, Brown), 18, y + 21).IsHitTestVisible = false;
            detailLabel = null;
            double top = 20;
            if (detail != null) {
                detailLabel = new TextBlock { Text = detail, FontSize = 12, Foreground = B("#8A8178"), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 32, ToolTip = detail.Length > 0 ? detail : null };
                detailLabel.Measure(new Size(420, Double.PositiveInfinity));
                top = detailLabel.DesiredSize.Height > 18 ? 6 : 11;
                At(settingsCanvas, detailLabel, 48, y + top + 20, 420);
            }
            At(settingsCanvas, T(title, 14, Ink, FontWeights.Medium), 48, y + top, 420);
            settingsGroup.Height += SettingsRow; settingsY += SettingsRow;
            return y;
        }
        // 开关行：更改即时保存。
        void ToggleRow(string icon, string title, string detail, Func<bool> get, Action<bool> set) {
            TextBlock unused;
            double y = SettingsRowBase(icon, title, detail, out unused);
            var box = At(settingsCanvas, new CheckBox { Style = (Style)window.FindResource("Switch") }, SettingsWidth - 16 - 42, y + 18, 42, 24);
            AutomationProperties.SetName(box, title);
            box.Click += delegate { set(box.IsChecked == true); DraftChanged(); };
            settingsSync.Add(() => box.IsChecked = get());
        }
        void ChoiceRow(string icon, string title, string[] labels, object[] values, Func<object> get, Action<object> set, Func<bool> enabled) {
            TextBlock unused;
            double y = SettingsRowBase(icon, title, null, out unused);
            var combo = At(settingsCanvas, new ComboBox { Style = (Style)window.FindResource("Pick"), ItemsSource = labels, FontSize = 13, Padding = new Thickness(12, 0, 30, 0) }, SettingsWidth - 16 - 190, y + 14, 190, 32);
            AutomationProperties.SetName(combo, title);
            combo.SelectionChanged += delegate {
                if (syncingSettings || combo.SelectedIndex < 0) return;
                set(values[combo.SelectedIndex]); DraftChanged();
            };
            settingsSync.Add(() => {
                combo.SelectedIndex = Math.Max(0, Array.IndexOf(values, get()));
                combo.IsEnabled = enabled == null || enabled();
            });
        }
        Button ButtonRow(string icon, string title, string detail, string text, Action handler, out TextBlock detailLabel) {
            double y = SettingsRowBase(icon, title, detail, out detailLabel);
            var probe = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.Medium };
            probe.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
            double width = Math.Max(96, Math.Ceiling(probe.DesiredSize.Width) + 36);
            var button = At(settingsCanvas, Action(text, "Btn", null, 13), SettingsWidth - 16 - width, y + 14, width, 32);
            AutomationProperties.SetName(button, title + "：" + text);
            button.Click += delegate { handler(); };
            return button;
        }
        void ValueRow(string icon, string title, string value) {
            TextBlock unused;
            double y = SettingsRowBase(icon, title, null, out unused);
            var label = At(settingsCanvas, T(value, 13, Muted, FontWeights.Normal), SettingsWidth - 16 - 240, y + 20, 240);
            label.TextAlignment = TextAlignment.Right;
        }
        void ShowSettingsSection(int index) {
            settingsSection = index;
            for (int i = 0; i < settingsSections.Length; i++) {
                bool on = i == index;
                ((ScrollViewer)settingsSections[i].Parent).Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                settingsTabs[i].Style = (Style)window.FindResource(on ? "Primary" : "Icon");
                settingsTabs[i].FontWeight = on ? FontWeights.SemiBold : FontWeights.Medium;
            }
            if (index == 1) autoStartStatus.Text = AutoStartStatus();
        }
        // 控件从编辑副本重新取值。
        void SyncSettings() {
            syncingSettings = true;
            try { foreach (Action sync in settingsSync) sync(); } finally { syncingSettings = false; }
        }
        // 每次更改即时保存；被拒绝或写入失败时控件回到已保存值。
        void DraftChanged() {
            if (!SaveSettings()) { draft = settings.Clone(); SyncSettings(); }
        }
        internal void ResetSettings() { draft = new LauncherSettings(); DraftChanged(); }
        internal bool SaveSettings() {
            LauncherSettings next = draft.Clone();
            if (updating && next.AllowUpdates != settings.AllowUpdates) { Alert("更新正在进行", "请等待当前更新结束后再改变联网选项。"); return false; }
            try { next.Save(settingsPath); }
            catch (Exception error) { Diagnostics.Error("settings_save_error", error); Alert("保存设置失败", error.Message + "\n运行设置保持原样。"); return false; }
            bool languageChanged=settings.Language!=next.Language;
            bool recordingChanged=settings.AutoNetworkRecording!=next.AutoNetworkRecording;
            settings = next; draft = next.Clone();
            if(recordingChanged)ApplyRecordingPreference();
            ApplySettings(); SyncSettings();
            settingsFeedback.Text = "设置已保存并生效，仅作用于本地启动器";
            Diagnostics.Write("settings_saved", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(next.Values()));
            AddLog("本地设置已保存");
            if(languageChanged && !updating && !deleting && checking.Count==0 && pending.Count==0 && Ask("界面语言已保存", "重新打开启动器后生效，不影响 Claude。",new[]{"稍后","立即重新打开"},0,0)==1) {
                try { using(var current=Process.GetCurrentProcess()) using(var child=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--restart-launcher "+current.Id+" "+current.StartTime.ToUniversalTime().Ticks) { UseShellExecute=false })) { if(child==null) throw new IOException("无法重新打开启动器。"); } ExitLauncher(); }
                catch(Exception error) { Alert("重新打开失败",error.Message); }
            }
            return true;
        }
        // 把已保存设置应用到启动器自身：刷新间隔、托盘、插画、提示、日志上限、上次页面记录。不触碰任何 Claude。
        void ApplySettings() {
            ApplyHotkeys();
            timer.Interval = TimeSpan.FromSeconds(settings.RefreshInterval);
            if (tray != null) tray.Visible = settings.ShowTray;
            foreach (UIElement element in artwork) element.Visibility = settings.ShowArtwork ? Visibility.Visible : Visibility.Collapsed;
            Appearance.Theme=settings.Theme; Appearance.Refresh();
            Appearance.ApplyWindowFrame(window);
            foreach(var art in artwork) art.Opacity=Appearance.Dark?0.3:1.0;
            if (!settings.ShowUsage) ClearUsage();
            if (!settings.LocalNotifications) { toastTimer.Stop(); toast.Visibility = Visibility.Collapsed; }
            if (logs.Count > settings.LogLimit) { logs.RemoveRange(settings.LogLimit, logs.Count - settings.LogLimit); SaveLogs(); RenderLogs(); }
            if (settings.RememberPage) RememberPage();
            else try { if (File.Exists(lastPagePath)) File.Delete(lastPagePath); } catch (Exception error) { Diagnostics.Error("last_page_clear_error", error); }
        }
        void RememberPage() {
            if (!settings.RememberPage || snapshotMode) return;
            try { LauncherSettings.WriteLastPage(lastPagePath, LauncherSettings.Pages[page]); } catch (Exception error) { Diagnostics.Error("last_page_write_error", error); }
        }
        internal string AutoStartStatus() {
            string exe = Assembly.GetExecutingAssembly().Location, value;
            try { value = AutoStart.Current(); } catch (Exception error) { return "无法读取开机启动状态：" + error.Message; }
            if (value == null) return AutoStart.IsInstalledCopy(exe, AutoStart.InstalledPath) ? "开机启动未开启。此项单独保存，确认后立即生效，不进入草稿。" : "开机启动未开启。只有安装到默认位置的正式启动器可以开启（当前为开发副本或其他位置）。";
            return AutoStart.PointsTo(value, exe) ? "开机启动已开启：登录 Windows 后只打开启动器，不启动 Claude。" : "开机启动项指向其他位置，启动器不会修改：" + value;
        }
        void ManageAutoStart() {
            string exe = Assembly.GetExecutingAssembly().Location, value;
            try { value = AutoStart.Current(); } catch (Exception error) { Alert("无法读取开机启动状态", error.Message); return; }
            bool enabled = AutoStart.PointsTo(value, exe);
            if (!enabled && value != null) { Alert("开机启动项指向其他位置", "当前值：" + value + "\n启动器不会修改不属于本程序的值。"); return; }
            if (!enabled && !AutoStart.IsInstalledCopy(exe, AutoStart.InstalledPath)) {
                Alert("请使用已安装的启动器", "开机启动只为安装到默认位置的正式副本开启，避免登录时运行临时开发版本：\n" + Diagnostics.Redact(AutoStart.InstalledPath)); return;
            }
            try {
                if (enabled) AutoStart.Disable(exe); else AutoStart.Enable(exe);
                Diagnostics.Write("autostart_changed", "enabled=" + !enabled);
                AddLog(enabled ? "已关闭开机启动" : "已开启开机启动");
            } catch (Exception error) { Diagnostics.Error("autostart_error", error); Alert("开机启动设置失败", error.Message); }
            autoStartStatus.Text = AutoStartStatus(); settingsFeedback.Text = autoStartStatus.Text;
        }
        void ExportSettings() {
            var dialog = new Microsoft.Win32.SaveFileDialog { FileName = "启动器设置.json", Filter = "JSON 文件|*.json" };
            if (dialog.ShowDialog(window) != true) return;
            try { File.WriteAllText(dialog.FileName, settings.ExportJson(), new UTF8Encoding(false)); settingsFeedback.Text = "已导出保存的设置，不含账号或凭据"; }
            catch (Exception error) { Alert("导出失败", error.Message); }
        }
        void ImportSettings() {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = "JSON|*.json", CheckFileExists = true };
            if (picker.ShowDialog(window) != true) return;
            try {
                if (!LocalProjectPath(picker.FileName)) throw new IOException("仅支持本地设置文件");
                byte[] data;
                using (var stream = new FileStream(picker.FileName, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                    if (stream.Length > 65536) throw new InvalidDataException("设置文件超过 64 KB");
                    data = new byte[stream.Length]; int read = 0, count;
                    while (read < data.Length && (count = stream.Read(data, read, data.Length - read)) > 0) read += count;
                    if (read != data.Length) throw new IOException("文件读取不完整");
                }
                var next = settings.Import(data); var old = settings.Values();
                var changes = next.Values().Where(p => !Object.Equals(old[p.Key], p.Value)).Select(p => p.Key + "：" + old[p.Key] + " → " + p.Value).ToArray();
                if (changes.Length == 0) { Alert("导入设置", "没有有效的变化。"); return; }
                if (Ask("确认导入设置？", string.Join("\n", changes), new[] { "取消", "导入" }, 0, 0) != 1) return;
                draft = next; DraftChanged();
            } catch (Exception error) { Alert("导入失败", error.Message); }
        }

        internal string DiagnosticsText() {
            return "Claude MultiLauncher " + Updates.DisplayVersion + " (" + Updates.Version + ")\nWindows " + Environment.OSVersion.Version +
                "\nNetwork: GitHub updates " + (settings.AllowUpdates ? "enabled" : "disabled") + "\nClaude/Anthropic requests: prohibited";
        }
        void CopyDiagnostics() {
            try { Clipboard.SetText(DiagnosticsText()); settingsFeedback.Text = "基础诊断已复制，不含账号、路径或日志"; }
            catch (Exception error) { Alert("无法复制诊断信息", error.Message); }
        }

        void ShowPage(int index) {
            page = index;
            for (int i = 0; i < 5; i++) {
                pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
                nav[i].Background = i == index ? B("#EDDDC9") : Brushes.Transparent;
            }
            Canvas.SetTop(indicator, 188 + (index == 4 ? 2 : index >= 2 ? index + 1 : index) * 56);
            if (index == 4) RenderProjects();
            Render();
        }
        // 仅用于测试与离屏预览：以给定进程状态渲染某页，不扫描真实进程。
        bool snapshotMode;
        internal FrameworkElement Snapshot(int index, List<Instance> state) {
            snapshotMode = true; healthy = true; instances = state; ShowPage(index);
            return (FrameworkElement)((ScrollViewer)window.Content).Content;
        }

        IEnumerable<int> Busy() { return pending.Keys.Concat(checking).ToList(); }
        bool IsBusy(int number) { return pending.ContainsKey(number) || checking.Contains(number); }

        void Message(string text, bool error) {
            message.Text = text; message.Foreground = B(error ? "#C9604A" : Muted);
            if (!String.IsNullOrEmpty(text) && text != lastLogged) { lastLogged = text; AddLog(text); if (error) Notify(text); }
        }
        // SPEC 消息通知：按已保存设置显示窗口内提示条，可选系统提示音；不推送、不读取 Claude 消息。
        internal bool Notify(string text) {
            if (!settings.LocalNotifications) return false;
            toastText.Text = text; toast.Visibility = Visibility.Visible;
            toastTimer.Stop(); toastTimer.Start();
            if (settings.NotificationSound && !snapshotMode) System.Media.SystemSounds.Exclamation.Play();
            return true;
        }
        void AddLog(string text) {
            string level = new[] { "失败", "错误", "未通过", "无法" }.Any(text.Contains) ? "错误" : new[] { "超时", "保护", "未确认", "已变化", "多个" }.Any(text.Contains) ? "警告" : "信息";
            Match match = Regex.Match(text, "账号 ([0-9]{2})");
            DateTime now = DateTime.Now;
            logs.Insert(0, new LogEntry { At = now, Time = now.ToString("yyyy-MM-dd HH:mm:ss"), Level = level, Instance = match.Success ? "Claude " + Int32.Parse(match.Groups[1].Value) : "系统", Text = text });
            if (logs.Count > settings.LogLimit) logs.RemoveRange(settings.LogLimit, logs.Count - settings.LogLimit);
            SaveLogs();
            RenderLogs();
        }
        // 只写启动器自己的日志文件；失败不弹窗、不再写日志（避免递归），内存记录保留。
        internal bool ClearStoredLogs() {
            if(!SaveLogs(new LogEntry[0])) return false;
            logs.Clear(); logPageIndex=0; RenderLogs(); return true;
        }
        bool logWriteWarned, diagnosticWriteWarned;
        bool SaveLogs(IEnumerable<LogEntry> values = null) {
            try { LogStore.Save(logPath, values ?? logs); LogStore.LastError=null; return true; }
            catch (Exception error) {
                LogStore.LastError=error.Message;
                if (!logWriteWarned && message != null) { logWriteWarned = true; message.Text = "启动器日志存储不可用：" + error.Message; }
                return false;
            }
        }
        // SPEC 账号与日志交互：时间、实例、级别、全文搜索组合筛选；结果保持新到旧。
        internal static List<LogEntry> FilterLogs(IEnumerable<LogEntry> entries, string query, string instance, string level, DateTime? since) {
            string q = (query ?? "").Trim();
            return entries.Where(e => (instance == null || e.Instance == instance) && (level == null || e.Level == level) && (since == null || e.At >= since.Value) &&
                (q.Length == 0 || (e.Time + " " + e.Level + " " + e.Instance + " " + e.Text).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
        }
        List<LogEntry> FilteredLogs() {
            if (logTime == null) return logs.ToList();
            // 最近 7 天／24 小时／1 小时／5 分钟／本次运行／全部时间。
            TimeSpan[] spans = { TimeSpan.FromDays(7), TimeSpan.FromHours(24), TimeSpan.FromHours(1), TimeSpan.FromMinutes(5) };
            int period = logTime.SelectedIndex;
            DateTime? since = period >= 0 && period < spans.Length ? DateTime.Now - spans[period] : period == 4 ? startedAt : (DateTime?)null;
            string instance = logInstance.SelectedIndex <= 0 ? null : (string)logInstance.SelectedItem;
            string level = logLevel.SelectedIndex <= 0 ? null : (string)logLevel.SelectedItem;
            return FilterLogs(logs, logSearch.Text, instance, level, since);
        }
        void RenderLogs() {
            if (logRows == null || logPrev == null) return;
            logRows.Children.Clear();
            List<LogEntry> shown = FilteredLogs();
            int pages = Math.Max(1, (shown.Count + 9) / 10);
            logPageIndex = Math.Max(0, Math.Min(logPageIndex, pages - 1));
            if (shown.Count == 0) {
                var empty = T(logs.Count == 0 ? "暂无日志" : "没有匹配的日志，可清除搜索或切换筛选条件", 13, "#A59B90", FontWeights.Normal); empty.TextAlignment = TextAlignment.Center;
                At(logRows, empty, 0, 190, 736);
            }
            var slice = shown.Skip(logPageIndex * 10).Take(10).ToList();
            for (int i = 0; i < slice.Count; i++) {
                LogEntry entry = slice[i]; double y = i * 40;
                if (i > 0) At(logRows, new Rectangle { Fill = B("#F3ECE3") }, 1, y, 734, 1);
                At(logRows, T(entry.Time, 13, "#8A7F74", FontWeights.Normal), 24, y + 10, 166);
                string[] tone = entry.Level == "错误" ? new[] { "#FCE3DD", "#C75F47" } : entry.Level == "警告" ? new[] { "#FCEBD2", "#C07A2A" } : new[] { "#DDF0E6", "#3C8A68" };
                var pill = At(logRows, new Border { CornerRadius = new CornerRadius(6), Background = B(tone[0]), ToolTip = entry.Level }, 196, y + 9, 46, 22);
                pill.Child = new TextBlock { Text = entry.Level, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = B(tone[1]), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                At(logRows, T(entry.Instance, 13, Ink, FontWeights.Normal), 290, y + 10, 100);
                // 只读可选择的事件内容；截断时悬停显示全文。
                var text = At(logRows, new TextBox { Text = entry.Text, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = B(Ink), FontSize = 13, Padding = new Thickness(0), ToolTip = entry.Text }, 402, y + 9, 314);
                AutomationProperties.SetName(text, "日志内容");
            }
            logPrev.IsEnabled = logPageIndex > 0;
            logNext.IsEnabled = logPageIndex < pages - 1;
            FillPager(logPager, logPrev, logNext, pages, logPageIndex, target => { logPageIndex = target; RenderLogs(); });
            logSummary.Text = shown.Count == logs.Count || shown.Count == 0 ? "共 " + logs.Count + " 条日志" : "匹配 " + shown.Count + " 条 / 共 " + logs.Count + " 条日志";
            if(LogStore.LastError!=null) logSummary.Text="日志存储不可用 · "+logSummary.Text;
        }
        // 数字页码：首页、末页、当前页前后各一页（从 0 起）。
        internal static List<int> PageNumbers(int pages, int current) {
            return Enumerable.Range(0, pages).Where(i => i == 0 || i == pages - 1 || Math.Abs(i - current) <= 1).ToList();
        }
        // 上一页、数字页码、下一页；pages 为 0 时清空（只有一页或显示全部）。
        void FillPager(StackPanel pager, Button previous, Button next, int pages, int current, Action<int> go) {
            pager.Children.Clear();
            if (pages == 0) return;
            pager.Children.Add(previous);
            int last = -1;
            foreach (int i in PageNumbers(pages, current)) {
                if (last >= 0 && i - last > 1) pager.Children.Add(new TextBlock { Text = "…", Width = 24, FontSize = 13, Foreground = B("#8A8178"), TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                int target = i;
                var number = new Button { Content = (i + 1).ToString(), Style = (Style)window.FindResource(i == current ? "Primary" : "Btn"), FontSize = 13, Width = 32, Height = 32, Padding = new Thickness(0), Margin = new Thickness(0, 0, 8, 0) };
                number.Tag = new CornerRadius(8);
                AutomationProperties.SetName(number, "第 " + (i + 1) + " 页");
                number.Click += delegate { go(target); };
                pager.Children.Add(number);
                last = i;
            }
            pager.Children.Add(next);
        }
        Button PagerButton(string glyph, string name, string id) {
            var button = new Button { Content = Glyph(glyph, 11, Ink), Style = (Style)window.FindResource("Btn"), Width = 32, Height = 32, Padding = new Thickness(0), Margin = new Thickness(0, 0, 8, 0), ToolTip = name };
            button.Tag = new CornerRadius(8);
            ((TextBlock)button.Content).SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
            AutomationProperties.SetName(button, name); AutomationProperties.SetAutomationId(button, id);
            return button;
        }
        // 导出全部筛选结果（不只是当前页），按时间正序。
        void ExportLogs() {
            List<LogEntry> shown = FilteredLogs();
            if (shown.Count == 0) { Alert("没有可导出的日志", "当前筛选条件下没有日志。"); return; }
            var dialog = new Microsoft.Win32.SaveFileDialog { FileName = "Claude 启动器日志.txt", Filter = "文本文件|*.txt" };
            if (dialog.ShowDialog(window) != true) return;
            try { File.WriteAllText(dialog.FileName, LogText(shown), new UTF8Encoding(true)); Message("已导出 " + shown.Count + " 条日志。", false); }
            catch (Exception error) { Alert("导出失败", error.Message); }
        }
        internal static string LogText(IEnumerable<LogEntry> newestFirst) {
            var output = new StringBuilder();
            foreach (LogEntry entry in newestFirst.Reverse()) output.Append(entry.Time + "\t" + entry.Level + "\t" + entry.Instance + "\t" + entry.Text + "\r\n");
            return output.ToString();
        }

        // ---- 实例显示名称 ----
        // 别名优先，其次本地 Claude Code 用户名，最后“账号 NN”；编号始终保留。
        string DisplayName(int n) {
            string alias;
            if (!accountNames.TryGetValue(n, out alias)) alias = CodeName(n);
            return alias != null ? alias + " · " + Two(n) : "账号 " + Two(n);
        }
        TextBox SearchBox(Canvas canvas, double x, double y, double width, double height, string placeholder, string name) {
            var grid = new Grid { Margin = new Thickness(14, 0, 12, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var glyph = Glyph("", 13, Muted); glyph.Margin = new Thickness(0, 0, 10, 0); grid.Children.Add(glyph);
            var hint = T(placeholder, 13, Faint, FontWeights.Normal); hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false;
            Grid.SetColumn(hint, 1); grid.Children.Add(hint);
            var box = new TextBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = B(Ink), FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(0) };
            Grid.SetColumn(box, 1); grid.Children.Add(box);
            box.TextChanged += delegate { hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            AutomationProperties.SetName(box, name);
            var border = Panel(10, "#EBFFFDFA"); border.Child = grid;
            At(canvas, border, x, y, width, height);
            return box;
        }
        ComboBox Choice(Canvas canvas, double x, double y, double width, double height, string[] items, string name) {
            var combo = At(canvas, new ComboBox { Style = (Style)window.FindResource("Pick"), ItemsSource = items, SelectedIndex = 0, FontSize = 13, Padding = new Thickness(14, 0, 30, 0) }, x, y, width, height);
            AutomationProperties.SetName(combo, name);
            return combo;
        }

        void Render() {
            if (cards.Count < 10) return;
            var busy = Busy();
            int shown = 0, running = 0;
            for (int n = 1; n <= 10; n++) {
                var found = instances.Where(x => x.Number == n).ToList();
                bool hasData = HasData(n), isChecking = checking.Contains(n), starting = pending.ContainsKey(n), incomplete = incompleteDeletes.Contains(n);
                bool visible = incomplete || Core.Visible(n, instances, busy, x => x == n && hasData);
                bool cancelled = errors.ContainsKey(n) && cancelledStorageChecks.Contains(n);
                bool broken = !healthy || (errors.ContainsKey(n) && !cancelled) || incomplete;
                string state = !healthy && starting ? "启动状态待确认" : !healthy ? "状态读取失败" : incomplete ? "删除未完成 · 请重试删除" : isChecking ? "正在检查…" : starting ? "正在启动…" :
                    found.Count > 1 ? "运行中 · 多个实例，请检查" : found.Count == 1 ? "运行中" : cancelled ? "已取消打开" : errors.ContainsKey(n) ? "未运行 · 操作失败" : "未运行";
                string dot = broken ? "#D0533F" : starting || isChecking || (cancelled && found.Count == 0) ? "#E0A23A" : found.Count > 0 ? "#3BAA6E" : "#B9B1A7";
                Card card = cards[n];
                card.Root.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                card.Status.Text = state == "未运行" ? "" : state; card.Status.Foreground = B(broken ? "#C9604A" : Ink);
                card.Status.ToolTip = errors.ContainsKey(n) ? errors[n] : found.Count > 0 ? "主进程 PID：" + String.Join("、", found.Select(x => x.ProcessId)) : displayFolder(n);
                card.Dot.Fill = B(dot);
                // 目录与 Code 配置状态移入卡片悬停提示（SPEC 实例卡片）。
                LaunchRecord record; launched.TryGetValue(n, out record);
                string code = healthy ? Core.CodeState(n, instances, record) : "Code 未确认";
                string codeNote = n == 1 ? "01 沿用默认 Code 配置，与普通终端 CLI 共用。" : code == "Code 已指定" ? "本次启动时已指定独立 Code 配置；尚未验证 Code 的实际写入位置。" :
                    code == "Code 待启动" ? "从启动器启动后才会指定独立 Code 配置。" : "运行中实例的 Code 配置未确认。保存工作后正常退出该 Claude，再从这里启动；不会迁移或删除旧记录。";
                card.Root.ToolTip = "目录：" + displayFolder(n) + "\n" + code + "：" + codeNote;
                string lastPath;
                if (networkPaths.TryGetValue(n, out lastPath)) card.Root.ToolTip += "\n" + lastPath;
                if (visible) { card.Title.Text = DisplayName(n); card.Title.ToolTip = card.Title.Text; }
                string title = incomplete ? "重试删除" : isChecking ? "检查中" : starting ? "启动中" : found.Count > 0 ? "打开" : hasData ? "启动" : "创建";
                card.Action.ToolTip = title;
                card.Action.IsEnabled = healthy && !deleting && !updating && (!incomplete && !starting && !isChecking && (loginAccount == 0 || loginAccount == n));
                AutomationProperties.SetName(card.Action, "账号 " + Two(n) + "，" + state);

                if (visible) { shown++; if (found.Count > 0) running++; }
            }
            emptyHint.Visibility = shown == 0 && healthy ? Visibility.Visible : Visibility.Collapsed;
            summary.Text = healthy ? "本机 " + shown + " 个账号 · " + running + " 个运行中" : "状态暂不可用";
            create.IsEnabled = healthy && loginAccount == 0 && !deleting && !updating;
            endLogin.Visibility = loginAccount != 0 ? Visibility.Visible : Visibility.Collapsed;
            endLogin.IsEnabled = checking.Count == 0 && pending.Count == 0;
            LayoutTutorial();
            RenderUsage();
            SyncPopupWatches();
            if (healthy && loginAccount != 0)
                Message("账号 " + Two(loginAccount) + " 登录保护中。" + (instances.Any(x => x.Number != loginAccount) ? "检测到其他 Claude！请停止登录，并正常退出其他实例。" : "完成登录并核对身份后，点「结束登录保护」恢复多开。"), false);
            if(!diagnosticWriteWarned && Diagnostics.LastError!=null) { diagnosticWriteWarned=true; message.Text="诊断日志存储不可用："+Diagnostics.LastError; }
        }
        // ---- 本地界面用量（SPEC 本地界面用量 [Windows]） ----
        bool CanObserveUsage() {
            return settings.ShowUsage && !snapshotMode && !closed && healthy && loginAccount == 0 && page == 0 &&
                window.IsVisible && window.WindowState != WindowState.Minimized && !readingUsage && DateTime.UtcNow - lastUsageRead >= TimeSpan.FromSeconds(1);
        }
        // 后台读取每个只有一个已核实主进程的账号；读取前后身份一致才采用。读取中保留旧值。
        // trigger 非 0：用户手动展开了该 PID 的官方用量弹窗（D3），只读这一个账号，不要求停在实例页；忙碌时排队合并。
        async Task<bool> ReadUsage(int trigger = 0) {
            if (trigger == 0 && !CanObserveUsage()) return false;
            int generation = usageGeneration;
            await usageReadGate.WaitAsync();
            try {
                if (generation != usageGeneration || !settings.ShowUsage || snapshotMode || closed || !healthy || loginAccount != 0) return false;
                if (trigger == 0 && !CanObserveUsage()) return false;
                readingUsage = true; if (trigger == 0) lastUsageRead = DateTime.UtcNow;
                return await ReadUsageCore(trigger);
            } finally { readingUsage = false; usageReadGate.Release(); }
        }
        async Task<bool> ReadUsageCore(int trigger) {
            int generation = usageGeneration;
            var before = instances.ToList();
            var results = await Task.Run(() => {
                    var read = new Dictionary<int, Tuple<UsageRecord, string, DateTime>>();
                    for (int n = 1; n <= 10; n++) {
                        var found = before.Where(x => x.Number == n).ToList();
                        if (found.Count != 1 || (trigger != 0 && found[0].ProcessId != trigger)) continue;
                        string identity = UsageInterface.Identity(n, found[0]);
                        read[n] = Tuple.Create(UsageReader(found[0].ProcessId, identity), identity, DateTime.Now);
                    }
                    List<Instance> after = null;
                    try { if (read.Count > 0) after = ScanProvider().Result; } catch (Exception) { }
                    foreach (int n in read.Keys.ToList()) {
                        var found = after == null ? null : after.Where(x => x.Number == n).ToList();
                        if (found == null || found.Count != 1 || UsageInterface.Identity(n, found[0]) != read[n].Item2)
                            read[n] = Tuple.Create(new UsageRecord { Status = "账号状态变化，待读取" }, (string)null, read[n].Item3);
                    }
                    return read;
                });
            if (trigger != 0) foreach (var pair in results) {
                UsageRecord fresh = pair.Value.Item1;
                // 只记录状态和有无，不记录百分比。
                Diagnostics.Write("usage_popup_read", "slot=" + pair.Key + "; status=" + fresh.Status + "; five=" + (fresh.FiveHour != null) + "; week=" + (fresh.Weekly != null) + "; " + fresh.Detail);
            }
            if (closed || generation != usageGeneration || !settings.ShowUsage || loginAccount != 0) return false;
            bool changed = false;
            foreach (var pair in results) {
                int n = pair.Key;
                string current = CurrentUsageIdentity(n);
                if (pair.Value.Item2 == null || current != pair.Value.Item2) { usage[n] = pair.Value.Item1; continue; }
                UsageRecord previous, stored, kept;
                usage.TryGetValue(n, out previous); savedUsage.TryGetValue(n, out stored);
                kept = previous != null && previous.Status == UsageInterface.Observed ? previous : stored;
                usage[n] = UsageInterface.Merge(kept, pair.Value.Item1, current, pair.Value.Item3);
                if (usage[n].Status == UsageInterface.Observed && usage[n] != stored) { savedUsage[n] = usage[n]; changed = true; }
            }
            // 身份已变化的保存记录不再恢复。
            foreach (int n in savedUsage.Keys.ToList()) {
                string current = CurrentUsageIdentity(n);
                if (current != null && current != savedUsage[n].Identity) { savedUsage.Remove(n); changed = true; }
            }
            foreach (var pair in results) {
                if (pair.Value.Item2 == null || pair.Value.Item2 != CurrentUsageIdentity(pair.Key)) continue;
                // 只用本次实际读到的值；缓存与 0% 估算不进入提醒。
                UsageRecord merged = usage[pair.Key];
                if (merged.Status != UsageInterface.Observed) { ObserveUsageAlert(pair.Key, null); continue; }
                var fresh = pair.Value.Item1;
                if (fresh.Status != UsageInterface.Observed) continue;
                ObserveUsageAlert(pair.Key, fresh.FiveHour == null ? null : merged.FiveHour);
            }
            if (changed) try { UsageInterface.Save(usagePath, savedUsage.Values); } catch (Exception error) { Diagnostics.Error("usage_save_error", error); }
            RenderUsage();
            return results.Any(pair => pair.Value.Item2 != null && pair.Value.Item2 == CurrentUsageIdentity(pair.Key) && pair.Value.Item1.Status == UsageInterface.Observed && pair.Value.Item1.FiveHour != null && pair.Value.Item1.Weekly != null);
        }
        // 只为一次手动展开读取，排队等待不消耗尝试；每个 PID 独立完成，同 PID 合并。
        async Task ReadExpandedUsage(int pid) {
            if (!readingPopups.Add(pid)) return;
            int generation = usageGeneration;
            try {
                foreach (int wait in new[] { 0, 200, 500, 1000, 2000 }) {
                    if (wait > 0) await Task.Delay(wait);
                    if (closed || generation != usageGeneration || !settings.ShowUsage || loginAccount != 0 || !healthy || !instances.Any(x => x.ProcessId == pid)) return;
                    if (await ReadUsage(pid)) return;
                }
            } finally { readingPopups.Remove(pid); }
        }
        // D3：为每个只有一个主进程、有可见窗口的账号注册一次展开通知；注册失败不重试；进程变化、登录保护、扫描失败或关闭显示时注销。
        void SyncPopupWatches() {
            if (snapshotMode) return;
            var wanted = new Dictionary<string, int>();
            if (settings.ShowUsage && healthy && loginAccount == 0 && !closed)
                foreach (var group in instances.Where(x => x.Number > 0).GroupBy(x => x.Number))
                    if (group.Count() == 1) wanted[UsageInterface.Identity(group.Key, group.First())] = group.First().ProcessId;
            foreach (string key in popupWatches.Keys.Where(k => !wanted.ContainsKey(k)).ToList()) {
                PopupWatch old = popupWatches[key]; popupWatches.Remove(key);
                if (old != null) Task.Run(() => old.Dispose());
            }
            foreach (var pair in wanted) {
                if (popupWatches.ContainsKey(pair.Key) || Native.WindowFor(pair.Value) == IntPtr.Zero) continue; // 托盘中无窗口：等窗口出现再注册
                string key = pair.Key; int pid = pair.Value;
                popupWatches[key] = null;
                Action opened = () => window.Dispatcher.BeginInvoke(new Action(async () => await ReadExpandedUsage(pid)));
                Task.Run(() => PopupWatch.Start(pid, opened)).ContinueWith(task => {
                    if (!popupWatches.ContainsKey(key)) { if (task.Result != null) Task.Run(() => task.Result.Dispose()); return; }
                    popupWatches[key] = task.Result;
                    if (task.Result == null) AddLog("PID " + pid + " 未提供用量展开通知；仍可在实例页主动读取。");
                }, TaskScheduler.FromCurrentSynchronizationContext());
            }
        }
        internal bool ObserveUsageAlert(int number, UsageMetric metric) {
            if (metric == null || settings.UsageAlert == 0 || double.IsNaN(metric.Percent) || metric.Percent < 0 || metric.Percent > 100) return false;
            string old; bool alerted = usageAlertState.TryGetValue(number, out old);
            if (metric.Percent < settings.UsageAlert) {
                if (alerted) { usageAlertState.Remove(number); if (!SaveAlertState()) usageAlertState[number] = old; }
                return false;
            }
            if (alerted && old == (metric.Reset ?? "")) return false;
            usageAlertState[number] = metric.Reset ?? "";
            if (!SaveAlertState()) { if (alerted) usageAlertState[number] = old; else usageAlertState.Remove(number); return false; }
            // 只提示，不推荐或切换其他账号（2026-11-05 用户要求）；只写账号编号。
            string text = "账号 " + Two(number) + " 五小时已用 " + Math.Round(metric.Percent).ToString("0") + "%（提醒阈值 " + settings.UsageAlert + "%）。";
            Message(text, true);
            return true;
        }
        bool SaveAlertState() {
            try { LauncherSettings.WriteAtomic(usagePath + ".usageAlertState", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(usageAlertState.ToDictionary(p => p.Key.ToString(), p => p.Value))); return true; }
            catch (Exception error) { Alert("用量提醒状态保存失败", error.Message); return false; }
        }
        // 只用于“交接给其他账号”的默认选择。
        int RecommendedAccount(int exclude) {
            return savedUsage.Where(p => p.Key != exclude && p.Value.FiveHour != null && HasData(p.Key) && !incompleteDeletes.Contains(p.Key) && !deleting && !updating && Core.OpeningBlocker(p.Key, 0, instances, loginAccount, Busy()) == null).OrderBy(p => p.Value.FiveHour.Percent).ThenBy(p => p.Key).Select(p => p.Key).FirstOrDefault();
        }
        string CurrentUsageIdentity(int n) {
            var found = instances.Where(x => x.Number == n).ToList();
            return found.Count == 1 ? UsageInterface.Identity(n, found[0]) : null;
        }
        // ---- 最近会话（SPEC 最近会话，取代用量趋势页）：各账号的会话按修改时间排在一起，每行可直接同步 ----
        // 只在用户点侧栏进入、点“刷新”或从这一页完成一次同步后读取；启动时恢复到这一页只显示“加载最近会话”。
        void BuildRecent(Canvas recentPage) {
            recentRefresh = At(recentPage, Action("刷新", "Btn", "", 14), 664, 56, 108, 44);
            recentRefresh.ToolTip = Appearance.Text("重新读取各账号的会话"); AutomationProperties.SetAutomationId(recentRefresh, "RecentRefresh");
            recentRefresh.Click += async delegate { await LoadRecent(); };
            // 两侧边框在非整数 DPI 下会向上取整，需为十行保留至少 500 DIP。
            var panel = At(recentPage, Panel(16, "#E6FFFDFA"), 36, 124, 736, 504);
            // 行用模板按需生成（虚拟化），“显示全部”有几千条也只创建看得见的行。
            var row = new FrameworkElementFactory(typeof(ContentControl));
            row.SetBinding(ContentControl.ContentProperty, new System.Windows.Data.Binding(".") { Converter = new RowBuilder { Build = value => RecentRow((SyncSessionRow)value) } });
            var itemStyle = new Style(typeof(ListBoxItem));
            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }));
            itemStyle.Setters.Add(new Setter(UIElement.FocusableProperty, false));
            recentList = new ListBox { ItemTemplate = new DataTemplate { VisualTree = row }, ItemContainerStyle = itemStyle, BorderThickness = new Thickness(0), Background = Brushes.Transparent }; // 10 行正好 500，等于面板内高，分页时不出滚动条。
            // 系统默认模板的外框写死 1 像素内边距，10 行放不下会出滚动条；只留滚动区，按行滚动以便虚拟化。
            var scroller = new FrameworkElementFactory(typeof(ScrollViewer));
            scroller.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled); scroller.SetValue(ScrollViewer.CanContentScrollProperty, true); scroller.SetValue(UIElement.FocusableProperty, false);
            scroller.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
            recentList.Template = new ControlTemplate(typeof(ListBox)) { VisualTree = scroller };
            VirtualizingStackPanel.SetIsVirtualizing(recentList, true);
            AutomationProperties.SetName(recentList, Appearance.Text("最近会话")); AutomationProperties.SetAutomationId(recentList, "RecentList");
            panel.Child = recentList; recentPanel = panel;
            recentEmpty = At(recentPage, T("", 14, "#8A8178", FontWeights.Normal), 76, 320, 656); recentEmpty.TextAlignment = TextAlignment.Center; recentEmpty.TextWrapping = TextWrapping.Wrap;
            recentLoad = At(recentPage, Action("加载最近会话", "Primary", "", 14), 310, 380, 188, 42);
            AutomationProperties.SetAutomationId(recentLoad, "RecentLoad"); recentLoad.Click += async delegate { await LoadRecent(); };
            recentDiagnose = At(recentPage, Action("问题诊断…", "Btn", null, 14), 330, 380, 148, 42);
            recentDiagnose.Click += async delegate { await RunSupportDiagnosis(); };
            recentPager = At(recentPage, new StackPanel { Orientation = Orientation.Horizontal }, 57, 640);
            recentPrev = PagerButton("", "上一页", "RecentPrevious"); recentPrev.Click += delegate { recentPageIndex--; UpdateRecent(); };
            recentNext = PagerButton("", "下一页", "RecentNext"); recentNext.Click += delegate { recentPageIndex++; UpdateRecent(); };
            recentSummary = At(recentPage, T("", 13, "#8A8178", FontWeights.Normal), 360, 647, 300); recentSummary.TextAlignment = TextAlignment.Right;
            recentAllButton = At(recentPage, Action("显示全部", "Btn", null, 13), 672, 639, 100, 34);
            AutomationProperties.SetAutomationId(recentAllButton, "RecentAll"); recentAllButton.Click += delegate { recentAll = !recentAll; UpdateRecent(); };
            UpdateRecent();
        }
        sealed class RowBuilder : System.Windows.Data.IValueConverter {
            public Func<object, object> Build;
            public object Convert(object value, Type type, object parameter, System.Globalization.CultureInfo culture) { return value == null ? null : Build(value); }
            public object ConvertBack(object value, Type type, object parameter, System.Globalization.CultureInfo culture) { throw new NotSupportedException(); }
        }
        internal void UpdateRecent() {
            if (recentList == null) return;
            var all = recentSessions ?? new List<SyncSessionRow>(); bool loaded = recentSessions != null;
            int pages = Math.Max(1, (all.Count + 9) / 10); recentPageIndex = Math.Max(0, Math.Min(recentPageIndex, pages - 1));
            recentList.ItemsSource = null; // 重建行：加载中时同步按钮要停用。
            recentList.ItemsSource = recentAll ? all : all.Skip(recentPageIndex * 10).Take(10).ToList();
            if (recentList.Items.Count > 0) recentList.ScrollIntoView(recentList.Items[0]);
            recentRefresh.IsEnabled = loaded && !recentLoading;
            recentLoad.Visibility = loaded || recentLoading ? Visibility.Collapsed : Visibility.Visible;
            recentDiagnose.Visibility = loaded && all.Count == 0 && !recentLoading ? Visibility.Visible : Visibility.Collapsed;
            recentEmpty.Text = Appearance.Text(all.Count > 0 ? "" : recentLoading ? "正在读取各账号的会话…"
                : !loaded ? "启动器不会自动读取会话。点下面的按钮，列出各账号最近修改的会话。"
                : "公共清单里的项目在各账号下都没有会话（已归档的不列出）。如果你确定有，可以运行问题诊断查看原因。");
            bool paged = !recentAll && all.Count > 10;
            recentAllButton.Visibility = all.Count > 10 ? Visibility.Visible : Visibility.Collapsed;
            recentAllButton.Content = Appearance.Text(recentAll ? "分页显示" : "显示全部");
            recentPrev.IsEnabled = recentPageIndex > 0; recentNext.IsEnabled = recentPageIndex < pages - 1;
            FillPager(recentPager, recentPrev, recentNext, paged ? pages : 0, recentPageIndex, target => { recentPageIndex = target; UpdateRecent(); });
            recentSummary.Text = recentLoading && loaded ? Appearance.Text("正在刷新…") : all.Count > 0 ? Appearance.Text("共 " + all.Count + " 条 · " + RecentAge(recentLoadedAt, DateTime.Now) + "读取") : "";
        }
        // 刚刚／N 分钟前／N 小时前；超过一天写日期，和 macOS 相同。
        internal static string RecentAge(DateTime time, DateTime now) {
            double seconds = Math.Max(0, (now - time).TotalSeconds);
            return seconds < 60 ? Appearance.Text("刚刚") : seconds < 3600 ? Appearance.Text(Math.Floor(seconds / 60) + " 分钟前") : seconds < 86400 ? Appearance.Text(Math.Floor(seconds / 3600) + " 小时前") : time.ToString("MM-dd HH:mm");
        }
        internal async Task LoadRecent() {
            if (snapshotMode || recentLoading) return;
            recentLoading = true; UpdateRecent();
            try {
                int[] accounts = Enumerable.Range(1, 10).Where(HasData).ToArray();
                var rows = await ReadSessions(false, accounts);
                recentSessions = rows; recentAccounts = accounts; recentLoadedAt = DateTime.Now;
            } catch (Exception error) { Message("最近会话读取失败：" + error.Message, true); }
            finally { recentLoading = false; UpdateRecent(); }
        }
        FrameworkElement RecentRow(SyncSessionRow session) {
            var row = new Canvas { Width = 734, Height = 50, Background = Brushes.Transparent };
            At(row, new Rectangle { Fill = B("#EFE7DC") }, 0, 49, 734, 1);
            string[] tone = Palette[(session.Account - 1) % 4];
            // 行由列表模板生成、菜单是弹出层，都不在窗口逻辑树里，界面翻译走不到，这里的文字要自己翻译。
            string where = session.Conflict ? Appearance.Text(SessionSync.ConflictText) : Appearance.Text("最新版本在%@").Replace("%@", Appearance.Text(DisplayName(session.Account)));
            var badge = At(row, new Border { CornerRadius = new CornerRadius(8), Background = B(tone[0]), ToolTip = where }, 18, 11, 28, 28);
            badge.Child = new TextBlock { Text = Two(session.Account), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = B(tone[1]), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(badge, where);
            var title = At(row, T(session.Title, 14, Ink, FontWeights.Medium), 58, 6, 450); title.ToolTip = session.Title;
            // 账号、项目、来源侧栏分组，再写关联副本的位置：这一行总是最新的那份。
            var parts = new List<string> { Appearance.Text(DisplayName(session.Account)),session.ProjectName ?? IOPath.GetFileName(session.ProjectPath) };
            if (session.Group != null) parts.Add(session.Group);
            var copies = session.Versions.Keys.Where(n => n != session.Account).OrderBy(n => n)
                .Select(n => Appearance.Text("账号 " + Two(n) + (SessionSync.VersionAt(session, n) == 2 ? " 已同步" : " 是旧版本"))).ToList();
            var detail = At(row, new TextBlock { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = session.ProjectPath + "\n" + where }, 58, 27, 450);
            detail.Inlines.Add(new System.Windows.Documents.Run(String.Join(" · ", parts)) { Foreground = B("#8A8178") });
            if (copies.Count > 0) detail.Inlines.Add(new System.Windows.Documents.Run(" · " + (session.Conflict ? where : String.Join(Appearance.Text("，"), copies))) { Foreground = B("#9A5A32"), FontWeight = FontWeights.SemiBold });
            var time = At(row, T(RecentAge(session.Modified, DateTime.Now), 12, "#8A8178", FontWeights.Normal), 512, 16, 100);
            time.TextAlignment = TextAlignment.Right; time.ToolTip = Appearance.Text("最后修改：" + session.Modified.ToString("yyyy-MM-dd HH:mm:ss"));
            var sync = At(row, Action(Appearance.Text("同步到…"), "Btn", "", 13), 622, 10, 96, 30);
            sync.IsEnabled = !recentLoading && !syncingSessions; AutomationProperties.SetName(sync, Appearance.Text("把「" + session.Title + "」同步到其他账号"));
            sync.Click += async delegate {
                await ScanNow(); // 当前运行状态，和同步窗口一样。
                var menu = RecentTargetMenu(session); menu.PlacementTarget = sync; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; menu.IsOpen = true;
            };
            return row;
        }
        // 目标菜单：每个账号写明它持有的版本；来源、已是最新和运行中的账号不可选。
        internal ContextMenu RecentTargetMenu(SyncSessionRow session) {
            var menu = new ContextMenu();
            menu.Items.Add(new MenuItem { Header = Appearance.Text("同步到（目标须已正常退出）"), IsEnabled = false });
            foreach (int n in recentAccounts) {
                int held = SessionSync.VersionAt(session, n); bool running = instances.Any(x => x.Number == n);
                string state = held == 3 ? SessionSync.ConflictText : held == 2 ? (n == session.Account ? "来源" : "已是最新") : running ? "运行中，请先退出" : held == 1 ? "有更新，替换旧版本" : "新增副本";
                var item = new MenuItem { Header = new TextBlock { Text = Appearance.Text(DisplayName(n)) + " · " + Appearance.Text(state) }, IsEnabled = held < 2 && !running, Tag = n };
                int target = n; item.Click += async delegate { await RecentSync(session, target); };
                menu.Items.Add(item);
            }
            return menu;
        }
        // 之后与同步窗口同一流程：确定写入位置、生成清理副本、预览、确认、写入。
        async Task RecentSync(SyncSessionRow session, int to) {
            if (syncingSessions || snapshotMode || recentLoading) return;
            syncingSessions = true; syncSessionsButton.IsEnabled = false; bool wrote = false;
            try {
                if (!await ScanNow()) { if (!closed) Alert("实例或保护状态已变化", scanError); return; }
                if (instances.Any(x => x.Number == to)) { Alert("目标账号正在运行", "请先在该账号中正常退出，再同步。启动器不会替你退出。"); return; }
                wrote = await SyncSelected(new List<SyncSessionRow> { session }, to);
            } catch (Exception error) { Alert("无法同步所选会话", error.Message); }
            finally { syncingSessions = false; syncSessionsButton.IsEnabled = !projectsUnreadable; }
            if (wrote && page == 1) await LoadRecent();
        }
        // 测试与离屏预览用：直接放入合成行，不读取任何账号。
        internal void SetRecent(List<SyncSessionRow> rows, int[] accounts) { recentSessions = rows; recentAccounts = accounts; recentLoadedAt = DateTime.Now; UpdateRecent(); }
        internal static List<SyncSessionRow> RecentDemo(DateTime now) {
            string[] titles = { "修复登录页的跳转问题", "整理发布说明", "给同步窗口加进度条", "重写设置导入", "排查 Windows 路径大小写", "首页插画换成高清版", "日志分页改成数字页码", "项目识别支持 worktree", "补充离线拒绝测试", "教程配图更新" };
            string[] projects = { "ClaudeLauncher", "Website", "Notes" };
            var rows = new List<SyncSessionRow>();
            for (int i = 0; i < 23; i++) {
                int account = i == 1 ? 3 : i % 3 + 1; DateTime modified = now.AddSeconds(-i * i * 1900 - 120);
                var row = new SyncSessionRow { Path = "demo", Id = "a", Title = titles[i % titles.Length], ProjectPath = @"C:\Users\example\Projects\" + projects[i % 3], ProjectName = projects[i % 3], Modified = modified, Stamp = modified.Ticks, Account = account,
                    Versions = new Dictionary<int, SyncVersion> { { account, new SyncVersion { Id = "a", Stamp = modified.Ticks } } } };
                if (i == 0) row.Versions[2] = new SyncVersion { Id = "b", Stamp = modified.Ticks - 1000 };
                if (i == 1) row.Versions[1] = new SyncVersion { Id = "c", Stamp = modified.Ticks - 5000 };
                if (i == 2) row.Versions[2] = new SyncVersion { Id = "d", Stamp = modified.Ticks };
                row.Linked = row.Versions.Count > 1; if (i == 3) row.Group = "发布";
                rows.Add(row);
            }
            return rows;
        }
        void ClearUsage() {
            usageGeneration++; usage.Clear(); savedUsage.Clear();
            try { if (File.Exists(usagePath)) File.Delete(usagePath); } catch (Exception error) { Diagnostics.Error("usage_clear_error", error); }
            RenderUsage(); SyncPopupWatches();
        }
        const string UsageNote = "在实例页激活窗口、切到实例页或点击时，或你在 Claude 中手动展开官方用量弹窗时，读取一次已显示的用量按钮和弹窗。不定时读取、不代点、不调用用量查询，不读官方历史、Cookies 或登录信息。首次读取会让该 Claude 进程开启本机网页辅助功能树，直到它退出。时间是本机观察时间，不是服务器实时额度，两项时间独立。未做组织核对：同一账号内切换组织后，在 Claude 重启前可能仍显示上一组织的数值。";
        void RenderUsage() {
            if (cards.Count < 10) return;
            DateTime now = DateTime.Now;
            for (int n = 1; n <= 10; n++) {
                Card card = cards[n];
                var found = instances.Where(x => x.Number == n).ToList();
                UsageRecord record; usage.TryGetValue(n, out record);
                string current = found.Count == 1 && (record != null || savedUsage.ContainsKey(n)) ? UsageInterface.Identity(n, found[0]) : null;
                if ((record == null || record.Status != UsageInterface.Observed) && savedUsage.ContainsKey(n) && savedUsage[n].Identity == current && (record == null || record.Status.StartsWith("未观察到") || record.Status == "界面读取未完成")) record = savedUsage[n];
                if (found.Count == 0 && savedUsage.ContainsKey(n)) record = savedUsage[n];
                string status = record != null ? record.Status : "未观察到 Code 用量";
                if (!snapshotMode && record != null && record.Identity != null && record.Identity != current) status = "账号进程变化，待读取";
                if (!snapshotMode && found.Count == 0) status = record != null && record.Status == UsageInterface.Observed ? "Claude 未运行 · 上次记录" : "Claude 未运行";
                if (found.Count > 1) status = "多个主进程，待核对";
                if (loginAccount != 0) status = "登录保护中";
                if (!healthy) status = "进程待核对";
                if (!settings.ShowUsage) status = "本地用量显示已关闭";
                bool available = status == UsageInterface.Observed || status == "Claude 未运行 · 上次记录";
                for (int row = 0; row < 2; row++) {
                    UsageMetric metric = available ? (row == 0 ? record.FiveHour : record.Weekly) : null;
                    card.Metrics[row] = metric;
                    bool estimated = metric != null && metric.Reset == UsageInterface.FiveHourEstimate;
                    card.Values[row].Text = metric != null ? (estimated ? "≈" : "") + Math.Round(metric.Percent).ToString("0") + "%" : "—";
                    card.Values[row].Foreground = B(metric != null ? Ink : Faint);
                    card.Quotas[row].Visibility = settings.ShowUsage ? Visibility.Visible : Visibility.Collapsed;
                    card.Rings[row].Data = QuotaRing(metric == null ? 0 : metric.Percent);
                    card.Rings[row].Stroke = B(UsageInterface.QuotaColor(metric == null ? 0 : metric.Percent));
                    card.Times[row].Text = estimated ? "估算" : metric != null ? UsageInterface.ResetCountdown(metric, now) : available ? "待展开" : found.Count == 0 && !snapshotMode ? "未运行" : "待读取";
                    string tip = metric != null ? UsageNote + "\n观察时间：" + metric.Observed.ToString("yyyy-MM-dd HH:mm:ss") + "\n官方重置说明：" + (metric.Reset.Length > 0 ? metric.Reset : "未提供") : UsageNote;
                    if (metric == null) {
                        tip += "\n读取状态：" + status + "\n请在 Claude Code 中手动展开用量弹窗并保持片刻，启动器会记录已显示的两项。";
                    }
                    if (status == "Claude 未运行 · 上次记录") tip += "\n" + status;
                    card.Quotas[row].ToolTip = card.Values[row].ToolTip = card.Times[row].ToolTip = tip;
                    AutomationProperties.SetName(card.Values[row], (row == 0 ? "5小时已使用" : "每周已使用") + "，" + card.Values[row].Text + "，" + card.Times[row].Text + (available ? "" : "，" + status));
                }
            }
        }
        // 仅供测试与离屏预览：注入一条合成观察记录，不读取真实 Claude。
        internal void SetUsage(int number, UsageRecord record) { usage[number] = record; RenderUsage(); }

        string Recent(int number) {
            DateTime at; return accountLastUsed.TryGetValue(number, out at) ? at.ToLocalTime().ToString("MM-dd HH:mm") : "—";
        }
        void RecordUse(int number) {
            accountLastUsed[number] = DateTime.UtcNow;
            try { LauncherSettings.WriteAtomic(settingsPath + ".accountLastUsed", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(accountLastUsed.ToDictionary(p => p.Key.ToString(), p => p.Value))); }
            catch (Exception error) { Message("账号 " + Two(number) + " 最近使用记录保存失败：" + error.Message, true); }
        }

        async Task Refresh() {
            if (scanning || closed) return;
            scanning = true;
            try { await ScanNow(); } finally { scanning = false; }
        }
        // 重新扫描进程并更新状态；返回扫描是否可信。扫描失败时全局暂停启动。
        Task<bool> latestScan;
        // 旧扫描被新扫描取代时不算失败：调用方改等新结果，否则定时刷新插队会让点击弹出无原因的错误。
        Task<bool> ScanNow() { return latestScan = Scan(++scanGeneration); }
        async Task<bool> Scan(int generation) {
            bool superseded = false;
            try {
                var latest = await ScanProvider();
                if (closed) return false;
                if (generation != scanGeneration) return await latestScan;
                string found = executable;
                if (String.IsNullOrEmpty(found) || !File.Exists(found)) found = await Task.Run(() => Core.FindExecutable(latest));
                if (closed) return false;
                if (generation != scanGeneration) return await latestScan;
                if (!healthy && pending.Count == 0) Message("选择一个账号。已运行的账号会直接切回原窗口。", false);
                Apply(latest); executable = found;
                lastRefreshError = ""; scanError = null;
                healthy = true;
            } catch (Exception error) {
                if (closed) return false;
                if (generation != scanGeneration) superseded = true;
                else {
                    if (lastRefreshError != error.Message) { Diagnostics.Error("refresh_error", error); lastRefreshError = error.Message; }
                    healthy = false; scanError = error.Message;
                    bool waiting = error is IncompleteProcessInfoException &&
                        pending.Values.Any(start => DateTime.UtcNow - start < TimeSpan.FromMinutes(1));
                    Message(waiting ? "正在等待 Windows 提供完整的进程信息，以确认 Claude 是否已打开。" : scanError, !waiting);
                }
            }
            if (superseded) return await latestScan;
            if (!closed) { Render(); OfferInitialSyncIfReady(); }
            return healthy;
        }
        void Apply(List<Instance> latest) {
            networkScanUtc=DateTime.UtcNow;
            processWatch.Refresh(latest.Where(x => x.Number > 0));
            if (DateTime.UtcNow >= nextHeartbeat) { Diagnostics.Write("heartbeat", "accounts=" + latest.Count(x => x.Number > 0)); nextHeartbeat = DateTime.UtcNow.AddSeconds(30); }
            string processState = String.Join(",", latest.OrderBy(x => x.Number).ThenBy(x => x.ProcessId).Select(x => x.Number + ":" + x.ProcessId));
            if (processState != lastProcessState) {
                foreach (var gone in instances.Where(x => !latest.Any(y => y.ProcessId == x.ProcessId))) Diagnostics.Write("account_process_gone", "slot=" + gone.Number + "; pid=" + gone.ProcessId + "; reason=unknown (可能正常退出，不能据此判定崩溃)");
                Diagnostics.Write("account_process_state", processState); lastProcessState = processState;
            }
            instances = latest;
            foreach (int number in awaitingWindow.Keys.ToArray()) {
                var attempt=awaitingWindow[number];
                if(!attempt.Recording) { awaitingWindow.Remove(number);continue; }
                var rows=latest.Where(x=>x.Number==number).ToList();
                var target=rows.Count==1 ? rows[0] : null;
                if (target!=null && target.KnownDesktop && attempt.Receipt.Matches(target) &&
                    WindowFor(target.ProcessId)!=IntPtr.Zero && Native.SameProcess(target)) {
                    attempt.Note("created",target);
                    awaitingWindow.Remove(number);
                } else if (!pending.ContainsKey(number) || DateTime.UtcNow-attempt.Receipt.Requested>TimeSpan.FromSeconds(35)) {
                    attempt.Note("unverified");
                    awaitingWindow.Remove(number);
                }
            }
            // 记录的进程退出、PID 变化或出现重复主进程后，不再沿用“已指定”。
            foreach (int number in launched.Keys.ToArray()) {
                var found = latest.Where(x => x.Number == number).ToList();
                bool alive = found.Count == 1 && found[0].ProcessId == launched[number].ProcessId;
                if (!alive && !pending.ContainsKey(number)) launched.Remove(number);
            }
            foreach (int number in pending.Keys.ToArray()) {
                IntPtr handle = instances.Where(x => x.Number == number).Select(x => WindowFor(x.ProcessId)).FirstOrDefault(x => x != IntPtr.Zero);
                if (handle != IntPtr.Zero) {
                    pending.Remove(number);
                    // 用户已切到其他应用时，不再抢占焦点。
                    if (window.IsActive) Native.Focus(handle);
                    Message("账号 " + Two(number) + " 已打开。首次使用请在 Claude 中登录。", false);
                } else if (DateTime.UtcNow - pending[number] > TimeSpan.FromSeconds(35)) {
                    pending.Remove(number);
                    errors[number] = Core.Running(number, instances) ? "已在运行但尚未显示窗口；可能在托盘中，请稍后重试。" : "启动失败：35 秒内未出现 Claude 主进程。请重试。";
                    Message("账号 " + Two(number) + "：" + errors[number], true);
                }
            }
        }

        async Task NewInstance() {
            if (!await ScanNow() || loginAccount != 0) return;
            int number = Core.NextFree(instances, Busy(), HasData);
            if (number == 0) { Alert("10 个账号空间都已创建", "请直接在列表中启动或打开对应账号。"); return; }
            await Select(number);
        }
        // link：官方新建会话的预填链接（同步会话 · 侧栏分组），随这次打开交给该账号；为空时与平常相同。
        async Task Select(int number, string link = null, string entryPoint = "window") {
            var attempt=new ManualOpen(networkMonitor,number,entryPoint);
            try {
            if (tutorialOverlay != null) return; // 托盘菜单和全局快捷键也不能在引导期间启动账号。
            if (IsBusy(number) || deleting || updating || incompleteDeletes.Contains(number)) return;
            Diagnostics.Write("account_click", "slot=" + number);
            if (!await ScanNow()) { Alert("暂时不能打开账号", scanError); return; }
            string failure = Core.OpeningBlocker(number, 0, instances, loginAccount, Busy());
            if (failure != null) { Alert("暂时不能打开账号", failure); return; }
            bool create = loginAccount == 0 && !Core.Running(number, instances) && !HasData(number);
            if (create) {
                checking.Add(number); Render(); // 对话框期间占用该编号，防止重入。
                int choice = Ask("创建账号 " + Two(number) + "？",
                    "将创建独立的本地数据目录。\n\n直接创建：立即启动，其他 Claude 保持运行。登录时浏览器回调可能打开其他窗口，登录后请核对身份。\n\n进入登录保护：需先正常退出其他 Claude；保护期间只允许打开这个账号，登录更稳妥。\n\n登录后在该账号建一个本地会话并正常退出，启动器会提示把其他账号的项目和会话同步过来。",
                    new[] { "直接创建", "进入登录保护", "取消" }, 2, 0);
                checking.Remove(number);
                bool ok = await ScanNow();
                if (choice == 1) { await ProtectAndOpen(number,attempt); return; }
                if (choice != 0) { attempt.Note("cancelled"); return; }
                failure = ok ? Core.OpeningBlocker(number, 0, instances, loginAccount, Busy()) : scanError;
                if (failure != null || Core.Running(number, instances)) { Alert("状态已变化，未创建", failure ?? "该账号已在运行，请重新点击。"); return; }
            }
            Instance current = instances.FirstOrDefault(x => x.Number == number);
            await CheckAndOpen(number, current == null ? 0 : current.ProcessId, create, link,attempt);
            } finally {
                if(attempt.Stage=="click") attempt.Note("failed");
            }
        }
        // 递归存储检查在后台进行；完成后重新扫描，核对 PID 与登录保护状态再操作。
        async Task CheckAndOpen(int number, int expectedPid, bool create, string link, ManualOpen attempt) {
            if(attempt==null)attempt=new ManualOpen(null,number,null);
            if (IsBusy(number)) return;
            checking.Add(number); errors.Remove(number); cancelledStorageChecks.Remove(number); Render();
            try {
            Message("正在检查账号 " + Two(number) + " 的存储…", false);
            // 只对本次点击有效，下次点击重新检查、重新警告（SPEC 存储校验）。
            bool riskAccepted = false;
            Func<Task<bool>> storageCleared = async () => {
                Exception problem = null;
                try { await ValidateStorage(number); } catch (Exception error) { problem = error; }
                if (problem == null) return true;
                Diagnostics.Error("storage_check_error", problem);
                if (closed) return false;
                if (riskAccepted && !(problem is StorageNotFolderException)) return true;
                errors[number] = problem.Message; Message("账号 " + Two(number) + "：" + problem.Message, true);
                if (problem is StorageNotFolderException) { Alert("账号存储隔离检查未通过", problem.Message); return false; }
                if (Ask("账号存储隔离检查未通过", problem.Message + "\n\n继续可能让账号之间共用数据，登录状态或配置可能互相影响。启动器不会修改这些文件。", new[] { "取消", "仍然继续" }, 0, 0) != 1) {
                    cancelledStorageChecks.Add(number);
                    Message("账号 " + Two(number) + "：已取消打开。", false);
                    attempt.Note("cancelled"); return false;
                }
                riskAccepted = true; errors.Remove(number);
                return true;
            };
            if (!await storageCleared() || closed) return;
            string failure;
            if (!await ScanNow()) { if(closed) return; Alert("实例或保护状态已变化", scanError); return; }
            failure = Core.OpeningBlocker(number, expectedPid, instances, loginAccount, Busy().Where(n => n != number));
            if (failure != null) { Message("账号 " + Two(number) + "：" + failure, true); Alert("实例或保护状态已变化", failure); return; }
            Instance running = instances.FirstOrDefault(x => x.Number == number);
            if (running != null) { await Activate(number, running, riskAccepted, link,attempt); return; }
            if (!create && loginAccount == 0 && !HasData(number)) { Message("账号目录已变化，未创建新目录。请重新点击。", true); return; }
            checking.Add(number); Render();
            Message("正在检测电脑网络环境…", false);
            bool confirmed = false;
            try {
                var lines = new List<string>();
                bool available = localProxyCheck && await Task.Run(() => ProxyCheck.Report(out lines));
                if (closed) return;
                string title = available ? "已检测到代理" : "未检测到可用代理";
                int choice = Ask(title, string.Join("\n", lines) + "\n\n仅检测本机配置，不代表外网连通性。",
                    available ? new[] { "确认启动", "取消" } : new[] { "取消", "仍然启动" }, available ? 1 : 0, 0);
                confirmed = choice == (available ? 0 : 1);
                if (!confirmed) attempt.Note("cancelled");
                if (confirmed) confirmed = await storageCleared();
            } catch (Exception error) { confirmed = false; Alert("启动前检查失败", error.Message); }
            if (!confirmed || closed) return;
            if (!await ScanNow()) { if(closed) return; Alert("实例或保护状态已变化", scanError); return; }
            failure = Core.OpeningBlocker(number, expectedPid, instances, loginAccount, Busy().Where(n => n != number));
            if (failure != null || Core.Running(number, instances) || deleting || updating) { Alert("状态已变化，未启动", failure ?? "请重新点击账号。"); return; }
            if (!create && loginAccount == 0 && !HasData(number)) { Alert("目录已变化", "请重新点击账号。"); return; }
            await Launch(number, riskAccepted, link,attempt);
            } finally { checking.Remove(number); if (!closed) Render(); }
        }
        async Task<LaunchRecord> DispatchLaunch(int number,string path,bool riskAccepted,string link,ManualOpen attempt) {
            DateTimeOffset? dispatched=null;
            Action request=attempt.Recording ? (Action)(() => dispatched=DateTimeOffset.UtcNow) : null;
            try { return await Task.Run(() => LaunchProvider(number,path,riskAccepted,link,request)); }
            finally { if(dispatched.HasValue)attempt.Note("request",null,dispatched); }
        }
        async Task Launch(int number, bool riskAccepted, string link, ManualOpen attempt) {
            if (number != 1 && !HasData(number)) SetInitialSync(number, true); // 新账号：就绪后询问一次同步（SPEC 新账号提示）
            pending[number] = DateTime.UtcNow; Render();
            Message("正在启动账号 " + Two(number) + "…", false);
            try {
                string path = executable;
                CopyLinkPrompt(link);
                var receipt=await DispatchLaunch(number,path,riskAccepted,link,attempt);
                attempt.Note("returned",new Instance { ProcessId=receipt.ProcessId, Started=receipt.Started });
                if(attempt.Recording){
                    attempt.Receipt=receipt;
                    awaitingWindow[number]=attempt;
                }
                RecordUse(number);
                if (number != 1) launched[number] = receipt;
            } catch (Exception error) {
                attempt.Note("failed");
                Diagnostics.Error("account_open_error", error);
                pending.Remove(number); errors[number] = error.Message;
                Message("账号 " + Two(number) + " 启动失败：" + error.Message, true);
            }
            if (!closed) Render();
        }
        async Task Activate(int number, Instance running, bool riskAccepted, string link, ManualOpen attempt) {
            IntPtr handle = WindowFor(running.ProcessId);
            if (handle != IntPtr.Zero && link == null) {
                // SPEC 启动行为：关闭“点击账号时恢复最小化窗口”时，不还原、不切换已最小化的窗口。
                if (!settings.RestoreMinimized && Native.IsMinimized(handle)) {
                    Message("账号 " + Two(number) + " 的窗口已最小化；按设置未自动恢复，请从任务栏打开。", false);
                    return;
                }
                attempt.Note("activate_request",running);
                bool focused = FocusWindow(handle);
                if(attempt.Recording) {
                    if(focused && running.KnownDesktop && ForegroundProcess()==running.ProcessId && Native.SameProcess(running))attempt.Note("activated",running);
                    else attempt.Note(focused?"unverified":"failed");
                }
                if (focused) RecordUse(number);
                Diagnostics.Write("account_reuse", "slot=" + number + "; pid=" + running.ProcessId + "; focused=" + focused);
                Message(focused ? "已切回账号 " + Two(number) + "（PID " + running.ProcessId + "），没有重复启动。" : "账号 " + Two(number) + " 已经运行；Windows 未允许切换焦点，请从任务栏打开。", !focused);
                return;
            }
            // SPEC Windows 例外：托盘实例无可见窗口时，用该 PID 自身的程序同目录再启动，由 Claude 单实例锁转交窗口。
            pending[number] = DateTime.UtcNow; Render();
            try {
                Diagnostics.Write("account_tray_relaunch", "slot=" + number + "; pid=" + running.ProcessId + "; claude=" + running.Executable);
                CopyLinkPrompt(link);
                var forwarder=await DispatchLaunch(number,running.Executable,riskAccepted,link,attempt);
                attempt.Note("returned",new Instance { ProcessId=forwarder.ProcessId,Started=forwarder.Started });
                // shortcut: 固定等 5 秒让转交进程退出后复查一次；若出现慢退出的误报，再改为多次复查。
                await Task.Delay(TimeSpan.FromSeconds(5));
                var after = await ScanProvider();
                if (closed) return;
                Apply(after);
                Core.Single(number, after);
                attempt.Note("unverified",running);
                RecordUse(number);
            } catch (Exception error) {
                attempt.Note("failed");
                Diagnostics.Error("account_open_error", error);
                pending.Remove(number); errors[number] = error.Message;
                Message(error.Message, true);
            }
            if (!closed) Render();
        }

        internal static long DirectoryBytes(string path, System.Threading.CancellationToken token) {
            token.ThrowIfCancellationRequested();
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return 0;
            long total = 0;
            foreach (string file in Directory.EnumerateFiles(path)) { token.ThrowIfCancellationRequested(); var info = new FileInfo(file); if ((info.Attributes & FileAttributes.ReparsePoint) == 0) total = checked(total + info.Length); }
            foreach (string folder in Directory.EnumerateDirectories(path)) total = checked(total + DirectoryBytes(folder, token));
            return total;
        }

        void ShowMore(int number, Button anchor) {
            bool exists = HasData(number);
            var menu = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            var open = new MenuItem { Header = Core.Running(number, instances) ? "打开" : "启动", IsEnabled = cards[number].Action.IsEnabled };
            open.Click += async delegate { await Select(number); };
            menu.Items.Add(open);
            var close = new MenuItem { Header = "关闭", IsEnabled = healthy && Core.Running(number, instances) && !IsBusy(number) && !deleting && !updating && loginAccount == 0 };
            close.Click += async delegate { await CloseAccount(number); };
            menu.Items.Add(close);
            bool incomplete = incompleteDeletes.Contains(number);
            string blocker = healthy ? Core.DeleteBlocker(number, instances, IsBusy(number), loginAccount) : scanError;
            var remove = new MenuItem { Header = incomplete ? "重试删除…" : "删除该实例…", Foreground = B("#C9604A"), IsEnabled = blocker == null && !deleting && (exists || incomplete) };
            if (blocker != null) { remove.ToolTip = blocker; ToolTipService.SetShowOnDisabled(remove, true); }
            remove.Click += async delegate { await Delete(number); };
            menu.Items.Add(new Separator()); menu.Items.Add(remove);
            menu.IsOpen = true;
        }
        async Task CloseAccount(int number) {
            if (IsBusy(number) || deleting || updating || loginAccount != 0) return;
            try {
                if (!await ScanNow()) throw new InvalidOperationException(scanError);
                if (IsBusy(number) || deleting || updating || loginAccount != 0) return;
                var target = Core.Single(number, instances);
                if (target == null) return;
                using (var process = Process.GetProcessById(target.ProcessId)) {
                    // WMI creation dates have microsecond precision; process FILETIME has 100 ns precision.
                    if (process.StartTime.ToUniversalTime().Ticks / 10 != target.Started.ToUniversalTime().Ticks / 10) throw new InvalidOperationException("账号进程已变化，请重试。");
                    if (!process.CloseMainWindow()) throw new InvalidOperationException("没有可关闭的窗口，请从 Claude 托盘菜单退出。");
                }
                Message("已请求关闭窗口；若 Claude 保留在托盘，请从托盘退出。", false);
                AddLog("账号 " + Two(number) + " 已请求关闭窗口");
            } catch (Exception error) { Message(error.Message, true); }
            await ScanNow();
        }
        internal static Geometry QuotaRing(double percent) {
            if (percent <= 0) return Geometry.Empty;
            if (percent >= 100) return new EllipseGeometry(new Point(29, 29), 26.5, 26.5);
            double angle = percent / 100 * Math.PI * 2;
            var figure = new PathFigure { StartPoint = new Point(29, 55.5), IsClosed = false };
            figure.Segments.Add(new ArcSegment(new Point(29 - 26.5 * Math.Sin(angle), 29 + 26.5 * Math.Cos(angle)), new Size(26.5, 26.5), 0, percent > 50, SweepDirection.Clockwise, true));
            return new PathGeometry(new[] { figure });
        }
        void OpenFolder(string path) {
            try {
                if (!Directory.Exists(path)) throw new DirectoryNotFoundException("目录不存在：" + path);
                Process.Start(new ProcessStartInfo(IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + path + "\"") { UseShellExecute = false });
            } catch (Exception error) { Message("无法打开目录：" + error.Message, true); }
        }

        async Task ProtectAndOpen(int number, ManualOpen attempt) {
            string failure = healthy ? Core.LoginBlocker(number, instances, Busy()) : scanError;
            if (failure != null) { Alert("状态已变化，未进入保护", failure); return; }
            try { LoginProtection.Save(ProfileDeletion.Local, number); }
            catch (Exception error) { Alert("无法保存登录保护状态", error.Message); return; }
            loginAccount = number;
            Diagnostics.Write("login_protection_begin", "slot=" + number);
            Render();
            Instance current = instances.FirstOrDefault(x => x.Number == number);
            await CheckAndOpen(number, current == null ? 0 : current.ProcessId, !HasData(number),null,attempt);
        }
        async Task EndLogin() {
            if (loginAccount == 0 || checking.Count > 0 || pending.Count > 0) return;
            int account = loginAccount;
            checking.Add(account); Render();
            int choice = Ask("结束登录保护？", "请确认登录已完成并核对账号身份，或已取消浏览器中的登录流程。结束保护后可以打开其他账号；启动器无法验证登录结果或拦截浏览器回调。",
                new[] { "继续保护", "结束保护" }, 0, 0);
            checking.Remove(account);
            if (choice == 1) {
                string failure = null;
                try { LoginProtection.Save(ProfileDeletion.Local, 0); } catch (Exception error) { failure = error.Message; }
                if (failure != null) Alert("无法结束登录保护", failure);
                else {
                    loginAccount = 0;
                    Diagnostics.Write("login_protection_end", "slot=" + account);
                    Message("已结束登录保护。只有确认登录完成、身份正确后，才应同时打开其他账号。", false);
                }
            }
            await ScanNow();
        }

        async Task Delete(int number) {
            if (deleting || updating) return;
            if (!await ScanNow()) { Alert("暂时不能删除", scanError); return; }
            string blocker = Core.DeleteBlocker(number, instances, IsBusy(number), loginAccount);
            if (blocker != null) { Alert("暂时不能删除", blocker); return; }
            deleting = true; checking.Add(number); Render();
            Message("正在检查账号 " + Two(number) + " 的目录和运行状态…", false);
            bool confirmed = false;
            try {
                string[] paths = await Task.Run(() => { ProfileDeletion.EnsureStopped(number); return ProfileDeletion.Prepare(number, Core.Root, ProfileDeletion.Local); });
                if (closed) return;
                if (paths.Length == 0) { DeletionJournal.Clear(number, ProfileDeletion.Local); incompleteDeletes.Remove(number); Message("账号 " + Two(number) + " 已没有本地数据。", false); return; }
                if (!ConfirmDelete(number, paths)) { Message("已取消删除，账号数据未改动。", false); return; }
                // 对话框期间状态可能变化：重新扫描进程并校验路径。
                checking.Remove(number);
                if (!await ScanNow()) throw new IOException("已取消删除：" + scanError);
                blocker = Core.DeleteBlocker(number, instances, IsBusy(number), loginAccount);
                if (blocker != null) throw new IOException("已取消删除：" + blocker);
                checking.Add(number); Render();
                confirmed = true;
                DeletionJournal.Begin(number, ProfileDeletion.Local);
                Message("正在将账号 " + Two(number) + " 的数据移入回收站…", false);
                var completion = new TaskCompletionSource<int>();
                var worker = new Thread(delegate() {
                    try { completion.SetResult(ProfileDeletion.Execute(number, Core.Root, ProfileDeletion.Local, paths, () => ProfileDeletion.EnsureStopped(number), RecycleBin.Move)); }
                    catch (Exception error) { completion.SetException(error); }
                });
                worker.SetApartmentState(ApartmentState.STA); worker.Start();
                await completion.Task;
                DeletionJournal.Clear(number, ProfileDeletion.Local);
                incompleteDeletes.Remove(number); errors.Remove(number); launched.Remove(number);
                Message("账号 " + Two(number) + " 本地数据已移入回收站。", false);
            } catch (Exception error) {
                Diagnostics.Error("delete_error", error);
                if (confirmed) incompleteDeletes.Add(number);
                Message(error.Message, true);
            } finally {
                deleting = false; checking.Remove(number);
            }
            if (!closed) await ScanNow();
        }
        bool ConfirmDelete(int number, string[] paths) {
            Window dialog = BuildDeleteDialog(number, paths);
            dialog.Owner = window;
            return dialog.ShowDialog() == true;
        }
        internal Window BuildDeleteDialog(int number, string[] paths) {
            var dialog = Dialog("删除账号 " + Two(number));
            var panel = (StackPanel)((ScrollViewer)dialog.Content).Content;
            panel.Children.Add(new TextBlock { Text = "删除账号 " + Two(number) + "？", FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = B("#C9604A") });
            panel.Children.Add(new TextBlock { Text = "将把以下目录移到 Windows 回收站，其中的登录状态、聊天缓存和 Claude Code 配置会一起移走。清空回收站前可以恢复。",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 10), Foreground = B("#4A433C") });
            panel.Children.Add(new TextBox { Text = String.Join(Environment.NewLine + Environment.NewLine, paths), IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 180, Padding = new Thickness(10), Background = B("#FAF6EF"), Foreground = B(Ink), BorderBrush = B("#E3D9CD") });
            panel.Children.Add(new TextBlock { Text = "这不会注销云端账号，也不会删除云端聊天记录。", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 16), Foreground = B("#4A433C") });
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "取消", IsCancel = true, IsDefault = true, Style = (Style)window.FindResource("Btn"), Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 12, 0) };
            var confirm = new Button { Content = "移到回收站", Style = (Style)window.FindResource("Danger"), Padding = new Thickness(18, 8, 18, 8) };
            AutomationProperties.SetAutomationId(confirm, "ConfirmDelete");
            confirm.Click += delegate { dialog.DialogResult = true; };
            actions.Children.Add(cancel); actions.Children.Add(confirm); panel.Children.Add(actions);
            dialog.Loaded += delegate { cancel.Focus(); };
            return dialog;
        }
        Window Dialog(string title) {
            var dialog = new Window { Title = title, Width = 520, SizeToContent = SizeToContent.Height, MaxHeight = Math.Max(420, SystemParameters.WorkArea.Height - 60),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                Background = B("#FFFCF7"), Foreground = B(Ink), FontFamily = window.FontFamily, FontSize = 14, Resources = window.Resources };
            dialog.LayoutUpdated += delegate { if(Appearance.Language==1) Appearance.TranslateTree(dialog); };
            dialog.Content = new ScrollViewer { Content = new StackPanel { Margin = new Thickness(26, 22, 26, 22) }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            return dialog;
        }
        // 返回按下的按钮序号；关闭窗口或 Esc 视为 cancelIndex。
        int Ask(string title, string detail, string[] buttons, int cancelIndex, int defaultIndex) {
            if (AskOverride != null) return AskOverride(title, detail, buttons, cancelIndex, defaultIndex);
            int result = cancelIndex;
            var dialog = BuildAsk(title, detail, buttons, cancelIndex, defaultIndex, index => result = index);
            // 主窗口隐藏在通知区域时（从托盘菜单操作），对话框居中置顶显示。
            if (window.IsLoaded && window.IsVisible) dialog.Owner = window; else { dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen; dialog.Topmost = true; }
            dialog.ShowDialog();
            return result;
        }
        // 只建窗口不显示，离屏预览也用它。
        internal Window BuildAsk(string title, string detail, string[] buttons, int cancelIndex, int defaultIndex, Action<int> chosen) {
            var dialog = Dialog(title);
            var panel = (StackPanel)((ScrollViewer)dialog.Content).Content;
            panel.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(new TextBlock { Text = detail ?? "", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 20), Foreground = B("#4A433C"), LineHeight = 21 });
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            for (int i = 0; i < buttons.Length; i++) {
                int index = i;
                var button = new Button { Content = buttons[i], Style = (Style)window.FindResource(i == defaultIndex && buttons.Length > 1 ? "Primary" : "Btn"),
                    Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(10, 0, 0, 0), IsCancel = i == cancelIndex, IsDefault = i == defaultIndex };
                button.Click += delegate { chosen(index); dialog.DialogResult = true; };
                actions.Children.Add(button);
                if (i == defaultIndex) dialog.Loaded += delegate { button.Focus(); };
            }
            panel.Children.Add(actions);
            return dialog;
        }
        void Alert(string title, string detail) { Ask(title, detail, new[] { "知道了" }, 0, 0); }

        // 正式运行：建立托盘图标与“再次打开时显示窗口”的信号，窗口隐藏后程序继续运行，直到“退出启动器”。
        public void Show() {
            CreateTray();
            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowSignalName);
            ThreadPool.RegisterWaitForSingleObject(signal, delegate { window.Dispatcher.BeginInvoke(new Action(ShowMain)); }, null, -1, false);
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            window.Show();
            Application.Current.Run();
            if (tray != null) tray.Dispose();
        }

        // 更新进度窗口：下载（真实进度）→ 校验 → 安装三步；下载期间可取消，关闭窗口视为取消。
        internal sealed class UpdateProgress {
            public Window Window; public TextBlock Source, Status, Detail; public ProgressBar Bar; public Button Cancel;
            public TextBlock[] Steps; public volatile bool Cancelled; public bool Finished; public Action OnCancel;
        }
        internal UpdateProgress BuildUpdateProgress(string version) {
            var progress = new UpdateProgress();
            var dialog = Dialog("更新启动器");
            dialog.Width = 460;
            var panel = (StackPanel)((ScrollViewer)dialog.Content).Content;
            panel.Children.Add(new TextBlock { Text = "正在更新到 " + version, FontSize = 18, FontWeight = FontWeights.SemiBold });
            panel.Children.Add(new TextBlock { Text = "当前版本 " + Updates.DisplayVersion + " · Claude 实例和账号数据不受影响", FontSize = 12, Foreground = B(Muted), Margin = new Thickness(0, 6, 0, 4) });
            progress.Source = new TextBlock { Text = " ", FontSize = 12, Foreground = B(Muted), Margin = new Thickness(0, 0, 0, 16) };
            panel.Children.Add(progress.Source);
            var steps = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            string[] names = { "1  下载", "2  校验", "3  安装" };
            progress.Steps = new TextBlock[names.Length];
            for (int i = 0; i < names.Length; i++) {
                if (i > 0) steps.Children.Add(new TextBlock { Text = "—", Foreground = B("#D9CFC3"), Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
                progress.Steps[i] = new TextBlock { Text = names[i], FontSize = 13, Foreground = B(Faint) };
                steps.Children.Add(new Border { Child = progress.Steps[i], CornerRadius = new CornerRadius(10), Background = B("#FAF6EF"), BorderBrush = B("#E8DFD3"), BorderThickness = new Thickness(1), Padding = new Thickness(10, 3, 10, 3) });
            }
            panel.Children.Add(steps);
            progress.Status = new TextBlock { Text = "正在准备…", TextWrapping = TextWrapping.Wrap, Foreground = B(Ink) };
            panel.Children.Add(progress.Status);
            progress.Bar = new ProgressBar { Height = 8, Minimum = 0, Maximum = 100, Margin = new Thickness(0, 10, 0, 6), Foreground = B(Brown), Background = B("#EEE8E0"), BorderThickness = new Thickness(0) };
            panel.Children.Add(progress.Bar);
            progress.Detail = new TextBlock { Text = " ", FontSize = 12, Foreground = B(Muted) };
            panel.Children.Add(progress.Detail);
            progress.Cancel = new Button { Content = "取消更新", Style = (Style)window.FindResource("Btn"), Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 18, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
            progress.Cancel.Click += delegate { progress.Cancelled = true; if (progress.OnCancel != null) progress.OnCancel(); };
            panel.Children.Add(progress.Cancel);
            dialog.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (progress.Finished) return;
                e.Cancel = true;
                if (progress.Cancel.IsEnabled) { progress.Cancelled = true; if (progress.OnCancel != null) dialog.Dispatcher.BeginInvoke(progress.OnCancel); }
            };
            progress.Window = dialog;
            SetUpdateStep(progress, 0);
            return progress;
        }
        static void SetUpdateStep(UpdateProgress progress, int active) {
            for (int i = 0; i < progress.Steps.Length; i++) {
                progress.Steps[i].Foreground = B(i < active ? "#3C8A68" : i == active ? "#9A6447" : Faint);
                progress.Steps[i].FontWeight = i == active ? FontWeights.SemiBold : FontWeights.Normal;
                var box = (Border)progress.Steps[i].Parent;
                box.Background = B(i == active ? "#F3E6DA" : i < active ? "#E3F3EA" : "#FAF6EF");
            }
        }
        static string Megabytes(long bytes) { return (bytes / 1048576.0).ToString("0.0") + " MB"; }
        static void CloseProgress(UpdateProgress progress) {
            if (progress == null || progress.Finished) return;
            progress.Finished = true; progress.Window.Close();
        }
        internal int BeginUpdateTask() { updating=true; return ++updateGeneration; }
        internal bool UpdateCurrent(int generation) { return !closed && generation==updateGeneration; }
        internal void CancelUpdateTask(int generation,UpdateProgress progress,object buttonContent) {
            if(!UpdateCurrent(generation)) return;
            progress.Cancelled=true; updateGeneration++; updating=false; CloseProgress(progress);
            window.IsEnabled=true; update.IsEnabled=true; update.Content=buttonContent; Render();
        }
        internal void DownloadProgress(int generation,UpdateProgress progress,int percent,long received,long total) {
            if(!UpdateCurrent(generation)||progress.Cancelled) return;
            progress.Bar.Value=percent; progress.Detail.Text=Megabytes(received)+" / "+Megabytes(total)+" · "+percent+"%";
        }
        internal void FinishUpdateTask(int generation,UpdateProgress progress,object buttonContent) {
            if(generation!=updateGeneration) return;
            updating=false;
            if(!closed) { CloseProgress(progress); window.IsEnabled=true; update.Content=buttonContent; update.IsEnabled=true; Render(); }
        }
        // SPEC 网络边界：只在已开启时检查本项目 GitHub Releases；失败时提供“前往 GitHub 下载”。
        async Task CheckUpdate(bool manual) {
            if (updating || closed) return;
            if (!settings.AllowUpdates) {
                if (manual) Alert("未开启检查更新", "请在系统设置中开启“允许检查 GitHub 更新”后再检查。未开启时启动器不会联网。");
                return;
            }
            if (manual && (deleting || pending.Count > 0 || checking.Count > 0)) { Message("请先等待当前操作完成。", true); return; }
            int generation = BeginUpdateTask();
            updating = true; update.IsEnabled = false; Render();
            object buttonContent = update.Content;
            if (manual) update.Content = "正在检查…";
            bool accepted = false;
            string failure = null;
            UpdateProgress progress = null;
            try {
                Release release;
                try { release = await Task.Run(() => Updates.Check(settings.AllowUpdates)); }
                catch (Exception error) { release = null; failure = error.Message; }
                if (closed || generation != updateGeneration) return;
                if (release != null) {
                    Diagnostics.Write("update_select", "version=" + release.version);
                    if (!Updates.IsNewer(release)) { if (manual) Alert("已是最新版本", "当前版本 " + Updates.DisplayVersion + "。"); return; }
                    if (!Updates.OsSupported(release.minimumOS, Environment.OSVersion.Version)) {
                        if (manual) Alert("新版本需要更高的系统版本", release.version + " 需要 Windows " + release.minimumOS + " 及以上。");
                        return;
                    }
                    if (deleting || pending.Count > 0 || checking.Count > 0) { Message("发现新版本 " + release.version + "，当前操作完成后可在系统设置中更新。", false); return; }
                    if (Ask("发现新版本 " + release.version, "当前版本 " + Updates.DisplayVersion + "。更新会先校验安装包，再关闭启动器、卸载旧版并安装新版，完成后重新打开；Claude 实例和账号数据不受影响。",
                        new[] { "稍后", "立即更新" }, 0, 1) != 1) return;
                    if (!settings.AllowUpdates) { Message("设置已更改，未开始更新。", true); return; }
                    accepted = true;
                    progress = BuildUpdateProgress(release.version);
                    progress.OnCancel = () => CancelUpdateTask(generation,progress,buttonContent);
                    progress.Window.Owner = window;
                    window.IsEnabled = false;
                    progress.Window.Show();
                    progress.Source.Text = "来源：GitHub";
                    progress.Status.Text = "正在从 GitHub 下载 " + release.file + "…";
                    progress.Detail.Text = "0.0 MB / " + Megabytes(release.size);
                    Message(progress.Status.Text, false);
                    var shown = progress; long total = release.size; int lastPercent = -1;
                    Action<long> report = received => {
                        int percent = (int)(received * 100 / Math.Max(1, total));
                        if (percent == lastPercent) return;
                        lastPercent = percent;
                        shown.Window.Dispatcher.BeginInvoke(new Action(() => {
                            DownloadProgress(generation,shown,percent,received,total);
                        }));
                    };
                    string setup = null;
                    bool allowed = settings.AllowUpdates;
                    try { setup = await Task.Run(() => Updates.Download(release, allowed, report, () => shown.Cancelled)); }
                    catch (OperationCanceledException) { if (generation != updateGeneration) return; CloseProgress(progress); Message("已取消更新，未做任何改动。", false); return; }
                    catch (Exception error) {
                        if (generation != updateGeneration) return;
                        if (progress.Cancelled) { CloseProgress(progress); Message("已取消更新，未做任何改动。", false); return; }
                        failure = error.Message;
                    }
                    if (closed || generation != updateGeneration) { if (setup != null) Updates.Discard(setup); return; }
                    if (setup != null) {
                        if (progress.Cancelled) { Updates.Discard(setup); CloseProgress(progress); Message("已取消更新，未做任何改动。", false); return; }
                        // 下载期间更新被关闭：安装前取消并清理临时文件，保留当前程序。
                        if (!settings.AllowUpdates) { Updates.Discard(setup); CloseProgress(progress); Message("设置在下载期间被更改，已取消更新并删除临时文件。", true); return; }
                        SetUpdateStep(progress, 1);
                        progress.Bar.IsIndeterminate = true;
                        progress.Status.Text = "正在校验安装包的签名与完整性…";
                        progress.Detail.Text = Megabytes(total) + " 已下载";
                        try { await Task.Run(() => Updates.ValidateSetup(setup, release)); }
                        catch (Exception error) { Updates.Discard(setup); if (generation != updateGeneration) return; Diagnostics.Error("update_setup_error", error); CloseProgress(progress); window.IsEnabled = true; Alert("无法安装更新", error.Message); return; }
                        if (closed || generation != updateGeneration || progress.Cancelled) { Updates.Discard(setup); return; }
                        SetUpdateStep(progress, 2);
                        progress.Bar.IsIndeterminate = false; progress.Bar.Value = 100;
                        progress.Status.Text = "校验通过。启动器即将关闭，由安装程序卸载旧版并安装新版，完成后会自动重新打开。";
                        progress.Detail.Text = "请稍候，不要手动打开启动器。";
                        Diagnostics.Write("update_handoff", "退出启动器，交由安装程序卸载旧版并安装新版");
                        await Task.Delay(TimeSpan.FromSeconds(2));
                        if (closed || generation != updateGeneration || progress.Cancelled) { Updates.Discard(setup); return; }
                        try { Updates.StartSetup(setup, release); } catch (Exception error) { Updates.Discard(setup); Alert("无法安装更新", error.Message); return; }
                        CloseProgress(progress);
                        ExitLauncher(); return;
                    }
                }
                CloseProgress(progress);
                window.IsEnabled = true;
                Diagnostics.Write("update_failed", failure);
                AddLog("检查更新失败：" + failure);
                if ((manual || accepted) && !closed &&
                    Ask("自动更新失败", "GitHub：" + failure + "\n\n可以前往 GitHub 手动下载最新版本。", new[] { "关闭", "前往 GitHub 下载" }, 0, 1) == 1) {
                    try { Process.Start(new ProcessStartInfo(Updates.ReleasesPage) { UseShellExecute = true }); }
                    catch (Exception error) { Message("无法打开浏览器：" + error.Message, true); }
                }
            } finally {
                FinishUpdateTask(generation,progress,buttonContent);
            }
        }

        const string Styles = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style x:Key='Btn' TargetType='Button'>
  <Setter Property='Foreground' Value='#2B2622'/><Setter Property='Background' Value='White'/>
  <Setter Property='BorderBrush' Value='#E3D9CD'/><Setter Property='BorderThickness' Value='1'/>
  <Setter Property='FontWeight' Value='Medium'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Padding' Value='10,4'/>
  <Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Tag'><Setter.Value><CornerRadius>12</CornerRadius></Setter.Value></Setter>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
   <Grid>
    <Border x:Name='Box' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='{TemplateBinding Tag}'/>
    <Border x:Name='Shade' Background='Black' Opacity='0' CornerRadius='{TemplateBinding Tag}'/>
    <Border x:Name='Focus' BorderBrush='#B9825F' BorderThickness='2' CornerRadius='{TemplateBinding Tag}' Visibility='Collapsed'/>
    <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='True'/>
   </Grid>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Shade' Property='Opacity' Value='0.04'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='Shade' Property='Opacity' Value='0.12'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Focus' Property='Visibility' Value='Visible'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'>
     <Setter TargetName='Box' Property='Background' Value='#EFE9E1'/><Setter TargetName='Box' Property='BorderBrush' Value='#EFE9E1'/>
     <Setter Property='Foreground' Value='#A59B90'/>
    </Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='InstanceCard' TargetType='Button' BasedOn='{StaticResource Btn}'>
  <Setter Property='Background' Value='#FFFFFF'/><Setter Property='BorderBrush' Value='#E2D9CE'/>
  <Setter Property='Padding' Value='0'/><Setter Property='HorizontalContentAlignment' Value='Left'/>
  <Setter Property='Tag'><Setter.Value><CornerRadius>14</CornerRadius></Setter.Value></Setter>
  <Style.Triggers>
   <Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='#F0E7DA'/><Setter Property='BorderBrush' Value='#BDA68F'/></Trigger>
   <Trigger Property='IsPressed' Value='True'><Setter Property='Background' Value='#E7DAC7'/></Trigger>
  </Style.Triggers>
 </Style>
 <Style x:Key='Primary' TargetType='Button' BasedOn='{StaticResource Btn}'>
  <Setter Property='Background' Value='#A8765A'/><Setter Property='Foreground' Value='White'/><Setter Property='BorderThickness' Value='0'/>
 </Style>
 <Style x:Key='Create' TargetType='Button' BasedOn='{StaticResource Btn}'><Setter Property='Foreground' Value='#9A6447'/></Style>
 <Style x:Key='Danger' TargetType='Button' BasedOn='{StaticResource Btn}'>
  <Setter Property='Background' Value='#C9604A'/><Setter Property='Foreground' Value='White'/><Setter Property='BorderThickness' Value='0'/>
 </Style>
 <Style x:Key='Pill' TargetType='Button' BasedOn='{StaticResource Primary}'>
  <Setter Property='Tag'><Setter.Value><CornerRadius>24</CornerRadius></Setter.Value></Setter>
 </Style>
 <Style x:Key='Icon' TargetType='Button' BasedOn='{StaticResource Btn}'>
  <Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='0'/>
  <Setter Property='Tag'><Setter.Value><CornerRadius>8</CornerRadius></Setter.Value></Setter>
 </Style>
 <Style x:Key='Nav' TargetType='Button' BasedOn='{StaticResource Icon}'>
  <Setter Property='HorizontalContentAlignment' Value='Left'/><Setter Property='Padding' Value='20,0,0,0'/>
  <Setter Property='Tag'><Setter.Value><CornerRadius>14</CornerRadius></Setter.Value></Setter>
 </Style>
 <Style x:Key='Pick' TargetType='ComboBox'>
  <Setter Property='Foreground' Value='#2B2622'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='ItemContainerStyle'><Setter.Value><Style TargetType='ComboBoxItem'>
   <Setter Property='Padding' Value='10,6'/><Setter Property='Cursor' Value='Hand'/>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
    <Border x:Name='Row' Background='Transparent' CornerRadius='6' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#F3E6DA'/></Trigger>
     <Trigger Property='IsSelected' Value='True'><Setter Property='Foreground' Value='#9A6447'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate></Setter.Value></Setter>
  </Style></Setter.Value></Setter>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'>
   <Grid>
    <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
     <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
      <Border x:Name='Box' Background='#F7FFFDFA' BorderBrush='#E3D9CD' BorderThickness='1' CornerRadius='10'>
       <TextBlock Text='&#xE70D;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10' Foreground='#6E655C' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,12,0'/>
      </Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#D2C3B2'/></Trigger></ControlTemplate.Triggers>
     </ControlTemplate></ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='{TemplateBinding Padding}' VerticalAlignment='Center' HorizontalAlignment='Left'/>
    <Border x:Name='Focus' BorderBrush='#B9825F' BorderThickness='2' CornerRadius='10' IsHitTestVisible='False' Visibility='Collapsed'/>
    <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
     <Border Background='#FFFCF7' BorderBrush='#E3D9CD' BorderThickness='1' CornerRadius='8' Margin='0,4,0,0' Padding='4' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'>
      <ScrollViewer MaxHeight='300' VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer>
     </Border>
    </Popup>
   </Grid>
   <ControlTemplate.Triggers>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Focus' Property='Visibility' Value='Visible'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Switch' TargetType='CheckBox'>
  <Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
   <Grid Background='Transparent'>
    <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
    <ContentPresenter VerticalAlignment='Top'/>
    <Border x:Name='Track' Grid.Column='1' Width='40' Height='20' CornerRadius='10' Background='#E6DED4' BorderBrush='#9A6447' BorderThickness='0' VerticalAlignment='Top' Margin='0,2,0,0'>
     <Ellipse x:Name='Knob' Width='16' Height='16' Fill='White' Margin='2,0' HorizontalAlignment='Left' VerticalAlignment='Center'/>
    </Border>
   </Grid>
   <ControlTemplate.Triggers>
    <Trigger Property='IsChecked' Value='True'><Setter TargetName='Track' Property='Background' Value='#A8765A'/><Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Track' Property='BorderThickness' Value='2'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
</ResourceDictionary>";
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClaudeLauncher {
    internal sealed class PrivacyView : DockPanel {
        internal readonly Button Refresh;
        PrivacyEvidence displayedSession;
        System.Collections.Generic.List<PrivacyItem> result;
        bool dark;
        readonly TextBlock summary = Label("",14,"#6E655C");
        readonly TextBlock scope = Label("",13,"#6E655C");
        readonly StackPanel rows = new StackPanel();
        readonly ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto };

        static TextBlock Label(string text, double size, string color) {
            return new TextBlock { Text=Appearance.Text(text), FontSize=size, Foreground=Appearance.Brush(color),
                TextWrapping=TextWrapping.Wrap, VerticalAlignment=VerticalAlignment.Center };
        }
        internal PrivacyView(Button refresh, bool embedded=false) {
            Margin=new Thickness(24,20,24,18);
            Refresh=refresh;
            AutomationProperties.SetAutomationId(Refresh,embedded?"PrivacyCheck":"RefreshPrivacy");
            if (!embedded) {
                Refresh.Width=116; Refresh.Height=38;
                var head=new DockPanel { Margin=new Thickness(0,0,0,8) };
                SetDock(head,Dock.Top); Children.Add(head);
                SetDock(Refresh,Dock.Right); head.Children.Add(Refresh);
                var title=Label("网络隐私检测",23,"#2B2622"); title.FontWeight=FontWeights.Bold;
                head.Children.Add(title);
            }
            SetDock(summary,Dock.Top); Children.Add(summary);
            summary.Margin=new Thickness(0,0,0,4);
            AutomationProperties.SetAutomationId(summary,"PrivacySummary");
            SetDock(scope,Dock.Top); Children.Add(scope);
            scope.Margin=new Thickness(0,0,0,14);
            var footer=Label("本次检测只读本机，不联网、不保存、不阻断。配置和端口线索不能证明泄露。",13,"#6E655C");
            footer.Margin=new Thickness(0,14,0,0); SetDock(footer,Dock.Bottom); Children.Add(footer);
            scroll.Content=rows; Children.Add(scroll);
            if (embedded) ShowOverview();
        }
        void SetAction(string text) {
            Refresh.Content=Appearance.Text(text);
            AutomationProperties.SetName(Refresh,(string)Refresh.Content);
        }
        void ShowOverview() {
            displayedSession=null;
            result=null;
            SetAction("开始检测");
            summary.Text=Appearance.Text("检测范围");
            summary.FontWeight=FontWeights.SemiBold; summary.FontSize=18;
            scope.Text=Appearance.Text("点「开始检测」查看本机快照。无需启动 Claude 或开启网络记录。");
            rows.Children.Clear();
            AddScope("\uE774","DNS 解析","检查活动网卡的 DNS 配置，提示多网卡和隧道外的解析风险。");
            AddScope("\uE968","IPv6 与路由","区分本地地址与公网范围地址，查看 IPv4 和 IPv6 的默认路由。");
            AddScope("\uE839","系统代理与端口","检查代理例外、PAC 配置和本机端口，识别代理未监听或监听范围过宽。");
            AddScope("\uE77B","账号连接与出口","有手动记录时，按账号核对直连、代理失败和出口变化。缺少证据时显示未知。");
            scroll.ScrollToTop();
        }
        void AddScope(string icon, string title, string detail) {
            var row=new DockPanel { MinHeight=89 };
            var glyph=Label(icon,21,"#735438");
            glyph.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
            glyph.HorizontalAlignment=HorizontalAlignment.Center;
            var badge=new Border { Width=44,Height=44,CornerRadius=new CornerRadius(12),Background=Appearance.Brush("#EADAC7"),
                Margin=new Thickness(16,0,16,0),VerticalAlignment=VerticalAlignment.Center,Child=glyph };
            SetDock(badge,Dock.Left); row.Children.Add(badge);
            var body=new StackPanel { Margin=new Thickness(0,10,14,10),VerticalAlignment=VerticalAlignment.Center };
            var heading=Label(title,16,"#2B2622"); heading.FontWeight=FontWeights.SemiBold;
            heading.Margin=new Thickness(0,0,0,5);
            body.Children.Add(heading); body.Children.Add(Label(detail,14,"#6E655C")); row.Children.Add(body);
            rows.Children.Add(new Border { CornerRadius=new CornerRadius(12),Background=Appearance.Brush("#FAF6F0"),
                BorderBrush=Appearance.Brush("#EBDFD2"),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,8),Child=row });
        }
        internal void ClearPreviousSession(PrivacyEvidence current) {
            if (displayedSession!=null && displayedSession!=current) ShowOverview();
        }
        internal void BeginRead() {
            displayedSession=null;
            result=null;
            Refresh.IsEnabled=false; rows.Children.Clear(); scope.Text="";
            summary.Text=Appearance.Text("正在读取本机网络配置…");
        }
        internal void Display(PrivacySnapshot snapshot, PrivacyEvidence evidence, bool recording) {
            displayedSession=evidence;
            SetAction("重新检测");
            summary.FontSize=14; summary.FontWeight=FontWeights.SemiBold;
            var items=PrivacyItem.Report(snapshot,evidence,recording);
            scope.Text=Appearance.Text(evidence==null?"仅本机配置 · 未读取账号连接":recording?
                "本机配置 + 本轮记录 · 仅显示检测时已收到的线索":"本机配置 + 上一轮记录 · 记录已停止");
            if (evidence!=null && evidence.Gap) scope.Text+=" · "+Appearance.Text("记录缺口");
            if (evidence==null || !evidence.HasExit) scope.Text+=" · "+Appearance.Text("公网出口未知");
            summary.Text=String.Format(Appearance.Text("{0} 快照    风险 {1}    需核对 {2}    已观察 {3}    未知 {4}"),
                DateTime.Now.ToString("HH:mm:ss"),items.Count(i=>i.Level==PrivacyItem.Risk),items.Count(i=>i.Level==PrivacyItem.Review),
                items.Count(i=>i.Level==PrivacyItem.Fact),items.Count(i=>i.Level==PrivacyItem.Unknown));
            result=items;
            RenderItems();
            scroll.ScrollToTop(); Refresh.IsEnabled=true;
        }
        internal void RefreshTheme() {
            if (result!=null && dark!=Appearance.Dark) RenderItems();
        }
        void RenderItems() {
            rows.Children.Clear();
            dark=Appearance.Dark;
            var background=dark?new SolidColorBrush(Color.FromRgb(53,46,41)):Appearance.Brush("#FAF6F0");
            foreach (var item in result) {
                string accent = item.Level==PrivacyItem.Risk?"#B23525":item.Level==PrivacyItem.Review?"#925510":
                    item.Level==PrivacyItem.Fact?"#2D676C":"#6E655C";
                if (dark) accent=item.Level==PrivacyItem.Risk?"#FFAC9A":item.Level==PrivacyItem.Review?"#FFC887":
                    item.Level==PrivacyItem.Fact?"#96D6D8":"#C5B6A5";
                var line=new DockPanel();
                // These are theme-specific colors. Do not darken them a second time.
                var status=new TextBlock { Text=Appearance.Text(item.Level), FontSize=13, TextWrapping=TextWrapping.Wrap,
                    Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(accent)) };
                status.Width=Appearance.Language==1?88:68; status.FontWeight=FontWeights.SemiBold;
                status.VerticalAlignment=VerticalAlignment.Top; status.Margin=new Thickness(0,2,0,0);
                SetDock(status,Dock.Left); line.Children.Add(status);
                var body=new StackPanel(); line.Children.Add(body);
                var title=Label(item.Title,15,"#2B2622"); title.FontWeight=FontWeights.SemiBold;
                body.Children.Add(title);
                var detail=Label(item.Detail,13,"#6E655C"); detail.Margin=new Thickness(0,3,0,0);
                body.Children.Add(detail);
                rows.Children.Add(new Border { Background=background, CornerRadius=new CornerRadius(10),
                    Margin=new Thickness(0,0,8,6), Padding=new Thickness(14,11,14,11), Child=line });
            }
        }
    }
}

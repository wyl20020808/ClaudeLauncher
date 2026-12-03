using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ClaudeLauncher {
    // The observer receives confirmed process identities and has no launcher commands.
    internal sealed class NetworkMonitorWindow : Window {
        readonly Func<IEnumerable<Instance>> instances;
        readonly Action<int, string, bool> notify;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 12 * 1024 * 1024 };
        readonly DispatcherTimer identities = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        readonly TextBox source = new TextBox(), ingress = new TextBox(), nodes = new TextBox();
        readonly TextBox trace = new TextBox(), iface = new TextBox(), gateway = new TextBox();
        readonly TextBox timeline = ReadBox(), report = ReadBox();
        readonly ComboBox runs = new ComboBox { MinWidth=200,MaxWidth=560 };
        readonly StackPanel runRow = new StackPanel { Orientation=Orientation.Horizontal,Visibility=Visibility.Collapsed };
        readonly TextBlock state = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
        readonly TextBlock coverageGap = new TextBlock { TextWrapping=TextWrapping.Wrap, Visibility=Visibility.Collapsed };
        readonly TextBlock clock = new TextBlock { TextWrapping = TextWrapping.Wrap };
        readonly string inputsPath;
        readonly string recordBase;
        internal static string RecordBaseOverride;
        string sessionWriteId, reportWriteId;
        bool sessionGranted, reportGranted;
        readonly ComboBox account = new ComboBox(), hours = new ComboBox();
        readonly TabControl tabs = new TabControl();
        readonly Button start, stop, mark, save, browse;
        string reportLog;
        int reportRequest, session;
        DateTimeOffset lastValid;
        Process worker;
        RestrictedObserverProcess restrictedWorker;
        CommandPipe input;
        Microsoft.Win32.PowerModeChangedEventHandler power;
        bool active, disposed, automatic, starting, stopping, restartAfterStop;
        long[] elapsed = new long[11];
        long monitorMs;
        internal bool Recording { get { return active; } }
        internal int LaunchSession { get { return active && !stopping && !disposed ? session : -1; } }
        internal string Status { get { return coverageGap.Visibility==Visibility.Visible ? state.Text+" · "+coverageGap.Text : state.Text; } }
        internal event Action RecordingStateChanged;

        // The WPF dispatcher only enqueues. One writer preserves ordering, including stop before EOF.
        internal sealed class CommandPipe {
            internal const int Capacity=32;
            readonly BlockingCollection<string> queue=new BlockingCollection<string>(Capacity);
            readonly Task writer;
            volatile bool discard;
            internal CommandPipe(TextWriter destination,Action broken) {
                writer=Task.Factory.StartNew(delegate {
                    try {
                        using(destination)foreach(string line in queue.GetConsumingEnumerable()) {
                            if(discard)break;
                            destination.WriteLine(line);
                        }
                    } catch(IOException) { broken(); } catch(ObjectDisposedException) { broken(); }
                },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
            }
            internal bool TrySend(string line) { return line.Length<=65536 && queue.TryAdd(line); }
            internal void Close(bool abort) { discard=abort;queue.CompleteAdding(); }
            internal bool Finished(int timeout) { return writer.Wait(timeout); }
        }

        static TextBox ReadBox() {
            return new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(8) };
        }
        public NetworkMonitorWindow(Window parent, Func<IEnumerable<Instance>> instances, Action<int,string,bool> notify, string inputsPath=null) {
            this.instances = instances; this.notify = notify;
            this.inputsPath=inputsPath;
            recordBase=RecordBaseOverride ?? KnownFolderPaths.Get(Environment.SpecialFolder.LocalApplicationData);
            Title = "Claude Master · " + Appearance.Text("网络记录"); Width = 760; Height = 650;
            MinWidth = 560; MinHeight = 490; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = parent.FontFamily; FontSize = 14; Icon = parent.Icon;
            var layout = new DockPanel { Margin = new Thickness(18) }; Content = layout;
            var form = new StackPanel(); DockPanel.SetDock(form, Dock.Top); layout.Children.Add(form);
            var logRow=new DockPanel(); form.Children.Add(logRow);
            browse=AddButton(logRow,"选择 Clash 日志…",delegate {
                var picker=new Microsoft.Win32.OpenFileDialog { Filter="Clash / Mihomo (*.log;*.jsonl)|*.log;*.jsonl",CheckFileExists=true };
                if(picker.ShowDialog(this)==true){
                    if(active)Preview(picker.FileName);else source.Text=picker.FileName;
                }
            });
            DockPanel.SetDock(browse,Dock.Right);
            var logField=new StackPanel(); logRow.Children.Add(logField); AddField(logField, "本地代理日志（可选，Mihomo）", source);
            AddField(form, "指定显式入口（可选，如 127.0.0.1:7890，TUN 留空）", ingress);
            nodes.AcceptsReturn = true; nodes.MinLines = 2; nodes.MaxLines = 4;
            AddField(form, "美国代理清单（每行 US=节点名，可选 US-IP=已核实的出口IP）", nodes);
            var evidence = new StackPanel();
            AddField(evidence, "正在追加的本机 pcapng 路径", trace);
            AddField(evidence, "记录中的出接口名称", iface);
            AddField(evidence, "末跳网关的本机 conntrack 日志路径", gateway);
            form.Children.Add(new Expander { Header=Appearance.Text("已有网卡或末跳记录（可选）"), Content=evidence });
            var actions = new WrapPanel(); form.Children.Add(actions);
            start = AddButton(actions, "开始记录", delegate { StartRecording(false); });
            stop = AddButton(actions, "停止记录", Pause);
            form.Children.Add(state); AutomationProperties.SetName(state, "网络记录状态");
            form.Children.Add(coverageGap); AutomationProperties.SetName(coverageGap,"当前监测缺口");
            form.Children.Add(clock); AutomationProperties.SetName(clock, "本次监测计时");
            var footer = new WrapPanel { Margin = new Thickness(0,10,0,0) }; DockPanel.SetDock(footer,Dock.Bottom); layout.Children.Add(footer);
            SetChoice(footer, account, "账号", new[] { "全部账号" }.Concat(Enumerable.Range(1,10).Select(n => "账号 " + n.ToString("00"))));
            SetChoice(footer, hours, "报告时段", new[] { "最近 1 小时", "最近 24 小时", "最近 7 天" }); hours.SelectedIndex = 1;
            mark = AddButton(footer, "标记收到停用通知", delegate { Send(new { op="mark", account=account.SelectedIndex }); });
            AddButton(footer, "预览报告", delegate { Preview(source.Text); });
            save = AddButton(footer, "保存脱敏报告", delegate { SendRange("export"); }); save.IsEnabled = false;
            account.SelectionChanged += delegate { InvalidateReport(); ShowTime(); };
            hours.SelectionChanged += delegate { InvalidateReport(); };
            source.TextChanged += delegate { InvalidateReport(); };
            nodes.TextChanged += delegate { InvalidateReport(); };
            tabs.Items.Add(new TabItem { Header = Appearance.Text("实时记录"), Content = timeline });
            var preview=new DockPanel();
            runRow.Children.Add(new Label { Content=Appearance.Text("定位运行"),Target=runs });
            AutomationProperties.SetName(runs,"定位运行");runRow.Children.Add(runs);
            DockPanel.SetDock(runRow,Dock.Top);preview.Children.Add(runRow);preview.Children.Add(report);
            runs.SelectionChanged+=delegate {
                var item=runs.SelectedItem as ComboBoxItem;
                if(item==null)return;
                int offset=(int)item.Tag;
                report.Select(offset,0);
                if(report.IsLoaded && report.LineCount>0) {
                    int line=report.GetLineIndexFromCharacterIndex(offset);
                    if(line>=0)report.ScrollToLine(line);
                }
            };
            tabs.Items.Add(new TabItem { Header = Appearance.Text("报告预览"), Content = preview }); tabs.SelectedIndex = 0; layout.Children.Add(tabs);
            AutomationProperties.SetName(timeline, "实时网络记录"); AutomationProperties.SetName(report, "脱敏报告预览");
            identities.Tick += delegate { if (active) SendRoots(); };
            Closing += delegate(object sender,System.ComponentModel.CancelEventArgs e) {
                if((active || starting || automatic) && !disposed){e.Cancel=true;Hide();Owner=null;}
            };
            Closed += delegate { disposed = true; identities.Stop(); StopPowerEvents(); Disconnect(); };
            ShowTime();
            SetState(false, "尚未记录。");
        }
        internal void Present(Window parent) {
            if(parent.IsLoaded && parent.IsVisible) Owner=parent;
            Show(); Activate();
        }
        internal void Finish() { StopRecording("quit"); disposed=true; Close(); }
        TextBox[] Inputs() { return new[]{source,ingress,nodes,trace,iface,gateway}; }
        void RememberInputs() {
            if(inputsPath==null)return;
            try {
                var values=Inputs().Select(box=>box.Text).ToArray();
                var saved=json.Serialize(values);
                if(File.Exists(inputsPath) ? LocalFiles.Read(inputsPath,65536)==saved : values.All(String.IsNullOrEmpty))return;
                LauncherSettings.WriteAtomic(inputsPath,saved);
            }
            catch(Exception){Warn("本次记录已开始，未能保存下次使用的日志设置。");}
        }
        void LoadInputs() {
            if(inputsPath==null || !File.Exists(inputsPath) || Inputs().Any(box=>box.Text.Length>0))return;
            try {
                string[] values=json.Deserialize<string[]>(LocalFiles.Read(inputsPath,65536));
                var fields=Inputs();
                if(values==null || values.Length!=fields.Length || values.Any(s=>s==null))throw new InvalidDataException();
                for(int i=0;i<fields.Length;i++)fields[i].Text=values[i];
            } catch(Exception){Warn("上次的日志设置不可读，本次只用系统证据。");}
        }
        internal void SetAutomatic(bool on) {
            if(automatic==on)return;
            automatic=on;
            if(!on){StopRecording("disabled");return;}
            if(stopping){restartAfterStop=true;return;}
            if(active){RememberInputs();return;}
            if(!starting){LoadInputs();StartRecording(true);}
        }
        internal void Pause() { StopRecording("pause"); }
        void StopRecording(string reason) {
            restartAfterStop=false;
            sessionWriteId=null;
            if((active||starting) && !stopping){
                stopping=true;stop.IsEnabled=false;Send(new {op="stop",reason});
                ConfirmStop(worker,session);
            }
        }
        void ConfirmStop(Process child,int recording) {
            if(child==null)return;
            var deadline=new DispatcherTimer { Interval=TimeSpan.FromSeconds(3) };
            deadline.Tick+=delegate {
                deadline.Stop();
                if(child==worker && session==recording && stopping && !disposed) {
                    Disconnect(true); Failure("采集器没有确认停止，记录通道已关闭。");
                }
            };
            deadline.Start();
        }
        void StartRecording(bool fromSetting) {
            if(active || starting || stopping || !EnsureWorker())return;
            starting=true; session++; lastValid=DateTimeOffset.MinValue;
            sessionWriteId=Guid.NewGuid().ToString("D");
            sessionGranted=false;
            SetState(false,"正在开启记录…"); start.IsEnabled=false; SendRoots();
            using(var master=Process.GetCurrentProcess())
                Send(new { op="start", writeId=sessionWriteId, automatic=fromSetting, masterBornMs=new DateTimeOffset(master.StartTime).ToUnixTimeMilliseconds(),
                    log=source.Text, ingress=ingress.Text, nodes=nodes.Text, trace=trace.Text, @interface=iface.Text, gateway=gateway.Text });
        }
        void ShowTime() {
            int n=Math.Max(0,account.SelectedIndex);
            clock.Text=Appearance.Text("本次有效监测")+" "+Duration(monitorMs)+"　"+Appearance.Text(n==0?"至少一个实例受监测":"所选实例受监测")+" "+Duration(elapsed[n]);
        }
        static string Duration(long ms) {
            long s=ms/1000; return String.Format("{0:00}:{1:00}:{2:00}",s/3600,s/60%60,s%60);
        }
        void Warn(string message){state.Text=Appearance.Text(message);if(RecordingStateChanged!=null)RecordingStateChanged();if(automatic)notify(0,state.Text,true);}
        string Interruption(string message) {
            return message+" · "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")+
                (lastValid==DateTimeOffset.MinValue ? " · 本次尚无有效采样凭据" : " · 最后有效采样 "+lastValid.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz"));
        }
        void Failure(string message){sessionWriteId=reportWriteId=null;starting=stopping=restartAfterStop=false;message=Interruption(message);SetState(false,message);Warn(message);}
        static void AddField(Panel panel,string label,TextBox box) {
            label=Appearance.Text(label);
            var text = new Label { Content = label, Target = box, Padding = new Thickness(0,3,0,3) }; panel.Children.Add(text);
            AutomationProperties.SetName(box,label); box.Margin = new Thickness(0,0,0,5); panel.Children.Add(box);
        }
        static Button AddButton(Panel panel,string label,Action click) {
            var b = new Button { Content = Appearance.Text(label), MinHeight = 32, Padding = new Thickness(10,3,10,3), Margin = new Thickness(0,2,6,2) };
            b.Click += delegate { click(); }; panel.Children.Add(b); return b;
        }
        static void SetChoice(Panel panel,ComboBox box,string name,IEnumerable<string> options) {
            foreach (var option in options) box.Items.Add(Appearance.Text(option));
            box.SelectedIndex=0; box.MinHeight=30; box.VerticalContentAlignment=VerticalAlignment.Center; box.Margin=new Thickness(0,2,6,2);
            AutomationProperties.SetName(box,name);panel.Children.Add(box);
        }
        void SetState(bool on,string message) {
            active=on; start.IsEnabled=!on && !starting; stop.IsEnabled=on && !stopping; mark.IsEnabled=on;
            if(!on){coverageGap.Text="";coverageGap.Visibility=Visibility.Collapsed;}
            source.IsEnabled=ingress.IsEnabled=nodes.IsEnabled=!on && !starting;
            browse.IsEnabled=!starting;
            browse.Content=Appearance.Text(on?"核对其他 Clash 日志…":"选择 Clash 日志…");
            trace.IsEnabled=iface.IsEnabled=gateway.IsEnabled=!on && !starting;
            state.Text=Appearance.Text(message);
            if(on) { identities.Start();ListenPowerEvents(); }
            else { identities.Stop();StopPowerEvents(); }
            if(RecordingStateChanged!=null)RecordingStateChanged();
        }
        void ListenPowerEvents() {
            if(power!=null)return;
            int recording=session;
            power=delegate(object sender,Microsoft.Win32.PowerModeChangedEventArgs e) {
                var time=DateTimeOffset.UtcNow;
                if(e.Mode!=Microsoft.Win32.PowerModes.Suspend && e.Mode!=Microsoft.Win32.PowerModes.Resume)return;
                Dispatcher.BeginInvoke(new Action(()=>PowerEvent(recording,e.Mode,time)));
            };
            try { Microsoft.Win32.SystemEvents.PowerModeChanged+=power; }
            catch(InvalidOperationException) { power=null;state.Text+=" · 系统休眠通知不可用"; }
            catch(System.Runtime.InteropServices.ExternalException) { power=null;state.Text+=" · 系统休眠通知不可用"; }
        }
        internal void PowerEvent(int recording,Microsoft.Win32.PowerModes mode,DateTimeOffset time) {
            if(LaunchSession!=recording || recording<0)return;
            if(mode!=Microsoft.Win32.PowerModes.Suspend && mode!=Microsoft.Win32.PowerModes.Resume)return;
            Send(new { op="power",stage=mode==Microsoft.Win32.PowerModes.Suspend?"suspend":"resume",asOfMs=time.ToUnixTimeMilliseconds() });
        }
        void StopPowerEvents() {
            if(power!=null){Microsoft.Win32.SystemEvents.PowerModeChanged-=power;power=null;}
        }
        void ChannelEnded(Process process) {
            if(disposed || worker!=process)return;
            string reason="监测进程通道已关闭，原因未知";
            try {
                if(process.HasExited)reason="监测进程已结束，Windows 退出码 0x"+process.ExitCode.ToString("X8");
            } catch(InvalidOperationException) { } catch(System.ComponentModel.Win32Exception) { }
            Disconnect(true);Failure(reason+"，后续时段未记录。");
        }
        bool EnsureWorker() {
            if (worker!=null) return true;
            try {
                string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClaudeNetworkObserver.exe");
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var digest=Assembly.GetExecutingAssembly().GetManifestResourceStream("ClaudeMaster.ObserverHash"))
                using(var hash=SHA256.Create()) {
                    if(digest==null) throw new System.Security.Cryptography.CryptographicException();
                    using(var reader=new StreamReader(digest)) {
                        string expected=reader.ReadToEnd().Trim();
                        if(!String.Equals(expected,BitConverter.ToString(hash.ComputeHash(file)).Replace("-",""),StringComparison.OrdinalIgnoreCase)) throw new System.Security.Cryptography.CryptographicException();
                    }
                    var child=RestrictedObserverProcess.Start(path,recordBase);
                    restrictedWorker=child;var p=worker=child.Process;
                    input=new CommandPipe(child.Input,()=>Dispatcher.BeginInvoke(new Action(()=>ChannelEnded(p))));
                    Task.Factory.StartNew(delegate {
                        try {
                            string line;
                            while((line=child.Output.ReadLine())!=null) {
                                string reply=line;
                                Dispatcher.BeginInvoke(new Action(delegate { if(!disposed && worker==p)Receive(reply); }));
                            }
                        } catch(IOException) { } catch(ObjectDisposedException) { }
                        Dispatcher.BeginInvoke(new Action(()=>ChannelEnded(p)));
                    },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
                }
                return true;
            } catch(CryptographicException) {
                Disconnect(true);Failure("采集器文件摘要校验失败，后续时段未记录。记录及预览暂不可用。");
            } catch(System.ComponentModel.Win32Exception e) {
                Disconnect(true);Failure("无法以受限权限启动采集器（Windows 错误 "+e.NativeErrorCode+"），后续时段未记录。记录及预览暂不可用。");
            } catch {
                Disconnect(true);Failure("未能打开或初始化监测组件，原因未知，后续时段未记录。记录及预览暂不可用。");
            }
            return false;
        }
        void Disconnect(bool abort=false) {
            var child=worker;worker=null;
            var restricted=restrictedWorker;restrictedWorker=null;
            var pipe=input;input=null;
            if(pipe!=null)pipe.Close(abort);
            if(child==null)return;
            // Only the Process object returned by our own hash-checked observer launch reaches this thread.
            // Retain its original handle. Never reopen a process by PID to terminate it.
            new Thread(new ThreadStart(delegate {
                try {
                    if(abort || pipe==null || !pipe.Finished(2000) || !child.WaitForExit(2000))
                        restricted.Terminate();
                } catch(InvalidOperationException) { } catch(System.ComponentModel.Win32Exception) { }
                finally {restricted.Dispose();}
            })) { Name="Claude Master observer shutdown" }.Start();
        }
        void Send(object value) {
            if(input==null)return;
            try { if(input.TrySend(json.Serialize(value)))return; }
            catch(InvalidOperationException) { }
            Disconnect(true);Failure("采集器未能及时接收命令，或命令超过容量，本次通道已关闭。");
        }
        internal Action<string,Instance,DateTimeOffset> LaunchEvents(int number, string entryPoint) {
            if(!active || disposed || stopping)return null;
            int recording=session;
            string attempt=Guid.NewGuid().ToString("D");
            return delegate(string stage, Instance instance,DateTimeOffset time) {
                if(!active || disposed || stopping || recording!=session)return;
                Send(new { op="launch", stage, attempt, account=number, entryPoint,
                    asOfMs=time.ToUnixTimeMilliseconds(), pid=instance==null?0:instance.ProcessId,
                    born=instance==null || instance.Started==DateTime.MinValue?0:new DateTimeOffset(instance.Started).ToUnixTimeMilliseconds() });
            };
        }
        void InvalidateReport() {reportWriteId=null;reportRequest++;save.IsEnabled=false;runs.Items.Clear();runRow.Visibility=Visibility.Collapsed;}
        void DisplayReport(string text) {
            report.Text=text;tabs.SelectedIndex=1;save.IsEnabled=text.StartsWith("Claude Master");
            runs.Items.Clear();
            foreach(System.Text.RegularExpressions.Match heading in System.Text.RegularExpressions.Regex.Matches(report.Text,
                @"(?m)^账号 [0-9]{2} · 本次运行 PID [0-9]+ · 系统创建 [^\r\n]+?(?= · 最后一次看见)"))
                runs.Items.Add(new ComboBoxItem { Content=heading.Value,Tag=heading.Index });
            runRow.Visibility=runs.Items.Count==0?Visibility.Collapsed:Visibility.Visible;
        }
        internal void Preview(string path) {
            if(!EnsureWorker())return;
            InvalidateReport();reportLog=path;SendRange("preview");
        }
        void SendRange(string op){
            string id=null;
            if(op=="export"){
                if(!save.IsEnabled || reportWriteId!=null || worker==null)return;
                reportWriteId=id=Guid.NewGuid().ToString("D");
                reportGranted=false;
            }
            Send(new { op=op, writeId=id, request=reportRequest, log=reportLog, nodes=nodes.Text, account=account.SelectedIndex, hours=new[]{1,24,168}[hours.SelectedIndex] });
        }
        void GrantRecordFile(Dictionary<string,object> reply) {
            object scopeValue,idValue;
            if(!reply.TryGetValue("scope",out scopeValue) || !reply.TryGetValue("writeId",out idValue))return;
            string scope=scopeValue as string,id=idValue as string;
            if(String.IsNullOrEmpty(id) || restrictedWorker==null)return;
            bool sessionFile=scope=="session" && starting && !stopping && id==sessionWriteId;
            bool reportFile=scope=="report" && save.IsEnabled && id==reportWriteId;
            if(!sessionFile && !reportFile){
                Guid ignored;
                if((scope=="session" || scope=="report") && Guid.TryParseExact(id,"D",out ignored))
                    Send(new {op="write_file",scope=scope,writeId=id,fileHandle=0,failure="cancelled"});
                return;
            }
            if(sessionFile){if(sessionGranted)return;sessionGranted=true;}
            else {if(reportGranted)return;reportGranted=true;}
            string name=null, failure=null;
            long handle=0;
            try {
                using(var file=ObserverRecordFile.Create(recordBase,sessionFile,out name))
                    handle=restrictedWorker.DuplicateAppendHandle(file);
            } catch(UnauthorizedAccessException) { failure="denied"; }
              catch(System.ComponentModel.Win32Exception e) { failure=e.NativeErrorCode==5?"denied":"io"; }
              catch(InvalidDataException) { failure="unsafe"; }
              catch(IOException) { failure="io"; }
            Send(new { op="write_file", scope=scope, writeId=id, fileName=handle==0?null:name, fileHandle=handle, failure=failure });
        }
        void SendRoots() {
            var list=instances();
            var confirmed=(list??Enumerable.Empty<Instance>()).Where(x=>x.Number>=1&&x.Number<=10)
                .GroupBy(x=>x.Number).Where(g=>g.Count()==1).Select(g=>g.First()).Where(x=>x.KnownDesktop && x.Started!=DateTime.MinValue).ToArray();
            var values=confirmed.Select(x=>new {account=x.Number,pid=x.ProcessId,
                    image=x.Executable, born=(x.Started.ToUniversalTime().Ticks-621355968000000000L)/TimeSpan.TicksPerMillisecond}).ToArray();
            var children=confirmed.Where(x=>x.MonitorChildren!=null).SelectMany(x=>x.MonitorChildren)
                .Select(x=>new { pid=x.Pid,parent=x.Parent,born=new DateTimeOffset(x.Started).ToUnixTimeMilliseconds() }).ToArray();
            Send(new { op="roots", asOfMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), healthy=list!=null, roots=values,
                candidates=children,candidatePartial=list==null || confirmed.Any(x=>!x.ChildScanComplete) });
        }
        void Receive(string line) {
            Dictionary<string,object> d;
            try { d=json.Deserialize<Dictionary<string,object>>(line); } catch { state.Text="有一条监测消息无法读取。";return; }
            if(d==null || !d.ContainsKey("type") || !d.ContainsKey("text"))return;
            if(d.ContainsKey("request") && Convert.ToInt32(d["request"])!=reportRequest)return;
            string type=Convert.ToString(d["type"]), text=Convert.ToString(d["text"]);
            if(type!="write_request" && d.ContainsKey("scope") && d.ContainsKey("writeId")){
                string id=d["writeId"] as string,scope=d["scope"] as string;
                if(scope=="session"){
                    if(id!=sessionWriteId)return;
                    sessionWriteId=null;
                } else if(scope=="report"){
                    if(id!=reportWriteId)return;
                    reportWriteId=null;
                    if(type=="error"){Warn(text);return;}
                }
            }
            switch(type){
                case "write_request":GrantRecordFile(d);break;
                case "started":
                    starting=false; elapsed=new long[11];monitorMs=0;ShowTime();
                    SetState(true,text+" · "+Appearance.Text("关闭详情后继续记录。"));tabs.SelectedIndex=0;
                    if(automatic && d.ContainsKey("inputsOK") && Convert.ToBoolean(d["inputsOK"]))RememberInputs();break;
                case "stopped":
                    sessionWriteId=null;
                    starting=stopping=false;SetState(false,text);
                    if(text.StartsWith("写入中断"))Warn(Interruption(text));
                    if(restartAfterStop && automatic){restartAfterStop=false;StartRecording(true);}
                    break;
                case "clock":
                    if(d.ContainsKey("lastValidMs") && Convert.ToInt64(d["lastValidMs"])>0)
                        lastValid=DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(d["lastValidMs"]));
                    var values=d.ContainsKey("elapsed")?d["elapsed"] as System.Collections.IEnumerable:null;
                    if(values!=null && d.ContainsKey("monitorMs")){
                        var samples=values.Cast<object>().Select(x=>Convert.ToInt64(x)).ToArray();
                        if(samples.Length==11){elapsed=samples;monitorMs=Convert.ToInt64(d["monitorMs"]);ShowTime();}
                    }break;
                case "report":DisplayReport(text);break;
                case "unavailable":InvalidateReport();report.Text=text;Failure(text);break;
                case "error":starting=false;SetState(active,text);Warn(text);break;
                case "saved":reportWriteId=null;state.Text=text;break;
                case "event":case "alert":
                    object kind;
                    if(d.TryGetValue("kind",out kind) && (Object.Equals(kind,"监测覆盖不足") || Object.Equals(kind,"采集恢复"))) {
                        bool gap=Object.Equals(kind,"监测覆盖不足");
                        coverageGap.Text=gap?text:"";
                        coverageGap.Visibility=gap?Visibility.Visible:Visibility.Collapsed;
                        if(RecordingStateChanged!=null)RecordingStateChanged();
                    }
                    if(timeline.Text.Length>80000)timeline.Text=timeline.Text.Substring(timeline.Text.IndexOf('\n',20000)+1);
                    timeline.AppendText(text+Environment.NewLine);timeline.ScrollToEnd();
                    if (type=="alert" || d.ContainsKey("route") && Convert.ToBoolean(d["route"])) {
                        int n=d.ContainsKey("account")?Convert.ToInt32(d["account"]):0;
                        notify(n,text,type=="alert");
                    }
                    break;
            }
        }
    }
}

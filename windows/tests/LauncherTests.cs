using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using ClaudeLauncher;

public static class LauncherTests {
    static void TestWindowFrame() {
        int previousTheme = Appearance.Theme;
        var shutdown = Application.Current.ShutdownMode;
        var probe = new Window { Width = 100, Height = 100, ShowInTaskbar = false };
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try {
            Check(Appearance.ColorRef(System.Windows.Media.Color.FromRgb(0x12, 0x34, 0x56)) == 0x563412, "DWM uses COLORREF byte order");
            var handle = new System.Windows.Interop.WindowInteropHelper(probe).EnsureHandle();
            foreach (int theme in new[] { 1, 2 }) {
                Appearance.Theme = theme; Appearance.Refresh();
                Check(Appearance.ColorRef(Appearance.Brush("#FAF6F0").Color) == (theme == 1 ? 0xF0F6FA : 0x1F2328), "Native title bar uses the application surface color");
                Check(Appearance.ColorRef(Appearance.Brush("#2B2622").Color) == (theme == 1 ? 0x22262B : 0xDAE6F0), "Native title text follows the theme");
                if (Appearance.ApplyWindowFrame(probe)) Check(true, "DWM accepts caption, text and border styling");
                else Console.WriteLine("SKIP: native caption styling unavailable on this Windows version.");
            }
        } finally { probe.Close(); Appearance.Theme = previousTheme; Appearance.Refresh(); Application.Current.ShutdownMode = shutdown; }
    }
    static int checks;
    static void Check(bool condition, string message) { checks++; if (!condition) throw new Exception(message); }
    static void WaitForMonitor(Func<bool> ready, string message) {
        var wait = System.Diagnostics.Stopwatch.StartNew();
        while (!ready() && wait.Elapsed < TimeSpan.FromSeconds(10)) {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Background, new Action(delegate { frame.Continue = false; }));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            System.Threading.Thread.Sleep(10);
        }
        Check(ready(), message);
    }
    // A/B use actual child handles and query WMI only for the helper PIDs. HWND/focus are simulated off screen.
    static void TestRecordFileGrant() {
        string temp=Path.Combine(Path.GetTempPath(),"master-record-grant-"+Guid.NewGuid().ToString("N"));
        string local=Path.Combine(temp,"Local"),sibling=Path.Combine(temp,"Sibling");
        Directory.CreateDirectory(local);Directory.CreateDirectory(sibling);
        string redirect=Path.Combine(local,"Claude Master"),keep=Path.Combine(sibling,"config.txt");
        try {
            File.WriteAllText(keep,"unchanged");
            typeof(SelfTest).GetMethod("Junction",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)
                .Invoke(null,new object[]{redirect,sibling});
            bool rejected=false;string name;
            try { using(ObserverRecordFile.Create(local,true,out name)){} }
            catch(System.ComponentModel.Win32Exception){rejected=true;}
            catch(InvalidDataException){rejected=true;}
            Check(rejected && Directory.GetFileSystemEntries(sibling).Length==1 && File.ReadAllText(keep)=="unchanged",
                "Host rejects a redirected record root before creating any file or directory in its target");
            Directory.Delete(redirect);
            using(var handle=ObserverRecordFile.Create(local,true,out name))
                Check(!handle.IsInvalid && name.StartsWith("session-") && name.EndsWith(".jsonl"),"Exclusive session file in the pinned root");
            Check(File.Exists(Path.Combine(redirect,"Network Records",name)),"Host and reader use the same record root");
        } finally {
            if(Directory.Exists(redirect) && (File.GetAttributes(redirect)&FileAttributes.ReparsePoint)!=0)Directory.Delete(redirect);
            Directory.Delete(temp,true);
        }
    }
    static void TestManualLaunchOrigins() {
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        string root=Path.Combine(Path.GetTempPath(),"master-origin-"+Guid.NewGuid().ToString("N"));
        string local=Path.Combine(root,"Local"),roaming=Path.Combine(root,"Roaming");
        string executable=Path.Combine(local,@"Programs\Claude\Claude.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(executable));
        File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location,executable);
        var children=new List<System.Diagnostics.Process>();
        var operations=new List<string>();
        var snapshot=new List<Instance>();
        string previousBase=NetworkMonitorWindow.RecordBaseOverride;
        NetworkMonitorWindow.RecordBaseOverride=root;
        var monitor=new NetworkMonitorWindow(new Window(),()=>snapshot,delegate {});
        string previous=Environment.GetEnvironmentVariable("LOCALAPPDATA");
        string journalDirectory=Path.Combine(root,"Claude Master","Network Records");
        var sync=System.Threading.SynchronizationContext.Current;
        try {
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
            Environment.SetEnvironmentVariable("LOCALAPPDATA",root);
            var ui=new LauncherUI(new LauncherSettings(),Path.Combine(root,"settings.json"));
            typeof(LauncherUI).GetField("networkMonitor",flags).SetValue(ui,monitor);
            ui.HasData=n=>n<=3;
            ui.ValidateStorage=n=>System.Threading.Tasks.Task.FromResult(0);
            ui.AskOverride=(title,message,buttons,cancel,defaultChoice)=>{
                Check(cancel == defaultChoice && buttons[cancel] == "取消" && title.Contains("01"), "Launch names target and defaults to cancel");
                return defaultChoice;
            };
            Check(!ui.ConfirmLaunch(1,true,new List<string>()) && !ui.ConfirmLaunch(1,false,new List<string>()),"Enter alone never starts account 01");
            ui.AskOverride=(title,message,buttons,cancel,defaultChoice)=>Array.IndexOf(buttons,"仍然启动");
            Func<int,string,LaunchRecord> start=(n,origin)=>{
                var info=Core.PrepareLaunch(n,executable,roaming);
                info.CreateNoWindow=true; info.RedirectStandardInput=true;info.Arguments+=" --wait-on-test-pipe";
                var requested=DateTime.UtcNow;
                var child=System.Diagnostics.Process.Start(info);children.Add(child);
                operations.Add(origin+"-"+n);
                return LaunchRecord.FromChild(child,requested);
            };
            var external=start(2,"external");
            using (var query = new System.Management.ManagementObjectSearcher(
                "SELECT ProcessId, ParentProcessId, ExecutablePath, CommandLine, CreationDate FROM Win32_Process WHERE ProcessId=" + external.ProcessId))
            using (var rows = query.Get())
            using (var row = rows.Cast<System.Management.ManagementObject>().Single()) {
                row["ExecutablePath"] = null; // Only this in-memory copy of the fixture row.
                var recovered = Core.ParseProcess(row, roaming, local);
                Check(recovered.Number == 2 && external.Matches(recovered) && recovered.Executable == executable,
                    "Missing WMI path recovered from the matching process handle");
                using (var host=System.Diagnostics.Process.GetCurrentProcess())
                    Check(recovered.ParentProcessId == host.Id, "Parent PID is available without starting network recording");
                string command = (string)row["CommandLine"];
                row["CommandLine"] = "Claude.exe --reopened-after-update --startup --restarted-by-app --example=private-value";
                var reopened = Core.ParseProcess(row, roaming, local);
                Check(reopened.Number == 1 && reopened.ImplicitDefault && reopened.ReopenedAfterUpdate && reopened.Startup && reopened.RestartedByApp,
                    "Recognize update marker without inferring who launched a default profile");
                row["CommandLine"] = command + " -- --reopened-after-update --startup --restarted-by-app";
                var positional=Core.ParseProcess(row, roaming, local);
                Check(!positional.ReopenedAfterUpdate && !positional.Startup && !positional.RestartedByApp, "Positional text is not a restart marker");
                row["CommandLine"] = command;
                row["ExecutablePath"] = Path.Combine(root, @"Other\Programs\Claude\Claude.exe");
                try { Core.ParseProcess(row, roaming, local); Check(false,"Unverified install path must block scan"); }
                catch (IncompleteProcessInfoException) { Check(true,"Lookalike directory cannot supply account identity or executable"); }
                row["ExecutablePath"] = executable;
                row["CreationDate"] = null;
                try { Core.ParseProcess(row, roaming, local); Check(false,"Missing process creation date must block scan"); }
                catch (IncompleteProcessInfoException) { Check(true,"Missing creation date cannot establish identity"); }
                row["ExecutablePath"] = null;
                row["CreationDate"] = System.Management.ManagementDateTimeConverter.ToDmtfDateTime(DateTime.Now.AddMinutes(-5));
                int reads = 0;
                try {
                    Core.ScanWithRetry(() => { reads++; return new List<Instance> { Core.ParseProcess(row, roaming, local) }; });
                    Check(false, "Mismatched creation time must block the scan");
                } catch (IncompleteProcessInfoException) { Check(reads == 2, "Persistent incomplete identity retries once and blocks"); }
                reads = 0;
                var fresh = Core.ScanWithRetry(() => {
                    if (++reads == 1) return new List<Instance> { Core.ParseProcess(row, roaming, local) };
                    return new List<Instance>();
                });
                Check(reads == 2 && fresh.Count == 0, "Process disappeared on fresh scan");
            }
            Func<List<Instance>> read=()=>{
                snapshot.Clear();
                foreach(var child in children) {
                    using(var query=new System.Management.ManagementObjectSearcher(
                        "SELECT ProcessId, ParentProcessId, ExecutablePath, CommandLine, CreationDate FROM Win32_Process WHERE ProcessId="+child.Id))
                    using(var rows=query.Get())foreach(System.Management.ManagementObject row in rows)using(row)
                        snapshot.Add(Core.ParseProcess(row,roaming,local));
                }
                return snapshot.ToList();
            };
            ui.ScanProvider=()=>System.Threading.Tasks.Task.FromResult(read());
            ui.LaunchProvider=(n,path,risk,link,dispatch)=>{ if(dispatch!=null)dispatch();return start(n,"Master"); };
            ui.WindowFor=pid=>new IntPtr(pid);
            var select=typeof(LauncherUI).GetMethod("Select",flags);
            Action<int,string> click=(n,entry)=>{
                var task=(System.Threading.Tasks.Task)select.Invoke(ui,new object[]{n,null,entry});
                WaitForMonitor(()=>task.IsCompleted,"Manual account operation completed");task.GetAwaiter().GetResult();
            };
            read();
            monitor.StartRecording();
            WaitForMonitor(()=>monitor.Recording,"Fixture recorder started after the independent account");
            click(1,"window");
            var scan = typeof(LauncherUI).GetMethod("ScanNow",flags);
            var provider = ui.ScanProvider;
            ui.ScanProvider = () => { throw new IncompleteProcessInfoException(); };
            Func<bool> refresh = () => {
                var task = (System.Threading.Tasks.Task<bool>)scan.Invoke(ui,null);
                WaitForMonitor(() => task.IsCompleted, "Simulated launch refresh completed");
                return task.GetAwaiter().GetResult();
            };
            var status = (TextBlock)typeof(LauncherUI).GetField("message",flags).GetValue(ui);
            Check(!refresh() && status.Text.Contains("正在等待 Windows"), "Incomplete startup scan stays unknown and displays progress");
            click(1,"tray");
            Check(!refresh() && operations.SequenceEqual(new[]{"external-2","Master-1"}), "A repeat click during incomplete scans cannot launch or focus another instance");
            ui.ScanProvider = provider;
            Check(refresh() && status.Text.Contains("账号 01 已打开"), "Recovered scan keeps confirmed window status");
            click(1,"tray");
            ui.WindowFor=pid=>IntPtr.Zero; // Existing tray instance must never re-dispatch.
            click(2,"window");
            ui.WindowFor=pid=>new IntPtr(pid);
            click(3,"tray");
            typeof(LauncherUI).GetMethod("Apply",flags).Invoke(ui,new object[]{read()});
            Check(operations.SequenceEqual(new[]{"external-2","Master-1","Master-3"}),"Independent operation log across cold starts, repeat, preexisting account");
            click(4,"window"); // The synthetic dialog declines creation.
            ui.HasData=n=>n<=6;
            ui.LaunchProvider=(n,path,risk,link,dispatch)=>{ dispatch();throw new IOException("fixture"); };
            click(5,"window");
            // A same-account external startup wins while the requested child only forwards and exits.
            ui.LaunchProvider=(n,path,risk,link,dispatch)=>{
                dispatch();
                start(n,"racing-external");
                var info=Core.PrepareLaunch(n,executable,roaming);
                info.Arguments+=" --launcher-test-probe";info.CreateNoWindow=true;info.RedirectStandardOutput=true;
                var requested=DateTime.UtcNow;
                using(var forwarder=System.Diagnostics.Process.Start(info)){
                    var receipt=LaunchRecord.FromChild(forwarder,requested);
                    if(!forwarder.WaitForExit(5000))throw new TimeoutException();
                    return receipt;
                }
            };
            click(6,"tray");
            for(int i=0;i<2;i++)typeof(LauncherUI).GetMethod("Apply",flags).Invoke(ui,new object[]{read()});
            var lastErrors=(Dictionary<int,string>)typeof(LauncherUI).GetField("errors",flags).GetValue(ui);
            var uses=(Dictionary<int,DateTime>)typeof(LauncherUI).GetField("accountLastUsed",flags).GetValue(ui);
            Check(uses.ContainsKey(1) && uses.ContainsKey(3) && !uses.ContainsKey(2) && !uses.ContainsKey(6),"Only verified cold windows change recent use");
            Check(lastErrors.ContainsKey(6) && lastErrors[6].Contains("未能核实"),"A competing same-slot PID is never reported as the opened window");
            var waiting=(Dictionary<int,DateTime>)typeof(LauncherUI).GetField("pending",flags).GetValue(ui);
            waiting[1]=DateTime.UtcNow.AddMinutes(-4);
            typeof(LauncherUI).GetMethod("Apply",flags).Invoke(ui,new object[]{read()});
            Check(!waiting.ContainsKey(1) && lastErrors.ContainsKey(1) && lastErrors[1].Contains("未能核实"),"Late window cannot turn an expired request into success");
            var before=operations.ToArray();
            ui.ScanProvider=()=>System.Threading.Tasks.Task.FromResult(read().Where(x=>x.Number==1).ToList());
            Check(!refresh() && !refresh(),"An incomplete scan checks missing identities without persistent handles");
            var retained=(List<Instance>)typeof(LauncherUI).GetField("instances",flags).GetValue(ui);
            Check(retained.Any(x=>x.Number==2) && retained.Any(x=>x.Number==3),"Retain the last complete snapshot while paused");
            Check(operations.SequenceEqual(before),"When other accounts disappear, refresh never starts another account");
            var log = LauncherUI.LogText((List<LogEntry>)typeof(LauncherUI).GetField("logs",flags).GetValue(ui));
            Check(log.Contains("账号 02 本轮未见原进程 PID " + external.ProcessId) && log.Contains("账号 03 本轮未见原进程 PID ") &&
                log.Contains("账号 01 扫描发现 PID ") && log.Contains("未指定账号目录") && log.Contains("账号 01 启动调用返回 PID "),
                "Export distinguishes disappearance, observed default process and Master launch receipt");
            Check(log.Contains("原进程仍在运行") && log.Contains("，匹配本次 Master 启动回执") && log.Contains("扫描时未匹配本次 Master 启动回执") &&
                log.Contains("父 PID ") && !log.Contains(executable),"Export distinguishes a scan gap and an independent start without executable paths");
            ui.ScanProvider=provider;
            Check(refresh(), "A complete scan clears the pause");
            LauncherUI.RequireCurrentConfirmation(false,true,TimeSpan.Zero);
            foreach(var gate in new[]{Tuple.Create(true,true,0),Tuple.Create(false,false,0),Tuple.Create(false,true,35)})
                try { LauncherUI.RequireCurrentConfirmation(gate.Item1,gate.Item2,TimeSpan.FromSeconds(gate.Item3));Check(false,"Expired or cancelled consent must block dispatch"); }
                catch(OperationCanceledException){Check(true,"Closed, missing or expired confirmation never authorizes dispatch");}
            var opts=LauncherSettings.FromValues(new Dictionary<string,object>{{"globalHotkeys",true},{"restoreMinimized",true}});
            Check(!opts.ExportJson().Contains("globalHotkeys") && !opts.ExportJson().Contains("restoreMinimized"),"Obsolete window settings are ignored even when previously enabled");
            try {Core.EnsureColdStart(2,read(),read());Check(false,"Running account must block dispatch");} catch(InvalidOperationException){Check(true,"Final cold-start guard rejects a running target");}
            monitor.PowerEvent(monitor.LaunchSession,Microsoft.Win32.PowerModes.StatusChange,DateTimeOffset.UtcNow);
            monitor.PowerEvent(monitor.LaunchSession,Microsoft.Win32.PowerModes.Suspend,DateTimeOffset.UtcNow);
            monitor.PowerEvent(monitor.LaunchSession,Microsoft.Win32.PowerModes.Resume,DateTimeOffset.UtcNow);
            var prior=monitor.LaunchEvents(1,"window");
            monitor.Pause();WaitForMonitor(()=>!monitor.Recording,"Fixture recorder stopped");
            string file=Directory.GetFiles(journalDirectory,"session-*.jsonl").Single();
            Check(File.ReadLines(file).Count(l=>l.Contains("系统通知即将休眠"))==1 && File.ReadLines(file).Count(l=>l.Contains("系统通知已唤醒"))==1,
                "Injected short suspend and resume notifications reached the isolated worker");
            Check(typeof(NetworkMonitorWindow).GetField("power",flags).GetValue(monitor)==null,"Recording stop unsubscribes the OS power listener");
            var commands=File.ReadAllLines(file).Select(s=>new System.Web.Script.Serialization.JavaScriptSerializer()
                .Deserialize<Dictionary<string,object>>(s)).Where(c=>c.ContainsKey("attempt")).ToList();
            var attempts=commands.GroupBy(c=>(string)c["attempt"]).ToList();
            Check(attempts.Count==8,"Each click has a distinct attempt in the real journal");
            Check(attempts[1].Select(c=>(string)c["kind"]).SequenceEqual(new[]{"通过 Master 点击账号","Master 操作失败"}),"The repeat click during an incomplete scan never dispatches a request");
            attempts.RemoveAt(1);
            foreach(int i in new[]{0,3})Check(attempts[i].Select(c=>(string)c["kind"]).SequenceEqual(new[]{"通过 Master 点击账号","Master 发起启动请求","启动调用已返回","已核实由 Master 启动"}),"One verified cold creation in each new slot");
            foreach(int i in new[]{1,2})Check(attempts[i].Select(c=>(string)c["kind"]).SequenceEqual(new[]{"通过 Master 点击账号","Master 操作取消"}),"Running accounts receive no activation or launch");
            Check((string)attempts[1].Last()["entryPoint"]=="tray" && !attempts[2].Last().ContainsKey("rootPid"),"Read-only click has no target operation");
            Check(attempts[4].Select(c=>(string)c["kind"]).SequenceEqual(new[]{"通过 Master 点击账号","Master 操作取消"}),"Cancellation before dispatch");
            Check(attempts[5].Select(c=>(string)c["kind"]).SequenceEqual(new[]{"通过 Master 点击账号","Master 发起启动请求","Master 操作失败"}),"Failed dispatch has no returned or created stage");
            Check(attempts[6].Select(c=>(string)c["kind"]).SequenceEqual(new[]{"通过 Master 点击账号","Master 发起启动请求","启动调用已返回","Master 操作结果未核实"}),"Forwarding child and competing external root remain distinct");
            var wmi=read().Single(r=>r.Number==2);
            Check(external.Matches(wmi) && Native.SameProcess(wmi),"Live WMI and OS handle agree on identity");
            wmi.Started=wmi.Started.AddMilliseconds(1);
            Check(!external.Matches(wmi) && !Native.SameProcess(wmi),"A reused PID cannot inherit a receipt");
            Check(!Core.IsInstalledDesktop(executable,Path.Combine(root,"different")),"Lookalike executable outside the install root");
            monitor.StartRecording();
            WaitForMonitor(()=>monitor.Recording,"Separate recording");
            prior("click",null,DateTimeOffset.UtcNow);
            monitor.Pause();WaitForMonitor(()=>!monitor.Recording,"Separate recording stopped");
            string next=Directory.GetFiles(journalDirectory,"session-*.jsonl").Single(f=>f!=file);
            Check(!File.ReadAllText(next).Contains("\"attempt\""),"A late callback from a prior authorization is discarded");
            monitor.StartRecording();
            WaitForMonitor(()=>monitor.Recording && (DateTimeOffset)typeof(NetworkMonitorWindow).GetField("lastValid",flags).GetValue(monitor)>DateTimeOffset.MinValue,
                "Isolated worker reported a valid system sample");
            // Kill only this test window's own child, after checking its packaged image and isolated record root.
            var worker=(System.Diagnostics.Process)typeof(NetworkMonitorWindow).GetField("worker",flags).GetValue(monitor);
            Check(String.Equals(worker.MainModule.FileName,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClaudeNetworkObserver.exe"),StringComparison.OrdinalIgnoreCase)
                && Environment.GetEnvironmentVariable("LOCALAPPDATA")==root,"Verified fixture worker for abrupt exit");
            worker.Kill();
            WaitForMonitor(()=>!monitor.Recording && monitor.Status.Contains("最后有效采样"),"Worker exit exposes discovery time and last valid sample");
            // 仅让本测试启动的管道夹具正常退出。在相邻两轮 WMI 扫描之间，从夹具外部入口启动默认进程。
            Action<int> finish = n => {
                int pid=read().Single(r=>r.Number==n).ProcessId;
                var child=children.Single(p=>p.Id==pid);
                child.StandardInput.Close();
                Check(child.WaitForExit(5000) && child.ExitCode==0,"Pipe fixture exited normally");
                children.Remove(child); child.Dispose();
            };
            finish(1); finish(6);
            Check(refresh() && snapshot.Select(x=>x.Number).OrderBy(x=>x).SequenceEqual(new[]{2,3}),"Only 02 and 03 remain");
            var pair=snapshot.ToArray();
            var previousUse=uses[1];
            int launches=operations.Count;
            finish(2); finish(3);
            var independent=start(1,"external");
            for(int i=0;i<6;i++) Check(refresh(),"Read external default after other processes exited");
            var lines=((List<LogEntry>)typeof(LauncherUI).GetField("logs",flags).GetValue(ui)).Select(x=>x.Text).ToList();
            foreach(var gone in pair)
                Check(lines.Any(line=>line.Contains("本轮未见原进程 PID "+gone.ProcessId) && line.Contains("未监听退出，原因未知") && !line.Contains("退出码")),"Manual snapshot cannot invent an exit code");
            Check(operations.Skip(launches).SequenceEqual(new[]{"external-1"}) && uses[1]==previousUse &&
                lines.Single(line=>line.Contains("扫描发现 PID "+independent.ProcessId+"，")).Contains("扫描时未匹配本次 Master 启动回执"),
                "External default observed once without any Master dispatch or recent-use update");
        } finally {
            System.Threading.SynchronizationContext.SetSynchronizationContext(sync);
            foreach(var child in children)using(child) { child.StandardInput.Close();if(!child.WaitForExit(5000))throw new IOException("Isolated helper did not exit"); }
            monitor.Finish();
            Environment.SetEnvironmentVariable("LOCALAPPDATA",previous);
            NetworkMonitorWindow.RecordBaseOverride=previousBase;
            Directory.Delete(root,true);
        }
    }
    sealed class StalledWriter : StringWriter {
        internal readonly System.Threading.ManualResetEvent writing=new System.Threading.ManualResetEvent(false);
        internal readonly System.Threading.ManualResetEvent resume=new System.Threading.ManualResetEvent(false);
        public override void WriteLine(string line) { writing.Set();resume.WaitOne();base.WriteLine(line); }
    }
    static void TestStalledPipe() {
        var monitor=new NetworkMonitorWindow(new Window(),()=>new Instance[0],delegate {});
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var stalled=new StalledWriter();
        var pipe=new NetworkMonitorWindow.CommandPipe(stalled,delegate {});
        try {
            typeof(NetworkMonitorWindow).GetField("input",flags).SetValue(monitor,pipe);
            typeof(NetworkMonitorWindow).GetField("active",flags).SetValue(monitor,true);
            var note=monitor.LaunchEvents(1,"window");
            note("click",null,DateTimeOffset.UtcNow);
            Check(stalled.writing.WaitOne(3000),"Background pipe writer reached fixture stall");
            var watch=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<=NetworkMonitorWindow.CommandPipe.Capacity;i++)note("request",null,DateTimeOffset.UtcNow);
            Check(watch.ElapsedMilliseconds<1000 && !monitor.Recording && monitor.Status.Contains("通道已关闭"),
                "A stalled bounded pipe closes without waiting on the WPF dispatcher");
        } finally {
            stalled.resume.Set();
            Check(pipe.Finished(3000),"Aborted pipe discards the bounded backlog");
            Check(stalled.ToString().Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Length==1,"Only the original in-flight line was written");
            monitor.Finish();stalled.writing.Dispose();stalled.resume.Dispose();
        }
    }
    static void TestPrivacyCheck() {
        Func<string,System.Net.IPAddress> ip=System.Net.IPAddress.Parse;
        var empty=PrivacyItem.Report(new PrivacySnapshot(),null,false);
        Check(empty.All(r=>r.Level==PrivacyItem.Unknown),"No evidence cannot mean no risk");
        var local=new PrivacySnapshot { RoutesKnown=true };
        local.AddAdapter(false,new[]{ip("fe80::1"),ip("fd00::1234"),ip("::ffff:8.8.8.8"),ip("2001:db8::1")},
            new[]{ip("::1"),ip("127.0.0.1"),ip("::ffff:127.0.0.1"),ip("::"),ip("ff02::2")});
        Check(local.GlobalV6==0 && local.LocalV6==3 && local.LocalDns==2 && !local.DnsOutside,"Link-local, ULA, mapped and documentation addresses are not public IPv6");
        local.ReadProxy(true,"localhost:7890",false,null,new[]{new System.Net.IPEndPoint(ip("::1"),7890)});
        Check(local.Missing.Count==0 && !local.Wildcard,"localhost may listen on IPv6");
        var items=PrivacyItem.Report(local,null,false);
        Check(items.All(r=>r.Level!=PrivacyItem.Risk && r.Level!=PrivacyItem.Review),"Loopback DNS and local IPv6 alone do not imply a leak");
        Check(items.Any(r=>r.Title=="公网出口 IP" && r.Level==PrivacyItem.Unknown),"No egress assertion without evidence");
        var s=new PrivacySnapshot { RoutesKnown=true, Split6=true, Default4=true };
        s.AddAdapter(true,new[]{ip("fd01::1")},new[]{ip("10.1.2.3"),ip("198.18.0.2")});
        s.AddAdapter(false,new[]{ip("2606:4700:4700::1111")},new[]{ip("10.1.2.3"),ip("2001:4860:4860::8888"),ip("8.8.8.8")});
        Check(s.Adapters==2 && s.Tunnels==1 && s.DnsAdapters==2 && s.InternalDns==2 && s.ExternalDns==2 && s.DnsV6==1 && s.DnsOutside,"DNS scope, duplicates and multiple adapters");
        Check(s.GlobalV6==1 && s.V6Outside,"Non-tunnel IPv6 is visible");
        s.ReadProxy(true,"http=127.0.0.2:7890;https=[::1]:7891;socks=example.invalid:7777",true,"private.invalid;*",
            new[]{new System.Net.IPEndPoint(ip("127.0.0.1"),7890),new System.Net.IPEndPoint(ip("::"),7891)});
        Check(s.Wildcard && s.Missing.SetEquals(new[]{7890}) && s.AllBypass && s.Remote && s.Pac,"Separate missing listener, wildcard, PAC, bypass and remote proxy");
        var e=new PrivacyEvidence();
        e.Observe(1,"event",new[]{"direct","dns","ipv6","not-a-signal"});
        e.Observe(1,"event",new[]{"dns"});
        e.Observe(3,"event",new[]{"dns","failed","exit-other"});
        e.Observe(0,"监测空档",new[]{"stun"});
        e.Observe(11,"event",new[]{"stun"});
        Check(e.Gap && e.Seen.Count==5 && e.Seen["dns"].SetEquals(new[]{1,3}),"Session aggregates only known signals by verified account");
        items=PrivacyItem.Report(s,e,false);
        Check(items[0].Level==PrivacyItem.Risk && items.Any(i=>i.Title=="出口不符" && i.Level==PrivacyItem.Risk) &&
            items.Any(i=>i.Title=="记录缺口" && i.Level==PrivacyItem.Unknown),"Evidence has priority and keeps gaps visible");
        Check(items.Any(i=>i.Title=="DNS 端口 53" && i.Level==PrivacyItem.Review && i.Detail.Contains("01, 03")) &&
            items.Any(i=>i.Title=="默认路由" && i.Detail.Contains("/1")),"Port signals are clues, not proof");
        Check(items.All(i=>!i.Detail.Contains(".invalid") && !i.Detail.Contains("2606:") && !i.Detail.Contains("10.1.2.3") && !i.Detail.Contains("127.0.0.")),"No raw address or exception list in privacy output");
        e.Observe(3,"event",new[]{"exit-match","exit-multiple"});
        items=PrivacyItem.Report(s,e,true);
        Check(items.Any(i=>i.Title=="同一账号多个出口" && i.Level==PrivacyItem.Review) && items.Any(i=>i.Title=="出口清单匹配") &&
            items.Any(i=>i.Title=="出口不符"),"A match cannot cancel an earlier exit mismatch");
        var failed=new PrivacySnapshot { Partial=true };
        failed.ReadProxy(true,"127.0.0.1:8080",false,null,null);
        Check(PrivacyItem.Report(failed,null,false).All(i=>i.Level==PrivacyItem.Unknown),"Missing listener data does not imply failed proxy");
        var view=new PrivacyView(new Button());
        view.BeginRead();
        Check(!view.Refresh.IsEnabled,"Privacy refresh serialized");
        view.Display(s,e,true);
        Check(view.Refresh.IsEnabled && Children(view).OfType<TextBlock>().Any(b=>b.Text=="代理入口异常"),"Privacy view renders synthetic risk");
        view.BeginRead(); view.Display(local,null,false);
        Check(!Children(view).OfType<TextBlock>().Any(b=>b.Text=="代理入口异常"),"Refresh replaces old result");
        var embedded=new PrivacyView(new Button(),true);
        embedded.Display(s,e,true);
        embedded.ClearPreviousSession(e);
        Check(Children(embedded).OfType<TextBlock>().Any(b=>b.Text=="代理入口异常"),"Same session keeps the snapshot");
        embedded.ClearPreviousSession(null);
        Check((string)embedded.Refresh.Content=="开始检测" && !Children(embedded).OfType<TextBlock>().Any(b=>b.Text.Contains("账号 01")),"Closing details drops displayed account evidence");
    }

    static void TestNetworkMonitor() {
        string sandbox = Path.Combine(Path.GetTempPath(), "claude-master-wpf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandbox);
        string previous = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        string previousBase=NetworkMonitorWindow.RecordBaseOverride;
        var shutdown = Application.Current.ShutdownMode;
        var parent = new Window();
        NetworkMonitorWindow monitor = null;
        try {
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Environment.SetEnvironmentVariable("LOCALAPPDATA", sandbox);
            NetworkMonitorWindow.RecordBaseOverride=sandbox;
            string inputsPath=Path.Combine(sandbox,"monitor-inputs.json");
            monitor = new NetworkMonitorWindow(parent, () => new Instance[0], delegate {});
            var nodes = Children(monitor).ToList();
            var buttons = nodes.OfType<Button>().ToDictionary(b => (string)b.Content);
            Func<string, Button> button = label => buttons[Appearance.Text(label)];
            Action<string> click = label => button(label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var report = nodes.OfType<TextBox>().Single(b => AutomationProperties.GetName(b) == "脱敏报告预览");
            string directory = Path.Combine(sandbox, "Claude Master", "Network Records");
            bool requested=false;
            monitor.CheckPrivacy=()=>requested=true;
            click("隐私检测");
            Check(requested && monitor.Privacy==null && !monitor.Recording && !Directory.Exists(directory),"Privacy action cannot start recording");
            click("预览报告");
            WaitForMonitor(() => report.Text.Contains("暂无"), "Empty preview reaches the packaged observer");
            Check(!Directory.Exists(directory), "Preview must not create a journal");
            string log=Path.Combine(sandbox,"clash.log");
            File.WriteAllText(log,DateTime.UtcNow.AddMinutes(-13).ToString("o")+" [TCP] 127.0.0.1:51002(Claude.exe) --> claude.ai:443 using private-node\n");
            nodes.OfType<TextBox>().Single(b=>AutomationProperties.GetName(b)==Appearance.Text("本地代理日志（可选，Mihomo）")).Text=log;
            click("预览报告");
            WaitForMonitor(()=>report.Text.Contains("缺少监测凭据 1 条"),"Existing Clash traffic is visible before consenting to recording");
            Check(!Directory.Exists(directory) && !report.Text.Contains("private-node"),"Clash-only preview is read-only and redacted");
            click("开始记录");
            WaitForMonitor(() => button("停止记录").IsEnabled, "Start from the network window");
            var receive=typeof(NetworkMonitorWindow).GetMethod("Receive",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            receive.Invoke(monitor,new object[]{@"{""type"":""event"",""kind"":""外联路径待核验"",""account"":2,""text"":""fixture"",""signals"":[""ipv6"",""dns""]}"});
            Check(monitor.Privacy.Seen["ipv6"].Contains(2) && monitor.Privacy.Seen["dns"].Contains(2),"Observer signal decoding");
            click("标记收到停用通知");
            click("停止记录");
            WaitForMonitor(() => !button("停止记录").IsEnabled, "Stop from the network window");
            click("预览报告");
            WaitForMonitor(() => button("保存脱敏报告").IsEnabled && report.Text.Contains("收到停用通知"), "Mark survives stop and preview");
            click("保存脱敏报告");
            WaitForMonitor(() => Directory.GetFiles(directory, "report-*.txt").Any(p => File.ReadAllText(p) == report.Text), "Saved report equals preview");
            Check(Directory.GetFiles(directory).Length == 2, "One observer session and one explicit export");
            var packagedWorker=(System.Diagnostics.Process)typeof(NetworkMonitorWindow).GetField("worker",System.Reflection.BindingFlags.Instance|
                System.Reflection.BindingFlags.NonPublic).GetValue(monitor);
            ObserverPermissions.Check(packagedWorker,sandbox,directory,log,Check);
            Check(!File.Exists(inputsPath), "Manual recording does not save automatic input preferences");
            string headings="Claude Master\n账号 01 · 本次运行 PID 12 · 系统创建 01:02 · 最后一次看见 01:03\n启动来源未知\n"+
                "账号 01 · 本次运行 PID 12 · 系统创建 01:04 · 最后一次看见 01:05\n启动来源未知";
            typeof(NetworkMonitorWindow).GetMethod("DisplayReport",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
                .Invoke(monitor,new object[]{headings});
            var runs=nodes.OfType<ComboBox>().Single(box=>AutomationProperties.GetName(box)=="定位运行");
            Check(runs.Items.Count==2,"Two runs with the same PID are individually navigable");
            runs.SelectedIndex=1;
            Check(report.Text.Substring(report.SelectionStart).StartsWith("账号 01 · 本次运行 PID 12 · 系统创建 01:04"),"Run selector jumps to the chosen creation");
            nodes.OfType<ComboBox>().Single(box=>AutomationProperties.GetName(box)=="账号").SelectedIndex=1;
            Check(runs.Items.Count==0 && !button("保存脱敏报告").IsEnabled,"Changing account invalidates run navigation and export");
            nodes.OfType<ComboBox>().Single(box=>AutomationProperties.GetName(box)=="账号").SelectedIndex=0;
            click("开始记录");
            WaitForMonitor(()=>monitor.Recording && !File.Exists(inputsPath),"Manual sessions never remember automatic inputs");
            Check(monitor.Privacy.Seen.Count==0,"New recording clears previous privacy signals");
            string rotated=Path.Combine(sandbox,"prior.log");
            File.WriteAllText(rotated,DateTime.UtcNow.AddMinutes(-20).ToString("o")+" [TCP] 127.0.0.1:55010 --> claude.ai:443 using DIRECT\n");
            monitor.Preview(rotated);
            WaitForMonitor(()=>report.Text.Contains("仅域名且缺少监测凭据的时间"),"Historical alternate source is usable while collecting");
            Check(monitor.Recording && nodes.OfType<TextBox>().Any(b=>b.Text==log),"Historical reconciliation preserves the live source and session");
            monitor.Pause();
            WaitForMonitor(()=>!monitor.Recording,"Pause ends this session");
            click("开始记录");
            WaitForMonitor(()=>monitor.Recording,"Only a new explicit click resumes collection");
            monitor.Close();
            Check(monitor.Privacy==null,"Closing network details discards privacy evidence");
            Check(!monitor.Recording && monitor.LaunchSession < 0 && !File.Exists(inputsPath),"Closing stops a manual session and leaves no future consent");
            monitor=null;

            string settingsPath=Path.Combine(sandbox,"settings.json");
            File.WriteAllText(settingsPath,"{\"version\":1,\"autoNetworkRecording\":true,\"allowUpdates\":true}");
            var settings=LauncherSettings.Load(settingsPath);
            Check(!settings.Values().ContainsKey("autoNetworkRecording") && settings.AllowUpdates,"Legacy recording consent is inert, manual updates still available");
            var ui=new LauncherUI(settings,settingsPath);
            var page=ui.Snapshot(3,new List<Instance>());
            var field=typeof(LauncherUI).GetField("networkMonitor",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            Check(field.GetValue(ui)==null && !Children(page).OfType<CheckBox>().Any(b=>AutomationProperties.GetName(b)=="打开 Claude Master 时自动记录"),"Settings cannot start a hidden recorder");
            byte[] imported=System.Text.Encoding.UTF8.GetBytes("{\"version\":1,\"settings\":{\"autoNetworkRecording\":true}}");
            Check(!new LauncherSettings().Import(imported).ExportJson().Contains("autoNetworkRecording"),"Import cannot grant recording consent");
        } finally {
            if (monitor != null) monitor.Finish();
            parent.Close();
            Environment.SetEnvironmentVariable("LOCALAPPDATA", previous);
            NetworkMonitorWindow.RecordBaseOverride=previousBase;
            Application.Current.ShutdownMode = shutdown;
            // The helper closes its input on window close and may still be releasing the directory.
            for (int i=0; i<30 && Directory.Exists(sandbox); i++) {
                try { Directory.Delete(sandbox,true); } catch (IOException) { System.Threading.Thread.Sleep(30); }
            }
        }
    }
    internal static System.Collections.Generic.IEnumerable<DependencyObject> Children(DependencyObject root) {
        yield return root;
        foreach (object child in LogicalTreeHelper.GetChildren(root)) {
            var node = child as DependencyObject;
            if (node != null) foreach (var descendant in Children(node)) yield return descendant;
        }
    }
    [STAThread]
    public static int Main(string[] args) {
        if(args.Contains("--wait-on-test-pipe")) { Console.ReadLine(); return 0; }
        if(args.SequenceEqual(new[]{"--monitor-ui-load"}))return KnownFolderPaths.RunTest(MonitorBench.Run);
        if (args.Contains("--exit-test-probe")) { System.Threading.Thread.Sleep(600); return 17; }
        if (args.Contains("--launcher-test-probe")) {
            Console.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("env:" + Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"))));
            foreach (string arg in args.Where(a => a != "--launcher-test-probe")) Console.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(arg)));
            return 0;
        }
        // 控制台代码页无法输出中文时，未处理异常连消息都打印不出，这里转为 Base64 以保证可读。
        try { return KnownFolderPaths.RunTest(Run); }
        catch (Exception error) {
            Console.WriteLine("FAIL (UTF-8 Base64): " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(error.GetType().Name + ": " + error.Message + "\n" + error.StackTrace)));
            return 1;
        }
    }
    static int Run() {
        string root = @"C:\Users\Other 用户\AppData\Roaming";
        var paths = new HashSet<string>();
        for (int i = 1; i <= 10; i++) {
            string folder = Core.Folder(i, root);
            Check(paths.Add(folder), "Directories must be unique");
            string command = "\"" + @"C:\Program Files\WindowsApps\Claude_3_x64__demo\app\Claude.exe" + "\"" +
                (folder == null ? "" : " --user-data-dir=\"" + folder + "\"");
            Check(Core.NumberFromCommand(command, root) == i, "Incorrect profile number");
            Check(Core.NumberFromCommand(command + " --type=renderer", root) == 0, "Renderer counted as account");
        }
        Check(Core.Folder(2, root) == Path.Combine(root, "Claude-Second"), "Existing second account changed");
        Check(Core.NumberFromCommand("Claude.exe --user-data-dir=\"" + @"C:\Unknown" + "\"", root) == 0, "Foreign directory counted");
        Check(Core.IsDesktop(@"C:\Program Files\WindowsApps\Claude_3_x64__demo\app\Claude.exe"), "Store installation not recognized");
        Check(!Core.IsDesktop(@"C:\Users\someone\.local\bin\claude.exe"), "CLI mistaken for desktop");
        var running = new List<Instance> { new Instance { Number=1, ProcessId=111 }, new Instance { Number=2, ProcessId=222 } };
        Check(!Core.NeedsLaunch(1, running), "Clicking running profile would launch again");
        Check(!Core.NeedsLaunch(2, running), "Second profile would launch again");
        Check(Core.NeedsLaunch(3, running), "Missing third profile should launch");
        bool rejected=false;
        try { Core.Folder(11, root); } catch (ArgumentOutOfRangeException) { rejected=true; }
        Check(rejected, "Must reject profile 11");
        rejected=false;
        try { Core.NumberFromCommand(null, root); } catch (InvalidOperationException) { rejected=true; }
        Check(rejected, "Unreadable process must fail closed");
        string local = @"C:\Users\Other 用户\AppData\Local";
        foreach (string malformed in new[] { "  ", "\"\"", "unreadable", "\"Claude.exe --user-data-dir=C:\\x", "--user-data-dir=C:\\x", "Claude.exe --type renderer",
            "Claude.exe --type=", "Claude.exe --USER-DATA-DIR=C:\\x", "Claude.exe /user-data-dir=C:\\x",
            "Claude.exe -user-data-dir=C:\\x", "Claude.exe -- --user-data-dir=C:\\x", "Claude.exe --user-data-dir=C:\\x --User-Data-Dir=C:\\y" }) {
            try { Core.NumberFromCommand(malformed,root,local); Check(false,"Ambiguous command was accepted: "+malformed); }
            catch (IncompleteProcessInfoException) { Check(true,"Ambiguous argument does not default to 01"); }
        }
        Check(Core.NumberFromCommand("Claude.exe --user-data-dir=\"" + root + @"\tmp\..\Claude-Second" + "\"",root,local)==2,
            "Normalized profile directory remains assigned to 02");
        Check(Core.NumberFromCommand("Claude.exe --other-switch",root,local)==1,"Normal default profile stays visible");
        Check(Core.NumberFromCommand("claude-desktop.exe --user-data-dir=\"" + Core.Folder(3,root) + "\"",root,local)==3,"Packaged execution alias keeps its profile");
        var pair = new[] { new Instance {Number=2,ProcessId=202,Started=DateTime.UtcNow}, new Instance {Number=3,ProcessId=303,Started=DateTime.UtcNow} };
        Core.EnsureColdStart(1,pair,pair.Reverse());
        foreach (var changed in new[] { new Instance[0], new[] {pair[0]}, new[] {pair[0],new Instance {Number=3,ProcessId=303,Started=pair[1].Started.AddSeconds(1)}} }) {
            bool stopped=false;
            try { Core.EnsureColdStart(1,pair,changed); } catch(InvalidOperationException) { stopped=true; }
            Check(stopped,"Exit or same-PID replacement invalidates account 01 confirmation");
        }
        for (int n = 1; n <= 10; n++) {
            foreach (string directory in ProfileDeletion.Candidates(n, root, local)) {
                Check(Core.NumberFromCommand("Claude.exe --user-data-dir=\"" + directory + "\"", root, local) == n, "Real/virtual directory mapped incorrectly");
                Check(Core.NumberFromCommand("Claude.exe --user-data-dir \"" + directory.Replace('\\', '/') + "/\"", root, local) == n, "Slash or space argument mapping failed");
            }
        }
        string[] installations = Core.InstallationCandidates(local, @"C:\Program Files", @"C:\Program Files (x86)");
        Check(installations.Contains(@"C:\Program Files\Claude\Claude.exe"), "Program Files installation missing");
        Check(installations.Contains(@"C:\Program Files (x86)\Claude\Claude.exe"), "Program Files x86 installation missing");
        Check(!installations.Any(s => s.EndsWith("claude-desktop.exe", StringComparison.OrdinalIgnoreCase)), "Never dispatch via a Windows execution alias");
        foreach (string path in installations) Check(Core.IsDesktop(path), "Discovered install cannot be recognized on restart");
        bool ambiguous=false;
        try { Core.FindExecutable(new List<Instance>{ new Instance{KnownDesktop=true,Executable="old"},new Instance{KnownDesktop=true,Executable="new"} }); }
        catch(InvalidOperationException){ ambiguous=true; }
        Check(ambiguous, "No executable fallback across a package transition");
        Check(Core.IsDesktop(@"C:\Users\Customer\AppData\Local\AnthropicClaude\app-1.2.3\Claude.exe"), "Versioned installation not recognized");
        SelfTest.Run();
        TestSharedClaudeReads();
        DeletionTests.Run(Check);
        TestLaunches();
        UpdateTests.Run(Check);
        Check(typeof(Instance).Assembly.GetType("ClaudeLauncher.ProcessWatch")==null, "No process exit listener in the host");
        Check(!typeof(Instance).Assembly.GetReferencedAssemblies().Any(a=>a.Name=="UIAutomationClient"), "No external UI automation client in the host");
        // 构造原生界面以验证 XAML 和控件，测试不显示窗口、不启动 Claude。
        new System.Windows.Application();
        TestWindowFrame();
        TestPrivacyCheck();
        TestNetworkMonitor();
        TestStalledPipe();
        TestRecordFileGrant();
        TestManualLaunchOrigins();
        // 合成设置与临时设置路径：不读写用户真实的 settings.json。
        string settingsDir = Path.Combine(Path.GetTempPath(), "claude-settings-test-" + Guid.NewGuid().ToString("N"));
        string settingsFile = Path.Combine(settingsDir, "settings.json");
        var ui = new LauncherUI(new LauncherSettings(), settingsFile);
        // 01 不可删（Core.DeleteBlocker），删除确认框只用于 02～10。
        var dialog = ui.BuildDeleteDialog(3, new[] { @"C:\fixture\Claude-Profile-03" });
        var controls = Children(dialog).ToArray();
        var confirm = controls.OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "ConfirmDelete");
        var cancel = controls.OfType<Button>().Single(b => b.IsCancel);
        Check(cancel.IsDefault && !confirm.IsDefault, "Enter must default to cancel");
        Check(controls.OfType<TextBox>().Single().IsReadOnly, "Deletion paths must be read-only");
        // 所有页面以合成状态渲染，不扫描真实进程。
        var state = new List<Instance> { new Instance { Number=1, ProcessId=111 }, new Instance { Number=2, ProcessId=222 } };
        for (int page = 0; page < LauncherSettings.Pages.Length; page++) {
            var pageRoot = ui.Snapshot(page, state);
            pageRoot.Measure(new Size(1080, 720)); pageRoot.Arrange(new Rect(0, 0, 1080, 720));
            Check(pageRoot.ActualWidth == 1080, "Page layout failed");
        }
        var buttons = Children(ui.Snapshot(0, state)).OfType<Button>().ToArray();
        Check(buttons.Single(b => AutomationProperties.GetAutomationId(b) == "Profile1").ToolTip as string == "查看状态", "Running card must only show status");
        var wholeCard = buttons.Single(b => AutomationProperties.GetAutomationId(b) == "Profile1");
        Check(wholeCard.Width == 784 && wholeCard.Height == 124 && wholeCard.Content is Canvas, "Primary action fills the card");
        Check(Children((DependencyObject)wholeCard.Content).OfType<TextBlock>().Any(t => t.Text == "weekly"), "Usage region is inside the card action");
        Check(!Children((DependencyObject)wholeCard.Content).OfType<Button>().Any(), "Secondary actions cannot bubble through the card button");
        wholeCard.ApplyTemplate();
        var surface = (Border)wholeCard.Template.FindName("Box", wholeCard);
        var normalBrush = surface.Background;
        var hoverKey = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
        wholeCard.SetValue(hoverKey, true);
        Check(surface.Background != normalBrush && surface.CornerRadius.TopLeft == 14, "Hover uses the whole rounded card surface");
        wholeCard.SetValue(hoverKey, false);
        var cardRoot = (Border)((Grid)wholeCard.Parent).Parent;
        Func<Point, Button> hitButton = point => {
            var hit = System.Windows.Media.VisualTreeHelper.HitTest(cardRoot, point);
            DependencyObject node = hit == null ? null : hit.VisualHit;
            while (node != null && !(node is Button)) node = System.Windows.Media.VisualTreeHelper.GetParent(node);
            return node as Button;
        };
        Check(hitButton(new Point(100, 60)) == wholeCard && hitButton(new Point(358, 60)) == wholeCard && hitButton(new Point(600, 100)) == wholeCard, "Name, usage and blank regions all hit the card action");
        Check(hitButton(new Point(752, 60)) != null && hitButton(new Point(752, 60)) != wholeCard, "More menu has its own hit target");
        Check(((Canvas)wholeCard.Content).Children.OfType<Border>().Any(b => b.Child is Image && b.Opacity == 1 && b.Width == 784 && ((Image)b.Child).OpacityMask != null), "Full-card illustration retains a localized readability mask");
        Check(buttons.Any(b => AutomationProperties.GetAutomationId(b) == "NewInstance"), "New instance button missing");
        // 托盘菜单账号项：与卡片同一份可见性和可用状态，只显示编号与运行状态。
        var trayItems = ui.TrayAccounts();
        Check(trayItems.Any(t => t.Item1 == 1 && t.Item2 == "账号 01 · 运行中" && t.Item3) && trayItems.Any(t => t.Item1 == 2 && t.Item2 == "账号 02 · 运行中"), "Tray account items wrong");
        Check(trayItems.All(t => System.Text.RegularExpressions.Regex.IsMatch(t.Item2, "^账号 [0-9]{2} · (运行中|未运行|检查中|启动中|删除未完成)$")), "Tray items must show only number and state");
        TestSettingsPage(ui, settingsFile, state);
        TestAccountsPage(ui, settingsFile, state);
        TestLogsPage(ui, settingsFile, state);
        TestUsageCards(ui, settingsFile, state);
        Directory.Delete(settingsDir, true);
        Check(ProxyCheck.LoopbackAddress("127.0.0.2").ToString() == "127.0.0.2", "Actual loopback retained");
        foreach (string bad in new[] { "127.evil", "127.1", "2130706433", "[127.0.0.1]", "127.00.0.1", "[::1", "8.8.8.8" }) Check(ProxyCheck.LoopbackAddress(bad) == null, "Strict loopback: " + bad);
        Check(ProxyCheck.IsLoopback("[::1]") && ProxyCheck.IsLoopback("localhost"), "IPv6 and localhost");
        var endpoints = new[] { new System.Net.IPEndPoint(System.Net.IPAddress.Parse("127.0.0.2"), 7890),
            new System.Net.IPEndPoint(System.Net.IPAddress.Any, 7891), new System.Net.IPEndPoint(System.Net.IPAddress.IPv6Any, 7892) };
        Check(ProxyCheck.IsListening(ProxyCheck.LoopbackAddress("127.0.0.2"),7890,endpoints) &&
            !ProxyCheck.IsListening(System.Net.IPAddress.Loopback,7890,endpoints),"Listener must match the configured IP and port");
        Check(ProxyCheck.IsListening(System.Net.IPAddress.Loopback,7891,endpoints) &&
            !ProxyCheck.IsListening(System.Net.IPAddress.IPv6Loopback,7891,endpoints) &&
            ProxyCheck.IsListening(System.Net.IPAddress.IPv6Loopback,7892,endpoints),"Wildcard listeners only apply in the same address family");
        Check(!ProxyCheck.IsListening(null,7891,endpoints) && !ProxyCheck.IsListening(System.Net.IPAddress.Loopback,7893,endpoints)
            && typeof(ProxyCheck).GetMethod("LoopbackPortOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)==null,
            "Unknown and absent listeners never trigger a connection attempt");
        Check(ProxyCheck.ProxyApplications(new[] { "v2rayN", "Hiddify", "Claude", "fake-clash" }).Length == 2, "Process names only");
        TestNewFeatures();
        SyncTests.Run();
        SessionSyncTests.Run(ui);
        TutorialTests.Run();
        Console.WriteLine("PASS: " + checks + " assertions; WPF layout loaded without showing windows.");
        return 0;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern bool CreateHardLink(string name, string existing, IntPtr security);
    static void TestNewFeatures() {
        var current = new LauncherSettings { UsageAlert = 70, LogLimit = 100, ShowTray = false };
        var imported = current.Import(System.Text.Encoding.UTF8.GetBytes("{\"version\":1,\"settings\":{\"usageAlert\":90,\"logLimit\":\"500\",\"showTray\":true,\"unknown\":true}}"));
        Check(imported.UsageAlert == 90 && imported.LogLimit == 100 && imported.ShowTray, "Import validates each value, preserves invalid");
        foreach (string bad in new[] { "{}", "{\"version\":2,\"settings\":{}}", "{\"version\":1,\"settings\":[]}" }) {
            bool rejected = false; try { current.Import(System.Text.Encoding.UTF8.GetBytes(bad)); } catch { rejected = true; } Check(rejected, "Invalid envelope rejected");
        }
        bool oversized = false; try { current.Import(new byte[65537]); } catch { oversized = true; } Check(oversized, "Import 64KB bound");
        Check(new LauncherSettings().UsageAlert == 80, "Feature defaults");
        string root = Path.Combine(Path.GetTempPath(), "launcher-handoff-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        try {
            string preferences = Path.Combine(root, "settings.json");
            var alerts = new LauncherUI(new LauncherSettings(), preferences); alerts.Snapshot(0, new List<Instance>());
            var high = new UsageMetric { Percent = 80, Reset = "reset-A", Observed = DateTime.Now };
            var alertFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Check(typeof(LauncherUI).GetMethod("ObserveUsageAlert",alertFlags)==null,"No old threshold alert or account recommendation");
            var alertCards = (System.Collections.IDictionary)typeof(LauncherUI).GetField("cards", alertFlags).GetValue(alerts);
            Check(alertCards.Values.Cast<object>().All(c => !Children((DependencyObject)c.GetType().GetField("Root").GetValue(c)).OfType<Button>().Any(b => (b.Content as string ?? "").Contains("切换"))), "Cards have no switch button");
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var cached = (Dictionary<int, UsageRecord>)typeof(LauncherUI).GetField("usage", flags).GetValue(alerts);
            cached[2] = new UsageRecord { Status = UsageInterface.Observed, Identity = "old", FiveHour = high };
            var oldSnapshot = alerts.Snapshot(0, new List<Instance>());
            typeof(LauncherUI).GetField("snapshotMode", flags).SetValue(alerts, false);
            typeof(LauncherUI).GetMethod("RenderUsage", flags).Invoke(alerts, null);
            var cardMap = (System.Collections.IDictionary)typeof(LauncherUI).GetField("cards", flags).GetValue(alerts);
            var keptValues = (TextBlock[])cardMap[2].GetType().GetField("Values").GetValue(cardMap[2]);
            Check(keptValues[0].Text == Math.Round(high.Percent).ToString("0") + "%", "Stopped account keeps last usage without status filler");
            typeof(LauncherUI).GetField("snapshotMode", flags).SetValue(alerts, true);
            typeof(LauncherUI).GetMethod("RecordUse", flags).Invoke(alerts, new object[] { 2 });
            var recentReload = new LauncherUI(new LauncherSettings(), preferences); recentReload.Snapshot(0, new List<Instance>());
            Check((string)typeof(LauncherUI).GetMethod("Recent", flags).Invoke(recentReload, new object[] { 2 }) != "—", "Recent usage persists");
            // 旧值 accounts（原用量趋势页）恢复到最近会话页；启动时恢复不读取会话，只显示加载按钮。
            LauncherSettings.WriteLastPage(Path.Combine(root, "last-page"), "accounts");
            var restored = new LauncherUI(new LauncherSettings { RememberPage = true }, preferences);
            Check((int)typeof(LauncherUI).GetField("page", flags).GetValue(restored) == 1, "Remembered accounts page opens recent sessions");
            Check(typeof(LauncherUI).GetField("recentSessions", flags).GetValue(restored) == null && ((Button)typeof(LauncherUI).GetField("recentLoad", flags).GetValue(restored)).Visibility == Visibility.Visible, "Restoring to recent sessions reads nothing and offers the load button");
            int reads=0;
            restored.PrivacyProvider=()=>{ reads++; return System.Threading.Tasks.Task.FromResult(new PrivacySnapshot { Partial=true }); };
            var nav=(Button[])typeof(LauncherUI).GetField("nav",flags).GetValue(restored);
            var pages=(Grid[])typeof(LauncherUI).GetField("pages",flags).GetValue(restored);
            var tab=nav[LauncherUI.NetworkPage];
            Check(AutomationProperties.GetName(tab)=="网络检测" && Canvas.GetTop(nav[4])<Canvas.GetTop(tab) &&
                Canvas.GetTop(tab)<Canvas.GetTop(nav[2]),"Network check is between Projects and Logs");
            tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var network=pages[LauncherUI.NetworkPage];
            var run=Children(network).OfType<Button>().Single(b=>AutomationProperties.GetAutomationId(b)=="PrivacyCheck");
            Check(network.Visibility==Visibility.Visible && pages[2].Visibility==Visibility.Collapsed && reads==0 &&
                (string)run.Content=="开始检测" && Children(network).OfType<Button>().Any(b=>AutomationProperties.GetAutomationId(b)=="NetworkRecords"),
                "The network page opens on demand with separate check and recording buttons");
            Check(LauncherSettings.ReadLastPage(Path.Combine(root,"last-page"))=="network","The selected network page is remembered");
            run.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(reads==1 && (string)run.Content=="重新检测" && Children(network).OfType<TextBlock>().Any(b=>b.Text=="公网出口 IP") &&
                typeof(LauncherUI).GetField("networkMonitor",flags).GetValue(restored)==null &&
                typeof(LauncherUI).GetField("privacyWindow",flags).GetValue(restored)==null,"One check renders inline without a dialog or recorder");
            nav[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(reads==1 && (string)run.Content=="重新检测","Switching pages neither refreshes nor discards the snapshot");
            int oldTheme=Appearance.Theme;
            try {
                Appearance.Theme=2; Appearance.Refresh();
                var view=(PrivacyView)typeof(LauncherUI).GetField("networkCheck",flags).GetValue(restored);
                view.RefreshTheme();
                Check(reads==1 && Children(view).OfType<TextBlock>().Any(b=>b.Text=="公网出口 IP"),"Theme change keeps results without rereading the network");
            } finally { Appearance.Theme=oldTheme; Appearance.Refresh(); }
            run.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(reads==2,"Explicit refresh triggers one more check");
            var restoredNetwork=new LauncherUI(new LauncherSettings { RememberPage=true },preferences);
            Check((int)typeof(LauncherUI).GetField("page",flags).GetValue(restoredNetwork)==LauncherUI.NetworkPage &&
                (string)((PrivacyView)typeof(LauncherUI).GetField("networkCheck",flags).GetValue(restoredNetwork)).Refresh.Content=="开始检测" &&
                typeof(LauncherUI).GetField("networkMonitor",flags).GetValue(restoredNetwork)==null,"Network page restoration has no snapshot or recorder");
            var networkSettings=new LauncherSettings { StartPage="network" };
            Check(new LauncherSettings().Import(System.Text.Encoding.UTF8.GetBytes(networkSettings.ExportJson())).StartPage=="network","Network startup page survives settings export and import");
            var startsHere=new LauncherUI(networkSettings,preferences);
            Check((int)typeof(LauncherUI).GetField("page",flags).GetValue(startsHere)==LauncherUI.NetworkPage &&
                typeof(LauncherUI).GetField("networkMonitor",flags).GetValue(startsHere)==null,"Network startup page opens without a recorder");
            File.Delete(Path.Combine(root, "last-page"));
            string file = Path.Combine(root, "CLAUDE.md");
            Check(Handoff.Append(root) && File.ReadAllText(file) == Handoff.Rule, "Handoff creates exact rule");
            Check(!Handoff.Append(root) && File.ReadAllText(file) == Handoff.Rule, "Handoff deduplicates");
            File.WriteAllText(file, "existing"); Check(Handoff.Append(root) && File.ReadAllText(file).StartsWith("existing\n\n"), "Append preserves original");
            File.WriteAllBytes(file, new byte[] { 255, 254 }); bool rejected = false; try { Handoff.Append(root); } catch { rejected = true; } Check(rejected && File.ReadAllBytes(file).Length == 2, "Invalid UTF8 unchanged");
            File.WriteAllBytes(file, new byte[1048577]); rejected = false; try { Handoff.Append(root); } catch { rejected = true; } Check(rejected && new FileInfo(file).Length == 1048577, "Oversized file unchanged");
            File.Delete(file); string other = Path.Combine(root, "other"); File.WriteAllText(other, "original");
            Check(CreateHardLink(file, other, IntPtr.Zero), "Hardlink fixture"); rejected = false; try { Handoff.Append(root); } catch { rejected = true; } Check(rejected && File.ReadAllText(other) == "original", "Hardlink refused"); File.Delete(file);
            Directory.CreateDirectory(file); rejected = false; try { Handoff.Append(root); } catch { rejected = true; } Check(rejected, "Directory refused"); Directory.Delete(file);
            Check(Handoff.Age(root) == null && Handoff.ContinuePrompt(root).Contains(root), "Handoff metadata and prompt");
            File.WriteAllText(Path.Combine(root, "HANDOFF.md"), "fixture"); Check(Handoff.Age(root).StartsWith("交接 "), "Handoff age");
            var cancelled = new System.Threading.CancellationToken(true); rejected = false; try { LauncherUI.DirectoryBytes(root, cancelled); } catch (OperationCanceledException) { rejected = true; } Check(rejected, "Directory size cancellation");
            Check(LauncherUI.DirectoryBytes(root, System.Threading.CancellationToken.None) > 0, "Directory size");
        } finally { Directory.Delete(root, true); }
    }

    // SPEC 系统设置 [Windows]：六分类、更改即时保存生效、恢复默认立即保存、更新入口受开关约束。
    static void TestSettingsPage(LauncherUI ui, string settingsFile, List<Instance> state) {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var recentPage = ui.Snapshot(1, state);
        Check(!Children(recentPage).OfType<TextBlock>().Any(t => t.Text == "账号管理" || t.Text == "登录邮箱"), "Account management table and navigation removed");
        var infoButtons = Children(ui.Snapshot(4, state)).OfType<Button>().Where(b => (b.ToolTip as string ?? "").StartsWith("从各账号本机记录里")).ToArray();
        Check(infoButtons.Length == 1 && AutomationProperties.GetName(infoButtons[0]).Length > 0, "Import info icon missing");
        var projectAll = Children(ui.Snapshot(4, state)).ToArray();
        Func<string, Button> projectButton = name => projectAll.OfType<Button>().Single(b => AutomationProperties.GetName(b) == name);
        var toolbar = new[] { projectButton("同步会话…"), projectButton("识别并导入"), projectButton("添加目录"), projectButton("刷新状态") };
        Check(toolbar.All(b => Canvas.GetTop(b) == 56 && b.Height == 44), "Project buttons share the title row");
        for (int i = 0; i + 1 < toolbar.Length; i++) Check(Canvas.GetLeft(toolbar[i]) + toolbar[i].Width + 10 == Canvas.GetLeft(toolbar[i + 1]), "Project buttons sit side by side: " + i);
        Check(Canvas.GetLeft(toolbar[3]) + toolbar[3].Width == 772 && toolbar[3].Width == 44 && toolbar[3].Content is TextBlock, "Refresh is an icon button at the right edge");
        foreach (int host in new[] { 0, 1 }) {
            var info = projectAll.OfType<Button>().Single(b => (b.ToolTip as string ?? "").StartsWith(host == 0 ? "把会话清理后同步" : "从各账号本机记录里"));
            Check(Canvas.GetLeft(info) > Canvas.GetLeft(toolbar[host]) && Canvas.GetLeft(info) + info.Width <= Canvas.GetLeft(toolbar[host]) + toolbar[host].Width && Canvas.GetTop(info) >= 56 && Canvas.GetTop(info) + info.Height <= 100, "Info icon sits inside its button: " + host);
        }
        var removedTexts = new[] { "所有账号共用一份本机项目入口", "共享目录中的代码", "同一项目请轮流使用", "本机目录入口", "选择账号后会复制路径", "添加一个已有文件夹", "查看实例启动、关闭与异常信息", "调整启动器自身的行为", "近 7 天 · 只记录", "依据：", "这些设置只影响本启动器", "语言更改在下次打开", "日志记录保存在数据目录", "安全确认和错误弹窗始终保留", "不会自动联网检查", "关闭窗口只隐藏", "非官方本地工具", "更改即时保存并生效" };
        foreach (int index in new[] { 1, 2, 3, 4 }) {
            var texts = Children(ui.Snapshot(index, state)).OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
            foreach (string removed in removedTexts) Check(!texts.Any(t => t.Contains(removed)), "Removed hint text on page " + index + ": " + removed);
        }
        Check(Children(ui.Snapshot(3, state)).OfType<TextBlock>().Any(t => t.Text == Diagnostics.Redact(LauncherSettings.DataDirectory)), "Data directory path stays in settings");
        var all = Children(ui.Snapshot(3, state)).ToArray();
        Func<string, CheckBox> toggle = name => all.OfType<CheckBox>().Single(b => AutomationProperties.GetName(b) == name);
        Func<string, ComboBox> choice = name => all.OfType<ComboBox>().Single(b => AutomationProperties.GetName(b) == name);
        Func<string, Button> button = id => all.OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == id || AutomationProperties.GetName(b) == id);
        Action<System.Windows.Controls.Primitives.ButtonBase> click = b => typeof(System.Windows.Controls.Primitives.ButtonBase).GetMethod("OnClick", flags).Invoke(b, null);
        Func<System.Threading.Tasks.Task> check = () => (System.Threading.Tasks.Task)typeof(LauncherUI).GetMethod("CheckUpdate", flags).Invoke(ui, new object[] { false });

        foreach (string tab in new[] { "常规", "启动行为", "外观", "数据与存储", "通知", "关于" }) Check(all.OfType<Button>().Count(b => AutomationProperties.GetName(b) == tab) == 1, "Settings tab missing: " + tab);
        Check(!all.OfType<FrameworkElement>().Any(e => e is TextBlock && new[] { "默认浏览器", "启动间隔", "默认打开方式" }.Contains(((TextBlock)e).Text)), "Fake settings must be removed");
        Check(!all.OfType<Button>().Any(b => new[] { "SaveSettings", "UndoSettings" }.Contains(AutomationProperties.GetAutomationId(b))), "Save and undo buttons must be removed");
        Check(toggle("显示水墨插画").IsChecked == true && toggle("允许检查 GitHub 更新").IsChecked == false && !File.Exists(settingsFile), "Settings must start from saved defaults");
        click(toggle("显示水墨插画"));
        Check(toggle("显示水墨插画").IsChecked == false && !LauncherSettings.Load(settingsFile).ShowArtwork, "Toggle must save immediately");
        click(toggle("显示水墨插画"));
        Check(LauncherSettings.Load(settingsFile).ShowArtwork, "Toggle back must save immediately");
        Check(choice("未恢复时的启动页面").IsEnabled, "Start page selectable when not restoring");
        click(toggle("恢复启动器上次页面"));
        Check(!choice("未恢复时的启动页面").IsEnabled && LauncherSettings.Load(settingsFile).RememberPage, "Start page disabled while restoring last page");
        click(toggle("恢复启动器上次页面"));

        var addLog = typeof(LauncherUI).GetMethod("AddLog", flags);
        for (int i = 0; i < 600; i++) addLog.Invoke(ui, new object[] { "合成日志 " + i });
        var logs = (System.Collections.IList)typeof(LauncherUI).GetField("logs", flags).GetValue(ui);
        Check(logs.Count == 500, "Default log limit must be 500");
        choice("启动器日志保留上限").SelectedIndex = 0;
        click(toggle("显示水墨插画")); click(toggle("显示窗口内提示"));
        var saved = LauncherSettings.Load(settingsFile);
        Check(saved.LogLimit == 100 && !saved.ShowArtwork && !saved.LocalNotifications && saved.LoadError == null, "Each change must be written");
        Check(logs.Count == 100, "Saved log limit must trim memory logs");
        var artwork = (List<UIElement>)typeof(LauncherUI).GetField("artwork", flags).GetValue(ui);
        Check(artwork.Count > 0 && artwork.All(e => e.Visibility == Visibility.Collapsed), "Artwork must follow the saved setting");
        Check(!ui.Notify("测试"), "Notifications off must not show the toast");
        ui.ResetSettings();
        Check(LauncherSettings.Load(settingsFile).SameAs(new LauncherSettings()) && artwork.All(e => e.Visibility == Visibility.Visible) && ui.Notify("测试"), "Reset must save and apply defaults");

        // 更新入口：未开启时不发请求；开启即保存。
        int before = Updates.Requests;
        check().Wait();
        Check(Updates.Requests == before, "Update check must not run while disabled");
        click(toggle("允许检查 GitHub 更新"));
        Check(LauncherSettings.Load(settingsFile).AllowUpdates, "Updates switch must save immediately");
        check().Wait();
        Check(Updates.Requests == before, "Old update preference never authorizes a background request");
        click(toggle("允许检查 GitHub 更新"));
        Check(!LauncherSettings.Load(settingsFile).AllowUpdates, "Updates must be off again");
        string diagnostics = ui.DiagnosticsText();
        Check(diagnostics.Contains(Updates.DisplayVersion) && diagnostics.Contains("GitHub updates disabled") && !diagnostics.Contains(":\\"), "Diagnostics must contain only version, OS and network switch");
    }
    static void TestSharedClaudeReads() {
        string root = Directory.CreateDirectory(Path.Combine(KnownFolderPaths.FixtureRoot, "shared-read")).FullName;
        string name = Path.Combine(root, ".claude.json"), sessions = Path.Combine(root, "sessions");
        File.WriteAllText(name, "{\"oauthAccount\":{\"displayName\":\"Example\"}}");
        var acl = new DirectorySecurity();
        acl.SetAccessRuleProtection(true, false);
        acl.AddAccessRule(new FileSystemAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User,
            FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));
        Directory.CreateDirectory(sessions, acl);
        string org = Directory.CreateDirectory(Path.Combine(sessions, Guid.NewGuid().ToString(), Guid.NewGuid().ToString())).FullName;
        string record = Path.Combine(org, "local_" + Guid.NewGuid() + ".json");
        File.WriteAllText(record, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(
            new { sessionId = "local_test", cwd = root, originCwd = "" }));
        // Windows 双向核对共享模式。先持有写入与替换权限，再调用真实读路径，避免靠计时制造竞态。
        Func<string, FileStream> writer = file => new FileStream(file, FileMode.Open, FileSystemRights.Write | FileSystemRights.Delete,
            FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.None);
        using (writer(name)) using (writer(record)) {
            Check(CodeUserName.Read(name) == "Example", "Display name read shares write and delete access");
            var found = Projects.Discover(new[] { sessions });
            Check(found.Rejected == 0 && found.Paths.SequenceEqual(new[] { root }), "Project discovery shares write and delete access");
            bool blocked = false;
            try { using (LocalFiles.OpenRead(name, 1024)) { } } catch (IOException) { blocked = true; }
            Check(blocked, "Default manager file sharing remains restrictive");
        }
    }
    // SPEC 账号与日志交互：搜索、状态筛选、别名、可见选择（01、02 为合成运行中进程；其余是否显示取决于本机已有目录，不作断言）。
    static void TestAccountsPage(LauncherUI ui, string settingsFile, List<Instance> state) {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var page = ui.Snapshot(1, state);
        Check(Children(page).OfType<TextBlock>().Any(t => t.Text == "最近会话") && !Children(page).OfType<TextBlock>().Any(t => t.Text == "用量趋势"), "Recent sessions replaced the usage trend page");
        Check(!Children(page).OfType<Button>().Any(b => AutomationProperties.GetName(b) == "同步配置…" || AutomationProperties.GetName(b) == "复制选中路径"), "Old account actions are removed");
        Func<string, int> named = text => Children(ui.Snapshot(1, state)).OfType<TextBlock>().Count(t => t.Text == text);
        Check(named("账号 02") == 1 && typeof(LauncherUI).GetField("CodeNameFiles",flags)==null,"No Claude configuration reads for display names");
        var aliases = (Dictionary<int, string>)typeof(LauncherUI).GetField("accountNames", flags).GetValue(ui);
        aliases[2] = "工作";
        Check(named("工作 · 02") == 1, "Existing aliases still display on the card");
        aliases.Remove(2);
        Check(named("账号 02") == 1, "Missing alias falls back to the slot number");
    }
    // SPEC 本地界面用量 [Windows]：卡片显示合成观察记录；关闭显示后清空并删除记录文件。不读取真实 Claude。
    static void TestUsageCards(LauncherUI ui, string settingsFile, List<Instance> state) {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var page = ui.Snapshot(0, state);
        Func<IEnumerable<string>> texts = () => Children(page).OfType<TextBlock>().Select(t => t.Text).ToList();
        Check(texts().Contains("—") && texts().Contains("无记录"), "Missing history is never advertised as live");
        DateTime at = DateTime.Now.AddMinutes(-1);
        ui.SetUsage(2, new UsageRecord { Status = UsageInterface.Observed, Weekly = new UsageMetric { Percent = 11, Reset = "周三19:00 重置", Observed = at } });
        Check(texts().Contains("11%") && texts().Contains("5-hour") && texts().Contains("weekly") && texts().Contains("历史 " + at.ToString("MM-dd HH:mm")), "Values explicitly timestamped as historical");
        var cards = (System.Collections.IDictionary)typeof(LauncherUI).GetField("cards", flags).GetValue(ui);
        var values = (TextBlock[])cards[2].GetType().GetField("Values").GetValue(cards[2]);
        var illustration = (Border)cards[2].GetType().GetField("Artwork").GetValue(cards[2]);
        var informationFade = (System.Windows.Media.LinearGradientBrush)((Image)illustration.Child).OpacityMask;
        Check(informationFade.GradientStops.First().Color.A == 0 && informationFade.GradientStops[2].Color.A == 45 && informationFade.GradientStops.Last().Color.A == 255, "White overlay fades from fully opaque at left to transparent at right");
        var panorama = ((Image)illustration.Child).Source as System.Windows.Media.Imaging.BitmapSource;
        Check(panorama != null && panorama.PixelWidth == 1960 && panorama.PixelHeight == 310 && Math.Abs((double)panorama.PixelWidth / panorama.PixelHeight - 784.0 / 124) < 0.02, "Card uses the new lossless 1960x310 banner directly");
        var quotaAreas = (Canvas[])cards[2].GetType().GetField("Quotas").GetValue(cards[2]);
        Check(Canvas.GetLeft(quotaAreas[0]) == 212 && Canvas.GetLeft(quotaAreas[1]) == 324, "Quota rings sit closer to the account name");
        foreach (var area in quotaAreas) {
            var track = area.Children.OfType<System.Windows.Shapes.Ellipse>().Single();
            Check(track.Fill == null && Canvas.GetTop(area) + Canvas.GetTop(track) + track.Height / 2 == 62, "Ring centers align with the card center and have transparent interiors");
        }
        Check(illustration.Opacity == 1, "Observed usage preserves artwork prominence");
        ui.SetUsage(2, new UsageRecord { Status = "未观察到 Code 用量" });
        Check(illustration.Opacity == 1 && values.All(v => v.Text == "—") && quotaAreas.All(q => q.Visibility == Visibility.Visible), "Missing metrics preserve artwork and show both placeholders");
        ui.SetUsage(2, new UsageRecord { Status = UsageInterface.Observed, Weekly = new UsageMetric { Percent = 11, Reset = "周三19:00 重置", Observed = at } });
        Check(illustration.Opacity == 1, "Receiving usage does not fade the full card");
        Check(values[0].Text == "—" && (values[1].ToolTip as string).Contains("已停止读取 Claude 界面"), "No tooltip encourages changing the official interface");
        ui.SetUsage(2, new UsageRecord { Status = UsageInterface.Observed, FiveHour = new UsageMetric { Percent = 0, Reset = UsageInterface.FiveHourEstimate, Observed = at } });
        Check(values[0].Text == "≈0%" && texts().Any(t=>t.StartsWith("历史 ")), "Estimated zero distinguished from live data");
        Check(UsageInterface.QuotaColor(59.9) == "#3C8A68" && UsageInterface.QuotaColor(60) == "#B88619" && UsageInterface.QuotaColor(80) == "#B88619" && UsageInterface.QuotaColor(80.1) == "#C64D40", "Quota color boundaries");
        var observed = new DateTime(2026, 11, 4, 18, 0, 0);
        var metric = new UsageMetric { Observed = observed, Reset = "周三19:00 重置" };
        Check(UsageInterface.ResetCountdown(metric, observed) == "1h" && UsageInterface.ResetCountdown(metric, observed.AddMinutes(1)) == "59m", "Countdown advances from the observation date");
        Check(UsageInterface.ResetCountdown(metric, observed.AddHours(2)) == "0m", "Expired reset must not roll forward");
        metric.Reset = "Resets 7pm";
        Check(UsageInterface.ResetCountdown(metric, observed) == "1h", "English reset clock");
        metric.Reset = "Resets in 2 hours 30 minutes";
        Check(UsageInterface.ResetCountdown(metric, observed) == "2h 30m", "Hours and minutes without seconds or reset suffix");
        Check(UsageInterface.ResetCountdown(metric, observed.AddMinutes(30)) == "2h", "Relative reset");
        metric.Reset = "周六19:00 重置";
        Check(UsageInterface.ResetCountdown(metric, observed) == "3d 1h", "Day countdown omits minutes");
        metric.Reset = "unknown";
        Check(UsageInterface.ResetCountdown(metric, observed) == "" && UsageInterface.ResetCountdown(null, observed) == "", "Unknown reset preserves source and absent data stays empty");
        Check(LauncherUI.QuotaRing(0).IsEmpty() && !LauncherUI.QuotaRing(100).IsEmpty(), "Ring endpoints");
        var ring = (System.Windows.Media.PathGeometry)LauncherUI.QuotaRing(25);
        Check(ring.Figures[0].StartPoint == new Point(29, 55.5) && ((System.Windows.Media.ArcSegment)ring.Figures[0].Segments[0]).SweepDirection == System.Windows.Media.SweepDirection.Clockwise, "Ring starts at bottom and follows the left side clockwise");
        string usageFile = Path.Combine(Path.GetDirectoryName(settingsFile), "usage-observations.json");
        File.WriteAllText(usageFile, "{}");
        var all = Children(ui.Snapshot(3, state)).ToArray();
        var toggle = all.OfType<CheckBox>().Single(b => AutomationProperties.GetName(b) == "显示历史用量");
        Check(toggle.IsChecked == true, "Usage display defaults on");
        typeof(System.Windows.Controls.Primitives.ButtonBase).GetMethod("OnClick", flags).Invoke(toggle, null);
        typeof(LauncherUI).GetMethod("SaveSettings", flags).Invoke(ui, null);
        page = ui.Snapshot(0, state);
        Check(!File.Exists(usageFile) && !texts().Contains("11%") && !texts().Contains("本地用量显示已关闭"), "Turning usage off must clear values and delete observations silently");
        Check(quotaAreas.All(q => q.Visibility == Visibility.Collapsed), "Turning usage off hides placeholders too");
    }
    static void TestLogsPage(LauncherUI ui, string settingsFile, List<Instance> state) {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var logs = (List<LogEntry>)typeof(LauncherUI).GetField("logs", flags).GetValue(ui);
        var addLog = typeof(LauncherUI).GetMethod("AddLog", flags);
        var render = typeof(LauncherUI).GetMethod("RenderLogs", flags);
        logs.Clear();
        addLog.Invoke(ui, new object[] { "账号 02 启动失败" });
        for (int i = 0; i < 15; i++) addLog.Invoke(ui, new object[] { "普通信息 " + i });
        logs[logs.Count - 2].At = DateTime.Now.AddMinutes(-10); // “普通信息 0”（系统）
        var all = Children(ui.Snapshot(2, state)).ToArray();
        Func<string, ComboBox> choice = name => all.OfType<ComboBox>().Single(b => AutomationProperties.GetName(b) == name);
        var search = all.OfType<TextBox>().Single(b => AutomationProperties.GetName(b) == "搜索日志");
        var prev = all.OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "LogPrevious");
        var next = all.OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "LogNext");
        var rows = (Canvas)typeof(LauncherUI).GetField("logRows", flags).GetValue(ui);
        Action<System.Windows.Controls.Primitives.ButtonBase> click = b => typeof(System.Windows.Controls.Primitives.ButtonBase).GetMethod("OnClick", flags).Invoke(b, null);
        Func<int> visibleEntries = () => rows.Children.OfType<TextBox>().Count();

        render.Invoke(ui, null);
        Check(visibleEntries() == 10 && !prev.IsEnabled && next.IsEnabled, "First page shows 10 entries");
        click(next);
        Check(visibleEntries() == 6 && prev.IsEnabled && !next.IsEnabled, "Second page shows the remainder");
        search.Text = "失败";
        Check(visibleEntries() == 1 && !prev.IsEnabled && !next.IsEnabled, "Search resets to first page and filters");
        search.Text = "";
        choice("日志级别筛选").SelectedIndex = 3;
        Check(visibleEntries() == 1, "Level filter");
        choice("日志级别筛选").SelectedIndex = 0; choice("日志实例筛选").SelectedIndex = 3;
        Check(visibleEntries() == 1, "Instance filter (Claude 2)");
        choice("日志实例筛选").SelectedIndex = 1;
        Check(choice("日志时间范围").Items.Cast<string>().SequenceEqual(new[] { "最近 7 天", "最近 24 小时", "最近 1 小时", "最近 5 分钟", "本次运行", "全部时间" }) && choice("日志时间范围").SelectedIndex == 0, "Time filter options and 7-day default");
        choice("日志时间范围").SelectedIndex = 3;
        Check(LauncherUI.FilterLogs(logs, "", "系统", null, DateTime.Now.AddMinutes(-5)).Count == 14 && visibleEntries() == 10, "Time filter excludes entries older than 5 minutes");
        search.Text = "不存在的内容";
        Check(visibleEntries() == 0 && rows.Children.OfType<TextBlock>().Any(t => t.Text.StartsWith("没有匹配的日志")), "Empty filtered result explains itself");
        search.Text = ""; choice("日志实例筛选").SelectedIndex = 0; choice("日志时间范围").SelectedIndex = 5;
        var pager = (StackPanel)typeof(LauncherUI).GetField("logPager", flags).GetValue(ui);
        var pageButtons = pager.Children.OfType<Button>().Where(b => AutomationProperties.GetName(b).StartsWith("第 ")).ToList();
        Check(pageButtons.Count == 2 && pager.Children[0] == prev && pager.Children[pager.Children.Count - 1] == next, "Numbered pager: previous, 1, 2, next");
        click(pageButtons[1]);
        Check(visibleEntries() == 6 && prev.IsEnabled, "Page number navigates");
        var summary = (TextBlock)typeof(LauncherUI).GetField("logSummary", flags).GetValue(ui);
        Check(summary.Text == "共 16 条日志", "Summary text: " + summary.Text);
        choice("日志时间范围").SelectedIndex = 0;
        string exported = LauncherUI.LogText(LauncherUI.FilterLogs(logs, "信息", null, null, null));
        string[] lines = exported.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        Check(lines.Length == 15 && lines[0].EndsWith("普通信息 0") && lines[14].EndsWith("普通信息 14"), "Export writes all filtered entries oldest first");
        Check(rows.Children.OfType<TextBox>().All(t => t.IsReadOnly && t.ToolTip is string), "Log text is read-only, selectable and has a full-text tooltip");

        // 持久化：写入启动器自己的日志文件（临时目录），重启后恢复；“本次运行”只含新进程的记录。
        string logFile = Path.Combine(Path.GetDirectoryName(settingsFile), "launcher-log.json");
        var saved = LogStore.Load(logFile);
        Check(saved.Count == logs.Count && saved[0].Text == logs[0].Text, "Logs must be written to launcher-log.json");
        System.Threading.Thread.Sleep(20);
        var restarted = new LauncherUI(new LauncherSettings(), settingsFile);
        var restored = (List<LogEntry>)typeof(LauncherUI).GetField("logs", flags).GetValue(restarted);
        Check(restored.Count == saved.Count + 1 && restored.Any(e => e.Text == "账号 02 启动失败"), "Logs must survive a restart");
        ((ComboBox)typeof(LauncherUI).GetField("logTime", flags).GetValue(restarted)).SelectedIndex = 4;
        var thisRun = (List<LogEntry>)typeof(LauncherUI).GetMethod("FilteredLogs", flags).Invoke(restarted, null);
        Check(thisRun.Count == 1 && thisRun[0].Text == "启动器已完成初始化", "“本次运行” must only show entries since this launch");
    }
    static void TestLaunches() {
        string fixture = Path.Combine(Path.GetTempPath(), "claude-launch-test-" + Guid.NewGuid().ToString("N"), "客户 测试 & O'Neil");
        Directory.CreateDirectory(fixture);
        string executable = Path.Combine(fixture, "启动探针.exe");
        File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location, executable);
        string roaming = Path.Combine(fixture, "Roaming");
        try {
            var running = new List<Instance>();
            for (int n = 1; n <= 10; n++) {
                Check(Core.NeedsLaunch(n, running), "New slot blocked by an existing account");
                var info = Core.PrepareLaunch(n, executable, roaming);
                info.Arguments += " --launcher-test-probe";
                info.UseShellExecute = false; info.CreateNoWindow = true; info.RedirectStandardOutput = true;
                using (var process = System.Diagnostics.Process.Start(info)) {
                    string[] output = process.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(x))).ToArray();
                    Check(process.WaitForExit(10000) && process.ExitCode == 0, "Launch probe failed");
                    string argument = output.Length < 2 ? "" : output[1];
                    Check(output.Length == (n == 1 ? 1 : 2) && argument == (n == 1 ? "" : "--user-data-dir=" + Core.Folder(n, roaming)), "Account path was split or altered during process launch");
                    Check(output[0] == "env:" + (n == 1 ? "" : Core.CodeConfig(Core.Folder(n, roaming))), "CLAUDE_CONFIG_DIR not passed (or leaked into 01)");
                }
                if (n > 1) {
                    string folder = Core.Folder(n, roaming), marker = Path.Combine(folder, "existing-data.txt");
                    Check(Directory.Exists(folder), "New account directory was not created");
                    File.WriteAllText(marker, "account-" + n);
                    Core.PrepareLaunch(n, executable, roaming);
                    Check(File.ReadAllText(marker) == "account-" + n, "Reopening destroyed account data");
                    for (int prior = 2; prior < n; prior++) Check(File.ReadAllText(Path.Combine(Core.Folder(prior, roaming), "existing-data.txt")) == "account-" + prior, "Adding account changed an existing account");
                }
                running.Add(new Instance { Number=n, ProcessId=1000+n });
                Check(!Core.NeedsLaunch(n, running), "Repeated click should reuse running account");
            }
        } finally {
            string parent = Path.GetFullPath(Path.GetDirectoryName(fixture));
            if (!parent.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(parent).StartsWith("claude-launch-test-")) throw new IOException("Invalid launch fixture cleanup root");
            RecycleBin.Move(parent);
        }
    }
}

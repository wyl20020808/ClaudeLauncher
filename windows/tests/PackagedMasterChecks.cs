// Built against the two shipped binaries by test-master-package.ps1. No launcher source is linked.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using ClaudeLauncher;

internal static partial class PackagedMasterChecks {
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern void GetSystemTimePreciseAsFileTime(out long time);
    const BindingFlags member=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static int checks;
    static T Field<T>(object instance,string name) { return (T)instance.GetType().GetField(name,member).GetValue(instance); }
    static void Set(object instance,string name,object value){instance.GetType().GetField(name,member).SetValue(instance,value);}
    static object Call(object instance,string name,params object[] args) {
        return instance.GetType().GetMethod(name,member).Invoke(instance,args);
    }
    static void Click(object window,string field) {
        Field<Button>(window,field).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Check(bool ok,string name) { if(!ok)throw new Exception(name);checks++; }
    static void Wait(Func<bool> ready,string name) {
        var timeout=Stopwatch.StartNew();
        while(!ready() && timeout.ElapsedMilliseconds<18000) {
            var frame=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
            Dispatcher.PushFrame(frame);System.Threading.Thread.Sleep(10);
        }
        Check(ready(),name);
    }
    [STAThread] public static int Main(string[] args) {
        if(args.Contains("--fixture-helper")) {
            int port=Int32.Parse(args[Array.IndexOf(args,"--fixture-helper")+1]);
            using(var socket=new TcpClient(AddressFamily.InterNetwork)) {
                socket.Connect(IPAddress.Loopback,port);
                Console.WriteLine(Process.GetCurrentProcess().Id);Console.Out.Flush();Console.ReadLine();
            }
            return 0;
        }
        if(args.Contains("--fixture")) {
            // Only this independent fixture generates a TCP connection, to the fixture listener.
            using(var endpoint=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            using(var connection=new TcpClient(AddressFamily.InterNetwork)) {
                int pos=Array.IndexOf(args,"--fixture");
                int port=Int32.Parse(args[pos+1]);
                connection.Connect(IPAddress.Loopback,port);
                Process helper=null;
                try {
                    if(args.Length>pos+2) {
                        var start=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"--fixture-helper "+Int32.Parse(args[pos+2])+" --type=renderer"){
                            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardInput=true
                        };
                        helper=Process.Start(start);
                        if(helper.StandardOutput.ReadLine()!=helper.Id.ToString())throw new IOException("Renderer fixture did not open its socket");
                    }
                    Console.WriteLine(((IPEndPoint)endpoint.Client.LocalEndPoint).Port);
                    if(helper!=null)Console.WriteLine(helper.Id);
                    Console.Out.Flush();Console.ReadLine();
                } finally {
                    if(helper!=null)using(helper){helper.StandardInput.Close();if(!helper.WaitForExit(3000))throw new IOException("Renderer fixture did not exit");}
                }
            }
            return 0;
        }
        try { return Run(args); } catch(Exception e) { Console.Error.WriteLine(e);return 1; }
    }
    const BindingFlags statics=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    static bool Within(string root,string path) {
        return !String.IsNullOrWhiteSpace(path) && Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    }
    static void CheckHostPaths(object ui,object monitor,string root,string local) {
        foreach(string field in new[]{"settingsPath","lastPagePath","namesPath","logPath","usagePath"})
            Check(Within(root,Field<string>(ui,field)),"Host path is in isolated fixture: "+field);
        Check(monitor.GetType().GetField("inputsPath",member)==null && Field<string>(monitor,"recordBase")==local,
              "Explicit host settings and record broker paths resolve inside fixture");
    }
    static bool IsRecording(object monitor) {return (bool)monitor.GetType().GetProperty("Recording",member).GetValue(monitor,null);}
    static string Status(object monitor) {return (string)monitor.GetType().GetProperty("Status",member).GetValue(monitor,null);}
    static IEnumerable<DependencyObject> Descendants(DependencyObject root) {
        yield return root;
        foreach(var node in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach(var child in Descendants(node))yield return child;
    }
    static void CheckWriteFailures(object monitor,string records) {
        int count=Directory.GetFiles(records,"session-*.jsonl").Length;
        var original=Directory.GetAccessControl(records);
        var denied=Directory.GetAccessControl(records);
        using(var user=WindowsIdentity.GetCurrent())
            denied.AddAccessRule(new FileSystemAccessRule(user.User,FileSystemRights.CreateFiles,AccessControlType.Deny));
        Directory.SetAccessControl(records,denied);
        try {
            Click(monitor,"start");
            Wait(()=>!IsRecording(monitor) && Status(monitor).Contains("权限"),"Broker refusal displays the failed recording permission");
            Check(Directory.GetFiles(records,"session-*.jsonl").Length==count,"Access-denied operation created no session file");
        } finally {
            denied.SetSecurityDescriptorBinaryForm(original.GetSecurityDescriptorBinaryForm(),AccessControlSections.Access);
            Directory.SetAccessControl(records,denied);
        }
        string cap=Path.Combine(records,"report-capacity-fixture.txt");
        using(var f=new FileStream(cap,FileMode.CreateNew))f.SetLength(64L*1024*1024);
        try {
            Click(monitor,"start");
            Wait(()=>!IsRecording(monitor) && Status(monitor).Contains("容量"),"Capacity prevents recording before creation");
            Check(Directory.GetFiles(records,"session-*.jsonl").Length==count,"Capacity failure created no session file");
        } finally {File.Delete(cap);}
    }
    static void CheckPreferenceAndInterruption(string root,string local,string records) {
        string settings=Path.Combine(root,"restart-settings.json");
        Func<LauncherUI> open=()=>(LauncherUI)Activator.CreateInstance(typeof(LauncherUI),member,null,
            new object[]{LauncherSettings.Load(settings),settings,false},null);
        File.WriteAllText(settings,"{\"version\":1,\"autoNetworkRecording\":true,\"allowUpdates\":true,\"refreshInterval\":1}");
        bool hadDirectory=Directory.Exists(records);
        int count=hadDirectory ? Directory.GetFiles(records,"session-*.jsonl").Length : 0;
        var ui=open();
        var page=(DependencyObject)Call(ui,"Snapshot",3,new List<Instance>());
        Check(!Descendants(page).OfType<CheckBox>().Any(t=>AutomationProperties.GetName(t)=="打开 Claude Master 时自动记录"),"Cannot grant persistent recording permission");
        Check(Field<object>(ui,"networkMonitor")==null && !LauncherSettings.Load(settings).Values().ContainsKey("autoNetworkRecording"),"Prior recording consent is ignored");
        Check(typeof(LauncherUI).GetField("timer",member)==null && typeof(LauncherUI).GetField("processWatch",member)==null,"No passive process poller or exit listener");
        Check(!typeof(LauncherUI).Assembly.GetReferencedAssemblies().Any(a=>a.Name=="UIAutomationClient"),"No client reading the official accessibility tree");
        var reopened=open();
        int networkPage=Array.IndexOf(LauncherSettings.Pages,"network");
        if(networkPage>=0) {
            var tab=Field<Button[]>(reopened,"nav")[networkPage];
            tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var panel=Field<Grid[]>(reopened,"pages")[networkPage];
            Check(panel.Visibility==Visibility.Visible && Descendants(panel).OfType<Button>().Any(b=>AutomationProperties.GetAutomationId(b)=="PrivacyCheck" &&
                (string)b.Content=="开始检测") && Field<object>(reopened,"privacyWindow")==null,"Packaged Network check opens inline and waits for a click");
            Console.WriteLine("NETWORK PAGE PASS: dedicated page, manual check, no automatic recording");
        }
        Check(Field<object>(reopened,"networkMonitor")==null && Directory.Exists(records)==hadDirectory && (!hadDirectory || Directory.GetFiles(records,"session-*.jsonl").Length==count),"Reopen creates no worker or journal");
        var monitor=Call(ui,"EnsureNetworkMonitor");
        try {
            CheckHostPaths(ui,monitor,root,local);
            Click(monitor,"start");
            Wait(()=>IsRecording(monitor),"Explicit click starts the collector");
            Call(Application.Current,"OnDeactivated",EventArgs.Empty);
            Wait(()=>!IsRecording(monitor) && !Field<bool>(monitor,"stopping"),"Switching away stops the manual session");
            Call(Application.Current,"OnActivated",EventArgs.Empty);
            Check(!IsRecording(monitor) && !Field<bool>(monitor,"starting"),"Returning to Master cannot resume recording");
            Click(monitor,"start");
            Wait(()=>IsRecording(monitor),"Fresh click starts the collector before fixture interruption");
            var owned=Field<Process>(monitor,"worker");
            Check(String.Equals(owned.MainModule.FileName,Path.Combine(root,"ClaudeNetworkObserver.exe"),StringComparison.OrdinalIgnoreCase),"Only terminate this test's packaged collector");
            owned.Kill();
            Wait(()=>!IsRecording(monitor) && Status(monitor).Contains("未记录"),"Collector interruption exposes the end of valid collection");
        } finally {Call(monitor,"Finish");}
    }
    static bool HasSocket(string report,string kind,string protocol) {
        return report.Split('\n').Any(line=>line.Contains(kind) && line.Contains(protocol));
    }
    static string CheckExport(object monitor,string records,string name) {
        var preview=System.Text.Encoding.UTF8.GetBytes(Field<TextBox>(monitor,"report").Text);
        var before=new HashSet<string>(Directory.GetFiles(records),StringComparer.OrdinalIgnoreCase);
        string saved=null;
        Click(monitor,"save");
        Wait(()=>{
            if(Field<string>(monitor,"reportWriteId")!=null)return false;
            var added=Directory.GetFiles(records).Where(path=>!before.Contains(path)).ToArray();
            if(added.Length>1)throw new IOException("One export created more than one file");
            if(added.Length==0)return false;
            saved=added[0];
            if(!Path.GetFileName(saved).StartsWith("report-",StringComparison.Ordinal) ||
                !String.Equals(Path.GetExtension(saved),".txt",StringComparison.OrdinalIgnoreCase) ||
                !Field<TextBlock>(monitor,"state").Text.EndsWith(saved,StringComparison.OrdinalIgnoreCase))return false;
            using(var input=new FileStream(saved,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using(var copy=new MemoryStream()) {
                input.CopyTo(copy);
                return copy.ToArray().SequenceEqual(preview);
            }
        },name);
        return saved;
    }
    sealed class FixturePipeMirror : TextWriter {
        readonly object original;
        internal string Line;
        public override System.Text.Encoding Encoding { get{return System.Text.Encoding.UTF8;} }
        internal FixturePipeMirror(object destination){original=destination;}
        public override void WriteLine(string line){
            if(Line!=null || !(bool)Call(original,"TrySend",line))throw new IOException("Fixture could not forward the original command");
            Line=line;
        }
    }
    static void VerifyRootsCommand(object monitor,List<Instance> expected,int rendererPid,int parentPid) {
        var original=Field<object>(monitor,"input");
        var mirror=new FixturePipeMirror(original);
        var pipe=Activator.CreateInstance(original.GetType(),member,null,new object[]{mirror,new Action(()=>{})},null);
        Set(monitor,"input",pipe);
        try {Call(monitor,"SendRoots");}
        finally {
            Set(monitor,"input",original);Call(pipe,"Close",false);
            if(!(bool)Call(pipe,"Finished",2000))throw new TimeoutException("Fixture roots forwarding");
        }
        var msg=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(mirror.Line);
        var roots=((object[])msg["roots"]).Cast<Dictionary<string,object>>().ToArray();
        Check((string)msg["op"]=="roots" && (bool)msg["healthy"] && roots.Length==2,"Production pipe forwarded a healthy two-root command");
        foreach(var item in expected) {
            var root=roots.Single(row=>(int)row["account"]==item.Number);
            bool samePid=(int)root["pid"]==item.ProcessId,sameBirth=Convert.ToInt64(root["born"])==new DateTimeOffset(item.Started).ToUnixTimeMilliseconds();
            bool sameImage=String.Equals((string)root["image"],item.Executable,StringComparison.OrdinalIgnoreCase);
            Console.WriteLine("ROOT COMMAND fixture account={0} pid={1} same-birth-ms={2} same-image={3}",item.Number,item.ProcessId,sameBirth,sameImage);
            Check(samePid && sameBirth && sameImage,"The worker received the verified account, PID, creation time and image");
        }
        var candidates=((object[])msg["candidates"]).Cast<Dictionary<string,object>>().ToArray();
        using(var child=Process.GetProcessById(rendererPid))
            Check(!(bool)msg["candidatePartial"] && candidates.Length==1 && (int)candidates[0]["pid"]==rendererPid &&
                  (int)candidates[0]["parent"]==parentPid && Convert.ToInt64(candidates[0]["born"])==new DateTimeOffset(child.StartTime).ToUnixTimeMilliseconds(),
                  "Production root command contains only the independently confirmed renderer, parent and birth");
    }
    static int Run(string[] args) {
        bool retainExport=args.Contains("--retain-fixture-report");
        bool previousReport=args.Contains("--previous-report-format");
        bool startupReport=!previousReport && !args.Contains("--previous-startup-format");
        bool startupSeries=args.Contains("--startup-series") && startupReport;
        args=args.Where(a=>a!="--retain-fixture-report" && a!="--previous-report-format" && a!="--previous-startup-format" && a!="--startup-series").ToArray();
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string local=Path.Combine(root,"fixture-local"),roaming=Path.Combine(root,"fixture-roaming");
        string image=Path.Combine(local,@"Programs\Claude\Claude.exe"),selected=Path.Combine(root,"selected.log");
        string records=Path.Combine(local,"Claude Master","Network Records");
        var assembly=typeof(LauncherUI).Assembly;
        var folders=assembly.GetType("ClaudeLauncher.KnownFolderPaths",true);
        folders.GetMethod("UseFixture",statics).Invoke(null,new object[]{root});
        folders.GetMethod("AssertFixture",statics).Invoke(null,null);
        Check(Core.Root==roaming && ProfileDeletion.Local==local && Within(root,Diagnostics.DirectoryPath)
              && Within(root,Path.GetTempPath()),"Preflight verified native Known Folders and temp before WPF");
        assembly.GetType("ClaudeLauncher.NetworkMonitorWindow",true).GetField("RecordBaseOverride",statics).SetValue(null,local);
        if(args.SequenceEqual(new[]{"--verify-isolation"})) {Console.WriteLine("Native paths preflight passed");return 0;}
        Directory.CreateDirectory(Path.GetDirectoryName(image));Directory.CreateDirectory(roaming);
        File.Copy(typeof(PackagedMasterChecks).Assembly.Location,image);
        File.WriteAllText(selected,"# fixture A - no connection record\n",new System.Text.UTF8Encoding(false));
        string other=Path.Combine(root,"alternate-empty.log");File.WriteAllText(other,"");
        string settings=Path.Combine(root,"fixture-settings.json");
        string config=Path.Combine(root,"unselected-fixture-config.yaml");
        File.WriteAllText(config,"fixture: keep\n");
        var preferences=new LauncherSettings();preferences.Save(settings);
        string[] preserved={selected,other,config,settings};
        var original=preserved.Select(File.ReadAllBytes).ToArray();
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var ui=(LauncherUI)Activator.CreateInstance(typeof(LauncherUI),member,null,new object[]{preferences,settings,false},null);
        var children=new List<Process>();
        var listeners=Enumerable.Range(0,startupReport?4:2).Select(i=>new TcpListener(IPAddress.Loopback,0)).ToArray();
        foreach(var listener in listeners){listener.ExclusiveAddressUse=true;listener.Start(1);}
        var rendererListener=new TcpListener(IPAddress.Loopback,0){ExclusiveAddressUse=true};
        rendererListener.Start(1);
        var accountPids=new Dictionary<int,int>();
        var peers=new List<TcpClient>();
        var sourceEndpoints=new Dictionary<int,string>();
        var connectionObserved=new Dictionary<int,DateTime>();
        Process baseline=null;
        object monitor=null;
        try {
            var parse=typeof(Core).GetMethod("ParseScan",statics);
            var receipt=typeof(LaunchRecord).GetMethod("FromChild",BindingFlags.Static|BindingFlags.NonPublic);
            var operations=new List<string>();
            int rendererPid=0;
            Func<int,string,LaunchRecord> launch=(account,source)=>{
                var info=Core.PrepareLaunch(account,image,roaming);
                var listener=listeners[account-1];
                info.Arguments+=" --fixture "+((IPEndPoint)listener.LocalEndpoint).Port;
                if(account==1)info.Arguments+=" "+((IPEndPoint)rendererListener.LocalEndpoint).Port;
                info.CreateNoWindow=true;info.RedirectStandardInput=true;info.RedirectStandardOutput=true;
                var requested=DateTime.UtcNow;
                var child=Process.Start(info);children.Add(child);
                accountPids.Add(account,child.Id);
                int port;
                if(!Int32.TryParse(child.StandardOutput.ReadLine(),out port) || port<=0)throw new IOException("Fixture UDP endpoint missing");
                var peer=listener.AcceptTcpClient();
                long acceptedAt;
                GetSystemTimePreciseAsFileTime(out acceptedAt);
                connectionObserved[account]=DateTime.FromFileTimeUtc(acceptedAt);
                peers.Add(peer);sourceEndpoints.Add(account,peer.Client.RemoteEndPoint.ToString());
                if(account==1) {
                    int helper=Int32.Parse(child.StandardOutput.ReadLine());
                    rendererPid=helper;
                    peers.Add(rendererListener.AcceptTcpClient());
                    using(var query=new ManagementObjectSearcher("SELECT ParentProcessId,ExecutablePath,CommandLine FROM Win32_Process WHERE ProcessId="+helper))
                    using(var result=query.Get()) {
                        var row=result.Cast<ManagementObject>().Single();
                        using(row)CheckRenderer(child.Id,image,row);
                    }
                }
                operations.Add(source+account);
                return (LaunchRecord)receipt.Invoke(null,new object[]{child,requested});
            };
            Func<List<Instance>> scan=()=>{
                var pids=children.Select(c=>c.Id).ToList();
                if(rendererPid>0)pids.Add(rendererPid);
                string filter=String.Join(" OR ",pids.Select(pid=>"ProcessId="+pid));
                using(var query=new ManagementObjectSearcher("SELECT ProcessId,ParentProcessId,ExecutablePath,CommandLine,CreationDate FROM Win32_Process WHERE "+filter))
                using(var result=query.Get())return (List<Instance>)parse.Invoke(null,new object[]{result,roaming,local,true});
            };
            var external=launch(2,"external-");
            var rows=scan();
            Set(ui,"HasData",(Func<int,bool>)(n=>n<=(startupReport?4:2)));
            Set(ui,"ValidateStorage",(Func<int,Task>)(n=>Task.FromResult(0)));
            Set(ui,"AskOverride",(Func<string,string,string[],int,int,int>)((title,msg,buttons,c,d)=>Array.IndexOf(buttons,"仍然启动")));
            Set(ui,"ScanProvider",(Func<Task<List<Instance>>>)(()=>Task.FromResult(scan())));
            Set(ui,"LaunchProvider",(Func<int,List<Instance>,bool,string,Action,LaunchRecord>)((n,confirmed,risk,link,dispatch)=>{dispatch();return launch(n,"manual-");}));
            Set(ui,"WindowFor",(Func<int,IntPtr>)(id=>new IntPtr(id)));
            // 旧发布包的激活路径只能打到测试替身，保留历史包回归能力。
            bool legacyFocus=ui.GetType().GetField("FocusWindow",member)!=null;
            if(legacyFocus) {
                int focused=0;
                Set(ui,"FocusWindow",(Func<IntPtr,bool>)(h=>{focused=h.ToInt32();operations.Add("focus-"+scan().Single(r=>r.ProcessId==focused).Number);return true;}));
                Set(ui,"ForegroundProcess",(Func<int>)(()=>focused));
            }
            Call(ui,"Snapshot",0,rows);
            Call(ui,"Apply",rows);
            monitor=Call(ui,"EnsureNetworkMonitor");
            CheckHostPaths(ui,monitor,root,local);
            Field<TextBox>(monitor,"source").Text=selected;
            var report=Field<TextBox>(monitor,"report");
            ObserverPermissions.CheckStartupHandles(root,()=>{
                Call(monitor,"Preview",selected);
                Wait(()=>report.Text.Length>0,"Read-only preview");
                return Field<Process>(monitor,"worker");
            },Check);
            Check(!Directory.Exists(records),"No records before consent");
            CheckPreferenceAndInterruption(root,local,records);
            CheckWriteFailures(monitor,records);
            Call(ui,"Apply",scan());
            Click(monitor,"start");
            Wait(()=>Field<Button>(monitor,"stop").IsEnabled || !Field<bool>(monitor,"starting"),"Start recording receipt");
            Check(IsRecording(monitor),"Start recording: "+Status(monitor));
            if(args.Length!=0) {
                if(args.Length!=1 || !Within(root,args[0]) || Path.GetFileName(args[0])!="ClaudeNetworkObserver.exe")throw new Exception("Expected extracted baseline helper");
                baseline=Process.Start(new ProcessStartInfo(args[0]) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true });
            }
            ObserverPermissions.Check(Field<Process>(monitor,"worker"),local,records,selected,Check,baseline,config);
            Action<int,string> clickAccount=(n,entry)=>{
                var task=(Task)Call(ui,"Select",n,null,entry);
                Wait(()=>task.IsCompleted,"Packaged account entry");task.GetAwaiter().GetResult();
            };
            clickAccount(1,"window");Call(ui,"Apply",scan());
            clickAccount(1,"tray");clickAccount(2,"window");
            Check(operations.SequenceEqual(legacyFocus ? new[]{"external-2","manual-1","focus-1","focus-2"} : new[]{"external-2","manual-1"}),"Independent operation log for packaged A/B");
            var identified=scan();
            VerifyRootsCommand(monitor,identified,rendererPid,accountPids[1]);
            foreach(var item in identified)ObserverPermissions.CheckFixtureProcess(Field<Process>(monitor,"worker"),item.ProcessId,item.Executable,item.Started);
            Check(identified.Count==2 && identified.All(item=>Field<bool>(item,"KnownDesktop")),"Restricted token can read both fixture process identities");
            var elapsed=monitor.GetType().GetField("elapsed",member);
            var heartbeat=new DispatcherTimer {Interval=TimeSpan.FromSeconds(4)};
            heartbeat.Tick+=delegate{Call(ui,"Apply",scan());};heartbeat.Start();
            try {
                Wait(()=>((long[])elapsed.GetValue(monitor))[1]>0 && ((long[])elapsed.GetValue(monitor))[2]>0,"Both fixture accounts have timed OS observations");
            } catch {
                Console.Error.WriteLine("Fixture collector status: "+Status(monitor));
                Console.Error.WriteLine("Fixture collector timeline: "+Field<TextBox>(monitor,"timeline").Text);
                throw;
            } finally {heartbeat.Stop();}
            var observed=(long[])elapsed.GetValue(monitor);
            Console.WriteLine("TIMED fixture 01={0} ms; fixture 02={1} ms; union={2} ms",observed[1],observed[2],observed[0]);
            Click(monitor,"stop");
            Wait(()=>!(bool)monitor.GetType().GetProperty("Recording",member).GetValue(monitor,null),"Pause confirms stop");
            var json=new JavaScriptSerializer();
            var flows=Directory.GetFiles(records,"session-*.jsonl").SelectMany(File.ReadAllLines)
                .Select(line=>json.Deserialize<Dictionary<string,object>>(line))
                .Where(row=>row.ContainsKey("protocol") && (string)row["protocol"]=="TCP" && row.ContainsKey("endpoint")).ToArray();
            foreach(var item in accountPids) {
                string peer=listeners[item.Key-1].LocalEndpoint.ToString();
                var matches=flows.Where(row=>(string)row["endpoint"]==peer).ToArray();
                Check(matches.Length>0 && matches.All(row=>(int)row["account"]==item.Key && (int)row["rootPid"]==item.Value),
                      "Independent TCP destination resolves only to fixture account and PID "+item.Key);
                Console.WriteLine("FLOW fixture account={0} pid={1} exclusive-peer={2} matching-events={3}",item.Key,item.Value,peer,matches.Length);
            }
            var rendererSocket=flows.Where(row=>(string)row["endpoint"]==rendererListener.LocalEndpoint.ToString()).ToArray();
            Check(rendererSocket.Length>0 && rendererSocket.All(row=>(int)row["account"]==1 && (int)row["rootPid"]==accountPids[1]),
                  "Renderer-specific fixture TCP socket belongs to its verified root account 01");
            Console.WriteLine("FLOW fixture renderer root-account=1 root-pid={0} exclusive-peer={1} matching-events={2}",accountPids[1],rendererListener.LocalEndpoint,rendererSocket.Length);
            Call(monitor,"Finish");monitor=Call(ui,"EnsureNetworkMonitor");
            report=Field<TextBox>(monitor,"report");
            var pick=Field<ComboBox>(monitor,"account");
            pick.SelectedIndex=1;
            Call(monitor,"Preview",selected);
            Wait(()=>report.Text.Contains("已核实由 Master 启动") && report.Text.Contains("通过 Master 激活已有实例")==legacyFocus,"New worker reads cold launch without activation");
            Check(HasSocket(report.Text,"本机连接，上游未知","TCP") && HasSocket(report.Text,"本地端点，目的地未知","UDP"),"Account 01 has a verified TCP connection and a bound UDP endpoint");
            pick.SelectedIndex=2;
            Call(monitor,"Preview",selected);
            string target="账号 02 · 本次运行 PID "+external.ProcessId;
            Wait(()=>report.Text.Contains(target),"History reports selected second account");
            Check(!report.Text.Contains("账号 01 · 本次运行 PID"),"Selected report excludes first account");
            Check(HasSocket(report.Text,"本机连接，上游未知","TCP") && HasSocket(report.Text,"本地端点，目的地未知","UDP"),"Independent account 02 has its own TCP connection and bound UDP endpoint");
            Check(report.Text.Contains("启动来源未知") && report.Text.Contains("通过 Master 激活已有实例")==legacyFocus
                && !report.Text.Contains("已核实由 Master 启动"),"Independent fixture startup stays unknown after status check");
            var runs=Field<ComboBox>(monitor,"runs");runs.SelectedIndex=0;
            Check(runs.Items.Count==1 && report.Text.Substring(report.SelectionStart).StartsWith(target),"Locate the selected run");
            const string selectedLabel="其中可核实为本次事后所选文件　";
            const string liveLabel="录制当时的 Clash 输入可读　";
            Func<string,string> reportLine=label=>report.Text.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)
                .Single(line=>line.StartsWith(label,StringComparison.Ordinal)).TrimEnd('\r');
            Check(reportLine(selectedLabel).Contains(" 至 ") && reportLine(liveLabel).Contains(" 至 "),"Recording A has a verified interval for account 02 and selected A");
            CheckExport(monitor,records,"Explicit export matches the exact UTF-8 preview bytes");
            Call(monitor,"Preview",other);
            Wait(()=>Field<Button>(monitor,"save").IsEnabled && report.Text.Contains(selectedLabel+"无已核实区间"),"Independent empty B has no verified interval");
            Check(report.Text.Contains(target) && reportLine(liveLabel).Contains(" 至 ") && reportLine(selectedLabel)==selectedLabel+"无已核实区间",
                "Preview B preserves the historical live A interval and keeps it separate from B");
            CheckExport(monitor,records,"Export for B matches its exact UTF-8 preview bytes");
            string shared=Path.Combine(root,"fixture-shared-node.log");
            File.WriteAllText(shared,"");
            Field<TextBox>(monitor,"source").Text=shared;Field<TextBox>(monitor,"ingress").Text="";
            Field<TextBox>(monitor,"nodes").Text=startupReport?"FixtureShared\nUS=FixtureShared":"FixtureShared";
            Call(ui,"Apply",scan());Click(monitor,"start");
            Wait(()=>IsRecording(monitor),"Start shared-node verification with the packaged collector");
            Wait(()=>((long[])elapsed.GetValue(monitor))[1]>0 && ((long[])elapsed.GetValue(monitor))[2]>0,"Both accounts observed before synthetic Clash writer runs");
            string at=DateTime.UtcNow.ToString("o");
            var destinations=new[]{"api.anthropic.com","claude.ai"};
            string expectedLog=String.Concat(Enumerable.Range(1,2).Select(n=>at+" [TCP] "+sourceEndpoints[n]+"(Claude) --> "+destinations[n-1]+":443 match Domain using GROUP[FixtureShared]\n"));
            File.AppendAllText(shared,expectedLog,new System.Text.UTF8Encoding(false));
            var live=Field<TextBox>(monitor,"timeline");
            Wait(()=>live.Text.Split('\n').Count(line=>line.Contains("已走指定代理"))>=2,"Both live kernel sockets match the independently written shared-node decisions");
            var wrong=scan();
            var changed=wrong.Single(row=>row.Number==1);
            changed.Started=changed.Started.AddMilliseconds(-1500);
            // 宿主短暂核对 PID 与创建时间，采集器再独立复核一次。
            {
                bool rejected=false;
                try { Call(ui,"Apply",wrong); }
                catch (TargetInvocationException error) {
                    rejected=error.InnerException is InvalidOperationException && error.InnerException.Message.Contains("仍在运行");
                }
                Check(rejected && Field<List<Instance>>(ui,"instances").Single(x=>x.Number==1).Started!=changed.Started,
                    "Host refuses a contradictory birth time with a short-lived identity query");
                Call(ui,"Apply",scan());
                Set(ui,"instances",wrong);
            }
            Call(monitor,"SendRoots");
            var gap=Field<TextBlock>(monitor,"coverageGap");
            Wait(()=>gap.Visibility==Visibility.Visible && Status(monitor).Contains("系统快照未复核到部分主进程"),"Bad fixture birth time exposes an explicit root-identity gap");
            var gapStart=((long[])elapsed.GetValue(monitor)).ToArray();
            Wait(()=>((long[])elapsed.GetValue(monitor))[2]>gapStart[2],"Verified second account keeps collecting through first account identity failure");
            Check(((long[])elapsed.GetValue(monitor))[1]==gapStart[1],"Wrong root frame cannot add time to the affected account");
            Call(ui,"Apply",scan());Call(monitor,"SendRoots");
            Wait(()=>gap.Visibility==Visibility.Collapsed && !Status(monitor).Contains("系统快照未复核到部分主进程"),"Healthy OS scan clears the live root-identity gap");
            Click(monitor,"stop");Wait(()=>!IsRecording(monitor),"Stop shared-node capture");
            var decisions=Directory.GetFiles(records,"session-*.jsonl").SelectMany(File.ReadAllLines)
                .Select(line=>json.Deserialize<Dictionary<string,object>>(line)).Where(row=>(string)row["kind"]=="已走指定代理").ToArray();
            foreach(var item in accountPids) {
                var expected=decisions.Where(row=>(int)row["account"]==item.Key).ToArray();
                Check(expected.Length==1 && (int)expected[0]["rootPid"]==item.Value && (string)expected[0]["node"]=="FixtureShared"
                      && (string)expected[0]["endpoint"]==destinations[item.Key-1],"Live shared-node decision belongs only to the expected instance "+item.Key);
                Console.WriteLine("CLASH fixture account={0} pid={1} source={2} destination={3} node=FixtureShared events=1",item.Key,item.Value,sourceEndpoints[item.Key],destinations[item.Key-1]);
            }
            CheckFixtureHash("driver-shared-log",System.Text.Encoding.UTF8.GetBytes(expectedLog),shared);
            pick.SelectedIndex=0;Call(monitor,"Preview",shared);
            Wait(()=>Field<Button>(monitor,"save").IsEnabled && report.Text.Contains("账号 01 · 本次运行 PID") &&
                report.Text.Contains("账号 02 · 本次运行 PID") && report.Text.Contains("节点 #1"),"Combined redacted report includes both verified runs and the shared node");
            if(startupReport) {
                int opening=report.Text.IndexOf("Claude 启动时的美国代理核验",StringComparison.Ordinal);
                int detail=report.Text.IndexOf("本时段运行摘要",StringComparison.Ordinal);
                Check(opening>=0 && detail>opening && report.Text.Substring(opening,detail-opening).Contains("窗口内可识别启动 2 次"),
                    "All Claude starts visible without selecting an account");
                Check(report.Text.Contains("Clash 已选指定美国节点") && !report.Text.Contains("FixtureShared"),
                    "Configured US decision reaches the packaged collector and is redacted on return");
            }
            string saved=CheckExport(monitor,records,"Combined report exactly matches its explicit export");
            if(retainExport && !startupReport) {
                string retained=Path.Combine(root,"verified-fixture-export.txt");
                File.Copy(saved,retained);
                Console.WriteLine("EXPORTED fixture SHA256 "+ObserverPermissions.Hash(File.ReadAllBytes(retained)));
            }
            if(!previousReport)CheckFilteredSummaries(monitor,records,shared,identified);
            if(startupReport) {
                string openingLog=Path.Combine(root,"opening-fixture.log");
                File.WriteAllText(openingLog,"");
                Field<TextBox>(monitor,"source").Text=openingLog;
                Field<TextBox>(monitor,"ingress").Text=listeners[2].LocalEndpoint.ToString();
                Field<TextBox>(monitor,"nodes").Text="US=FirstFixture";
                Call(ui,"Apply",scan());Click(monitor,"start");
                Wait(()=>IsRecording(monitor) && live.Text.Contains("指定 TCP 入口有监听，实际美国出口待核实") &&
                    Field<long>(monitor,"monitorMs")>0,"Passive listener present before independent cold launch");
                clickAccount(3,"window");Call(ui,"Apply",scan());Call(monitor,"SendRoots");
                Wait(()=>live.Text.Split('\n').Any(line=>line.Contains("账号 03") && line.Contains("对端为指定本机代理入口")),
                    "First fixture connection observed through the configured TCP endpoint");
                File.AppendAllText(openingLog,DateTime.UtcNow.ToString("o")+" [TCP] "+sourceEndpoints[3]+
                    "(Claude) --> claude.ai:443 match Domain using GROUP[FirstFixture]\n",new System.Text.UTF8Encoding(false));
                Wait(()=>live.Text.Contains("FirstFixture") && ((long[])elapsed.GetValue(monitor))[3]>3500,
                    "First connection selects the declared node while startup sampling continues");
                pick.SelectedIndex=0;Call(monitor,"Preview",openingLog);
                Wait(()=>Field<Button>(monitor,"save").IsEnabled,"Startup report ready for all Claude instances");
                var birth=scan().Single(row=>row.Number==3).Started.ToLocalTime().ToString("MM-dd HH:mm:ss.fff");
                var verdict=report.Text.Split('\n').Single(line=>line.StartsWith("  "+birth+" · ",StringComparison.Ordinal));
                Check(verdict.Contains("命中指定美国路径") && verdict.Contains("前后两次系统快照均见指定 TCP 入口监听") &&
                    verdict.Contains("仅核实节点") && !report.Text.Contains("FirstFixture"),
                    "Live cold-start listener, US selection and true egress evidence remain distinct");
                Console.WriteLine("OPENING from final package: "+verdict);
                CheckExport(monitor,records,"Cold-start receipt exactly equals the UI preview");
                Click(monitor,"stop");Wait(()=>!IsRecording(monitor),"Stop verified US-node capture");
                using(var closedPort=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)) {
                    // Reserve the port without listening. Only the independent
                    // fourth fixture connects, to its own different listener.
                    closedPort.ExclusiveAddressUse=true;closedPort.Bind(new IPEndPoint(IPAddress.Loopback,0));
                    Field<TextBox>(monitor,"ingress").Text=closedPort.LocalEndPoint.ToString();
                    Field<TextBox>(monitor,"source").Text=Path.Combine(root,"absent-clash.log");
                    Call(ui,"Apply",scan());Click(monitor,"start");
                    Wait(()=>IsRecording(monitor) && live.Text.Contains("未见指定 TCP 入口监听，请核对 Clash") &&
                        Field<long>(monitor,"monitorMs")>0,"Windows observes an absent listener and continues with missing Clash log");
                    clickAccount(4,"window");Call(ui,"Apply",scan());Call(monitor,"SendRoots");
                    Wait(()=>((long[])elapsed.GetValue(monitor))[4]>3500,"System sampling continued with Clash absent at startup");
                    Call(monitor,"Preview",Field<TextBox>(monitor,"source").Text);
                    Wait(()=>Field<Button>(monitor,"save").IsEnabled,"Missing-Clash startup report ready");
                    var offBirth=scan().Single(row=>row.Number==4).Started.ToLocalTime().ToString("MM-dd HH:mm:ss.fff");
                    var off=report.Text.Split('\n').Single(line=>line.StartsWith("  "+offBirth+" · ",StringComparison.Ordinal));
                    Check(off.Contains("证据不足") && off.Contains("前后两次系统快照均未见指定 TCP 入口监听") &&
                        report.Text.Contains("所选本机日志不可读"),"Missing proxy detected without claiming direct egress");
                    Console.WriteLine("OPENING missing proxy: "+off);
                    string startupExport=CheckExport(monitor,records,"Combined startup outcomes exactly match the saved file");
                    if(retainExport) {
                        File.Copy(startupExport,Path.Combine(root,"verified-fixture-export.txt"));
                        Console.WriteLine("EXPORTED startup fixture SHA256 "+ObserverPermissions.Hash(File.ReadAllBytes(startupExport)));
                    }
                }
                if(startupSeries) {
                    Click(monitor,"stop");Wait(()=>!IsRecording(monitor),"Start independent cold-launch series");
                    string seriesLog=Path.Combine(root,"startup-series.log");
                    File.WriteAllText(seriesLog,"");
                    Field<TextBox>(monitor,"source").Text=seriesLog;
                    Field<TextBox>(monitor,"ingress").Text=listeners[3].LocalEndpoint.ToString();
                    Call(ui,"Apply",scan());Click(monitor,"start");
                    Wait(()=>IsRecording(monitor) && Field<long>(monitor,"monitorMs")>0,"Series sampler active before first launch");
                    // Seven allowed decisions, one DIRECT, one other node, one
                    // silent log. Restart the same synthetic desktop each time.
                    var nodes=new[]{"FirstFixture","FirstFixture","DIRECT","FirstFixture","OtherFixture","FirstFixture",
                        "FirstFixture","FirstFixture","FirstFixture",null};
                    var expectedStarts=new Dictionary<string,string>();
                    foreach(string node in nodes) {
                        var former=children.Single(x=>x.Id==accountPids[4]);
                        former.StandardInput.Close();
                        if(!former.WaitForExit(5000))throw new Exception("Synthetic desktop did not exit normally");
                        children.Remove(former);former.Dispose();sourceEndpoints.Remove(4);accountPids.Remove(4);
                        Call(ui,"Apply",scan());Call(monitor,"SendRoots");
                        long before=((long[])elapsed.GetValue(monitor))[4];
                        launch(4,"external-series-");Call(ui,"Apply",scan());Call(monitor,"SendRoots");
                        string when=connectionObserved[4].ToString("o");
                        if(node!=null)File.AppendAllText(seriesLog,when+" [TCP] "+sourceEndpoints[4]+
                            "(Claude) --> claude.ai:443 match Domain using GROUP["+node+"]\n",new System.Text.UTF8Encoding(false));
                        var born=scan().Single(row=>row.Number==4).Started.ToLocalTime().ToString("MM-dd HH:mm:ss.fff");
                        expectedStarts.Add(born,node==null?"证据不足":node=="FirstFixture"?"命中指定美国路径":"观察到风险");
                        Wait(()=>((long[])elapsed.GetValue(monitor))[4]>=before+6000,"Series cold start registered with consecutive valid samples");
                        Console.WriteLine("Series captured launch {0}/10 at {1}",expectedStarts.Count,born);
                    }
                    pick.SelectedIndex=0;Call(monitor,"Preview",seriesLog);
                    Wait(()=>Field<Button>(monitor,"save").IsEnabled,"Series preview ready");
                    int correct=0;
                    foreach(var item in expectedStarts) {
                        var line=report.Text.Split('\n').Single(s=>s.StartsWith("  "+item.Key+" · ",StringComparison.Ordinal));
                        Console.WriteLine("SERIES expected {0}: {1}",item.Value,line);
                        if(line.StartsWith("  "+item.Key+" · "+item.Value,StringComparison.Ordinal))correct++;
                    }
                    Check(correct==10,"Ten independent cold launches agree with the external operation ledger: "+correct+"/10");
                    var privacy=monitor.GetType().GetProperty("Privacy",member);
                    if(privacy!=null) { // Older published packages predate the privacy view.
                        var evidence=privacy.GetValue(monitor,null);
                        var signals=Field<Dictionary<string,SortedSet<int>>>(evidence,"Seen");
                        Check(signals["direct"].SetEquals(new[]{4}) && signals["node-other"].SetEquals(new[]{4}),
                            "Privacy flags DIRECT and the unlisted node only for fixture account 04");
                        var legacy=typeof(LauncherUI).GetField("networkCheck",member)==null?(Window)Call(ui,"BuildPrivacy"):null;
                        var inline=legacy==null?Field<object>(ui,"networkCheck"):legacy.Content;
                        var snapshot=Activator.CreateInstance(assembly.GetType("ClaudeLauncher.PrivacySnapshot",true),true);
                        Call(inline,"Display",snapshot,evidence,true);
                        var lines=Descendants((DependencyObject)inline).OfType<TextBlock>().Select(t=>t.Text).ToArray();
                        Check(lines.Contains("代理选择直连") && lines.Contains("节点不符") && lines.Any(t=>t.Contains("账号 04")) &&
                            lines.All(t=>!t.Contains("FirstFixture") && !t.Contains("OtherFixture") && !t.Contains("claude.ai")),
                            "Packaged privacy view renders both risks without disclosing destinations or node names");
                        if(legacy!=null)legacy.Close();
                        Console.WriteLine("PRIVACY PASS: DIRECT and node mismatch attributed to 04, view redacted");
                    }
                    string seriesExport=CheckExport(monitor,records,"Ten-start series preview matches the exported bytes");
                    if(retainExport)File.Copy(seriesExport,Path.Combine(root,"verified-fixture-export.txt"),true);
                }
            }
            Call(monitor,"Finish");monitor=null;
            for(int i=0;i<preserved.Length;i++)CheckFixtureHash(Path.GetFileName(preserved[i]),original[i],preserved[i]);
            Console.WriteLine("PACKAGED PASS: "+checks+" checks (synthetic desktop processes, packaged WPF host and worker)");
            return 0;
        } finally {
            foreach(var peer in peers)peer.Close();
            foreach(var listener in listeners)listener.Stop();
            rendererListener.Stop();
            if(monitor!=null)Call(monitor,"Finish");
            if(baseline!=null)using(baseline){baseline.StandardInput.Close();if(!baseline.WaitForExit(5000))throw new Exception("Baseline helper did not exit");}
            foreach(var child in children)using(child){child.StandardInput.Close();if(!child.WaitForExit(3000))throw new Exception("fixture did not exit");}
            app.Shutdown();
        }
    }
    static void CheckFixtureHash(string label,byte[] before,string path) {
        byte[] after=File.ReadAllBytes(path);
        Console.WriteLine("FIXTURE SHA256 {0} expected={1} actual={2}",label,ObserverPermissions.Hash(before),ObserverPermissions.Hash(after));
        Check(before.SequenceEqual(after),"Whole-run content check "+label);
    }
    static void CheckRenderer(int pid,string image,ManagementObject row) {
        Check(Convert.ToInt32(row["ParentProcessId"])==pid && String.Equals(image,row["ExecutablePath"] as string,StringComparison.OrdinalIgnoreCase)
            && (row["CommandLine"] as string ?? "").Contains("--type=renderer"),"Independent WMI confirms the fixture renderer's parent PID and executable");
    }
}

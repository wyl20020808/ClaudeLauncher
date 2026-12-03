using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using ClaudeLauncher;

// Optional 2 x 6.5 s off-screen measurement. Only the fixture producer writes the selected Clash source.
internal static class MonitorBench {
    [StructLayout(LayoutKind.Sequential)]
    struct IoCounters { internal ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }
    [DllImport("kernel32.dll")] static extern bool GetProcessIoCounters(IntPtr process, out IoCounters io);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("advapi32.dll")] static extern bool IsTokenRestricted(IntPtr token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token,int kind,ref int result,int size,out int used);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    static void Wait(Func<bool> ready) {
        var deadline=Stopwatch.StartNew();
        while(!ready()) {
            if(deadline.ElapsedMilliseconds>10000)throw new TimeoutException();
            var frame=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
            Dispatcher.PushFrame(frame);Thread.Sleep(2);
        }
    }
    static long JournalBytes(string root) {
        return Directory.EnumerateFiles(root,"*.jsonl",SearchOption.AllDirectories).Sum(s=>new FileInfo(s).Length);
    }
    static void Measure(string label, Process observer,string root,string sampleFile,string[] samples) {
        var dispatcher=Dispatcher.CurrentDispatcher;
        var latency=new double[samples.Length];
        IoCounters before,after;
        observer.Refresh();
        var cpu=observer.TotalProcessorTime;
        long journal=JournalBytes(root),rssStart=observer.WorkingSet64;
        if(!GetProcessIoCounters(observer.Handle,out before))throw new InvalidOperationException("GetProcessIoCounters");
        var frame=new DispatcherFrame();
        var duration=Stopwatch.StartNew();
        var producer=Task.Run(()=>{
            try {
                using(var stream=new FileStream(sampleFile,FileMode.Append,FileAccess.Write,FileShare.ReadWrite))
                using(var writer=new StreamWriter(stream,new UTF8Encoding(false))) {
                    for(int i=0;i<samples.Length;i++) {
                        writer.WriteLine(samples[i]);writer.Flush();
                        int index=i;var watch=Stopwatch.StartNew();
                        dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>latency[index]=watch.Elapsed.TotalMilliseconds));
                        Thread.Sleep(50);
                    }
                }
            } finally {dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));}
        });
        Dispatcher.PushFrame(frame);producer.GetAwaiter().GetResult();duration.Stop();
        observer.Refresh();
        if(!GetProcessIoCounters(observer.Handle,out after))throw new InvalidOperationException("GetProcessIoCounters");
        Array.Sort(latency);
        Console.WriteLine("{0}: wall={1:F2}s observer_cpu={2:F1}ms rss_start={3} rss_end={4} process_write_bytes={5} journal_growth={6} input_p50={7:F3}ms p95={8:F3}ms max={9:F3}ms posts={10}",
            label,duration.Elapsed.TotalSeconds,(observer.TotalProcessorTime-cpu).TotalMilliseconds,rssStart,observer.WorkingSet64,
            after.WriteBytes-before.WriteBytes,JournalBytes(root)-journal,latency[samples.Length/2],latency[(int)Math.Ceiling(samples.Length*.95)-1],
            latency.Last(),samples.Length);
    }
    internal static int Run() {
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        string root=Path.Combine(Path.GetTempPath(),"master-ui-load-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string source=Path.Combine(root,"fixture.log"),saved=Environment.GetEnvironmentVariable("LOCALAPPDATA");
        var samples=Enumerable.Range(0,130).Select(i=>DateTime.UtcNow.ToString("o")+" [TCP] 127.0.0.1:"+(50000+i)+" --> claude.ai:443 using DIRECT").ToArray();
        string previousBase=NetworkMonitorWindow.RecordBaseOverride;
        NetworkMonitorWindow.RecordBaseOverride=root;
        var monitor=new NetworkMonitorWindow(new Window(),()=>new Instance[0],delegate {});
        Process observer=null;
        try {
            Environment.SetEnvironmentVariable("LOCALAPPDATA",root);
            File.WriteAllText(source,"");
            var fields=LauncherTests.Children(monitor).ToList();
            fields.OfType<TextBox>().Single(b=>AutomationProperties.GetName(b)==Appearance.Text("本地代理日志（可选，Mihomo）")).Text=source;
            monitor.Preview(source);
            var report=fields.OfType<TextBox>().Single(b=>AutomationProperties.GetName(b)=="脱敏报告预览");
            Wait(()=>report.Text.Length>0);
            observer=(Process)typeof(NetworkMonitorWindow).GetField("worker",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(monitor);
            using(var handle=Process.GetProcessById(observer.Id)) {
                IntPtr token;
                if(!OpenProcessToken(handle.Handle,8,out token))throw new InvalidOperationException("OpenProcessToken");
                try {
                    int elevated=0,container=0,used;
                    if(!GetTokenInformation(token,20,ref elevated,4,out used) || !GetTokenInformation(token,29,ref container,4,out used))
                        throw new InvalidOperationException("GetTokenInformation");
                    Console.WriteLine("Windows {0}, {1}-bit observer test host, CPUs={2}; observer token elevated={3} AppContainer={4} restricted={5}",
                        Environment.OSVersion.Version,IntPtr.Size*8,Environment.ProcessorCount,elevated,container,IsTokenRestricted(token));
                } finally { CloseHandle(token); }
                Measure("off",handle,root,source,samples);
                var start=fields.OfType<Button>().Single(b=>(string)b.Content==Appearance.Text("开始记录"));
                start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(()=>monitor.Recording);
                Measure("on",handle,root,source,samples);
                monitor.Finish();
                if(!handle.WaitForExit(5000))throw new TimeoutException("Observer exit");
            }
            return 0;
        } finally {
            if(observer!=null && monitor.IsLoaded)monitor.Finish();
            Environment.SetEnvironmentVariable("LOCALAPPDATA",saved);
            NetworkMonitorWindow.RecordBaseOverride=previousBase;
            Directory.Delete(root,true);app.Shutdown();
        }
    }
}

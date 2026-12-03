// Report expectations come from the independent fixture operation log, never from observer code.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Controls;
using ClaudeLauncher;

internal static partial class PackagedMasterChecks {
    enum Origin { Created, Returned, Unknown }
    enum EvidenceSpan { Complete, Gap, Insufficient }
    sealed class ExpectedRun {
        internal int Account,Pid;
        internal DateTimeOffset Born,Last;
        internal Origin Origin;
        internal EvidenceSpan Master,Sampling;
        internal bool HostAliveWithoutSampling;
        internal ExpectedRun(int account,int pid,DateTimeOffset born,DateTimeOffset last,Origin origin,EvidenceSpan span) {
            Account=account;Pid=pid;Born=born;Last=last;Origin=origin;Sampling=span;
            Master=span==EvidenceSpan.Insufficient?EvidenceSpan.Insufficient:EvidenceSpan.Complete;
            HostAliveWithoutSampling=span==EvidenceSpan.Gap;
        }
        internal string Heading {
            get{return String.Format(CultureInfo.InvariantCulture,"账号 {0:00} · 本次运行 PID {1} · 系统创建 {2:MM-dd HH:mm:ss.fff}",Account,Pid,Born.ToLocalTime());}
        }
    }
    static readonly string[] SpanNames={"完整","有可定位缺口","资料不足"};
    static readonly string[] DetailOrigins={"已核实由 Master 启动","Master 发起过请求，创建来源未知","启动来源未知"};
    static string Counts(IEnumerable<EvidenceSpan> spans) {
        return String.Join("，",Enumerable.Range(0,3).Select(i=>SpanNames[i]+" "+spans.Count(v=>(int)v==i)+" 次"));
    }
    static void CheckOpening(string text,ExpectedRun[] runs,DateTimeOffset since,string filter) {
        var headings=Regex.Matches(text,@"(?m)^账号 \d\d · 本次运行 PID \d+ · 系统创建 [^\r\n·]+")
            .Cast<Match>().ToArray();
        string opening=text.Substring(0,headings.Length==0?text.Length:headings[0].Index);
        int start=opening.IndexOf("本时段运行摘要",StringComparison.Ordinal);
        Check(start>=0 && !opening.Substring(0,start).Contains("套接字按进程"),filter+" answers the selected window in its opening");
        Check(opening.Contains("窗口内见过的可区分运行 "+runs.Length+" 次") && headings.Length==runs.Length,filter+" summary counts exactly the displayed runs");
        int before=runs.Count(r=>r.Born<since);
        Check(opening.Contains("系统创建时间在窗口内 "+(runs.Length-before)+" 次，窗口前已存在 "+before+" 次"),filter+" distinguishes new and previously existing processes");
        Check(opening.Contains("已核实由 Master 创建 "+runs.Count(r=>r.Origin==Origin.Created)+" 次，只有 Master 请求及返回 "+
            runs.Count(r=>r.Origin==Origin.Returned)+" 次，来源未知 "+runs.Count(r=>r.Origin==Origin.Unknown)+" 次") &&
            opening.Contains("没有可核实的外部入口证据") && (!runs.Any(r=>r.Origin==Origin.Returned) ||
            opening.Contains("请求回执能核对系统返回的实例，其创建方仍未知")),filter+" creation evidence excludes activations and unbound clicks");
        Check(opening.Contains("有效采样覆盖　"+Counts(runs.Select(r=>r.Sampling))) &&
              opening.Contains("Master 存续证据　"+Counts(runs.Select(r=>r.Master))),filter+" independently classified collection and host coverage");
        int overlap=runs.Count(r=>r.HostAliveWithoutSampling);
        Check(opening.Contains("有 Master 存续区间但缺少实例有效采样 "+overlap+" 次"),filter+" counts host-alive sampling gaps");
        foreach(var run in runs) {
            int i=Array.FindIndex(headings,m=>m.Value.TrimEnd()==run.Heading);
            Check(i>=0,filter+" has the expected account, PID and kernel birth");
            int finish=i+1<headings.Length?headings[i+1].Index:text.Length;
            string detail=text.Substring(headings[i].Index,finish-headings[i].Index);
            Check(detail.Split('\n').Any(line=>line.StartsWith(DetailOrigins[(int)run.Origin],StringComparison.Ordinal)) &&
                detail.Contains("覆盖分类　Master 存续证据 "+SpanNames[(int)run.Master]+"　实例有效采样 "+SpanNames[(int)run.Sampling]),
                filter+" detail agrees with the independent provenance and coverage ledger for "+run.Heading);
        }
        Console.WriteLine("REPORT SUMMARY {0}: runs={1} born-in-window={2} prior={3}; origins={4},{5},{6}; sampling={7},{8},{9}; master={10},{11},{12}; host-alive/gap={13}",
            filter,runs.Length,runs.Length-before,before,runs.Count(r=>r.Origin==Origin.Created),runs.Count(r=>r.Origin==Origin.Returned),runs.Count(r=>r.Origin==Origin.Unknown),
            runs.Count(r=>r.Sampling==EvidenceSpan.Complete),runs.Count(r=>r.Sampling==EvidenceSpan.Gap),runs.Count(r=>r.Sampling==EvidenceSpan.Insufficient),
            runs.Count(r=>r.Master==EvidenceSpan.Complete),runs.Count(r=>r.Master==EvidenceSpan.Gap),runs.Count(r=>r.Master==EvidenceSpan.Insufficient),overlap);
    }
    static ExpectedRun[] AddHistoricalFixture(string records,DateTimeOffset now) {
        var old=now.AddHours(-3);
        var full=new ExpectedRun(3,80003,old,old.AddSeconds(5),Origin.Returned,EvidenceSpan.Complete);
        var point=new ExpectedRun(4,80004,old.AddMinutes(10),old.AddMinutes(10),Origin.Unknown,EvidenceSpan.Insufficient);
        var across=new ExpectedRun(3,80003,now.AddMinutes(-90),now.AddMinutes(-40),Origin.Unknown,EvidenceSpan.Gap){Master=EvidenceSpan.Gap};
        var prior=new ExpectedRun(5,80005,now.AddDays(-2),now.AddDays(-2),Origin.Unknown,EvidenceSpan.Insufficient);
        var json=new JavaScriptSerializer();
        var rows=new List<string>();
        Action<string,DateTimeOffset,ExpectedRun,long> add=(kind,at,r,from)=>rows.Add(json.Serialize(new {
            kind=kind,time=at.ToString("o"),account=r==null?0:r.Account,rootPid=r==null?0:r.Pid,bornMs=r==null?0:r.Born.ToUnixTimeMilliseconds(),fromMs=from
        }));
        Action<string> store=name=>{
            File.WriteAllLines(Path.Combine(records,"session-summary-"+name+".jsonl"),rows,new UTF8Encoding(false));
            rows.Clear();
        };
        add("开始记录",prior.Born,null,0);
        add("观察到运行实例",prior.Last,prior,0);
        add("停止记录",prior.Last,null,0);
        store("two-days-ago");
        add("开始记录",full.Born,null,0);
        add("Master 发起过请求，创建来源未知",full.Born,full,0);
        add("系统快照可读区间",full.Last,null,full.Born.ToUnixTimeMilliseconds());
        add("实例计时",full.Last,full,full.Born.ToUnixTimeMilliseconds());
        add("观察到运行实例",point.Last,point,0);
        add("停止记录",point.Last,null,0);
        store("three-hours-ago");
        add("开始记录",now.AddMinutes(-55),null,0);
        add("观察到运行实例",across.Last,across,0);
        add("停止记录",across.Last,null,0);
        store("cross-window");
        return new[]{full,point,across,prior};
    }
    static void CheckFilteredSummaries(object monitor,string records,string source,List<Instance> instances) {
        var now=DateTimeOffset.UtcNow;
        var runs=instances.Select(r=>new ExpectedRun(r.Number,r.ProcessId,new DateTimeOffset(r.Started),now,
                r.Number==1?Origin.Created:Origin.Unknown,EvidenceSpan.Gap)).ToList();
        var report=Field<TextBox>(monitor,"report");
        CheckOpening(report.Text,runs.ToArray(),now.AddHours(-24),"live all / 24h");
        var account=Field<ComboBox>(monitor,"account");
        var hours=Field<ComboBox>(monitor,"hours");
        Action<int,int> preview=(number,h)=>{
            string label="account "+number+" / "+h+"h";
            account.SelectedIndex=number;hours.SelectedIndex=Array.IndexOf(new[]{1,24,168},h);
            Call(monitor,"Preview",source);Wait(()=>Field<Button>(monitor,"save").IsEnabled,label+" preview ready");
            var since=now.AddHours(-h);
            var expected=runs.Where(r=>(number==0 || r.Account==number) && r.Last>=since).ToArray();
            CheckOpening(report.Text,expected,since,label);
            CheckExport(monitor,records,label+" summary and details preserved byte-for-byte by export");
        };
        preview(1,24);
        preview(2,24);
        runs.AddRange(AddHistoricalFixture(records,now));
        preview(0,24);
        preview(0,1);
        preview(3,24);
        preview(3,1);
        preview(4,1);
        preview(0,168);
        CheckTimingOnlyReport(monitor,now);
    }
    static void CheckTimingOnlyReport(object priorMonitor,DateTimeOffset now) {
        string root=Directory.GetParent(Field<string>(priorMonitor,"recordBase")).FullName;
        string local=Path.Combine(root,"timing-only-fixture");
        string records=Path.Combine(local,"Claude Master","Network Records");
        Directory.CreateDirectory(records);
        var item=new ExpectedRun(6,80006,now.AddHours(-2),now.AddHours(-2).AddSeconds(5),Origin.Unknown,EvidenceSpan.Complete){Master=EvidenceSpan.Gap};
        string row=new JavaScriptSerializer().Serialize(new {kind="实例计时",time=item.Last.ToString("o"),account=item.Account,
            rootPid=item.Pid,bornMs=item.Born.ToUnixTimeMilliseconds(),fromMs=item.Born.ToUnixTimeMilliseconds()});
        File.WriteAllText(Path.Combine(records,"session-only-timing.jsonl"),row+"\n",new UTF8Encoding(false));
        var field=priorMonitor.GetType().GetField("RecordBaseOverride",statics);
        object saved=field.GetValue(null),monitor=null;
        try {
            field.SetValue(null,local);
            var ui=(LauncherUI)Activator.CreateInstance(typeof(LauncherUI),member,null,
                new object[]{new LauncherSettings(),Path.Combine(root,"timing-only-settings.json"),false},null);
            monitor=Call(ui,"EnsureNetworkMonitor");
            CheckHostPaths(ui,monitor,root,local);
            var report=Field<TextBox>(monitor,"report");
            Call(monitor,"Preview","");
            Wait(()=>Field<Button>(monitor,"save").IsEnabled,"Timing-only history preview ready");
            CheckOpening(report.Text,new[]{item},now.AddHours(-24),"timing-only / 24h");
            Check(!report.Text.Contains("无已保存的观测") && report.Text.Contains("已覆盖 5000 毫秒") &&
                  report.Text.Contains("所选时段缺少本机整体采样的计时凭据") && report.Text.Contains("至少一个实例受监测 00:00:05"),
                  "Timing-only run retains its duration without an empty-history claim");
            CheckExport(monitor,records,"Timing-only preview and export are byte-identical");
        } finally {
            if(monitor!=null)Call(monitor,"Finish");
            field.SetValue(null,saved);
        }
    }
}

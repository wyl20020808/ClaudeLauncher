using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Win32;

namespace ClaudeLauncher {
    // One manual read. No address, proxy URL, adapter name or exception leaves this snapshot.
    internal sealed class PrivacySnapshot {
        internal int Adapters, Tunnels, DnsAdapters, LocalDns, InternalDns, ExternalDns, DnsV6, GlobalV6, LocalV6;
        internal bool Partial, DnsOutside, V6Outside, RoutesKnown, Default4, Default6, Split4, Split6;
        internal bool ProxyKnown, Manual, Pac, Bypass, AllBypass, Invalid, Remote, ListenersKnown, Wildcard;
        internal readonly SortedSet<int> Ports = new SortedSet<int>(), Missing = new SortedSet<int>();
        readonly HashSet<IPAddress> resolvers = new HashSet<IPAddress>();

        static bool Global6(IPAddress ip) {
            byte[] b = ip.GetAddressBytes();
            return (b[0] & 0xe0) == 0x20 && !(b[0]==0x20 && b[1]==1 && b[2]==0x0d && b[3]==0xb8)
                && !(b[0]==0x3f && b[1]==0xff && (b[2]&0xf0)==0);
        }
        static bool Private4(IPAddress ip) {
            byte[] b = ip.GetAddressBytes();
            return b[0]==10 || b[0]==0 || (b[0]==172 && b[1]>=16 && b[1]<=31) ||
                (b[0]==192 && b[1]==168) || (b[0]==169 && b[1]==254) || (b[0]==100 && (b[1]&192)==64) ||
                (b[0]==198 && (b[1]==18 || b[1]==19)) || (b[0]==192 && b[1]==0 && b[2]==2) ||
                (b[0]==198 && b[1]==51 && b[2]==100) || (b[0]==203 && b[1]==0 && b[2]==113);
        }
        internal void AddAdapter(bool tunnel, IEnumerable<IPAddress> unicast, IEnumerable<IPAddress> dns) {
            Adapters++;
            if (tunnel) Tunnels++;
            foreach (var ip in unicast) {
                if (ip.AddressFamily != AddressFamily.InterNetworkV6 || ip.IsIPv4MappedToIPv6 ||
                    IPAddress.IsLoopback(ip) || ip.IsIPv6Multicast || ip.Equals(IPAddress.IPv6Any)) continue;
                if (Global6(ip)) { GlobalV6++; if (!tunnel) V6Outside=true; } else LocalV6++;
            }
            bool any = false;
            foreach (var raw in dns) {
                var ip = raw.IsIPv4MappedToIPv6 ? raw.MapToIPv4() : raw;
                bool v6 = ip.AddressFamily == AddressFamily.InterNetworkV6;
                if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) || ip.IsIPv6Multicast ||
                    (!v6 && ip.GetAddressBytes()[0]>=224)) continue;
                any = true;
                if (!tunnel && !IPAddress.IsLoopback(ip)) DnsOutside=true;
                if (!resolvers.Add(ip)) continue;
                if (v6) DnsV6++;
                if (IPAddress.IsLoopback(ip)) LocalDns++;
                else if (v6 ? !Global6(ip) : Private4(ip)) InternalDns++;
                else ExternalDns++;
            }
            if (any) DnsAdapters++;
        }
        internal void ReadProxy(bool enabled, string server, bool pac, string exceptions, IPEndPoint[] listeners) {
            Manual=enabled; Pac=pac;
            Bypass=enabled && !String.IsNullOrWhiteSpace(exceptions);
            AllBypass=Bypass && exceptions.Split(';').Any(s=>s.Trim()=="*");
            ListenersKnown=listeners!=null;
            if (enabled) {
                var entries=ProxyCheck.Findings(1,server,null,null);
                Invalid=entries.Count==0 || entries.Count!=(server??"").Split(';').Count(s=>s.Trim().Length>0);
                foreach (var entry in entries) {
                    var local=ProxyCheck.LoopbackAddress(entry.Host);
                    if (local==null) { Remote=true; continue; }
                    Ports.Add(entry.Port);
                    if (listeners==null) continue;
                    bool host=entry.Host.Equals("localhost",StringComparison.OrdinalIgnoreCase);
                    if (!ProxyCheck.IsListening(local,entry.Port,listeners) &&
                        !(host && ProxyCheck.IsListening(IPAddress.IPv6Loopback,entry.Port,listeners))) Missing.Add(entry.Port);
                    Wildcard |= listeners.Any(p=>p.Port==entry.Port && (host || p.AddressFamily==local.AddressFamily) &&
                        (p.Address.Equals(IPAddress.Any) || p.Address.Equals(IPAddress.IPv6Any)));
                }
            }
            ProxyKnown=true;
        }
        // Only local active route metadata. A default or split default is not a route decision for a particular flow.
        void ReadRoutes() {
            const string query = "SELECT DestinationPrefix FROM MSFT_NetRoute WHERE DestinationPrefix='0.0.0.0/0' OR DestinationPrefix='::/0' OR DestinationPrefix='0.0.0.0/1' OR DestinationPrefix='128.0.0.0/1' OR DestinationPrefix='::/1' OR DestinationPrefix='8000::/1'";
            using (var search = new ManagementObjectSearcher(@"root\StandardCimv2",query)) {
                search.Options.Timeout=TimeSpan.FromSeconds(3);
                using (var rows=search.Get()) {
                    foreach (ManagementObject row in rows) using(row) {
                        switch (row["DestinationPrefix"] as string) {
                            case "0.0.0.0/0": Default4=true; break;
                            case "::/0": Default6=true; break;
                            case "0.0.0.0/1": case "128.0.0.0/1": Split4=true; break;
                            case "::/1": case "8000::/1": Split6=true; break;
                        }
                    }
                }
                RoutesKnown=true;
            }
        }
        internal static PrivacySnapshot Capture() {
            var s=new PrivacySnapshot();
            try {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces()) {
                    try {
                        if (nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
                        var p=nic.GetIPProperties();
                        bool tunnel=nic.NetworkInterfaceType==NetworkInterfaceType.Ppp || nic.NetworkInterfaceType==NetworkInterfaceType.Tunnel ||
                            ProxyCheck.LooksLikeTunnel(nic.Name,nic.Description);
                        s.AddAdapter(tunnel,p.UnicastAddresses.Select(a=>a.Address),p.DnsAddresses);
                    } catch { s.Partial=true; }
                }
            } catch { s.Partial=true; }
            s.resolvers.Clear();
            try {
                using (var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings")) {
                    if (key!=null) {
                        bool manual=Object.Equals(key.GetValue("ProxyEnable",0),1);
                        IPEndPoint[] listeners=null;
                        if (manual) try { listeners=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners(); } catch { }
                        s.ReadProxy(manual,manual?key.GetValue("ProxyServer",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string:null,
                            !String.IsNullOrWhiteSpace(key.GetValue("AutoConfigURL",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string),
                            manual?key.GetValue("ProxyOverride",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string:null,listeners);
                    }
                }
            } catch { s.ProxyKnown=false; }
            try { s.ReadRoutes(); } catch { s.RoutesKnown=false; }
            return s;
        }
    }

    // Bounded by the signal vocabulary and the ten account slots. No log replay.
    internal sealed class PrivacyEvidence {
        internal bool Gap;
        internal readonly Dictionary<string,SortedSet<int>> Seen=new Dictionary<string,SortedSet<int>>();
        internal bool HasExit { get { return Seen.ContainsKey("exit") || Seen.ContainsKey("exit-other") || Seen.ContainsKey("exit-match"); } }
        internal void Observe(int account, string kind, object signals) {
            if (kind=="监测空档" || kind=="监测覆盖不足") Gap=true;
            var list=signals as System.Collections.IEnumerable;
            if (account<1 || account>10 || list==null || signals is string) return;
            foreach (string code in list.OfType<string>()) {
                if (!PrivacyItem.Events.ContainsKey(code)) continue;
                SortedSet<int> ids;
                if (!Seen.TryGetValue(code,out ids)) Seen.Add(code,ids=new SortedSet<int>());
                ids.Add(account);
            }
        }
    }

    internal sealed class PrivacyItem {
        internal const string Risk="风险", Review="需核对", Fact="已观察", Unknown="未知";
        internal readonly string Level, Title, Detail;
        internal PrivacyItem(string level, string title, string detail, params object[] args) {
            Level=level; Title=title; Detail=String.Format(Appearance.Text(detail),args);
        }
        // Values are localized when the dialog opens, not on the observer's I/O thread.
        internal static readonly Dictionary<string,string[]> Events=new Dictionary<string,string[]> {
            {"direct",new[]{Risk,"代理选择直连","规则选择了 DIRECT。仍可能经过外层隧道，不能据此认定公网 IP。"}},
            {"bypass",new[]{Risk,"跳过指定入口","发现未经过指定本机入口的出站尝试。连接是否成功、外层路径均未知。"}},
            {"exit-other",new[]{Risk,"出口不符","末跳记录中的公网源地址不在指定出口清单内。"}},
            {"exit-multiple",new[]{Review,"同一账号多个出口","本轮匹配到不同的公网源地址。双栈或分流也可能造成差异，不能据此认定断线。"}},
            {"exit-match",new[]{Fact,"出口清单匹配","部分连接的末跳公网源地址命中指定清单。只代表匹配到的连接。"}},
            {"node-other",new[]{Risk,"节点不符","代理选择与预期节点或指定清单不符。节点名不能证明出口 IP。"}},
            {"failed",new[]{Risk,"代理连接失败","发现失败或拒绝事件。不能据此判断之后是否回退直连。"}},
            {"dns",new[]{Review,"DNS 端口 53","发现指向非回环地址的 53 端口出站记录。未读取内容，解析路径未知。"}},
            {"dns853",new[]{Review,"DNS 端口 853","发现 853 端口出站记录。可能是加密 DNS，协议和上游未核实。"}},
            {"ipv6",new[]{Review,"IPv6 出站","观察到公网范围的 IPv6 目标地址。目标地址不代表本机出口。"}},
            {"udp443",new[]{Review,"UDP 443","观察到 UDP 443 外发，可能是 QUIC。无法据此确定代理路径。"}},
            {"stun",new[]{Review,"STUN / TURN","观察到 3478 或 5349 端口出站记录。不能证明使用了 WebRTC 或地址泄露。"}},
            {"proxy",new[]{Fact,"代理出站","有匹配的代理逐流记录。只覆盖对应连接。"}},
            {"exit",new[]{Fact,"末跳记录","已匹配末跳公网源地址，只代表对应连接。详情请查看网络记录。"}}
        };
        internal static List<PrivacyItem> Report(PrivacySnapshot s, PrivacyEvidence evidence, bool recording) {
            var items=new List<PrivacyItem>();
            if (evidence!=null) {
                foreach (var pair in Events) {
                    SortedSet<int> accounts;
                    if (!evidence.Seen.TryGetValue(pair.Key,out accounts)) continue;
                    var e=pair.Value;
                    items.Add(new PrivacyItem(e[0],e[1],"{0} · {1}",Appearance.Text("账号")+" "+String.Join(", ",accounts.Select(n=>n.ToString("00"))),Appearance.Text(e[2])));
                }
                if (evidence.Gap) items.Add(new PrivacyItem(Unknown,"记录缺口","本轮曾发生采集中断或覆盖不足，缺失时段无法判断。"));
            }
            if (s.Partial || s.Adapters==0) items.Add(new PrivacyItem(Unknown,"网卡信息","没有可用网卡或部分读取失败。以下统计可能不完整。"));
            if (!s.ProxyKnown) items.Add(new PrivacyItem(Unknown,"系统代理","无法读取当前用户的代理设置。"));
            else {
                if (!s.Manual && !s.Pac)
                    items.Add(new PrivacyItem(s.Adapters>0 && s.Tunnels==0 && !s.Partial?Review:Fact,"系统代理","未见手动代理或 PAC 地址。自动发现、应用代理和隧道可能另行生效。"));
                if (s.Invalid) items.Add(new PrivacyItem(Unknown,"代理格式","部分代理配置无法识别，无法核对对应入口。"));
                if (s.Pac) items.Add(new PrivacyItem(Review,"PAC 自动配置","配置了脚本地址。未下载或执行脚本，无法判断是否选择直连。"));
                if (s.Bypass) items.Add(new PrivacyItem(s.AllBypass?Risk:Review,"代理例外",s.AllBypass?
                    "手动代理例外中有全匹配通配符。需核对实际生效范围。":"手动代理设有例外。是否匹配当前连接未知。"));
                if (s.Remote) items.Add(new PrivacyItem(Unknown,"其他代理入口","发现非回环或无法识别的主机。未解析主机名或测试连通性。"));
                if (s.Ports.Count>0) {
                    if (!s.ListenersKnown) items.Add(new PrivacyItem(Unknown,"本机代理入口","监听表不可用，无法核对本机代理。"));
                    else if (s.Missing.Count>0) items.Add(new PrivacyItem(Risk,"代理入口异常","未看到匹配的 TCP 监听，端口 {0}。代理可能不可用，是否直连未知。",String.Join(", ",s.Missing)));
                    else items.Add(new PrivacyItem(Fact,"本机代理入口","端口 {0} 有匹配的 TCP 监听。不能证明代理可用或出口正确。",String.Join(", ",s.Ports)));
                    if (s.Wildcard) items.Add(new PrivacyItem(Review,"代理监听范围","代理端口监听所有本机地址。其他设备能否访问取决于防火墙等设置。"));
                }
            }
            if (s.DnsAdapters==0) items.Add(new PrivacyItem(Unknown,"DNS 服务器","未读取到可用的 DNS 地址，不能据此推断解析路径。"));
            else {
                items.Add(new PrivacyItem(s.DnsOutside?Review:Fact,"DNS 服务器","回环 {0} · 内网或特殊地址 {1} · 公网范围 {2}，其中 IPv6 共 {3}。实际使用的解析器未知。",
                    s.LocalDns,s.InternalDns,s.ExternalDns,s.DnsV6));
                if (s.DnsOutside && s.Tunnels>0)
                    items.Add(new PrivacyItem(Review,"隧道外 DNS 配置","疑似隧道与普通网卡并存。普通网卡仍配置非回环 DNS，需核对实际分流。"));
                else if (s.DnsAdapters>1)
                    items.Add(new PrivacyItem(Review,"多网卡 DNS","有 {0} 张活动网卡配置 DNS。接口优先级与系统策略会影响选择。",s.DnsAdapters));
            }
            if (s.GlobalV6>0) items.Add(new PrivacyItem(s.V6Outside?Review:Fact,"IPv6 地址",s.V6Outside?
                "有 {0} 个公网范围地址，普通网卡上也有。请核对 IPv6 是否纳入代理。":"有 {0} 个公网范围地址，仅见于疑似隧道网卡。不能证明实际出口。",s.GlobalV6));
            else if (s.Adapters>0) items.Add(new PrivacyItem(s.Partial?Unknown:Fact,"IPv6 地址",s.LocalV6>0?
                "只见本地或特殊范围地址。链路本地地址不代表公网泄露。":"在已读取的网卡上未见 IPv6 单播地址。"));
            if (s.RoutesKnown) items.Add(new PrivacyItem((s.Default6 || s.Split6) && s.V6Outside?Review:Fact,"默认路由",
                "IPv4 {0} · IPv6 {1}。只检查 /0 和 /1 路由，具体连接走哪条路径未知。",Route(s.Default4,s.Split4),Route(s.Default6,s.Split6)));
            else items.Add(new PrivacyItem(Unknown,"默认路由","无法读取本机路由表，不能判断 IPv4 或 IPv6 的默认路径。"));
            if (s.Adapters>0) items.Add(new PrivacyItem(Fact,"活动网卡","共 {0} 张，疑似隧道 {1} 张。按类型和名称识别，不能证明接管了流量。",s.Adapters,s.Tunnels));
            if (evidence==null) items.Add(new PrivacyItem(Unknown,"Claude 连接","没有本轮记录。可在「网络记录」手动开始记录，再打开隐私检测。"));
            else items.Add(new PrivacyItem(Fact,"记录范围",recording?
                "仅汇总本轮已归属的连接线索。短连接和系统代查可能遗漏。":"记录已停止。账号线索来自上一轮，网卡和代理为本次快照。"));
            if (evidence==null || !evidence.HasExit)
                items.Add(new PrivacyItem(Unknown,"公网出口 IP","没有匹配的末跳证据。未访问外部查 IP 服务。"));
            items.Add(new PrivacyItem(Unknown,"断线与熔断","不模拟断线、不阻断连接。代理失效时是否自动回退直连，无法由快照证明。"));
            items.Add(new PrivacyItem(Unknown,"其他暴露途径","未验证系统代查、DoH、WebRTC 候选地址或网站实际可见的信息。没有线索不代表安全。"));
            return items.OrderBy(i=>i.Level==Risk?0:i.Level==Review?1:i.Level==Fact?2:3).ToList();
        }
        static string Route(bool full, bool split) {
            return full ? (split?"/0 + /1":"/0") : (split?"/1":Appearance.Text("未见"));
        }
    }
}

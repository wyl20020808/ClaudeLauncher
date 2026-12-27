// Claude Master's observer only consumes existing local evidence.
package main

import (
	"fmt"
	"net/netip"
	"path/filepath"
	"sort"
	"strconv"
	"strings"
	"time"
)

type rootProcess struct {
	Account, PID int
	Born         int64
	Image        string
}
type processInfo struct {
	parent int
	born   int64
	image  string
}
type owner struct {
	account int
	born    int64
}
type flow struct {
	direction    string
	CreatedMS    int64
	PID          int
	Proto, State string
	Local, Peer  netip.AddrPort
	In, Out      *uint64
	Interface    string
}
type snapshot struct {
	completeListeners bool // only sources enumerating the full TCP listener tables
	CoreUnavailable   bool
	Packets           []wirePacket
	Processes         map[int]processInfo
	Flows             []flow
	Environment       string
	// Incomplete sources are a visible coverage gap, never evidence of bypass.
	Gaps []string
}
type entry struct {
	StartSocket  string    `json:"startSocket,omitempty"`
	USMatch      string    `json:"usMatch,omitempty"`
	NodeNo       int       `json:"-"` // Pseudonym scoped to one redacted report.
	ReturnedPID  int       `json:"returnedPid,omitempty"`
	ReturnedBorn int64     `json:"returnedBorn,omitempty"`
	ActionNo     int       `json:"-"`
	RootPID      int       `json:"rootPid,omitempty"`
	Attempt      string    `json:"attempt,omitempty"`
	EntryPoint   string    `json:"entryPoint,omitempty"`
	MasterBornMS int64     `json:"masterBornMs,omitempty"`
	BornMS       int64     `json:"bornMs,omitempty"`
	FromMS       int64     `json:"fromMs,omitempty"`
	ClashSource  string    `json:"clashSource,omitempty"`
	ClashKey     string    `json:"clashKey,omitempty"`
	Time         time.Time `json:"time"`
	Account      int       `json:"account,omitempty"`
	Kind         string    `json:"kind"`
	Protocol     string    `json:"protocol,omitempty"`
	Endpoint     string    `json:"endpoint,omitempty"`
	Node         string    `json:"node,omitempty"`
	Source       string    `json:"source,omitempty"`
	In, Out      *uint64   `json:",omitempty"`
	Egress       string    `json:"egress,omitempty"`
	State        string    `json:"state,omitempty"`
	Rule         string    `json:"rule,omitempty"`
	Direction    string    `json:"direction,omitempty"`
	RouteChanged bool      `json:"routeChanged,omitempty"`
	NewFlow      bool      `json:"newFlow,omitempty"`
}
type policy struct {
	node    map[int]string
	ingress netip.AddrPort
	usNodes map[string]bool
	usExits map[netip.Addr]bool
}

func parsePolicy(nodes, endpoint string) (policy, error) {
	p := policy{node: map[int]string{}, usNodes: map[string]bool{}, usExits: map[netip.Addr]bool{}}
	if s := strings.TrimSpace(endpoint); s != "" {
		ap, e := netip.ParseAddrPort(s)
		if e != nil || !ap.Addr().IsLoopback() || ap.Port() == 0 {
			return p, fmt.Errorf("入口须为本机回环 IP 和端口")
		}
		p.ingress = normalize(ap)
	}
	for _, line := range strings.Split(strings.ReplaceAll(nodes, "\r", ""), "\n") {
		line = strings.TrimSpace(line)
		if line == "" {
			continue
		}
		account := 0
		name := line
		if left, right, ok := strings.Cut(line, "="); ok {
			name = strings.TrimSpace(right)
			switch strings.ToUpper(strings.TrimSpace(left)) {
			case "US":
				if !validLabel(name) || strings.EqualFold(name, "DIRECT") || strings.HasPrefix(strings.ToUpper(name), "REJECT") {
					return p, fmt.Errorf("US= 后须填写实际美国代理节点名")
				}
				p.usNodes[name] = true
				continue
			case "US-IP":
				ip, err := netip.ParseAddr(name)
				if err != nil || ip.Zone() != "" || !publicPeer(ip) {
					return p, fmt.Errorf("US-IP= 后须填写已核实属于美国出口的公网 IP")
				}
				p.usExits[ip.Unmap()] = true
				continue
			}
			n, e := strconv.Atoi(strings.TrimSpace(left))
			if e != nil || n < 1 || n > 10 {
				return p, fmt.Errorf("账号基准格式为 01=节点名")
			}
			account = n
			name = strings.TrimSpace(right)
		}
		if !validLabel(name) || p.node[account] != "" {
			return p, fmt.Errorf("节点名无效或同一账号重复")
		}
		p.node[account] = name
	}
	return p, nil
}
func validLabel(s string) bool {
	if s == "" || len(s) > 160 || strings.ContainsAny(s, "\r\n\t@/\\?#\x00") {
		return false
	}
	for _, r := range s {
		if r < 32 || r == 127 {
			return false
		}
	}
	return true
}
func normalize(ap netip.AddrPort) netip.AddrPort {
	if !ap.IsValid() {
		return netip.AddrPort{}
	}
	return netip.AddrPortFrom(ap.Addr().Unmap(), ap.Port())
}
func endpoint(host, port string) netip.AddrPort {
	address, e := netip.ParseAddr(strings.Trim(host, "[]"))
	n, pe := strconv.ParseUint(port, 10, 16)
	if e != nil || pe != nil || n == 0 {
		return netip.AddrPort{}
	}
	return normalize(netip.AddrPortFrom(address, uint16(n)))
}
func sameImage(a, b string) bool {
	if strings.Contains(a, "\\") {
		return strings.EqualFold(a, b)
	}
	return a == b
}
func helperImage(main, child string) bool {
	if sameImage(main, child) {
		return true
	}
	const suffix = "/Contents/MacOS/Claude"
	if !strings.HasSuffix(main, suffix) {
		return false
	}
	base := strings.TrimSuffix(main, suffix) + "/Contents/Frameworks/"
	return strings.HasPrefix(child, base) && strings.HasPrefix(filepath.Base(child), "Claude Helper")
}
func owners(roots []rootProcess, processes map[int]processInfo) map[int]owner {
	result := map[int]owner{}
	counts := map[int]int{}
	pids := map[int]int{}
	for _, r := range roots {
		counts[r.Account]++
		pids[r.PID]++
	}
	for _, r := range roots {
		proc, ok := processes[r.PID]
		if !ok || r.Account < 1 || r.Account > 10 || counts[r.Account] != 1 || pids[r.PID] != 1 || r.Born <= 0 || proc.born <= 0 || !sameImage(r.Image, proc.image) || r.Born != proc.born {
			continue
		}
		result[r.PID] = owner{r.Account, proc.born}
		// Every intermediary must belong to the same executable/bundle and live parent.
		for pid, candidate := range processes {
			if pids[pid] != 0 || !helperImage(r.Image, candidate.image) {
				continue
			}
			curr := candidate
			for depth := 0; depth < 16; depth++ {
				parent, exists := processes[curr.parent]
				if !exists || curr.born < parent.born || !helperImage(r.Image, parent.image) {
					break
				}
				if curr.parent == r.PID {
					result[pid] = owner{r.Account, candidate.born}
					break
				}
				if pids[curr.parent] != 0 {
					break
				}
				curr = parent
			}
		}
	}
	return result
}

// Keep only identities present on both sides of the OS connection-table read.
// A reused PID between those reads could otherwise attach another process's sockets.
func (s *snapshot) verifyProcesses(after map[int]processInfo) {
	for pid, before := range s.Processes {
		if current, ok := after[pid]; !ok || current != before {
			delete(s.Processes, pid)
		}
	}
}

type flowKey struct {
	pid         int
	born        int64
	net         string
	local, peer netip.AddrPort
	createdMS   int64
}
type evidence struct {
	FileID       string
	Offset       int64
	ProcessHint  bool
	OtherProcess bool
	Proto        string
	Local        netip.AddrPort
	Host         string
	Port         uint16
	Node         string
	Rule         string
	When         time.Time
	Failed       bool
	Remote       netip.AddrPort // Original destination from the final gateway.
	Egress       netip.Addr
}
type sourceKey struct {
	net   string
	local netip.AddrPort
}
type recentBinding struct {
	pid                        int
	born                       int64
	peer                       netip.AddrPort
	first, last, conflictUntil time.Time
}
type earlyClashFact struct {
	line evidence
	pid  int
	peer netip.AddrPort
}

func (p earlyClashFact) corroborated(f flow, at time.Time) bool {
	return f.Proto == "TCP" && f.Local == p.line.Local && f.CreatedMS > 0 &&
		f.CreatedMS <= p.line.When.UnixMilli() && !at.Before(p.line.When) &&
		at.Sub(p.line.When) <= 2*startupBatch && (p.pid == 0 || (p.pid == f.PID && p.peer == f.Peer))
}

type engine struct {
	earlyClash        []earlyClashFact
	ingressSamples    []ingressSample
	ingressRun        [11]runKey
	started           time.Time
	bindings          map[sourceKey]recentBinding
	relays            map[string]relayWindow
	previous          map[flowKey]flow
	seen              map[string]time.Time
	routes            map[flowKey]string
	last              time.Time
	environment, gaps string
}
type relayWindow struct {
	at       time.Time
	outgoing netip.AddrPort
	warned   bool
}

func freshEngine() *engine {
	return &engine{previous: map[flowKey]flow{}, seen: map[string]time.Time{}, routes: map[flowKey]string{}, relays: map[string]relayWindow{}, bindings: map[sourceKey]recentBinding{}}
}
func listenerFor(f flow, all []flow) bool {
	for _, l := range all {
		if l.PID == f.PID && l.Proto == f.Proto && l.State == "listen" && l.Local.Port() == f.Local.Port() && (l.Local.Addr().IsUnspecified() || l.Local.Addr() == f.Local.Addr()) {
			return true
		}
	}
	return false
}
func isService(host string) bool {
	h := strings.ToLower(strings.TrimSuffix(host, "."))
	for _, d := range []string{"claude.ai", "claude.com", "anthropic.com"} {
		if h == d || strings.HasSuffix(h, "."+d) {
			return true
		}
	}
	return false
}

var reservedNetworks = []netip.Prefix{
	netip.MustParsePrefix("0.0.0.0/8"), netip.MustParsePrefix("100.64.0.0/10"), netip.MustParsePrefix("192.0.0.0/24"),
	netip.MustParsePrefix("192.0.2.0/24"), netip.MustParsePrefix("198.18.0.0/15"), netip.MustParsePrefix("198.51.100.0/24"),
	netip.MustParsePrefix("203.0.113.0/24"), netip.MustParsePrefix("240.0.0.0/4"), netip.MustParsePrefix("2001:db8::/32"),
}

func publicPeer(ip netip.Addr) bool {
	ip = ip.Unmap()
	if !ip.IsGlobalUnicast() || ip.IsPrivate() {
		return false
	}
	for _, prefix := range reservedNetworks {
		if prefix.Contains(ip) {
			return false
		}
	}
	return true
}

// Only tag already attributed observations. Never infer an outbound connection
// from a listener, a local UDP binding, or an established pair alone.
func (c *controller) privacySignals(r entry) []string {
	if r.Account < 1 || r.Account > 10 {
		return nil
	}
	switch r.Kind {
	case "末跳记录匹配公网源地址":
		ip, err := netip.ParseAddr(r.Egress)
		if err != nil || !publicPeer(ip) {
			return nil
		}
		code := "exit"
		if r.USMatch == "exit-other" || r.USMatch == "exit-match" {
			code = r.USMatch
		}
		// Compare only inside one recording and account. Concurrent routes and
		// dual stack can also produce multiple IPs, so do not infer a failover.
		first := &c.firstExit[r.Account]
		if *first == "" {
			*first = ip.Unmap().String()
		} else if *first != ip.Unmap().String() {
			return []string{code, "exit-multiple"}
		}
		return []string{code}
	case "与预期节点不同", "已观察到代理出站", "已走指定代理":
		if r.Kind == "与预期节点不同" || r.USMatch == "node-other" {
			return []string{"node-other"}
		}
		return []string{"proxy"}
	case "代理规则选择直连":
		return []string{"direct"}
	case "本机代理入口拒绝连接", "代理连接失败", "代理拒绝连接":
		return []string{"failed"}
	case "外联路径待核验", "跳过指定显式入口":
		if r.Direction != "出站" {
			return nil
		}
	case "指定网卡已观察到外发":
		// Outbound direction was verified by packetEvidence.
	default:
		return nil
	}
	peer, err := netip.ParseAddrPort(r.Endpoint)
	ip := peer.Addr().Unmap()
	if err != nil || !ip.IsValid() || ip.IsLoopback() || ip.IsUnspecified() || ip.IsMulticast() {
		return nil
	}
	var signals []string
	if r.Kind == "跳过指定显式入口" {
		signals = append(signals, "bypass")
	}
	if ip.Is6() && publicPeer(ip) {
		signals = append(signals, "ipv6")
	}
	switch peer.Port() {
	case 53:
		signals = append(signals, "dns")
	case 853:
		signals = append(signals, "dns853")
	case 443:
		if r.Protocol == "UDP" {
			signals = append(signals, "udp443")
		}
	case 3478, 5349:
		signals = append(signals, "stun")
	}
	return signals
}

func delta(n, old *uint64) *uint64 {
	if n == nil || old == nil || *n < *old {
		return nil
	}
	d := *n - *old
	return &d
}
func (e *engine) sample(now time.Time, roots []rootProcess, s snapshot, logs []evidence, p policy) []entry {
	var out []entry
	add := func(a int, k, proto, target, node, source string, in, up *uint64) {
		out = append(out, entry{Time: now, Account: a, Kind: k, Protocol: proto, Endpoint: target, Node: node, Source: source, In: in, Out: up})
	}
	if !e.last.IsZero() && (now.Before(e.last) || now.Sub(e.last) > maxSampleGap) {
		e.earlyClash = nil
		add(0, "监测空档", "", "", "", "两次采样间隔 "+now.Sub(e.last).Round(time.Second).String(), nil, nil)
		e.previous = map[flowKey]flow{}
		e.routes = map[flowKey]string{}
		e.bindings = map[sourceKey]recentBinding{}
		e.relays = map[string]relayWindow{}
		e.seen = map[string]time.Time{}
	}
	lastSample := e.last
	e.last = now
	for k, v := range e.relays {
		if now.Sub(v.at) > time.Minute {
			delete(e.relays, k)
		}
	}
	if s.Environment != "" && s.Environment != e.environment {
		add(0, "环境状态", "", "", "", s.Environment, nil, nil)
		e.environment = s.Environment
	}
	sort.Strings(s.Gaps)
	gaps := strings.Join(s.Gaps, " · ")
	if gaps != e.gaps {
		if gaps != "" {
			add(0, "监测覆盖不足", "", "", "", gaps, nil, nil)
		} else {
			add(0, "采集恢复", "", "", "", "本机采集", nil, nil)
		}
		e.gaps = gaps
	}
	byPID := owners(roots, s.Processes)
	previousFacts := e.earlyClash
	e.earlyClash = nil
	var rootBirth [11]int64
	for _, r := range roots {
		if _, ok := byPID[r.PID]; ok && r.Account >= 1 && r.Account <= 10 {
			rootBirth[r.Account] = r.Born
		}
	}
	// Correlate only the opening sockets. Include the recording generation
	// and observed bind lifetime so a reused local port cannot fill a gap.
	socketID := func(f flow, a owner) string {
		if birth := rootBirth[a.account]; birth <= 0 || now.UnixMilli()-birth > startupLimit.Milliseconds()+10000 {
			return ""
		}
		binding := e.bindings[sourceKey{f.Proto, f.Local}]
		if binding.conflictUntil.After(now) {
			return ""
		}
		return privateSourceID(fmt.Sprintf("%d/%d/%d/%s/%s/%s/%d", e.started.UnixNano(), f.PID, a.born, f.Proto, f.Local, f.Peer, binding.first.UnixNano()))
	}
	current := map[flowKey]flow{}
	bindings := map[sourceKey][]flow{}
	for key, b := range e.bindings {
		if now.Sub(b.last) > 10*time.Second {
			delete(e.bindings, key)
		}
	}
	localIPs := map[netip.Addr]bool{}
	for _, f := range s.Flows {
		if f.Local.IsValid() {
			localIPs[f.Local.Addr()] = true
		}
		if f.State == "listen" || !f.Local.IsValid() {
			continue
		}
		bind := sourceKey{f.Proto, f.Local}
		bindings[bind] = append(bindings[bind], f)
		a, tracked := byPID[f.PID]
		previous, known := e.bindings[bind]
		first := now
		if known && previous.last.Equal(lastSample) {
			first = previous.first
		}
		peer := f.Peer
		if !tracked {
			// Competing binds matter for port reuse; their destinations do not.
			peer = netip.AddrPort{}
		}
		if known && (previous.pid != f.PID || previous.born != a.born || previous.peer != peer) {
			first = now
			// Only a unique, identical TCP tuple witnessed with a Claude-tagged
			// log can bridge delayed host identity. Preserve existing conflicts.
			promotion := false
			if tracked && previous.pid == f.PID && previous.born == 0 && previous.last.Equal(lastSample) &&
				f.CreatedMS >= a.born && a.born <= previous.last.UnixMilli() {
				for _, pending := range previousFacts {
					if pending.pid == f.PID && pending.corroborated(f, now) {
						promotion = true
						break
					}
				}
			}
			if !promotion {
				previous.conflictUntil = now.Add(10 * time.Second)
			}
		}
		if f.CreatedMS > 0 && tracked && f.CreatedMS >= a.born && f.CreatedMS <= now.UnixMilli() {
			first = time.UnixMilli(f.CreatedMS)
		}
		e.bindings[bind] = recentBinding{f.PID, a.born, peer, first, now, previous.conflictUntil}
		if !tracked {
			continue
		}
		k := flowKey{f.PID, a.born, f.Proto, f.Local, f.Peer, f.CreatedMS}
		old, exists := e.previous[k]
		// An established pair alone does not identify who initiated it. Preserve
		// direction across states only when the kernel confirms the same socket.
		f.direction = "未知"
		switch {
		case f.State == "syn-sent":
			f.direction = "出站"
		case f.State == "syn-received":
			f.direction = "入站"
		case exists && f.CreatedMS > 0:
			f.direction = old.direction
		}
		current[k] = f
		target := ""
		if f.Peer.IsValid() {
			target = f.Peer.String()
		}
		if !exists || old.State != f.State {
			kind := "外联路径待核验"
			if !f.Peer.IsValid() {
				kind = "本地端点，目的地未知"
			} else if f.direction == "入站" {
				kind = "入站连接"
			} else if p.ingress.IsValid() && f.Peer == p.ingress {
				kind = "对端为指定本机代理入口"
				if f.direction == "出站" {
					kind = "连接指定本机代理入口"
				}
			} else if f.Peer.Addr().IsLoopback() {
				kind = "本机连接，上游未知"
			} else if p.ingress.IsValid() && publicPeer(f.Peer.Addr()) && f.direction == "出站" {
				kind = "跳过指定显式入口"
			}
			source := "系统连接表 · " + f.State
			if f.Interface != "" {
				source += " · " + f.Interface
			}
			if kind == "跳过指定显式入口" {
				source += " · 应用直接选择目标地址，外层隧道及公网出口未核实"
			}
			add(a.account, kind, f.Proto, target, "", source, nil, nil)
			row := &out[len(out)-1]
			row.State = f.State
			row.Direction = f.direction
			row.NewFlow = !exists && f.Peer.IsValid() && f.direction != "入站" && !listenerFor(f, s.Flows)
			if row.NewFlow || kind == "跳过指定显式入口" {
				row.StartSocket = socketID(f, a)
			}
		}
		if exists {
			down, up := delta(f.In, old.In), delta(f.Out, old.Out)
			if (down != nil && *down > 0) || (up != nil && *up > 0) {
				add(a.account, "流量增量", f.Proto, target, "", "系统连接计数器", down, up)
			}
		}
	}
	for key := range e.routes {
		if _, ok := current[key]; !ok {
			delete(e.routes, key)
		}
	}
	for key, t := range e.seen {
		if now.Sub(t) > 30*time.Second {
			delete(e.seen, key)
		}
	}
	if !s.CoreUnavailable {
		// One retry, then forget. No unmatched application list or raw log is written.
		for _, p := range previousFacts {
			fs := bindings[sourceKey{"TCP", p.line.Local}]
			if len(fs) == 1 && p.corroborated(fs[0], now) {
				if a, ok := byPID[fs[0].PID]; ok && fs[0].CreatedMS >= a.born &&
					p.line.When.UnixMilli()-rootBirth[a.account] < startupLimit.Milliseconds() {
					logs = append(logs, p.line)
				}
			}
		}
	}
	if s.CoreUnavailable {
		// A partial owner table cannot exclude competing bindings. Still show
		// socket observations independently available from successful sources.
		logs = nil
		s.Packets = nil
		e.bindings = map[sourceKey]recentBinding{}
	}
	for _, l := range logs {
		if l.OtherProcess || l.When.IsZero() || l.When.Before(e.started) || now.Sub(l.When) > 10*time.Second || l.When.Sub(now) > 2*time.Second {
			continue
		}
		bind := sourceKey{l.Proto, l.Local}
		fs := bindings[bind]
		conflict := e.bindings[bind].conflictUntil.After(now)
		if l.Proto == "UDP" && !l.Local.Addr().IsUnspecified() {
			wild := netip.IPv4Unspecified()
			if l.Local.Addr().Is6() {
				wild = netip.IPv6Unspecified()
			}
			wildKey := sourceKey{l.Proto, netip.AddrPortFrom(wild, l.Local.Port())}
			fs = append(append([]flow(nil), fs...), bindings[wildKey]...)
			conflict = conflict || e.bindings[wildKey].conflictUntil.After(now)
		}
		if !conflict && l.Proto == "TCP" && l.ProcessHint && !l.Egress.IsValid() && !l.When.After(now) &&
			now.Sub(l.When) <= startupBatch && len(fs) <= 1 && len(e.earlyClash) < 128 {
			// A snapshot can precede the first connection or the host's verified
			// identity list. A subsequent kernel birth is mandatory for a retry.
			if len(fs) == 0 {
				e.earlyClash = append(e.earlyClash, earlyClashFact{line: l})
			} else if _, ok := byPID[fs[0].PID]; !ok {
				e.earlyClash = append(e.earlyClash, earlyClashFact{l, fs[0].PID, fs[0].Peer})
			}
		}
		if len(fs) != 1 || conflict {
			continue
		}
		f := fs[0]
		a, tracked := byPID[f.PID]
		// Bind only during an observed socket lifetime. A new socket at the
		// next sample cannot corroborate a log left by a short-lived predecessor.
		binding := e.bindings[sourceKey{f.Proto, f.Local}]
		if !tracked || l.When.UnixMilli() < binding.first.UnixMilli() || l.When.After(now) || listenerFor(f, s.Flows) {
			continue
		}
		if l.Egress.IsValid() {
			// NAT records must identify the exact original four endpoints. A wildcard
			// UDP bind, a loopback proxy or another proxy's uplink cannot prove egress.
			if !tracked || a.born > l.When.UnixMilli() || f.Local != l.Local || f.Peer != l.Remote || listenerFor(f, s.Flows) {
				continue
			}
			key := fmt.Sprintf("egress/%d/%d/%s/%s/%s/%s", f.PID, a.born, f.Proto, f.Local, f.Peer, l.Egress)
			_, seen := e.seen[key]
			e.seen[key] = now
			if !seen {
				r := entry{Time: l.When.UTC(), Account: a.account, Kind: "末跳记录匹配公网源地址", Protocol: f.Proto, Endpoint: f.Peer.String(), Egress: l.Egress.String(), Source: "用户指定末跳的 conntrack 双向连接记录", StartSocket: socketID(f, a)}
				if len(p.usExits) > 0 {
					r.USMatch = "exit-other"
					if p.usExits[l.Egress.Unmap()] {
						r.USMatch = "exit-match"
					}
				}
				out = append(out, r)
			}
			continue
		}
		if f.Peer.IsValid() && !f.Peer.Addr().IsLoopback() {
			// For a TUN connection match the remote endpoint as well as the source.
			// An encrypted proxy uplink or a reused port alone cannot identify the app.
			if f.Peer.Port() != l.Port {
				continue
			}
			if ip, err := netip.ParseAddr(l.Host); err != nil || ip.Unmap() != f.Peer.Addr() {
				continue
			}
		}
		mark := fmt.Sprintf("%d/%s/%s/%s/%d/%s/%d", f.PID, l.Proto, l.Local, l.Host, l.Port, l.Node, l.When.UnixNano())
		if _, seen := e.seen[mark]; seen {
			continue
		}
		e.seen[mark] = now
		if time.UnixMilli(a.born).After(l.When) || (p.ingress.IsValid() && f.Peer.IsValid() && f.Peer.Addr().IsLoopback() && f.Peer != p.ingress) {
			continue
		}
		k := flowKey{f.PID, a.born, f.Proto, f.Local, f.Peer, f.CreatedMS}
		kind := "已观察到代理出站"
		expected := p.node[a.account]
		if expected == "" {
			expected = p.node[0]
		}
		switch {
		case l.Failed:
			kind = "代理连接失败"
		case strings.EqualFold(l.Node, "REJECT") || strings.EqualFold(l.Node, "REJECT-DROP"):
			kind = "代理拒绝连接"
		case strings.EqualFold(l.Node, "DIRECT"):
			kind = "代理规则选择直连"
		case expected != "" && l.Node != expected:
			kind = "与预期节点不同"
		case expected != "":
			kind = "已走指定代理"
		}
		if isService(l.Host) && !l.Failed && kind != "代理拒绝连接" {
			for _, inc := range s.Flows {
				if inc.PID == f.PID && inc.Peer.IsValid() && !inc.Peer.Addr().IsLoopback() && !localIPs[inc.Peer.Addr()] && inc.State == "established" && listenerFor(inc, s.Flows) {
					key := fmt.Sprintf("%d/%d/%s/%s", f.PID, a.born, inc.Local, inc.Peer)
					prior, seen := e.relays[key]
					if seen && !prior.warned && prior.outgoing != f.Local {
						add(a.account, "疑似本机转发", l.Proto, l.Host, "", "同一进程的监听端口可见远端连接，同时有多条 Claude 出站；来向与实际转发仍待核对", nil, nil)
						prior.warned = true
					}
					prior.at = now
					prior.outgoing = f.Local
					e.relays[key] = prior
					break
				}
			}
		}
		route := kind + "/" + l.Node
		previousRoute := e.routes[k]
		e.routes[k] = route
		out = append(out, entry{Time: l.When.UTC(), Account: a.account, Kind: kind, Protocol: l.Proto, Endpoint: l.Host, Node: l.Node, Source: "代理逐连接记录与系统端点匹配", ClashSource: l.FileID, ClashKey: sourceRecordKey(l), Rule: l.Rule, Direction: "出站", RouteChanged: previousRoute != "" && previousRoute != route})
		row := &out[len(out)-1]
		row.StartSocket = socketID(f, a)
		if len(p.usNodes) > 0 && (kind == "与预期节点不同" || kind == "已观察到代理出站" || kind == "已走指定代理") {
			row.USMatch = "node-other"
			if p.usNodes[l.Node] {
				row.USMatch = "node-match"
			}
		}

	}
	live := s.Packets[:0]
	for _, pkt := range s.Packets {
		key := sourceKey{pkt.proto, pkt.src}
		if pkt.state == "TCP RST/ACK" && pkt.src == p.ingress {
			key.local = pkt.dst
		}
		binding, known := e.bindings[key]
		if pkt.proto == "UDP" && !known {
			wild := netip.IPv4Unspecified()
			if key.local.Addr().Is6() {
				wild = netip.IPv6Unspecified()
			}
			binding, known = e.bindings[sourceKey{key.net, netip.AddrPortFrom(wild, key.local.Port())}]
		}
		if known && !binding.conflictUntil.After(now) && pkt.when.UnixMilli() >= binding.first.UnixMilli() && !pkt.when.After(now) && !pkt.when.Before(e.started) {
			live = append(live, pkt)
		}
	}
	out = append(out, localRefusals(now, live, p.ingress, e.previous, current, byPID, e.seen)...)
	if len(s.Gaps) == 0 {
		for k, f := range e.previous {
			if _, exists := current[k]; exists {
				continue
			}
			a, valid := byPID[f.PID]
			if !valid || a.born != k.born || !f.Peer.IsValid() {
				continue
			}
			add(a.account, "连接不再可见", f.Proto, f.Peer.String(), "", "连续两次系统快照，关闭原因未知", nil, nil)
		}
	}
	e.previous = current
	out = append(out, packetEvidence(now, live, s.Flows, byPID, e.seen)...)
	// owners rejects duplicate accounts, so a child event has exactly one root.
	var verified [11]rootProcess
	for _, root := range roots {
		if _, ok := byPID[root.PID]; ok && root.Account >= 1 && root.Account <= 10 {
			verified[root.Account] = root
		}
	}
	for i := range out {
		if out[i].Account > 0 {
			root := verified[out[i].Account]
			out[i].RootPID, out[i].BornMS = root.PID, root.Born
		}
	}
	out = append(out, e.observeStartupIngress(now, p.ingress, s, verified)...)
	return out
}

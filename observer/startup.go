package main

import (
	"net/netip"
	"strings"
	"time"
)

const startupLimit = 30 * time.Second
const startupBatch = 3 * time.Second // one normal system sampling cycle

const ingressKind = "启动前后指定入口监听核对"
const (
	listenerPresent = "指定 TCP 入口有监听，实际美国出口待核实"
	listenerAbsent  = "未见指定 TCP 入口监听，请核对 Clash"
	listenerUnknown = "指定 TCP 入口监听状态未知"
	ingressAbsent   = "前后两次系统快照均未见指定 TCP 入口监听"
	ingressPresent  = "前后两次系统快照均见指定 TCP 入口监听"
	ingressAppeared = "启动前未见指定 TCP 入口监听，启动后已见"
	ingressLost     = "启动前已见指定 TCP 入口监听，启动后未见"
)

type ingressSample struct {
	ms    int64
	state string
}

func listenerState(s snapshot, ingress netip.AddrPort) string {
	if !ingress.IsValid() {
		return ""
	}
	ambiguous := false
	for _, f := range s.Flows {
		if f.Proto != "TCP" || f.State != "listen" || f.Local.Port() != ingress.Port() {
			continue
		}
		ip := f.Local.Addr().Unmap()
		if ip == ingress.Addr() || ip.IsUnspecified() && ip.Is4() == ingress.Addr().Is4() {
			return listenerPresent
		}
		if ip.Is6() && ip.IsUnspecified() && ingress.Addr().Is4() {
			ambiguous = true // the table does not expose IPV6_V6ONLY
		}
	}
	if !s.completeListeners || ambiguous {
		return listenerUnknown
	}
	return listenerAbsent
}

func (e *engine) observeStartupIngress(now time.Time, ingress netip.AddrPort, s snapshot, roots [11]rootProcess) []entry {
	state := listenerState(s, ingress)
	if state == "" {
		return nil
	}
	ms := now.UnixMilli()
	samples := e.ingressSamples
	if len(samples) > 0 && ms <= samples[len(samples)-1].ms {
		samples = nil
	}
	for len(samples) > 0 && (ms-samples[0].ms > startupLimit.Milliseconds() || len(samples) >= 16) {
		samples = samples[1:]
	}
	samples = append(samples, ingressSample{ms, state})
	e.ingressSamples = samples
	var out []entry
	for n, r := range roots {
		key := runKey{n, r.PID, r.Born}
		if !key.valid() || key == e.ingressRun[n] {
			continue
		}
		for i := 1; i < len(samples); i++ {
			a, b := samples[i-1], samples[i]
			if a.ms >= r.Born || b.ms < r.Born || b.ms-a.ms > 2*startupBatch.Milliseconds() {
				continue
			}
			var result string
			switch {
			case a.state == listenerPresent && b.state == listenerPresent:
				result = ingressPresent
			case a.state == listenerAbsent && b.state == listenerAbsent:
				result = ingressAbsent
			case a.state == listenerPresent && b.state == listenerAbsent:
				result = ingressLost
			case a.state == listenerAbsent && b.state == listenerPresent:
				result = ingressAppeared
			}
			if result != "" {
				out = append(out, entry{Time: time.UnixMilli(b.ms).UTC(), FromMS: a.ms, Kind: ingressKind, Source: result, Account: n, RootPID: r.PID, BornMS: r.Born})
			}
			e.ingressRun[n] = key
			break
		}
	}
	return out
}

// Return only fixed descriptions of evidence. Never export an input node,
// public address or the internal socket correlation token here.
func startupFact(r entry) string {
	switch r.Kind {
	case "末跳记录匹配公网源地址":
		switch r.USMatch {
		case "exit-match":
			return "末跳公网 IP 命中指定美国出口"
		case "exit-other":
			return "末跳公网 IP 不在指定美国出口清单"
		}
	case "已走指定代理", "已观察到代理出站", "与预期节点不同":
		switch r.USMatch {
		case "node-match":
			return "Clash 已选指定美国节点"
		case "node-other":
			return "Clash 选择了清单外节点"
		}
	case "代理规则选择直连":
		return "Clash 规则选择 DIRECT"
	case "跳过指定显式入口":
		return "出向连接跳过指定显式入口"
	case "本机代理入口拒绝连接", "代理连接失败", "代理拒绝连接":
		return r.Kind
	}
	return ""
}

func openingConnection(r entry) bool {
	if r.NewFlow || startupFact(r) != "" {
		return true
	}
	switch r.Kind {
	case "连接指定本机代理入口", "对端为指定本机代理入口", "末跳记录匹配公网源地址",
		"已走指定代理", "已观察到代理出站", "与预期节点不同":
		return true
	}
	return false
}

type openingVerdict struct {
	class  int
	detail string
}

// Use only persisted host evidence for this same lifetime. A later session
// cannot establish that all earlier Master processes were closed.
func openingMasterEvidence(run reviewedRun) string {
	if len(run.master) == 0 {
		return "启动时大师是否开着缺少存续区间证据"
	}
	first := run.master[0].from
	if first == run.key.born {
		return "启动时有大师存续证据"
	}
	return "Claude 已先存在，大师存续证据从 " + stamp(first) + " 起，之前是否打开未知"
}

const (
	openUnknown = iota
	openNode
	openExit
	openRisk
)

func reviewOpening(run reviewedRun, monitor []period, now int64) openingVerdict {
	birth := run.key.born
	first := int64(0)
	for _, e := range run.events {
		t := e.Time.UnixMilli()
		if t >= birth && t < birth+startupLimit.Milliseconds() && openingConnection(e) {
			first = t
			break // report events are in timestamp order
		}
	}
	if first == 0 {
		return openingVerdict{openUnknown, "启动后 30 秒内尚无可归属的联网证据"}
	}
	end := min(first+startupBatch.Milliseconds(), birth+startupLimit.Milliseconds())
	type flowProof struct{ node, exit bool }
	proofs := map[string]flowProof{}
	seen := map[string]bool{}
	var facts []string
	unbound, risk := false, false
	sawIngress := false
	for _, e := range run.events {
		t := e.Time.UnixMilli()
		if t < first || !openingConnection(e) {
			continue
		}
		if t >= end {
			break
		}
		fact := startupFact(e)
		if e.Kind == "连接指定本机代理入口" || e.Kind == "对端为指定本机代理入口" {
			sawIngress = true
		}
		if fact != "" && !seen[fact] {
			facts = append(facts, fact)
			seen[fact] = true
		}
		p := proofs[e.StartSocket]
		switch fact {
		case "Clash 已选指定美国节点":
			p.node = true
		case "末跳公网 IP 命中指定美国出口":
			p.exit = true
		case "":
		default:
			risk = true
		}
		if e.StartSocket == "" {
			unbound = true
		} else {
			proofs[e.StartSocket] = p
		}
	}
	detail := "首批证据 " + stamp(first)
	if len(facts) > 0 {
		detail += " · " + strings.Join(facts, "、")
	} else if sawIngress {
		detail += " · 已见本机代理入口，没有匹配到美国节点或末跳凭据"
	} else {
		detail += " · 有连接，缺少可核对的美国代理决策或出口记录"
	}
	// A positive route at a later time cannot certify a missed beginning.
	if now < end || duration(clipPeriods(monitor, birth, end)) != end-birth {
		return openingVerdict{openUnknown, detail + " · 起点至首批结束缺少连续有效采样"}
	}
	// A healthy machine-wide sampler may still have learned this process
	// identity late. Require one uninterrupted instance interval through the
	// batch, allowing two normal ticks to discover and verify the new root.
	instanceSeen := false
	for _, span := range run.sample {
		if span.from <= birth+2*startupBatch.Milliseconds() && span.to >= end && span.from <= end {
			instanceSeen = true
			break
		}
	}
	if !instanceSeen {
		return openingVerdict{openUnknown, detail + " · 缺少从启动初期延续至首批结束的实例采样"}
	}
	if risk {
		return openingVerdict{openRisk, detail}
	}
	allExit := len(proofs) > 0
	for _, proof := range proofs {
		if !proof.node && !proof.exit {
			unbound = true
		}
		allExit = allExit && proof.exit
	}
	if unbound || len(proofs) == 0 {
		return openingVerdict{openUnknown, detail + " · 尚有连接缺少美国路径凭据"}
	}
	if allExit {
		return openingVerdict{openExit, detail}
	}
	return openingVerdict{openNode, detail + " · 至少一条仅核实节点选择"}
}

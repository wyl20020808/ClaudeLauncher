package main

import (
	"net/netip"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

// Ground truth is the fixture's first sockets and independent proxy/gateway
// decisions. All addresses below are data; the observer sends no packets.
func TestOpeningRoutesFromSystemAndProxy(t *testing.T) {
	cases := []struct {
		name, first, later                  string
		unknownSocket, lateMaster, lateRoot bool
		class, why                          string
	}{
		{"US proxy", "trusted", "", false, false, false, "命中指定美国路径", "Clash 已选指定美国节点"},
		{"US exit", "exit", "", false, false, false, "命中指定美国出口 IP", "末跳公网 IP 命中指定美国出口"},
		{"unlisted exit", "other-exit", "", false, false, false, "观察到风险", "末跳公网 IP 不在指定美国出口清单"},
		{"direct", "DIRECT", "", false, false, false, "观察到风险", "Clash 规则选择 DIRECT"},
		{"wrong node", "US-looking label", "", false, false, false, "观察到风险", "Clash 选择了清单外节点"},
		{"reject", "REJECT", "", false, false, false, "观察到风险", "代理拒绝连接"},
		{"broken", "failure", "", false, false, false, "观察到风险", "代理连接失败"},
		{"Clash off known SYN", "bypass", "", false, false, false, "观察到风险", "跳过指定显式入口"},
		{"Clash silent", "", "", false, false, false, "证据不足", "已见本机代理入口"},
		{"second unclassified socket", "trusted", "", true, false, false, "证据不足", "尚有连接缺少美国路径凭据"},
		{"later recovery", "DIRECT", "trusted", false, false, false, "观察到风险", "Clash 规则选择 DIRECT"},
		{"later failure", "trusted", "DIRECT", false, false, false, "命中指定美国路径", "Clash 已选指定美国节点"},
		{"late Master", "trusted", "", false, true, false, "证据不足", "起点至首批结束缺少连续有效采样"},
		{"late root", "trusted", "", false, false, true, "证据不足", "缺少从启动初期延续至首批结束的实例采样"},
		{"old neutral expected node", "legacy", "", false, false, false, "证据不足", "缺少美国路径凭据"},
	}
	for _, tc := range cases {
		t.Run(tc.name, func(t *testing.T) {
			base := localTemp(t)
			born := instant.UnixMilli()
			at := func(s int) time.Time { return instant.Add(time.Duration(s) * time.Second) }
			roots := []rootProcess{{1, 101, born, appImage}}
			f := flow{PID: 101, Proto: "TCP", State: "established", Local: address("127.0.0.1:51200"), Peer: address("127.0.0.1:7890"), CreatedMS: born + 900}
			s := snapshot{Processes: map[int]processInfo{101: {1, born, appImage}}}
			cfg := "US=trusted\nUS-IP=8.8.4.4"
			ingress := "127.0.0.1:7890"
			nat := tc.first == "exit" || tc.first == "other-exit"
			if nat || tc.first == "bypass" {
				f.Local = address("10.1.0.2:51200")
				f.Peer = address("93.184.216.34:443")
				f.State = "syn-sent"
				if nat {
					ingress = ""
				}
			}
			if tc.first == "legacy" {
				cfg = "legacy"
			}
			p, err := parsePolicy(cfg, ingress)
			if err != nil {
				t.Fatal(err)
			}
			s.Flows = []flow{f}
			if tc.unknownSocket {
				extra := f
				extra.Local = address("127.0.0.1:51201")
				s.Flows = append(s.Flows, extra)
			}
			engine := freshEngine()
			engine.started = at(-1)
			var facts []evidence
			if nat {
				ip := netip.MustParseAddr("8.8.4.4")
				if tc.first == "other-exit" {
					ip = netip.MustParseAddr("1.1.1.1")
				}
				facts = []evidence{{When: at(1), Proto: "TCP", Local: f.Local, Remote: f.Peer, Egress: ip}}
			} else if tc.first != "" && tc.first != "bypass" {
				fact := logFact(t, at(1), f.Local.String(), tc.first)
				fact.Failed = tc.first == "failure"
				facts = []evidence{fact}
			}
			monitorFrom, rootFrom := -1, 1
			if tc.lateMaster {
				monitorFrom = 1
			}
			if tc.lateRoot {
				rootFrom = 9
			}
			rows := []entry{{Time: at(monitorFrom), Kind: "开始记录"}}
			rows = append(rows, engine.sample(at(1), roots, s, facts, p)...)
			if tc.later != "" {
				rows = append(rows, engine.sample(at(11), roots, s, []evidence{logFact(t, at(11), f.Local.String(), tc.later)}, p)...)
			}
			rows = append(rows, entry{Time: at(12), Kind: "实例计时", Account: 1, RootPID: 101, BornMS: born, FromMS: at(rootFrom).UnixMilli()},
				entry{Time: at(12), Kind: "监测计时区间", FromMS: at(monitorFrom).UnixMilli()})
			summaryJournal(t, base, "start", rows...)
			got := readReport(base, command{Hours: 1}, at(25))
			begin := strings.Split(got.text, "本时段运行摘要")[0]
			if got.err != nil || !strings.Contains(begin, " · "+tc.class) || !strings.Contains(begin, tc.why) ||
				strings.Contains(begin, "8.8.4.4") || strings.Contains(begin, "trusted") || strings.Contains(begin, "账号 01") {
				t.Fatal(got.err, begin)
			}
		})
	}
}

func TestOfflineOpeningHintsWithoutMaster(t *testing.T) {
	base := localTemp(t)
	log := filepath.Join(base, "history.log")
	lines := []string{
		auditLine(instant, "127.0.0.1:51001", "(Claude)"),
		auditLine(instant, "127.0.0.1:51002", "(Claude)"),
		auditLine(instant, "127.0.0.1:51003", "(browser.exe)"),
		auditLine(instant, "127.0.0.1:51004", ""),
	}
	for i, line := range lines {
		p := strings.Index(line, " using ")
		if p < 0 {
			t.Fatal(line)
		}
		node := "DIRECT"
		if i == 1 {
			node = "US-private"
		}
		lines[i] = line[:p] + " using Group[" + node + "]\n"
	}
	if err := os.WriteFile(log, []byte(strings.Join(lines, "")), 0600); err != nil {
		t.Fatal(err)
	}
	r := readReport(base, command{Hours: 1, Log: log, Nodes: "US=US-private"}, instant.Add(time.Minute))
	for _, s := range []string{"可识别启动 0 次", "DIRECT 1 条，匹配本次指定美国节点 1 条", "仅服务域名 1 条，其他进程 1 条"} {
		if !strings.Contains(r.text, s) {
			t.Fatal(r.err, s, r.text)
		}
	}
	if strings.Contains(r.text, "US-private") {
		t.Fatal("node exposed")
	}
}

func TestIngressBracketsNeedTwoPassiveObservations(t *testing.T) {
	ep := address("127.0.0.1:7890")
	listen := flow{Proto: "TCP", State: "listen", Local: address("0.0.0.0:7890")}
	up := snapshot{completeListeners: true, Flows: []flow{listen}}
	down := snapshot{completeListeners: true}
	ambiguous := snapshot{completeListeners: true, Flows: []flow{{Proto: "TCP", State: "listen", Local: address("[::]:7890")}}}
	roots := [11]rootProcess{1: {1, 101, instant.UnixMilli(), appImage}}
	for _, tc := range []struct {
		name          string
		before, after snapshot
		offset        int
		want          string
	}{
		{"open", up, up, -1, ingressPresent}, {"off", down, down, -1, ingressAbsent},
		{"opened late", down, up, -1, ingressAppeared}, {"lost", up, down, -1, ingressLost},
		{"master late", up, up, 1, ""}, {"sample gap", down, down, -10, ""},
		{"filtered table", snapshot{}, down, -1, ""}, {"dual stack unknown", ambiguous, down, -1, ""},
	} {
		t.Run(tc.name, func(t *testing.T) {
			e := freshEngine()
			e.observeStartupIngress(instant.Add(time.Duration(tc.offset)*time.Second), ep, tc.before, [11]rootProcess{})
			rows := e.observeStartupIngress(instant.Add(2*time.Second), ep, tc.after, roots)
			if tc.want == "" {
				if len(rows) > 0 {
					t.Fatal(rows)
				}
				return
			}
			if len(rows) != 1 || rows[0].reportSource() != tc.want || rows[0].runKey() != (runKey{1, 101, instant.UnixMilli()}) {
				t.Fatal(rows)
			}
			if again := e.observeStartupIngress(instant.Add(3*time.Second), ep, tc.after, roots); len(again) > 0 {
				t.Fatal("duplicate", again)
			}
			base := localTemp(t)
			summaryJournal(t, base, "passive", rows...)
			report := readReport(base, command{Hours: 1}, instant.Add(time.Minute))
			head := strings.Split(report.text, "本时段运行摘要")[0]
			if !strings.Contains(head, tc.want) || !strings.Contains(head, "启动可判定率 0/1") {
				t.Fatal(head)
			}
		})
	}
}

func TestStartupCoverageDenominatorAndUSList(t *testing.T) {
	for _, input := range []string{"US=DIRECT", "US=REJECT", "US-IP=127.0.0.1", "US-IP=not-an-ip", "US-IP=2001:db8::1"} {
		if _, err := parsePolicy(input, ""); err == nil {
			t.Fatal(input)
		}
	}
	p, err := parsePolicy("01=Old\nUS=East\nUS=West\nUS-IP=8.8.4.4", "")
	if err != nil || p.node[1] != "Old" || len(p.usNodes) != 2 || !p.usExits[netip.MustParseAddr("8.8.4.4")] {
		t.Fatal(p, err)
	}
	base := localTemp(t)
	ms := instant.UnixMilli()
	rows := []entry{{Time: instant.Add(time.Minute), Kind: "监测计时区间", FromMS: ms - 1000}}
	for i := 0; i < 10; i++ {
		born := ms + int64(i)*6000
		r := entry{Time: time.UnixMilli(born + 1000), Account: 1, RootPID: 101, BornMS: born, Kind: "代理规则选择直连", Direction: "出站", Protocol: "TCP", StartSocket: "same"}
		switch {
		case i < 7:
			r.Kind, r.USMatch = "已观察到代理出站", "node-match"
		case i == 7:
			r.Kind, r.USMatch = "末跳记录匹配公网源地址", "exit-match"
		case i == 9:
			r.Kind = "外联路径待核验"
			r.NewFlow = true
		}
		rows = append(rows, r, entry{Time: time.UnixMilli(born + 5000), Account: 1, RootPID: 101, BornMS: born, Kind: "实例计时", FromMS: born + 1000})
	}
	summaryJournal(t, base, "ten", rows...)
	report := readReport(base, command{Hours: 1}, instant.Add(2*time.Minute))
	for _, line := range []string{"启动可判定率 9/10（90.0%", "首批全部有指定美国路径证据 8/10", "全部核实到出口 IP 1/10"} {
		if !strings.Contains(report.text, line) {
			t.Fatal(line, report.text)
		}
	}
}

func TestOpeningMasterEvidence(t *testing.T) {
	birth := instant.UnixMilli()
	run := reviewedRun{runRecord: &runRecord{key: runKey{1, 101, birth}}}
	for _, tc := range []struct {
		first int64
		want  string
	}{
		{0, "启动时大师是否开着缺少存续区间证据"},
		{birth, "启动时有大师存续证据"},
		{birth + 600000, "Claude 已先存在，大师存续证据从 " + stamp(birth+600000) + " 起，之前是否打开未知"},
	} {
		run.master = nil
		if tc.first > 0 {
			run.master = []period{{tc.first, tc.first + 3000}}
		}
		if got := openingMasterEvidence(run); got != tc.want {
			t.Errorf("first %d: %s", tc.first, got)
		}
	}
}

func TestEarlyClashLineBeforeIdentity(t *testing.T) {
	for _, tc := range []struct {
		name                                         string
		initialPID, laterPID                         int
		initialSocket, competing, kernelTime, reused bool
		want                                         int
	}{
		{"socket appeared after table read", 0, 101, false, false, true, false, 1},
		{"host identity arrives one tick later", 101, 101, true, false, true, false, 1},
		{"port reused", 801, 101, true, false, true, true, 0},
		{"ambiguous original port", 101, 101, true, true, true, false, 0},
		{"no kernel lifetime", 101, 101, true, false, false, false, 0},
	} {
		t.Run(tc.name, func(t *testing.T) {
			e := freshEngine()
			e.started = instant.Add(-time.Second)
			root := rootProcess{1, 101, instant.UnixMilli(), appImage}
			f := flow{PID: tc.initialPID, Proto: "TCP", State: "established", Local: address("127.0.0.1:50122"), Peer: address("127.0.0.1:7890")}
			early := snapshot{}
			if tc.initialSocket {
				early.Flows = []flow{f}
			}
			if tc.competing {
				another := f
				another.PID = 999
				early.Flows = append(early.Flows, another)
			}
			at := instant.Add(time.Second)
			line := logFact(t, at, f.Local.String(), "trusted")
			p, _ := parsePolicy("US=trusted", "127.0.0.1:7890")
			if got := e.sample(at, nil, early, []evidence{line}, p); count(got, 1, "已观察到代理出站") > 0 {
				t.Fatal(got)
			}
			f.PID = tc.laterPID
			if tc.kernelTime {
				f.CreatedMS = instant.Add(time.Millisecond * 50).UnixMilli()
			}
			if tc.reused {
				f.CreatedMS = at.Add(time.Second).UnixMilli()
			}
			next := snapshot{Flows: []flow{f}, Processes: map[int]processInfo{101: {1, root.Born, appImage}}}
			got := e.sample(at.Add(3*time.Second), []rootProcess{root}, next, nil, p)
			if count(got, 1, "已观察到代理出站") != tc.want {
				t.Fatal(got)
			}
			if again := e.sample(at.Add(6*time.Second), []rootProcess{root}, next, nil, p); count(again, 1, "已观察到代理出站") != 0 {
				t.Fatal(again)
			}
		})
	}
}

package main

import (
	"encoding/json"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

// The fixture author recorded these endpoints, actors and expected decisions
// independently of the matcher. Lines without a visible originating socket must
// remain unattributed even when their timestamp, process name or node agrees.
func TestIndependentNetworkReplay(t *testing.T) {
	roots, s := fixture()
	shared := address("127.0.0.1:7890")
	first, second := s.Flows[0], s.Flows[1]
	second.Local, second.Peer = address("127.0.0.1:51002"), shared
	browser := flow{PID: 990, Proto: "TCP", State: "established", Local: address("127.0.0.1:52001"), Peer: shared}
	udp := flow{PID: 202, Proto: "UDP", State: "bound", Local: address("0.0.0.0:51500")}
	bypass := flow{PID: 102, Proto: "TCP", State: "syn-sent", Local: address("10.0.0.10:51501"), Peer: address("93.184.216.34:443")}
	s.Flows = []flow{first, second, browser, udp, bypass}
	p, err := parsePolicy("SharedNode", shared.String())
	if err != nil {
		t.Fatal(err)
	}
	e := freshEngine()
	e.started = instant
	var rows []entry
	rows = append(rows, e.sample(instant, roots, s, nil, p)...)
	if count(rows, 1, "跳过指定显式入口") != 1 {
		t.Fatalf("independent bypass socket missing: %v", rows)
	}
	type attribution struct {
		account int
		kind    string
	}
	trace := []struct {
		file     string
		expected []attribution
	}{
		{"process.log", []attribution{{1, "已走指定代理"}, {2, "已走指定代理"}, {0, ""}, {0, ""}, {2, "代理规则选择直连"}}},
		{"domain.log", []attribution{{0, ""}, {2, "代理规则选择直连"}, {0, ""}, {1, "代理连接失败"}}},
	}
	for i, file := range trace {
		raw, err := os.ReadFile(filepath.Join("testdata", "network", file.file))
		if err != nil {
			t.Fatal(err)
		}
		lines := strings.Split(strings.TrimSpace(string(raw)), "\n")
		if len(lines) != len(file.expected) {
			t.Fatal("fixture length")
		}
		var facts []evidence
		for _, line := range lines {
			f, ok := parseLine([]byte(strings.TrimSpace(line)))
			if !ok {
				t.Fatalf("fixture parse %s", line)
			}
			facts = append(facts, f)
		}
		events := e.sample(instant.Add(time.Duration(i+1)*time.Second), roots, s, facts, p)
		rows = append(rows, events...)
		got := map[string]attribution{}
		for _, ev := range events {
			if ev.ClashKey == "" {
				continue
			}
			root := roots[ev.Account-1]
			if ev.RootPID != root.PID || ev.BornMS != root.Born || ev.Time != facts[0].When.UTC() {
				t.Fatalf("run identity/time %v", ev)
			}
			got[ev.ClashKey] = attribution{ev.Account, ev.Kind}
		}
		for i, f := range facts {
			if actual := got[clashKey(f)]; actual != file.expected[i] {
				t.Fatalf("%s:%d got %+v want %+v", file.file, i+1, actual, file.expected[i])
			}
		}
	}
	var foundChange, foundRule bool
	for _, r := range rows {
		if r.RouteChanged && r.Account == 2 && r.Kind == "代理规则选择直连" {
			foundChange = true
		}
		if r.Rule == "DOMAINSUFFIX" && r.Account == 1 {
			foundRule = true
		}
	}
	if !foundChange || !foundRule {
		t.Fatal("decision change/rule missing", rows)
	}
	j, err := openJournal(localTemp(t), true)
	if err != nil {
		t.Fatal(err)
	}
	defer j.close()
	for _, r := range rows {
		if err := j.append(r); err != nil {
			t.Fatal(err)
		}
	}
	// Legacy record from an unowned browser connection. Even its event time
	// does not belong in the customer's live instance report.
	if err := j.append(entry{Time: instant.Add(30 * time.Second), Kind: "账号未知", Protocol: "TCP", Endpoint: "hidden-domain.claude.ai"}); err != nil {
		t.Fatal(err)
	}
	facPath, err := filepath.Abs(filepath.Join("testdata", "network", "rotated.log"))
	if err != nil {
		t.Fatal(err)
	}
	report, err := j.report(0, 24, instant.Add(time.Minute), facPath)
	if err != nil {
		t.Fatal(err)
	}
	for _, want := range []string{"逐条核实 0 条", "缺少监测凭据 2 条", "旧有逐流判断仅保留在原运行记录", "HTTP 请求数未知", "决策发生变化", "未核实公网出口", "用户发消息次数未知", "代理连接失败"} {
		if !strings.Contains(report, want) {
			t.Fatalf("missing %q: %s", want, report)
		}
	}
	records, _ := json.Marshal(rows)
	for _, denied := range []string{"· 账号未知 · 账号未知", "private-history", "BrowserNode", "cli-only", "hidden-domain", "short-lived", "browser.exe", "SYNTHETIC_TEST_SECRET"} {
		if strings.Contains(string(records), denied) || strings.Contains(report, denied) {
			t.Fatalf("private history escaped: %s", denied)
		}
	}
}

func TestEventCannotPredateSocket(t *testing.T) {
	roots, s := fixture()
	f := logFact(t, instant, s.Flows[0].Local.String(), "Shared")
	e := freshEngine()
	reused := instant.Add(time.Second)
	s.Flows[0].CreatedMS = reused.UnixMilli()
	rows := e.sample(reused, roots, s, []evidence{f}, policy{})
	if count(rows, 1, "已观察到代理出站") != 0 {
		t.Fatal("socket postdates short flow", rows)
	}
	s.CoreUnavailable = true
	f.When = reused
	rows = e.sample(reused, roots, s, []evidence{f}, policy{})
	if count(rows, 1, "已观察到代理出站") != 0 {
		t.Fatal("partial table asserted uniqueness", rows)
	}
}

func TestTunRequiresRemoteEndpoint(t *testing.T) {
	roots, s := fixture()
	f := logFact(t, instant, s.Flows[1].Local.String(), "Shared")
	if rows := freshEngine().sample(instant, roots, s, []evidence{f}, policy{}); count(rows, 2, "已观察到代理出站") != 0 {
		t.Fatal("unresolved hostname treated as socket peer", rows)
	}
	f.Host = s.Flows[1].Peer.Addr().String()
	if rows := freshEngine().sample(instant, roots, s, []evidence{f}, policy{}); count(rows, 2, "已观察到代理出站") != 1 {
		t.Fatal("numeric match lost", rows)
	}
}

func TestEstablishedSocketDoesNotProveInitiator(t *testing.T) {
	roots, s := fixture()
	p, _ := parsePolicy("", "127.0.0.1:7890")
	check := func(rows []entry, outbound bool) {
		t.Helper()
		want := 0
		if outbound {
			want = 1
		}
		if count(rows, 1, "连接指定本机代理入口") != want || count(rows, 2, "跳过指定显式入口") != want {
			t.Fatal(rows)
		}
	}
	check(freshEngine().sample(instant, roots, s, nil, p), false)
	for i := range s.Flows {
		s.Flows[i].CreatedMS = instant.Add(-time.Second).UnixMilli()
		s.Flows[i].State = "syn-sent"
	}
	e := freshEngine()
	check(e.sample(instant, roots, s, nil, p), true)
	for i := range s.Flows {
		s.Flows[i].State = "established"
	}
	check(e.sample(instant.Add(time.Second), roots, s, nil, p), true)
	for i := range s.Flows {
		s.Flows[i].CreatedMS = instant.Add(time.Second).UnixMilli()
	}
	check(e.sample(instant.Add(2*time.Second), roots, s, nil, p), false)
}

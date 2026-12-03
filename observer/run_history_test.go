package main

import (
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

func TestRunReportAgainstOperationLog(t *testing.T) {
	for _, stage := range []string{"created", "returned_instance"} {
		t.Run(stage, func(t *testing.T) { replayRunReport(t, stage) })
	}
}

func replayRunReport(t *testing.T, launchResult string) {
	// Independent operator schedule (milliseconds relative to instant):
	// external 02 born at -60000, Master first opened at -1000. User starts
	// recording at 0, launches 01 at 100 (OS birth 200), activates 01 at
	// 2000 and 02 at 5000. At 3500/3600 both use the same named node via separate
	// sockets. 01 switches to DIRECT at 6500. Only A is opened during recording.
	// A byte-for-byte copy B is selected after stopping. Verified samples
	// at 1,4,7 and 68,71 seconds cover 6+3 seconds per instance, 9 in union.
	tz := time.Local
	time.Local = time.UTC
	defer func() { time.Local = tz }()
	base := localTemp(t)
	live := filepath.Join(base, "private-live-A.log")
	other := filepath.Join(base, "private-comparison-B.log")
	if err := os.WriteFile(live, nil, 0600); err != nil {
		t.Fatal(err)
	}
	at := func(ms int64) time.Time { return instant.Add(time.Duration(ms) * time.Millisecond) }
	roots, s := fixture()
	// Both clients initiate TCP at +900 ms; 02's peer is outside the
	// configured explicit proxy. No gateway or exterior VPN data is supplied.
	shared := s.Flows[1]
	shared.Local, shared.Peer = address("127.0.0.1:51002"), s.Flows[0].Peer
	s.Flows = append(s.Flows, shared)
	for i := range s.Flows {
		s.Flows[i].State = "syn-sent"
		s.Flows[i].CreatedMS = at(900).UnixMilli()
	}
	roots[0].Born = at(200).UnixMilli()
	s.Processes[101] = processInfo{1, roots[0].Born, appImage}
	s.Processes[102] = processInfo{101, at(210).UnixMilli(), helperPath}
	c := controller{base: base, output: func(reply) {}, notices: map[string]time.Time{}}
	start := func(ms int64) {
		var err error
		c.journal, err = openJournal(base, true)
		if err != nil {
			t.Fatal(err)
		}
		c.attempts = map[string]launchAttempt{}
		c.engine = freshEngine()
		c.engine.started = at(ms)
		c.clock = usageClock{}
		c.clashWindow = period{}
		c.systemWindow = period{}
		c.tail, err = newTail(live)
		if err != nil {
			t.Fatal(err)
		}
		c.clashSource, c.clashState = "", ""
		c.record(entry{Kind: "开始记录", Time: at(ms), MasterBornMS: at(-1000).UnixMilli()})
	}
	pol, _ := parsePolicy("01=FixtureNode", "127.0.0.1:7890")
	appendLog := func(ms int64, port int, node string) {
		line := fmt.Sprintf("%s [TCP] 127.0.0.1:%d(Claude) --> api.anthropic.com:443 match Domain using GROUP[%s]\n", at(ms).Format(time.RFC3339Nano), port, node)
		f, err := os.OpenFile(live, os.O_APPEND|os.O_WRONLY, 0600)
		if err != nil {
			t.Fatal(err)
		}
		_, err = f.WriteString(line)
		closeErr := f.Close()
		if err != nil || closeErr != nil {
			t.Fatal(err, closeErr)
		}
	}
	sample := func(ms int64) {
		logs, gap := c.tail.read(parseLine)
		if gap != "" {
			t.Fatal(gap)
		}
		c.observeInterval(at(ms), true, &c.systemWindow, "系统快照可读区间")
		c.observeClashInput(at(ms), gap)
		for _, r := range c.clock.observe(at(ms), roots, owners(roots, s.Processes), true) {
			c.record(r)
		}
		for _, r := range c.engine.sample(at(ms), roots, s, logs, pol) {
			c.record(r)
		}
	}
	event := func(ms int64, acct, id int, stage string) {
		r := roots[acct-1]
		point := "window"
		if acct == 2 {
			point = "tray"
			if launchResult == "returned_instance" {
				point = "menu"
			}
		}
		c.acceptLaunch(command{Op: "launch", Account: acct, PID: r.PID, Born: r.Born, Attempt: fmt.Sprintf("00000000-0000-4000-8000-%012d", id),
			Stage: stage, EntryPoint: point, AsOfMS: at(ms).UnixMilli()}, at(ms))
	}
	start(0)
	event(100, 1, 1, "click")
	event(120, 1, 1, "request")
	event(230, 1, 1, "returned")
	event(300, 1, 1, launchResult)
	sample(1000)
	for i := range s.Flows {
		s.Flows[i].State = "established"
	}
	event(2000, 1, 2, "click")
	event(2010, 1, 2, "activate_request")
	event(2030, 1, 2, "activated")
	appendLog(3500, 51001, "FixtureNode")
	appendLog(3600, 51002, "FixtureNode")
	sample(4000)
	event(5000, 2, 3, "click")
	event(5010, 2, 3, "activate_request")
	event(5050, 2, 3, "activated")
	appendLog(6500, 51001, "DIRECT")
	sample(7000)
	c.flushTime()
	c.record(entry{Time: at(7100), Kind: "停止记录", Source: stopExplanation("pause")})
	c.close()
	start(67000)
	// Delayed callback from a former authorization must not mint a receipt.
	event(67010, 2, 3, "created")
	sample(68000)
	sample(71000)
	c.flushTime()
	c.record(entry{Time: at(71500), Account: 2, Kind: "收到停用通知"})
	c.close()
	// Independently selected B has identical content and no recording history.
	raw, err := os.ReadFile(live)
	if err != nil {
		t.Fatal(err)
	}
	if err = os.WriteFile(other, raw, 0600); err != nil {
		t.Fatal(err)
	}
	result := readReport(base, command{Hours: 1, Log: other}, at(75000))
	if result.err != nil {
		t.Fatal(result.err)
	}
	for _, want := range []string{"至少一个实例受监测 00:00:09", "账号 01 · 本次运行 PID 101", "账号 02 · 本次运行 PID 201", "已覆盖 9000 毫秒 / 所选时段内已核实存续 70800 毫秒", "已覆盖 9000 毫秒 / 所选时段内已核实存续 131000 毫秒", launchKinds[launchResult], "启动来源未知", "通过 Master 激活已有实例", "用户暂停", "真实退出时间未知", "代理规则选择直连", "已走指定代理", "尚无停止记录"} {
		if !strings.Contains(result.text, want) {
			t.Fatalf("missing %s\n%s", want, result.text)
		}
	}
	two := strings.Split(result.text, "账号 02 · 本次运行 PID 201")[1]
	if strings.Contains(two, launchKinds["created"]) || strings.Contains(result.text, "FixtureNode") || strings.Contains(result.text, "127.0.0.1") {
		t.Fatal(result.text)
	}
	if count := strings.Count(result.text, "节点 #1 有 1 条"); count != 2 {
		t.Fatalf("shared node summary for two independent sockets: %d", count)
	}
	if strings.Contains(result.text, "节点 #2") || strings.Contains(result.text, filepath.Base(live)) || strings.Contains(result.text, filepath.Base(other)) {
		t.Fatal(result.text)
	}
	if launchResult == "returned_instance" && strings.Contains(result.text, launchKinds["created"]) {
		t.Fatal("callback promoted to verified creation")
	}
	if os.Getenv("CLAUDE_MASTER_PRINT_EXAMPLE") == "1" && launchResult == "returned_instance" {
		fmt.Println("BEGIN_EXAMPLE\n" + result.text + "END_EXAMPLE")
	}
}

func TestOldCreatedEvidenceAndLaterReturnedProcess(t *testing.T) {
	base := localTemp(t)
	j, err := openJournal(base, true)
	if err != nil {
		t.Fatal(err)
	}
	defer j.close()
	// Earlier versions already verified a creation. Another operation returning
	// the same process later provides no reason to discard the original proof.
	born := instant.Add(-3 * time.Hour).UnixMilli()
	created := entry{Account: 1, RootPID: 77, BornMS: born, Time: instant.Add(-2 * time.Hour), Kind: "已核实由 Master 启动"}
	if err = j.append(created); err != nil {
		t.Fatal(err)
	}
	later := entry{Account: 1, RootPID: 77, BornMS: born, Time: instant, Kind: launchKinds["returned_instance"]}
	if err = j.append(later); err != nil {
		t.Fatal(err)
	}
	reused := later
	reused.BornMS = instant.Add(5 * time.Second).UnixMilli()
	reused.Time = instant.Add(6 * time.Second)
	if err = j.append(reused); err != nil {
		t.Fatal(err)
	}
	report, err := j.report(1, 1, instant.Add(time.Minute))
	if err != nil {
		t.Fatal(err)
	}
	sections := strings.Split(report, "账号 01 · 本次运行 PID 77")
	if len(sections) != 3 || !strings.Contains(sections[1], "已核实由 Master 启动") || strings.Contains(sections[2], "已核实由 Master 启动") ||
		!strings.Contains(sections[2], launchKinds["returned_instance"]) {
		t.Fatal(report)
	}
}

func TestPartialFinalWritePreservesCompleteEvidence(t *testing.T) {
	base := localTemp(t)
	j, err := openJournal(base, true)
	if err != nil {
		t.Fatal(err)
	}
	if err = j.append(entry{Time: instant, Kind: "开始记录"}); err != nil {
		t.Fatal(err)
	}
	if _, err = j.file.WriteString("{"); err != nil {
		t.Fatal(err)
	}
	j.close()
	got := readReport(base, command{Hours: 1}, instant.Add(time.Minute))
	if got.err != nil || !strings.Contains(got.text, "记录末尾不完整") || !strings.Contains(got.text, "开始记录") {
		t.Fatal(got)
	}
}

func TestRejectedLaunchReceipts(t *testing.T) {
	base := localTemp(t)
	c := controller{base: base, output: func(reply) {}}
	c.handle(command{Op: "start"})
	defer c.close()
	now := time.Now().UTC()
	event := command{Op: "launch", Account: 1, Attempt: "12345678-0000-4100-8000-123456789abc", AsOfMS: now.UnixMilli(), Born: now.UnixMilli(), PID: 44}
	for _, stage := range []string{"click", "request", "returned", "created"} {
		event.Stage = stage
		if stage == "created" {
			event.PID++
		}
		c.acceptLaunch(event, now)
	}
	result := readReport(base, command{Hours: 1}, now.Add(time.Second))
	if result.err != nil || strings.Contains(result.text, launchKinds["created"]) || !strings.Contains(result.text, "Master 操作结果未核实") {
		t.Fatal(result)
	}
}

func TestSampleWriteFailureStopsRecording(t *testing.T) {
	base := localTemp(t)
	var replies []reply
	c := controller{base: base, output: func(r reply) { replies = append(replies, r) }, collect: func(rootInventory) snapshot { return snapshot{} }}
	c.handle(command{Op: "start"})
	c.journal.used = journalLimit
	c.tick()
	if c.journal != nil || len(replies) == 0 || !strings.Contains(replies[len(replies)-1].Text, "写入中断") {
		t.Fatal(replies)
	}
	files, err := filepath.Glob(filepath.Join(base, "Claude Master", "Network Records", "*"))
	if err != nil || len(files) != 1 {
		t.Fatal(files, err)
	}
}

func TestShortSleepCutsEveryCoverageLayer(t *testing.T) {
	base := localTemp(t)
	c := controller{base: base, output: func(reply) {}, collect: func(rootInventory) snapshot { t.Fatal("sampled while suspended"); return snapshot{} }}
	c.handle(command{Op: "start"})
	defer c.close()
	start := time.Now().UTC().Add(-10 * time.Second)
	c.engine.started = start
	roots, s := fixture()
	for i := range roots {
		roots[i].Born = start.Add(-time.Minute).UnixMilli()
		s.Processes[roots[i].PID] = processInfo{1, roots[i].Born, appImage}
	}
	sample := func(n int) {
		at := start.Add(time.Duration(n) * time.Second)
		for _, r := range c.clock.observe(at, roots, owners(roots, s.Processes), true) {
			c.record(r)
		}
		c.observeInterval(at, true, &c.systemWindow, "系统快照可读区间")
		c.observeInterval(at, true, &c.clashWindow, "Clash 可读区间")
	}
	sample(1)
	sample(3)
	c.handle(command{Op: "power", Stage: "suspend", AsOfMS: start.Add(4 * time.Second).UnixMilli()})
	c.tick()
	c.handle(command{Op: "power", Stage: "resume", AsOfMS: start.Add(5 * time.Second).UnixMilli()})
	sample(6)
	sample(8)
	c.flushTime()
	report := readReport(base, command{Hours: 1}, time.Now().UTC())
	for _, s := range []string{"至少一个实例受监测 00:00:04", "系统通知即将休眠", "系统通知已唤醒"} {
		if report.err != nil || !strings.Contains(report.text, s) {
			t.Fatal(report)
		}
	}
	if c.clock.monitor != 4000 || c.clock.elapsed[0] != 4000 || c.healthy {
		t.Fatal("bridged power transition")
	}
}

func TestPowerNotificationDuringSnapshot(t *testing.T) {
	c := controller{base: localTemp(t), output: func(reply) {}}
	c.handle(command{Op: "start"})
	defer c.close()
	c.collect = func(rootInventory) snapshot {
		c.powerReceived.Add(1)
		return snapshot{}
	}
	c.tick()
	if c.clock.lastObservationMS != 0 || c.systemWindow.to != 0 || !c.engine.last.IsZero() {
		t.Fatal("snapshot spanning a received power notification was committed")
	}
}

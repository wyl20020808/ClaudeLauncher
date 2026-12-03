package main

import (
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

func TestAccountClocksAndMissingIntervals(t *testing.T) {
	roots, s := fixture()
	var c usageClock
	var history []entry
	at := func(seconds int, healthy bool) {
		history = append(history, c.observe(instant.Add(time.Duration(seconds)*time.Second), roots, owners(roots, s.Processes), healthy)...)
	}
	at(0, true)
	at(3, true)
	at(6, true)
	if c.elapsed[0] != 6000 || c.elapsed[1] != 6000 || c.elapsed[2] != 6000 {
		t.Fatal("simultaneous accounts", c.elapsed)
	}
	roots = roots[:1]
	at(9, true)
	at(90, true)
	at(93, true)
	at(96, false)
	at(99, false)
	at(102, true)
	at(105, true)
	// The same PID and account can refer to a different process after a restart.
	roots[0].Born = instant.Add(106 * time.Second).UnixMilli()
	s.Processes[101] = processInfo{parent: 1, born: roots[0].Born, image: appImage}
	at(108, true)
	at(111, true)
	if c.monitor != 21000 || c.elapsed[1] != 18000 || c.elapsed[0] != 18000 || c.elapsed[2] != 6000 {
		t.Fatal(c)
	}
	at(100, true)
	at(104, true)
	at(111, true)
	at(114, true)
	if c.elapsed[1] != 21000 || c.elapsed[0] != 21000 {
		t.Fatal("clock adjustment double counted", c)
	}
	history = append(history, c.flush()...)
	var report timeReport
	for _, row := range history {
		report.add(row, instant.Add(-time.Hour))
		report.add(row, instant.Add(-time.Hour))
	}
	result := report.summary(0)
	for _, want := range []string{"有效监测 00:00:24", "至少一个实例受监测 00:00:21", "账号 02　已监测运行 00:00:06", "缺少计时凭据"} {
		if !strings.Contains(result, want) {
			t.Fatal(result)
		}
	}
	var clipped timeReport
	for _, row := range history {
		clipped.add(row, instant.Add(110*time.Second))
	}
	if result = clipped.summary(1); !strings.Contains(result, "已监测运行 00:00:04") || strings.Contains(result, "账号 02") {
		t.Fatal(result)
	}
}

func auditLine(at time.Time, source, process string) string {
	return fmt.Sprintf("%s [TCP] %s%s --> api.anthropic.com:443 match Domain using GROUP[SensitiveNode]\n", at.Format(time.RFC3339Nano), source, process)
}

func TestClashHistoryCoverageAndPrivacy(t *testing.T) {
	base := localTemp(t)
	path := filepath.Join(base, "clash.log")
	start := instant
	earlier := start.Add(-13 * time.Minute)
	since := start.Add(-24 * time.Hour)
	verified := auditLine(start, "127.0.0.1:51001", "(Claude Helper (Renderer), uid=501)")
	missing := auditLine(earlier, "127.0.0.1:51002", "(claude.exe)")
	named := auditLine(start, "127.0.0.1:51003", "(Claude)")
	bare := auditLine(start, "127.0.0.1:51004", "(uid=501)")
	browser := auditLine(start, "127.0.0.1:51005", "(chrome.exe)")
	older := auditLine(since.Add(-time.Minute), "127.0.0.1:51009", "(Claude)")
	contents := missing + verified + named + bare + browser + missing + older + "[TCP] 127.0.0.1:10101(Claude) --> claude.ai:443 using DIRECT\n" + strings.Repeat("Z", 8300) + "\n"
	if err := os.WriteFile(path, []byte(contents), 0600); err != nil {
		t.Fatal(err)
	}
	fact, ok := parseLine([]byte(strings.TrimSpace(verified)))
	if !ok || !fact.ProcessHint || fact.OtherProcess {
		t.Fatal(fact)
	}
	src, err := newTail(path)
	if err != nil {
		t.Fatal(err)
	}
	fact.FileID, fact.Offset = src.fileID, int64(len(missing))
	src.close()
	roots, s := fixture()
	e := freshEngine()
	rows := e.sample(start, roots, s, []evidence{fact}, policy{})
	j, err := openJournal(base, true)
	if err != nil {
		t.Fatal(err)
	}
	defer j.close()
	for _, r := range rows {
		if err := j.append(r); err != nil {
			t.Fatal(err)
		}
	}
	if err := j.append(entry{Kind: "监测计时区间", Time: start.Add(time.Minute), FromMS: start.UnixMilli()}); err != nil {
		t.Fatal(err)
	}
	result, err := j.report(0, 24, start.Add(time.Hour), path)
	if err != nil {
		t.Fatal(err)
	}
	for _, want := range []string{"逐条核实 1 条", "有效监测时段 1 条", "缺少监测凭据 1 条", "候选记录 2/3", "仅服务域名 1 条", "其他进程 1 条", "重复 1 条", earlier.Local().Format("01-02 15:04:05"), "有 2 条记录"} {
		if !strings.Contains(result, want) {
			t.Fatalf("%s: %s", want, result)
		}
	}
	for _, private := range []string{"SensitiveNode", "127.0.0.1", "api.anthropic.com", "uid=501", clashKey(fact), path} {
		if strings.Contains(result, private) {
			t.Fatalf("private field %s in report", private)
		}
	}
	report2, err := j.report(2, 24, start.Add(time.Hour), path)
	if err != nil || !strings.Contains(report2, "账号 02 唯一匹配 0 条") || strings.Contains(report2, "候选记录 2/3") {
		t.Fatal(report2, err)
	}
	if b, e := os.ReadFile(path); e != nil || string(b) != contents {
		t.Fatal("source changed", e)
	}
	// A different recorded process contradicts a currently matching socket.
	other, _ := parseLine([]byte(strings.TrimSpace(auditLine(start, "127.0.0.1:51001", "(chrome.exe)"))))
	if count(freshEngine().sample(start, roots, s, []evidence{other}, policy{}), 1, "已观察到代理出站") != 0 {
		t.Fatal("browser attributed to account")
	}
}

func TestClashOnlyPreviewAndMissingAutoSource(t *testing.T) {
	base := localTemp(t)
	proxy := filepath.Join(base, "core.log")
	if err := os.WriteFile(proxy, []byte(auditLine(time.Now().Add(-time.Minute), "127.0.0.1:51001", "(Claude)")), 0600); err != nil {
		t.Fatal(err)
	}
	var last reply
	c := controller{base: base, output: func(r reply) { last = r }, collect: func(rootInventory) snapshot { return snapshot{} }}
	defer c.close()
	r := command{Op: "preview", Hours: 24, Log: proxy}
	c.handle(r)
	if !strings.Contains(c.preview, "缺少监测凭据 1 条") {
		t.Fatal(c.preview)
	}
	dir := filepath.Join(base, "Claude Master", "Network Records")
	if _, err := os.Stat(dir); !os.IsNotExist(err) {
		t.Fatal("preview created storage", err)
	}
	r.Op = "export"
	r.Log = ""
	c.handle(r)
	if last.Type != "error" {
		t.Fatal("export mixed sources", last)
	}
	r.Log = proxy
	c.handle(r)
	list, err := os.ReadDir(dir)
	if err != nil || len(list) != 1 || !strings.HasPrefix(list[0].Name(), "report-") {
		t.Fatal(list, err)
	}
	missing := proxy + ".log"
	c.handle(command{Op: "start", Log: missing})
	if c.journal == nil || len(c.inputGaps) != 1 {
		t.Fatal(last)
	}
	c.stop()
	c.handle(command{Op: "start", Log: missing, Automatic: true})
	if c.journal == nil || len(c.inputGaps) != 1 {
		t.Fatal(last)
	}
	truth := true
	c.handle(command{Op: "roots", Healthy: &truth})
	c.tick()
	if c.clock.slots[0].pid == 0 || last.Type != "clock" {
		t.Fatal("valid system monitoring lost with optional source", last)
	}
	c.rootsAt = time.Now().Add(-time.Minute)
	c.tick()
	if c.clock.slots[0].pid != 0 {
		t.Fatal("stale identity list counted")
	}
	c.stop()
	c.handle(command{Op: "preview", Hours: 24, Log: missing})
	if !strings.Contains(c.preview, "监测覆盖不足") || !strings.Contains(c.preview, "核对结果未知") {
		t.Fatal(c.preview)
	}
}

func TestClashIPDestinationWithoutHostname(t *testing.T) {
	path := filepath.Join(localTemp(t), "ip.log")
	lines := auditLine(instant, "127.0.0.1:51001", "") + auditLine(instant, "127.0.0.1:51002", "(Claude.exe)") + auditLine(instant, "127.0.0.1:51003", "(browser.exe)")
	lines = strings.ReplaceAll(lines, "api.anthropic.com", "203.0.113.5")
	if err := os.WriteFile(path, []byte(lines), 0600); err != nil {
		t.Fatal(err)
	}
	roots, s := fixture()
	f, ok := parseLine([]byte(strings.Split(lines, "\n")[0]))
	if !ok {
		t.Fatal("could not parse numeric destination")
	}
	src, err := newTail(path)
	if err != nil {
		t.Fatal(err)
	}
	f.FileID = src.fileID
	src.close()
	attribution := map[string]int{}
	for _, row := range freshEngine().sample(instant, roots, s, []evidence{f}, policy{}) {
		if row.ClashKey != "" {
			attribution[row.ClashKey] = row.Account
		}
	}
	text, _ := auditClash(path, 0, instant.Add(-time.Hour), instant.Add(time.Hour), nil, attribution, nil, nil)
	if !strings.Contains(text, "逐条核实 1 条") || !strings.Contains(text, "缺少监测凭据 1 条") ||
		!strings.Contains(text, "候选记录 1/2") || !strings.Contains(text, "其他进程 0 条") {
		t.Fatal(text)
	}
}

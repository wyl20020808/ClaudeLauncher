package main

import (
	"encoding/json"
	"io"
	"os"
	"path/filepath"
	"strings"
	"sync"
	"testing"
	"time"
)

// Three independent copies have identical lines. Only the original file was
// opened during recording, and the old name later refers to a different file.
func TestHistoricalAuditCannotClaimDifferentClashSource(t *testing.T) {
	base := localTemp(t)
	a, b := filepath.Join(base, "chosen-private-A.log"), filepath.Join(base, "separate-private-B.log")
	old := filepath.Join(base, "renamed-private-A.log")
	if err := os.WriteFile(a, nil, 0600); err != nil {
		t.Fatal(err)
	}
	roots, s := fixture()
	birth := time.Now().Add(-time.Minute).UnixMilli()
	for i := range roots {
		roots[i].Born = birth
	}
	for pid, proc := range s.Processes {
		proc.born = birth
		s.Processes[pid] = proc
	}
	c := controller{base: base, collect: func(rootInventory) snapshot { return s }, output: func(reply) {}}
	defer c.close()
	truth := true
	c.handle(command{Op: "roots", Roots: roots, Healthy: &truth})
	c.handle(command{Op: "start", Log: a})
	c.tick()
	time.Sleep(5 * time.Millisecond)
	line := []byte(auditLine(time.Now().UTC(), s.Flows[0].Local.String(), "(Claude)"))
	if err := os.WriteFile(a, line, 0600); err != nil {
		t.Fatal(err)
	}
	if err := os.WriteFile(b, line, 0600); err != nil {
		t.Fatal(err)
	}
	c.tick()
	preview := func(path string) string {
		cmd := command{Op: "preview", Log: path, Account: 1, Hours: 1}
		c.handle(cmd)
		if strings.Contains(c.preview, base) || strings.Contains(c.preview, filepath.Base(path)) {
			t.Fatal("private path exported")
		}
		return c.preview
	}
	if v := preview(a); !strings.Contains(v, "唯一匹配 1 条") || !strings.Contains(v, "实时输入与事后所选为同一文件") || strings.Contains(v, "其中可核实为本次事后所选文件　无已核实区间") {
		t.Fatalf("A lost exact event:\n%s", v)
	}
	if v := preview(b); !strings.Contains(v, "唯一匹配 0 条") || !strings.Contains(v, "其中可核实为本次事后所选文件　无已核实区间") || !strings.Contains(v, "这条逐流证据来自另一份实时输入") || !strings.Contains(v, "落在有效监测时段 1 条") {
		t.Fatalf("B falsely claims A's independent socket attribution:\n%s", v)
	}
	bReport := c.preview
	c.handle(command{Op: "export", Log: b, Account: 1, Hours: 1})
	exports, _ := filepath.Glob(filepath.Join(base, "Claude Master", "Network Records", "report-*.txt"))
	if len(exports) != 1 {
		t.Fatalf("exports %v", exports)
	}
	saved, err := os.ReadFile(exports[0])
	if err != nil || string(saved) != bReport || strings.Contains(string(saved), c.clashSource) {
		t.Fatal("export differs or exposed local source identity")
	}
	before := c.clock.elapsed
	time.Sleep(2 * time.Millisecond) // ensure a distinct millisecond even on a RAM-backed temp directory
	c.tick()
	if c.clock.elapsed[1] <= before[1] || c.clock.elapsed[0]-before[0] != c.clock.elapsed[1]-before[1] || c.clock.elapsed[2]-before[2] != c.clock.elapsed[1]-before[1] {
		t.Fatal("A/B previews disturbed concurrently observed accounts", before, c.clock.elapsed)
	}
	if err := os.Rename(a, old); err != nil {
		t.Fatal(err)
	}
	c.tick() // active selected path is now missing; system timing continues
	if v := preview(a); !strings.Contains(v, "所选本机日志不可读") || !strings.Contains(v, "实时来源与事后文件的关系未知") {
		t.Fatal(v)
	}
	if err := os.WriteFile(a, line, 0600); err != nil {
		t.Fatal(err)
	}
	if v := preview(old); !strings.Contains(v, "唯一匹配 1 条") {
		t.Fatal("renamed original lost", v)
	}
	if v := preview(a); !strings.Contains(v, "唯一匹配 0 条") {
		t.Fatal("replacement at original name acquired old event", v)
	}
	c.tick()
	time.Sleep(5 * time.Millisecond)
	c.tick()
	time.Sleep(5 * time.Millisecond)
	c.tick()
	if v := preview(a); !strings.Contains(v, "有录制当时读取这份文件的凭据") || !strings.Contains(v, "唯一匹配 0 条") || strings.Contains(v, "其中可核实为本次事后所选文件　无已核实区间") {
		t.Fatal(v)
	}
	// Return to the first file and observe an in-place truncation. Replay the
	// old line at the original offset; this cannot resurrect its historical index.
	if err := os.Rename(a, a+".old"); err != nil {
		t.Fatal(err)
	}
	if err := os.Rename(old, a); err != nil {
		t.Fatal(err)
	}
	c.tick()
	if err := os.Truncate(a, 0); err != nil {
		t.Fatal(err)
	}
	c.tick()
	if err := os.WriteFile(a, line, 0600); err != nil {
		t.Fatal(err)
	}
	if v := preview(a); !strings.Contains(v, "唯一匹配 0 条") || !strings.Contains(v, "本文件被截断") {
		t.Fatal(v)
	}

}

// Exercise the production command loop. Hold the preview reader at a barrier
// until a *new* live clock update arrives, then finish reading the real B file.
func TestClashPreviewDoesNotSuspendLiveSampling(t *testing.T) {
	base := localTemp(t)
	a, b := filepath.Join(base, "live.log"), filepath.Join(base, "history.log")
	for _, path := range []string{a, b} {
		if err := os.WriteFile(path, nil, 0600); err != nil {
			t.Fatal(err)
		}
	}
	roots, s := fixture()
	for i := range roots {
		roots[i].Born = time.Now().Add(-time.Minute).UnixMilli()
		p := s.Processes[roots[i].PID]
		p.born = roots[i].Born
		s.Processes[roots[i].PID] = p
	}
	input, sender := io.Pipe()
	reader, output := io.Pipe()
	reading, resume := make(chan struct{}), make(chan struct{})
	var release sync.Once
	unblock := func() { release.Do(func() { close(resume) }) }
	done := make(chan struct{})
	go func() {
		defer close(done)
		defer output.Close()
		runWithSources(input, output, base, func(rootInventory) snapshot { return s }, func(dir string, cmd command, at time.Time) reportResult {
			close(reading)
			<-resume
			return readReport(dir, cmd, at)
		}, false)
	}()
	msgs := make(chan reply, 128)
	go func() {
		defer close(msgs)
		dec := json.NewDecoder(reader)
		for {
			var msg reply
			if dec.Decode(&msg) != nil {
				return
			}
			msgs <- msg
		}
	}()
	t.Cleanup(func() {
		unblock()
		sender.Close()
		select {
		case <-done:
		case <-time.After(10 * time.Second):
			t.Error("observer did not terminate")
		}
		reader.Close()
	})
	send := func(c command) {
		if err := json.NewEncoder(sender).Encode(c); err != nil {
			t.Fatal(err)
		}
	}
	wait := func(kind string) reply {
		t.Helper()
		timeout := time.After(10 * time.Second)
		for {
			select {
			case m, ok := <-msgs:
				if !ok {
					t.Fatal("observer closed")
				}
				if m.Type == kind {
					return m
				}
			case <-timeout:
				t.Fatalf("timeout waiting for %s", kind)
			}
		}
	}
	truth := true
	send(command{Op: "roots", Healthy: &truth, Roots: roots})
	send(command{Op: "start", Log: a})
	wait("clock")
	send(command{Op: "preview", Log: b, Hours: 1, Request: 7})
	select {
	case <-reading:
	case <-time.After(5 * time.Second):
		t.Fatal("B preview did not start")
	}
	c := wait("clock")
	if len(c.Elapsed) != 11 || c.Elapsed[0] <= 0 || c.Elapsed[0] != c.Elapsed[1] || c.Elapsed[1] != c.Elapsed[2] {
		t.Fatalf("invalid live overlap during B preview: %+v", c)
	}
	unblock()
	if r := wait("report"); r.Request != 7 || !strings.Contains(r.Text, "缺少录制当时读取这份文件的凭据") {
		t.Fatal(r)
	}
}

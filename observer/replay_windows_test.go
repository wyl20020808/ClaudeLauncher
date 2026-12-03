//go:build windows

package main

import (
	"bufio"
	"context"
	"encoding/json"
	"os"
	"os/exec"
	"strings"
	"testing"
	"time"
)

// The resource measurement driver starts this test binary with a temporary
// base. It exercises the real pipe loop, timers, parser and journal while
// replacing only the operating-system collector with the same offline sample.
func TestResourceFixture(t *testing.T) {
	base := os.Getenv("CLAUDE_MASTER_REPLAY_BASE")
	if base == "" {
		t.Skip("run scripts/measure-observer.py on Windows")
	}
	_, s := fixture()
	runWithSources(os.Stdin, os.Stdout, base, func(inventory rootInventory) snapshot {
		roots := inventory.roots
		for _, r := range roots {
			if r.PID != 101 && r.PID != 201 {
				continue
			}
			s.Processes[r.PID] = processInfo{1, r.Born, appImage}
			s.Processes[r.PID+1] = processInfo{r.PID, r.Born + 1, helperPath}
		}
		return s
	}, readReport, false)
}

func TestRecorderKilledAndReopened(t *testing.T) {
	base := localTemp(t)
	exe, err := os.Executable()
	if err != nil {
		t.Fatal(err)
	}
	roots, _ := fixture()
	for i := range roots {
		roots[i].Born = time.Now().Add(-time.Minute).UnixMilli()
	}
	// Child 1 is killed immediately after a persisted observation. Child 2
	// sees the same synthetic processes three seconds later. Both sessions
	// have only one sample, so joining them would manufacture coverage.
	for pass := 0; pass < 2; pass++ {
		ctx, cancel := context.WithTimeout(context.Background(), 10*time.Second)
		defer cancel()
		cmd := exec.CommandContext(ctx, exe, "-test.run=^TestResourceFixture$")
		cmd.Env = append(os.Environ(), "CLAUDE_MASTER_REPLAY_BASE="+base)
		in, err := cmd.StdinPipe()
		if err != nil {
			t.Fatal(err)
		}
		out, err := cmd.StdoutPipe()
		if err != nil {
			t.Fatal(err)
		}
		if err = cmd.Start(); err != nil {
			t.Fatal(err)
		}
		encoder := json.NewEncoder(in)
		truth := true
		if err = encoder.Encode(command{Op: "roots", Roots: roots, Healthy: &truth}); err != nil {
			t.Fatal(err)
		}
		if err = encoder.Encode(command{Op: "start"}); err != nil {
			t.Fatal(err)
		}
		scanner := bufio.NewScanner(out)
		got := false
		for scanner.Scan() {
			var r reply
			if json.Unmarshal(scanner.Bytes(), &r) == nil && r.Type == "clock" {
				got = true
				break
			}
		}
		if !got {
			t.Fatalf("child %d produced no clock", pass)
		}
		if pass == 0 {
			if err = cmd.Process.Kill(); err != nil {
				t.Fatal(err)
			}
			if cmd.Wait() == nil {
				t.Fatal("expected abrupt exit")
			}
			time.Sleep(3 * time.Second)
		} else {
			if err = encoder.Encode(command{Op: "stop", Reason: "pause"}); err != nil {
				t.Fatal(err)
			}
			in.Close()
			if err = cmd.Wait(); err != nil {
				t.Fatal(err)
			}
		}
	}
	got := readReport(base, command{Hours: 1}, time.Now().UTC())
	if got.err != nil || !strings.Contains(got.text, "尚无停止记录") || !strings.Contains(got.text, "用户暂停") || !strings.Contains(got.text, "实例有效监测 00:00:00") {
		t.Fatal(got)
	}
}

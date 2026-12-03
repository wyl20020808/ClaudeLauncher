//go:build windows

package main

import (
	"bufio"
	"bytes"
	"errors"
	"fmt"
	"io"
	"net"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"syscall"
	"testing"
	"time"
)

// The test binary alone has a child-launch probe. The shipped collector has no such operation.
func TestHelperCannotCreateChild(t *testing.T) {
	exe, err := os.Executable()
	if err != nil {
		t.Fatal(err)
	}
	if os.Getenv("MASTER_CHILD_POLICY_TEST") != "1" {
		cmd := exec.Command(exe, "-test.run=^TestHelperCannotCreateChild$", "-test.v")
		cmd.Env = append(os.Environ(), "MASTER_CHILD_POLICY_TEST=1")
		out, err := cmd.CombinedOutput()
		if err != nil || !bytes.Contains(out, []byte("CreateProcess denied")) {
			t.Fatalf("fixture: %s, %v", out, err)
		}
		t.Logf("%s", out)
		return
	}
	if err := exec.Command(exe, "-test.run=^$").Run(); err != nil {
		t.Fatalf("same harmless self-test must start before restriction: %v", err)
	}
	if err := prohibitChildProcesses(); err != nil {
		t.Fatal(err)
	}
	err = exec.Command(exe, "-test.run=^$").Run()
	var code syscall.Errno
	if !errors.As(err, &code) || (code != 367 && code != syscall.ERROR_ACCESS_DENIED) {
		t.Fatalf("expected CreateProcess policy denial: %v", err)
	}
	t.Logf("CreateProcess denied: Win32 %d", code)
}

func TestUnavailableHelperHandlesStop(t *testing.T) {
	var out bytes.Buffer
	base := localTemp(t)
	j, err := openJournal(base, true)
	if err != nil {
		t.Fatal(err)
	}
	if err = j.append(entry{Time: time.Now().UTC(), Kind: "收到停用通知", Account: 1}); err != nil {
		t.Fatal(err)
	}
	j.close()
	historyOnly(strings.NewReader("{\"op\":\"roots\"}\n{\"op\":\"start\"}\n{\"op\":\"stop\"}\n{\"op\":\"preview\",\"hours\":1}\n{\"op\":\"export\",\"hours\":1}\n"), &out, base, "policy")
	if strings.Count(out.String(), "\"unavailable\"") != 2 || !strings.Contains(out.String(), "\"stopped\"") ||
		!strings.Contains(out.String(), "收到停用通知") || strings.Contains(out.String(), "\"saved\"") {
		t.Fatal(out.String())
	}
	files, err := filepath.Glob(filepath.Join(base, "Claude Master", "Network Records", "*.jsonl"))
	if err != nil || len(files) != 1 {
		t.Fatalf("unexpected live record %v: %v", files, err)
	}
}

// This fixture, not the observer, opens a loopback socket. It never runs Claude.
func TestLocalSocketFixture(t *testing.T) {
	addr := os.Getenv("CLAUDE_MASTER_TEST_PEER")
	if addr == "" {
		return
	}
	if os.Getenv("MASTER_FIXTURE_CHILD") == "" {
		// Synthetic root launches the same test image as its network helper.
		child := exec.Command(os.Args[0], "-test.run=^TestLocalSocketFixture$")
		child.Env = append(os.Environ(), "MASTER_FIXTURE_CHILD=1")
		if err := child.Run(); err != nil {
			t.Fatal(err)
		}
		return
	}
	c, err := net.DialTimeout("tcp", addr, 3*time.Second)
	if err != nil {
		t.Fatal(err)
	}
	defer c.Close()
	if _, err = fmt.Fprintf(c, "ready %d\n", os.Getpid()); err != nil {
		t.Fatal(err)
	}
	io.Copy(io.Discard, c)
}
func TestWindowsObservesActualSocket(t *testing.T) {
	for _, addr := range []string{"127.0.0.1:0", "[::1]:0"} {
		t.Run(addr, func(t *testing.T) { testWindowsFixtureSocket(t, addr) })
	}
}

func testWindowsFixtureSocket(t *testing.T, addr string) {
	listener, e := net.Listen("tcp", addr)
	if e != nil {
		t.Fatal(e)
	}
	defer listener.Close()
	exe, e := os.Executable()
	if e != nil {
		t.Fatal(e)
	}
	source, e := os.Open(exe)
	if e != nil {
		t.Fatal(e)
	}
	defer source.Close()
	image := filepath.Join(t.TempDir(), "Claude.exe")
	out, e := os.OpenFile(image, os.O_CREATE|os.O_EXCL|os.O_WRONLY, 0700)
	if e != nil {
		t.Fatal(e)
	}
	_, e = io.Copy(out, source)
	out.Close()
	if e != nil {
		t.Fatal(e)
	}
	cmd := exec.Command(image, "-test.run=^TestLocalSocketFixture$")
	cmd.Env = append(os.Environ(), "CLAUDE_MASTER_TEST_PEER="+listener.Addr().String())
	if e = cmd.Start(); e != nil {
		t.Fatal(e)
	}
	t.Cleanup(func() {
		if cmd.ProcessState == nil {
			cmd.Process.Kill()
			cmd.Wait()
		}
	})
	listener.(*net.TCPListener).SetDeadline(time.Now().Add(8 * time.Second))
	conn, e := listener.Accept()
	if e != nil {
		t.Fatal(e)
	}
	defer conn.Close()
	conn.SetReadDeadline(time.Now().Add(4 * time.Second))
	var childPID int
	if _, err := fmt.Fscanf(bufio.NewReader(conn), "ready %d\n", &childPID); err != nil || childPID == cmd.Process.Pid {
		t.Fatal("missing independent fixture child identity", err)
	}
	proc, ok := desktopProcess(cmd.Process.Pid, false)
	if !ok || !strings.EqualFold(proc.image, image) {
		t.Fatal("fixture process not identified")
	}
	acceptedAt := time.Now().UnixMilli()
	roots := []rootProcess{{3, cmd.Process.Pid, proc.born, proc.image}}
	child, ok := desktopProcess(childPID, true)
	if !ok || child.parent != cmd.Process.Pid || !sameImage(proc.image, child.image) {
		t.Fatal("limited kernel query did not corroborate the synthetic parent")
	}
	hint := processCandidate{childPID, cmd.Process.Pid, child.born}
	s := machineSnapshot(rootInventory{roots: roots, candidates: []processCandidate{hint}})
	if got := owners(roots, s.Processes)[childPID]; got.account != 3 || got.born != child.born {
		t.Fatal("real helper did not bind to the synthetic root")
	}
	// A second stale PID/creation pair cannot erase the verified first root.
	old := rootProcess{4, childPID, child.born - 1, child.image}
	partial := machineSnapshot(rootInventory{roots: append(append([]rootProcess{}, roots...), old)})
	if _, ok := partial.Processes[cmd.Process.Pid]; !ok || len(partial.Processes) != 1 {
		t.Fatal("a stale second root changed the first instance")
	}
	gap := entry{Kind: "监测覆盖不足", Source: strings.Join(partial.Gaps, " · ")}.text(true)
	if !strings.Contains(gap, rootProofGap) || !strings.Contains(gap, helperListGap) {
		t.Fatal("missing root or child inventory gap from redacted report", gap)
	}
	hint.Born--
	partial = machineSnapshot(rootInventory{roots: roots, candidates: []processCandidate{hint}})
	gap = entry{Kind: "监测覆盖不足", Source: strings.Join(partial.Gaps, " · ")}.text(true)
	if len(partial.Processes) != 1 || !strings.Contains(gap, helperProofGap) {
		t.Fatal("a stale helper gained ownership or lost its reason", gap)
	}
	foundCreated := false
	for _, f := range s.Flows {
		if f.PID == childPID && f.Peer.String() == listener.Addr().String() && f.CreatedMS >= proc.born && f.CreatedMS <= acceptedAt {
			foundCreated = true
		}
	}
	if !foundCreated {
		t.Log("socket creation timestamp unavailable; exercising snapshot fallback")
	} else {
		t.Log("kernel socket creation timestamp matched isolated client")
	}
	pol, e := parsePolicy("", listener.Addr().String())
	if e != nil {
		t.Fatal(e)
	}
	rows := freshEngine().sample(time.Now().UTC(), roots, s, nil, pol)
	if count(rows, 3, "对端为指定本机代理入口") != 1 {
		t.Fatalf("missing real loopback socket: %v %v", rows, s.Gaps)
	}
	conn.Close()
	if err := cmd.Wait(); err != nil {
		t.Fatal(err)
	}
}
func TestReadOnlyInputPermitsLogRotation(t *testing.T) {
	dir := t.TempDir()
	path := filepath.Join(dir, "core.log")
	if err := os.WriteFile(path, []byte("before\n"), 0600); err != nil {
		t.Fatal(err)
	}
	reader, err := newTail(path)
	if err != nil {
		t.Fatal(err)
	}
	defer reader.close()
	if err = os.Rename(path, filepath.Join(dir, "previous.log")); err != nil {
		t.Fatalf("monitor blocked log rotation: %v", err)
	}
	if err = os.WriteFile(path, []byte("2026-11-28T04:00:00Z [TCP] 127.0.0.1:51001 --> claude.ai:443 using LOCAL\n"), 0600); err != nil {
		t.Fatal(err)
	}
	rows, gap := reader.read(parseLine)
	if len(rows) != 0 || !strings.Contains(gap, "轮换") {
		t.Fatal(rows, gap)
	}
}
func TestJunctionCannotRedirectJournal(t *testing.T) {
	base := t.TempDir()
	outside := t.TempDir()
	dir := filepath.Join(base, "Claude Master")
	if e := os.Mkdir(dir, 0700); e != nil {
		t.Fatal(e)
	}
	dest := filepath.Join(dir, "Network Records")
	cmd := exec.Command("cmd.exe", "/d", "/c", "mklink", "/j", dest, outside)
	if o, e := cmd.CombinedOutput(); e != nil {
		t.Fatalf("junction fixture: %s %v", o, e)
	}
	if j, e := openJournal(base, true); e == nil {
		j.close()
		t.Fatal("followed junction")
	}
	files, e := os.ReadDir(outside)
	if e != nil || len(files) != 0 {
		t.Fatal("outside directory modified")
	}
}

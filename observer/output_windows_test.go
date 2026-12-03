//go:build windows

package main

import (
	"bytes"
	"encoding/json"
	"os"
	"path/filepath"
	"strings"
	"syscall"
	"testing"
	"time"
)

const grantID = "4a51852f-e3bd-476e-ab79-27151dcb5e8f"
const otherGrantID = "1b1c66ed-b63f-4fef-877d-e2f3442ee084"

func duplicateTestHandle(t *testing.T, f *os.File, rights uint32) uint64 {
	t.Helper()
	process, e := syscall.GetCurrentProcess()
	if e != nil {
		t.Fatal(e)
	}
	var dup syscall.Handle
	if e = syscall.DuplicateHandle(process, syscall.Handle(f.Fd()), process, &dup, rights, false, 0); e != nil {
		t.Fatal(e)
	}
	return uint64(dup)
}

func TestRestrictedWriteProtocol(t *testing.T) {
	base := localTemp(t)
	dir := filepath.Join(base, "Claude Master", "Network Records")
	var replies []reply
	c := controller{base: base, brokered: true, output: func(v reply) { replies = append(replies, v) }}
	defer c.close()
	last := func() reply { return replies[len(replies)-1] }
	noRoot := func() {
		if _, e := os.Stat(dir); !os.IsNotExist(e) {
			t.Fatal("worker created directory", e)
		}
	}
	c.handle(command{Op: "export", WriteID: grantID})
	if last().Type != "error" {
		t.Fatal(last())
	}
	noRoot()
	c.handle(command{Op: "start", WriteID: grantID, Log: filepath.Join(base, "invalid.bin")})
	if last().Type != "error" {
		t.Fatal(last())
	}
	noRoot()
	c.handle(command{Op: "start", WriteID: grantID, Log: filepath.Join(base, "missing.log")})
	if r := last(); r.Type != "write_request" || r.Scope != "session" || r.WriteID != grantID {
		t.Fatal(r)
	}
	noRoot()
	c.handle(command{Op: "write_file", Scope: "session", WriteID: grantID, Failure: "denied"})
	if last().Type != "error" || !strings.Contains(last().Text, "权限") || c.journal != nil {
		t.Fatal(last())
	}
	noRoot()
	c.handle(command{Op: "start", WriteID: otherGrantID})
	// Act as the host: only now create a *new* leaf below the synthetic root.
	if err := os.MkdirAll(dir, 0700); err != nil {
		t.Fatal(err)
	}
	grant := func(scope, id string) (command, string) {
		name := scope + "-20261128T010203Z-" + strings.ReplaceAll(id, "-", "")
		if scope == "session" {
			name += ".jsonl"
		} else {
			name += ".txt"
		}
		path := filepath.Join(dir, name)
		f, e := os.OpenFile(path, os.O_CREATE|os.O_EXCL|os.O_RDWR, 0600)
		if e != nil {
			t.Fatal(e)
		}
		h := duplicateTestHandle(t, f, appendGrant)
		f.Close()
		return command{Op: "write_file", Scope: scope, WriteID: id, FileName: name, FileHandle: h}, path
	}
	session, path := grant("session", otherGrantID)
	c.handle(session)
	if c.journal == nil {
		t.Fatalf("grant rejected %+v", last())
	}
	c.handle(command{Op: "mark", Account: 1})
	c.stop()
	data, e := os.ReadFile(path)
	if e != nil || !bytes.Contains(data, []byte("收到停用通知")) {
		t.Fatal(string(data), e)
	}
	c.handle(command{Op: "preview", Hours: 1, Request: 7})
	view := c.preview
	if !strings.Contains(view, "收到停用通知") {
		t.Fatal(view)
	}
	c.handle(command{Op: "export", Hours: 1, Request: 6, WriteID: grantID})
	if last().Type != "error" || len(c.writes) != 0 {
		t.Fatal("accepted stale preview", last())
	}
	c.handle(command{Op: "export", Hours: 1, Request: 7, WriteID: grantID})
	if r := last(); r.Type != "write_request" || r.Scope != "report" || r.WriteID != grantID {
		t.Fatal(r)
	}
	report, output := grant("report", grantID)
	c.handle(report)
	if last().Type != "saved" {
		t.Fatal(last())
	}
	actual, e := os.ReadFile(output)
	if e != nil || string(actual) != view {
		t.Fatal(e, string(actual))
	}
}

func TestRestrictedOutputRejectsWrongHandle(t *testing.T) {
	base := localTemp(t)
	j, e := recordDirectory(base, true)
	if e != nil {
		t.Fatal(e)
	}
	defer j.close()
	name := "report-20261128T010203Z-55555555555555555555555555555555.txt"
	f, e := os.Create(filepath.Join(j.path, name))
	if e != nil {
		t.Fatal(e)
	}
	defer f.Close()
	outside, e := os.Create(filepath.Join(base, "unrelated-config.txt"))
	if e != nil {
		t.Fatal(e)
	}
	defer outside.Close()
	check := func(h uint64, want bool) {
		t.Helper()
		actual, err := verifiedAppendFile(j, command{FileHandle: h, FileName: name})
		if want != (err == nil) {
			t.Fatalf("unexpected grant result %v", err)
		}
		if actual != nil {
			actual.Close()
		} else {
			// Invalid raw numbers were never adopted or closed by the worker.
			var info syscall.ByHandleFileInformation
			if e := syscall.GetFileInformationByHandle(syscall.Handle(h), &info); e != nil {
				t.Fatalf("arbitrary handle closed: %v", e)
			}
			syscall.CloseHandle(syscall.Handle(h))
		}
	}
	check(duplicateTestHandle(t, f, appendGrant), true)
	check(duplicateTestHandle(t, f, syscall.GENERIC_WRITE|syscall.GENERIC_READ), false)
	check(duplicateTestHandle(t, outside, appendGrant), false)
	if _, err := f.WriteString("original"); err != nil {
		t.Fatal(err)
	}
	check(duplicateTestHandle(t, f, appendGrant), false)
	orig, _ := os.ReadFile(filepath.Join(j.path, name))
	if string(orig) != "original" {
		t.Fatal("fixture overwritten")
	}
	other, _ := os.ReadFile(outside.Name())
	if len(other) != 0 {
		t.Fatal("out-of-scope write")
	}
}

func TestDisabledWorkerOnlyReads(t *testing.T) {
	base := localTemp(t)
	input := new(bytes.Buffer)
	enc := json.NewEncoder(input)
	for _, cmd := range []command{{Op: "start", WriteID: grantID}, {Op: "preview", Hours: 1}, {Op: "export", WriteID: grantID}} {
		if err := enc.Encode(cmd); err != nil {
			t.Fatal(err)
		}
	}
	var out bytes.Buffer
	historyOnly(input, &out, base, "受限令牌不可用，仅可预览")
	if strings.Contains(out.String(), "write_request") || strings.Contains(out.String(), "saved") {
		t.Fatal(out.String())
	}
	if _, e := os.Stat(filepath.Join(base, "Claude Master")); !os.IsNotExist(e) {
		t.Fatal("disabled worker wrote files", e)
	}
}

func TestBrokerChecksQuotaBeforeGrant(t *testing.T) {
	base := localTemp(t)
	j, e := openJournal(base, true)
	if e != nil {
		t.Fatal(e)
	}
	if e = j.file.Truncate(journalLimit); e != nil {
		t.Fatal(e)
	}
	j.close()
	var last reply
	c := controller{base: base, brokered: true, output: func(r reply) { last = r }}
	defer c.close()
	c.handle(command{Op: "start", WriteID: grantID, MasterBornMS: time.Now().UnixMilli()})
	if last.Type != "error" || !strings.Contains(last.Text, "容量") || len(c.writes) != 0 {
		t.Fatal(last)
	}
}

func TestSessionAndReportGrantsCannotConsumeEachOther(t *testing.T) {
	base := localTemp(t)
	j, err := openJournal(base, true)
	if err != nil {
		t.Fatal(err)
	}
	if err = j.append(entry{Time: time.Now().UTC(), Kind: "开始记录"}); err != nil {
		t.Fatal(err)
	}
	j.close()
	var last reply
	c := controller{base: base, brokered: true, output: func(r reply) { last = r }}
	defer c.close()
	c.handle(command{Op: "preview", Hours: 1, Request: 8})
	c.handle(command{Op: "export", Hours: 1, Request: 8, WriteID: grantID})
	c.handle(command{Op: "start", WriteID: otherGrantID})
	if len(c.writes) != 2 {
		t.Fatal(c.writes)
	}
	c.handle(command{Op: "start", WriteID: grantID})
	if last.Type != "error" || last.Scope != "session" || last.WriteID != grantID || len(c.writes) != 2 {
		t.Fatal(last)
	}
	// A stale response that guesses some existing numeric handle cannot
	// close it. Only an outstanding (including known cancelled) transaction
	// permits validation of the supplied leaf and ownership transfer.
	f, err := os.Create(filepath.Join(base, "guard"))
	if err != nil {
		t.Fatal(err)
	}
	defer f.Close()
	c.handle(command{Op: "write_file", Scope: "session", WriteID: grantID, FileName: "report-20261128T010203Z-55555555555555555555555555555555.txt", FileHandle: uint64(f.Fd())})
	if _, err := f.WriteString("guard"); err != nil {
		t.Fatal("unsolicited handle closed")
	}
	c.handle(command{Op: "preview", Hours: 1, Request: 9})
	if c.writes["report"] != nil || c.writes["session"] == nil || c.preview == "" {
		t.Fatal("preview cancelled wrong request")
	}
	c.handle(command{Op: "export", Hours: 1, Request: 9, WriteID: "1b1c66ed-b63f-4fef-877d-e2f3442ee089"})
	c.stop()
	if c.writes["session"] != nil || c.writes["report"] == nil {
		t.Fatal("stop cancelled wrong request")
	}
}

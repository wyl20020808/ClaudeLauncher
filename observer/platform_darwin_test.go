//go:build darwin

package main

import (
	"errors"
	"os"
	"path/filepath"
	"testing"
	"time"
)

func TestDarwinKernelBirthOfTestProcess(t *testing.T) {
	// Queries this isolated test executable only; no Claude instance is needed.
	pid := os.Getpid()
	first := kernelBirthMS(pid)
	if first <= 0 || first > time.Now().UnixMilli() || kernelBirthMS(pid) != first || kernelBirthMS(-1) != 0 {
		t.Fatal("KERN_PROC_PID did not identify the current test process")
	}
}

func TestDarwinUserPermissionDenials(t *testing.T) {
	if os.Geteuid() == 0 {
		t.Skip("run the isolated permission fixture as an ordinary user")
	}
	// Use actual mode checks in a private test directory. Do not touch TCC,
	// system settings, Claude profiles, or a user's selected Clash file.
	base, err := filepath.EvalSymlinks(t.TempDir())
	if err != nil {
		t.Fatal(err)
	}
	input := filepath.Join(base, "synthetic.log")
	if err = os.WriteFile(input, []byte("fixture"), 0000); err != nil {
		t.Fatal(err)
	}
	if f, err := openSharedInput(input); f != nil || !errors.Is(err, os.ErrPermission) {
		if f != nil {
			f.Close()
		}
		t.Fatalf("expected the OS to refuse reading mode 0000, got %v", err)
	}
	if err = os.Chmod(base, 0500); err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { _ = os.Chmod(base, 0700) })
	if j, err := openJournal(base, true); j != nil || !errors.Is(err, os.ErrPermission) {
		if j != nil {
			j.close()
		}
		t.Fatalf("expected the OS to refuse a journal in the read-only fixture, got %v", err)
	}
	t.Logf("effective UID %d: OS denied the synthetic input read and journal creation", os.Geteuid())
}

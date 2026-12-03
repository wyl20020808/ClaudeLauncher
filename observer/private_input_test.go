package main

import (
	"os"
	"path/filepath"
	"runtime"
	"testing"
)

func TestPrivatePathsRejectedBeforeReading(t *testing.T) {
	base := localTemp(t)
	t.Setenv("HOME", base)
	t.Setenv("USERPROFILE", base)
	t.Setenv("APPDATA", filepath.Join(base, "AppData", "Roaming"))
	t.Setenv("LOCALAPPDATA", filepath.Join(base, "AppData", "Local"))
	config, err := os.UserConfigDir()
	if err != nil {
		t.Fatal(err)
	}
	paths := []string{
		filepath.Join(base, ".claude", "logs", "selected.log"),
		filepath.Join(config, "Claude", "logs", "core.log"),
		filepath.Join(config, "Claude-Second", "ClaudeCodeConfig", "selected.jsonl"),
		filepath.Join(config, "Claude-Profile-10", "Network", "selected.log"),
		filepath.Join(base, "relocated", "projects", "repo", "01234567-89ab-cdef-0123-456789abcdef.jsonl"),
		filepath.Join(base, "relocated", "projects", "repo", "01234567-89ab-cdef-0123-456789abcdef", "subagents", "agent-a123.jsonl"),
	}
	if runtime.GOOS == "windows" {
		paths = append(paths, filepath.Join(os.Getenv("LOCALAPPDATA"), "Packages", "Claude_pzs8sxrjxfjjc", "LocalCache", "Roaming", "Claude-Profile-04", "x.log"),
			filepath.Join(os.Getenv("LOCALAPPDATA"), "Claude-Data", "claude_pzs8sxrjxfjjc", "x.log"),
			filepath.Join(base, "file:stream.log"))
	}
	for _, path := range paths {
		// Paths are deliberately absent. A filesystem lookup would return
		// not-exist, and cannot pass this before-open policy assertion.
		if !privateInput(path) {
			t.Fatalf("unprotected: %s", path)
		}
		if f, e := openInput(path); f != nil || e != unsafePath {
			t.Fatalf("should reject without open: %s, %v", path, e)
		}
	}
	path := filepath.Join(base, "Clash", "Claude", "core.log")
	if e := os.MkdirAll(filepath.Dir(path), 0700); e != nil {
		t.Fatal(e)
	}
	if e := os.WriteFile(path, []byte("synthetic"), 0600); e != nil {
		t.Fatal(e)
	}
	f, e := openInput(path)
	if e != nil {
		t.Fatal("independent user-selected Clash directory", e)
	}
	f.Close()
	alias := filepath.Join(base, "alias.log")
	if e := os.Link(path, alias); e != nil {
		t.Fatalf("hard-link fixture: %v", e)
	}
	if f, e := openInput(alias); e == nil {
		f.Close()
		t.Fatal("alias bypassed input identity")
	}
}

package main

import (
	"bytes"
	"go/ast"
	"go/format"
	"go/parser"
	"go/token"
	"os"
	"strconv"
	"strings"
	"testing"
)

// Keep the permanently read-only boundary visible in ordinary builds on both platforms.
// Any new runtime OS capability must be reviewed, even if the GUI never calls it yet.
func TestRuntimeCapabilities(t *testing.T) {
	allowed := map[string]string{
		"net":       "Interfaces",
		"syscall":   "NewLazyDLL OpenCurrentProcessToken GetTokenInformation CloseHandle UTF16ToString OpenProcess GetProcessTimes Handle GetFileInformationByHandle UTF16PtrFromString RegOpenKeyEx RegQueryValueEx RegCloseKey Errno Getfsstat CreateFile Syscall6",
		"os":        "Getenv UserHomeDir UserCacheDir UserConfigDir OpenRoot Lstat Open SameFile NewFile",
		"os/exec":   "CommandContext",
		"os/signal": "Ignore",
	}
	imports := "bufio bytes context crypto/rand crypto/sha256 encoding/binary encoding/csv encoding/hex encoding/json errors fmt io net net/netip os os/exec os/signal path/filepath regexp runtime sort strconv strings sync/atomic syscall time unsafe"
	reads := map[string]bool{
		"/bin/ps -www -axo pid=,ppid=,lstart=,comm=":                       true,
		"/usr/bin/nettop -n -x -L 1 -J interface,state,bytes_in,bytes_out": true,
		"/usr/sbin/lsof -bnPl -i -FpftPnT":                                 true,
		"/usr/sbin/scutil --proxy":                                         true,
	}
	entries, e := os.ReadDir(".")
	if e != nil {
		t.Fatal(e)
	}
	for _, file := range entries {
		name := file.Name()
		if !strings.HasSuffix(name, ".go") || strings.HasSuffix(name, "_test.go") {
			continue
		}
		f, e := parser.ParseFile(token.NewFileSet(), name, nil, 0)
		if e != nil {
			t.Fatal(e)
		}
		aliases := map[string]string{}
		for _, im := range f.Imports {
			path, _ := strconv.Unquote(im.Path.Value)
			if !containsWord(imports, path) {
				t.Errorf("%s unreviewed import %s", name, path)
			}
			alias := path[strings.LastIndex(path, "/")+1:]
			if im.Name != nil {
				alias = im.Name.Name
			}
			aliases[alias] = path
		}
		ast.Inspect(f, func(n ast.Node) bool {
			c, ok := n.(*ast.CallExpr)
			if !ok {
				return true
			}
			if id, ok := c.Fun.(*ast.Ident); ok && id.Name == "readSystem" {
				var words []string
				for _, arg := range c.Args {
					lit, ok := arg.(*ast.BasicLit)
					if !ok {
						t.Fatal("dynamic system command")
					}
					word, _ := strconv.Unquote(lit.Value)
					words = append(words, word)
				}
				if !reads[strings.Join(words, " ")] {
					t.Errorf("unreviewed system invocation %v", words)
				}
			}
			sel, ok := c.Fun.(*ast.SelectorExpr)
			if !ok {
				return true
			}
			method := sel.Sel.Name
			if method == "Syscall6" {
				var call bytes.Buffer
				_ = format.Node(&call, token.NewFileSet(), c)
				if name != "platform_darwin.go" || strings.Join(strings.Fields(call.String()), "") !=
					"syscall.Syscall6(syscall.SYS___SYSCTL,uintptr(unsafe.Pointer(&[4]int32{1,14,1,int32(pid)})),4,uintptr(unsafe.Pointer(&record[0])),uintptr(unsafe.Pointer(&size)),0,0)" {
					t.Fatal("only read-only KERN_PROC_PID is approved")
				}
			}
			if method == "Ignore" {
				if len(c.Args) != 1 || name != "platform_darwin.go" {
					t.Fatal("only a broken helper output pipe may be ignored")
				}
				sig, ok := c.Args[0].(*ast.SelectorExpr)
				if !ok || sig.Sel.Name != "SIGPIPE" {
					t.Fatal("only SIGPIPE may be ignored")
				}
			}
			receiver, ok := sel.X.(*ast.Ident)
			if ok {
				if methods, limited := allowed[aliases[receiver.Name]]; limited && !containsWord(methods, method) {
					t.Errorf("%s unreviewed API %s.%s", name, receiver.Name, method)
				}
			}
			if containsWord("Remove RemoveAll Rename Chmod Chown Truncate WriteFile Link Symlink MkdirAll SetValue SetDeadline Dial Listen", method) {
				t.Errorf("%s forbidden runtime operation %s", name, method)
			}
			if containsWord("OpenFile Mkdir Write WriteString", method) && name != "journal.go" && !(name == "main.go" && method == "WriteString") {
				t.Errorf("%s unexpected writer %s", name, method)
			}
			if method == "NewProc" && len(c.Args) == 1 {
				lit, ok := c.Args[0].(*ast.BasicLit)
				if !ok {
					t.Fatal("dynamic native procedure")
				}
				proc, _ := strconv.Unquote(lit.Value)
				if !containsWord("GetExtendedTcpTable GetExtendedUdpTable GetPerTcpConnectionEStats GetPerTcp6ConnectionEStats NtQueryInformationProcess NtQueryObject QueryFullProcessImageNameW GetFinalPathNameByHandleW GetDriveTypeW SetProcessMitigationPolicy GetProcessMitigationPolicy", proc) {
					t.Errorf("unreviewed native operation %s", proc)
				}
			}
			if method == "Call" {
				caller, _ := sel.X.(*ast.Ident)
				if caller != nil && caller.Name == "queryProcess" {
					var call bytes.Buffer
					_ = format.Node(&call, token.NewFileSet(), c)
					if name != "platform_windows.go" || strings.Join(strings.Fields(call.String()), "") != "queryProcess.Call(uintptr(ph),0,uintptr(unsafe.Pointer(&basic[0])),unsafe.Sizeof(basic),uintptr(unsafe.Pointer(&used)))" {
						t.Fatal("only ProcessBasicInformation for the candidate parent identity is allowed")
					}
				}
				if caller != nil && caller.Name == "queryObject" {
					var call bytes.Buffer
					_ = format.Node(&call, token.NewFileSet(), c)
					if name != "platform_windows.go" || strings.Join(strings.Fields(call.String()), "") != "queryObject.Call(raw,0,uintptr(unsafe.Pointer(&basic[0])),unsafe.Sizeof(basic),uintptr(unsafe.Pointer(&returned)))" {
						t.Fatal("only the supplied handle's granted access is queried")
					}
				}
				if caller != nil && (caller.Name == "setMitigation" || caller.Name == "getMitigation") {
					var arguments bytes.Buffer
					_ = format.Node(&arguments, token.NewFileSet(), c)
					want := "setMitigation.Call(processChildProcessPolicy,uintptr(unsafe.Pointer(&flags)),unsafe.Sizeof(flags))"
					if caller.Name == "getMitigation" {
						want = "getMitigation.Call(^uintptr(0),processChildProcessPolicy,uintptr(unsafe.Pointer(&flags)),unsafe.Sizeof(flags))"
					}
					if name != "platform_windows.go" || strings.Join(strings.Fields(arguments.String()), "") != want {
						t.Fatal("mitigation is limited to the helper child-process policy")
					}
				}
			}
			if method == "GetTokenInformation" {
				field, ok := c.Args[1].(*ast.SelectorExpr)
				if !ok || name != "platform_windows.go" || !containsWord("TokenRestrictedSids TokenIntegrityLevel", field.Sel.Name) {
					t.Error("read only our restricted SIDs and integrity level")
				}
			}
			if method == "RegOpenKeyEx" {
				last, ok := c.Args[3].(*ast.SelectorExpr)
				if !ok || last.Sel.Name != "KEY_QUERY_VALUE" {
					t.Error("registry access must be query only")
				}
			}
			if method == "OpenFile" {
				var flags bytes.Buffer
				if err := format.Node(&flags, token.NewFileSet(), c.Args[1]); err != nil || strings.ReplaceAll(flags.String(), " ", "") != "os.O_WRONLY|os.O_CREATE|os.O_EXCL" {
					t.Error("writes require exclusive creation", flags.String())
				}
			}
			if method == "OpenProcess" {
				flags, ok := c.Args[0].(*ast.BasicLit)
				if !ok || flags.Value != "0x1000" {
					t.Error("process access must be limited query only")
				}
			}
			if method == "CreateFile" {
				access, a := c.Args[1].(*ast.SelectorExpr)
				disposition, d := c.Args[4].(*ast.SelectorExpr)
				if !a || !d || access.Sel.Name != "GENERIC_READ" || disposition.Sel.Name != "OPEN_EXISTING" {
					t.Fatal("input must be an existing read-only file")
				}
			}
			return true
		})
	}
}
func containsWord(list, s string) bool {
	for _, item := range strings.Fields(list) {
		if item == s {
			return true
		}
	}
	return false
}

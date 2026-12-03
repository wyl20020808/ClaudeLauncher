//go:build darwin

package main

import (
	"bytes"
	"context"
	"encoding/binary"
	"fmt"
	"io"
	"os"
	"os/exec"
	"os/signal"
	"strings"
	"syscall"
	"time"
	"unsafe"
)

// The host may close its reading pipe first on exit. Let stdin EOF flush the
// last observed interval even when the final UI notification has no reader.
func init() { signal.Ignore(syscall.SIGPIPE) }

func localVolume(path string) bool {
	// Inspect cached mount metadata before looking up a path. statfs(path) could
	// contact a file server or wake an automounter just to decide to reject it.
	const noWait = 2 // MNT_NOWAIT
	n, err := syscall.Getfsstat(nil, noWait)
	if err != nil || n < 1 || n > 1024 {
		return false
	}
	table := make([]syscall.Statfs_t, n+1)
	n, err = syscall.Getfsstat(table, noWait)
	if err != nil || n >= len(table) {
		return false
	}
	path = strings.ToLower(path)
	known := false
	for i := 0; i < n; i++ {
		s := &table[i]
		mount := strings.ToLower(mountString(s.Mntonname[:]))
		if mount != "" && (mount == "/" || path == mount || strings.HasPrefix(path, mount+"/")) {
			if s.Flags&0x1000 == 0 || mountString(s.Fstypename[:]) == "autofs" {
				return false
			} // MNT_LOCAL
			known = true
		}
	}
	return known
}
func mountString(name []int8) string {
	b := make([]byte, 0, len(name))
	for _, c := range name {
		if c == 0 {
			break
		}
		b = append(b, byte(c))
	}
	return string(b)
}
func safeObject(path string, info os.FileInfo) bool {
	return info.Mode()&os.ModeSymlink == 0 && (info.IsDir() || info.Mode().IsRegular())
}
func clashFileIdentity(f *os.File) string {
	st, err := f.Stat()
	if err != nil {
		return ""
	}
	info, ok := st.Sys().(*syscall.Stat_t)
	if !ok || info.Ino == 0 || info.Birthtimespec.Sec <= 0 {
		return ""
	}
	return privateSourceID(fmt.Sprintf("mac:%d:%d:%d:%d:%d", info.Dev, info.Ino, info.Gen, info.Birthtimespec.Sec, info.Birthtimespec.Nsec))
}

func safeInputHandle(_ *os.File, st os.FileInfo) bool {
	info, ok := st.Sys().(*syscall.Stat_t)
	return ok && info.Nlink == 1
}
func openSharedInput(path string) (*os.File, error) { return os.Open(path) }

// ps lstart has only whole seconds. Both supported 64-bit Darwin ABIs begin
// kinfo_proc with extern_proc.p_starttime (timeval: int64 sec, int32 usec).
// Read KERN_PROC_PID only for the official process tree candidates.
func kernelBirthMS(pid int) int64 {
	if pid <= 0 {
		return 0
	}
	var record [1024]byte
	size := uintptr(len(record))
	// CTL_KERN, KERN_PROC, KERN_PROC_PID; no new-value pointer or length.
	_, _, err := syscall.Syscall6(syscall.SYS___SYSCTL, uintptr(unsafe.Pointer(&[4]int32{1, 14, 1, int32(pid)})), 4,
		uintptr(unsafe.Pointer(&record[0])), uintptr(unsafe.Pointer(&size)), 0, 0)
	if err != 0 || size < 12 || size > uintptr(len(record)) {
		return 0
	}
	sec := int64(binary.LittleEndian.Uint64(record[:8]))
	usec := binary.LittleEndian.Uint32(record[8:12])
	if sec <= 0 || usec >= 1000000 {
		return 0
	}
	return sec*1000 + int64(usec)/1000
}

// The only subprocesses on macOS are absolute-path, numeric, read-only system utilities.
func readSystem(path string, args ...string) (string, bool) {
	ctx, cancel := context.WithTimeout(context.Background(), 4*time.Second)
	defer cancel()
	cmd := exec.CommandContext(ctx, path, args...)
	cmd.Env = []string{"LC_ALL=C", "TZ=UTC", "PATH=/usr/bin:/bin:/usr/sbin:/sbin"}
	pipe, e := cmd.StdoutPipe()
	if e != nil {
		return "", false
	}
	if cmd.Start() != nil {
		return "", false
	}
	var buf bytes.Buffer
	n, e := io.CopyN(&buf, pipe, 4<<20)
	if n == 4<<20 {
		cancel()
	}
	exit := cmd.Wait()
	return buf.String(), e == io.EOF && exit == nil
}
func machineSnapshot(inventory rootInventory) snapshot {
	roots := inventory.roots
	s := snapshot{}
	processes, ok := readSystem("/bin/ps", "-www", "-axo", "pid=,ppid=,lstart=,comm=")
	s.Processes = psTable(processes)
	// Use the coarse ps result only to choose which processes to query.
	coarse := append([]rootProcess(nil), roots...)
	for i := range coarse {
		coarse[i].Born = coarse[i].Born / 1000 * 1000
	}
	candidates := owners(coarse, s.Processes)
	birthGap := false
	for pid, p := range s.Processes {
		if _, ok := candidates[pid]; !ok {
			delete(s.Processes, pid)
			continue
		}
		birth := kernelBirthMS(pid)
		if birth == 0 || birth/1000 != p.born/1000 {
			delete(s.Processes, pid)
			birthGap = true
			continue
		}
		p.born = birth
		s.Processes[pid] = p
	}
	if birthGap {
		s.Gaps = append(s.Gaps, "部分进程创建时间无法复核")
	}
	if !ok {
		s.CoreUnavailable = true
		s.Gaps = append(s.Gaps, "进程列表不可用")
	}
	raw, ok := readSystem("/usr/bin/nettop", "-n", "-x", "-L", "1", "-J", "interface,state,bytes_in,bytes_out")
	flows, parsed := nettopRows(raw)
	if !ok || !parsed || len(flows) == 0 {
		// Apple's libproc lsof is built without device-cache files. Keep user,
		// host and port lookups disabled and avoid blocking filesystem calls.
		fallback, ok := readSystem("/usr/sbin/lsof", "-bnPl", "-i", "-FpftPnT")
		flows = lsofRows(fallback)
		if !ok {
			s.CoreUnavailable = true
		}
		s.Gaps = append(s.Gaps, "网卡与字节计数不可用，使用套接字快照")
		if !ok && len(flows) == 0 {
			s.Gaps = append(s.Gaps, "套接字表不可用")
		}
	}
	s.Flows = flows
	changed := false
	for pid, p := range s.Processes {
		if kernelBirthMS(pid) != p.born {
			delete(s.Processes, pid)
			changed = true
		}
	}
	if changed {
		s.Gaps = append(s.Gaps, "读取套接字期间进程身份已变化或不可读")
	}
	values, ok := readSystem("/usr/sbin/scutil", "--proxy")
	s.Environment = "系统代理状态未知"
	if ok {
		s.Environment = "未见已启用的系统显式代理"
		for _, k := range []string{"HTTPEnable", "HTTPSEnable", "SOCKSEnable"} {
			if strings.Contains(values, k+" : 1") {
				s.Environment = "系统显式代理已启用"
				break
			}
		}
		if strings.Contains(values, "ProxyAutoConfigEnable : 1") {
			s.Environment += " · 有 PAC 配置"
		}
	}
	for _, f := range flows {
		if strings.HasPrefix(f.Interface, "utun") || strings.HasPrefix(f.Interface, "ipsec") {
			s.Environment += " · 发现疑似活动隧道接口"
			break
		}
	}
	return s
}

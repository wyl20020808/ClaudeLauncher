//go:build windows

package main

import (
	"encoding/binary"
	"errors"
	"fmt"
	"net"
	"net/netip"
	"os"
	"path/filepath"
	"strconv"
	"strings"
	"syscall"
	"time"
	"unsafe"
)

var iphlp = syscall.NewLazyDLL(filepath.Join(os.Getenv("SystemRoot"), "System32", "iphlpapi.dll"))
var tcpTable = iphlp.NewProc("GetExtendedTcpTable")
var udpTable = iphlp.NewProc("GetExtendedUdpTable")
var tcpStats = iphlp.NewProc("GetPerTcpConnectionEStats")
var tcp6Stats = iphlp.NewProc("GetPerTcp6ConnectionEStats")
var kernel = syscall.NewLazyDLL("kernel32.dll")
var finalPath = kernel.NewProc("GetFinalPathNameByHandleW")
var imageName = kernel.NewProc("QueryFullProcessImageNameW")
var driveType = kernel.NewProc("GetDriveTypeW")
var queryProcess = syscall.NewLazyDLL("ntdll.dll").NewProc("NtQueryInformationProcess")
var queryObject = syscall.NewLazyDLL("ntdll.dll").NewProc("NtQueryObject")

// APPEND_DATA | READ_ATTRIBUTES | SYNCHRONIZE, the exact DuplicateHandle
// grant from the host. PUBLIC_OBJECT_BASIC_INFORMATION from winternl.h.
const appendGrant = 0x00100084

var setMitigation = kernel.NewProc("SetProcessMitigationPolicy")
var getMitigation = kernel.NewProc("GetProcessMitigationPolicy")

func init() {
	brokerWindowsWrites = true
	acceptBrokerHandle = verifiedAppendFile
	prepareProcess = func() error {
		if err := prohibitChildProcesses(); err != nil {
			return err
		}
		if len(os.Args) != 2 || os.Args[1] != "--restricted" || !workerTokenVerified() {
			return errors.New("缺少受限采集令牌，仅可预览历史。请从 Claude Master 重新打开网络记录。")
		}
		return nil
	}
}

// Compare a proposed grant to the existing leaf under our pinned root before
// adopting its handle. Checking a number from stdin must never close another
// live file/pipe. Only the host can transfer the append capability.
func verifiedAppendFile(j *journal, cmd command) (*os.File, error) {
	raw := uintptr(cmd.FileHandle)
	if raw <= 2 || uint64(raw) != cmd.FileHandle {
		return nil, unsafePath
	}
	var basic [14]uint32
	var returned uint32
	if queryObject.Find() != nil {
		return nil, unsafePath
	}
	status, _, _ := queryObject.Call(raw, 0, uintptr(unsafe.Pointer(&basic[0])), unsafe.Sizeof(basic), uintptr(unsafe.Pointer(&returned)))
	if status != 0 || returned < 8 || basic[1] != appendGrant {
		return nil, unsafePath
	}
	var given syscall.ByHandleFileInformation
	if syscall.GetFileInformationByHandle(syscall.Handle(raw), &given) != nil ||
		given.NumberOfLinks != 1 || given.FileSizeHigh != 0 || given.FileSizeLow != 0 ||
		given.FileIndexHigh == 0 && given.FileIndexLow == 0 ||
		given.FileAttributes&(syscall.FILE_ATTRIBUTE_REPARSE_POINT|syscall.FILE_ATTRIBUTE_DIRECTORY) != 0 {
		return nil, unsafePath
	}
	leaf, err := j.dir.Open(cmd.FileName)
	if err != nil {
		return nil, err
	}
	defer leaf.Close()
	st, err := leaf.Stat()
	var inside syscall.ByHandleFileInformation
	if err != nil || !st.Mode().IsRegular() || !safeInputHandle(leaf, st) ||
		syscall.GetFileInformationByHandle(syscall.Handle(leaf.Fd()), &inside) != nil ||
		inside.VolumeSerialNumber != given.VolumeSerialNumber ||
		inside.FileIndexHigh != given.FileIndexHigh || inside.FileIndexLow != given.FileIndexLow ||
		inside.CreationTime != given.CreationTime {
		return nil, unsafePath
	}
	f := os.NewFile(raw, filepath.Join(j.path, cmd.FileName))
	if f == nil {
		return nil, unsafePath
	}
	return f, nil
}

func workerTokenVerified() bool {
	token, err := syscall.OpenCurrentProcessToken()
	if err != nil {
		return false
	}
	defer token.Close()
	// TOKEN_GROUPS and TOKEN_MANDATORY_LABEL contain native pointers.
	// GetTokenInformation rejects unaligned buffers with ERROR_NOACCESS.
	var words [64]uint64
	buf := (*[512]byte)(unsafe.Pointer(&words[0]))
	var used uint32
	if syscall.GetTokenInformation(token, syscall.TokenRestrictedSids, &buf[0], uint32(len(buf)), &used) != nil {
		return false
	}
	type groups struct {
		count uint32
		first syscall.SIDAndAttributes
	}
	g := (*groups)(unsafe.Pointer(&buf[0]))
	if used < uint32(unsafe.Sizeof(*g)) || used > uint32(len(buf)) || g.count != 1 || g.first.Sid == nil {
		return false
	}
	name, err := g.first.Sid.String()
	if err != nil {
		return false
	}
	numbers, ok := strings.CutPrefix(name, "S-1-5-11361879-")
	if !ok {
		return false
	}
	fields := strings.Split(numbers, "-")
	if len(fields) != 4 {
		return false
	}
	for _, field := range fields {
		if _, err := strconv.ParseUint(field, 10, 32); err != nil {
			return false
		}
	}
	// The host lowers integrity before CreateProcessAsUser. Verify the
	// actual primary token here so a future launch-path change fails closed.
	if syscall.GetTokenInformation(token, syscall.TokenIntegrityLevel, &buf[0], uint32(len(buf)), &used) != nil || used < uint32(unsafe.Sizeof(syscall.SIDAndAttributes{})) || used > uint32(len(buf)) {
		return false
	}
	label := (*syscall.SIDAndAttributes)(unsafe.Pointer(&buf[0]))
	if label.Sid == nil {
		return false
	}
	integrity, err := label.Sid.String()
	if err != nil {
		return false
	}
	return integrity == "S-1-16-0"
}

func prohibitChildProcesses() error {
	const processChildProcessPolicy = 13
	const noChildProcessCreation = 1
	rejected := errors.New("系统未能强制禁止采集器创建子进程，仅可预览历史记录。")
	if setMitigation.Find() != nil || getMitigation.Find() != nil {
		return rejected
	}
	flags := uint32(noChildProcessCreation)
	ok, _, _ := setMitigation.Call(processChildProcessPolicy, uintptr(unsafe.Pointer(&flags)), unsafe.Sizeof(flags))
	if ok == 0 {
		return rejected
	}
	flags = 0
	// -1 is the current process pseudo-handle, never a target selected by PID.
	ok, _, _ = getMitigation.Call(^uintptr(0), processChildProcessPolicy, uintptr(unsafe.Pointer(&flags)), unsafe.Sizeof(flags))
	if ok == 0 || flags&noChildProcessCreation == 0 {
		return rejected
	}
	return nil
}

func localVolume(path string) bool {
	vol := filepath.VolumeName(path)
	if len(vol) != 2 || vol[1] != ':' {
		return false
	}
	name, _ := syscall.UTF16PtrFromString(vol + "\\")
	typ, _, _ := driveType.Call(uintptr(unsafe.Pointer(name)))
	return typ == 3 || typ == 6 // fixed local volume or RAM disk
}
func safeObject(path string, info os.FileInfo) bool {
	data, ok := info.Sys().(*syscall.Win32FileAttributeData)
	return ok && data.FileAttributes&syscall.FILE_ATTRIBUTE_REPARSE_POINT == 0 && (info.IsDir() || info.Mode().IsRegular())
}
func openSharedInput(path string) (*os.File, error) {
	name, err := syscall.UTF16PtrFromString(path)
	if err != nil {
		return nil, err
	}
	// A reader must allow the proxy or capture tool to rename, truncate or rotate its own log.
	handle, err := syscall.CreateFile(name, syscall.GENERIC_READ, syscall.FILE_SHARE_READ|syscall.FILE_SHARE_WRITE|syscall.FILE_SHARE_DELETE, nil, syscall.OPEN_EXISTING, syscall.FILE_FLAG_OPEN_REPARSE_POINT, 0)
	if err != nil {
		return nil, err
	}
	return os.NewFile(uintptr(handle), path), nil
}

// Bind observations to the actual file, including its creation time in case
// a filesystem reuses a deleted file's index.
func clashFileIdentity(f *os.File) string {
	var info syscall.ByHandleFileInformation
	if syscall.GetFileInformationByHandle(syscall.Handle(f.Fd()), &info) != nil || info.FileIndexHigh == 0 && info.FileIndexLow == 0 || info.CreationTime.Nanoseconds() <= 0 {
		return ""
	}
	return privateSourceID(fmt.Sprintf("win:%d:%d:%d:%d:%d", info.VolumeSerialNumber, info.FileIndexHigh, info.FileIndexLow, info.CreationTime.HighDateTime, info.CreationTime.LowDateTime))
}

func safeInputHandle(f *os.File, _ os.FileInfo) bool {
	var info syscall.ByHandleFileInformation
	h := syscall.Handle(f.Fd())
	if syscall.GetFileInformationByHandle(h, &info) != nil || info.NumberOfLinks != 1 {
		return false
	}
	// Expand 8.3 aliases on the opened file before reading any bytes.
	var path [32768]uint16
	n, _, _ := finalPath.Call(uintptr(h), uintptr(unsafe.Pointer(&path[0])), uintptr(len(path)), 0)
	if n == 0 || n >= uintptr(len(path)) {
		return false
	}
	resolved := strings.TrimPrefix(syscall.UTF16ToString(path[:n]), `\\?\`)
	return filepath.IsAbs(resolved) && localVolume(resolved) && !privateInput(resolved)
}

// The worker's Untrusted integrity token can see a filtered Toolhelp list
// even when it can query the exact PID. Open only candidates from the
// host's existing Desktop inventory, never enumerate or open other images.
func desktopProcess(pid int, needParent bool) (processInfo, bool) {
	if pid <= 0 || uint64(pid) > 0xffffffff {
		return processInfo{}, false
	}
	ph, err := syscall.OpenProcess(0x1000, false, uint32(pid))
	if err != nil {
		return processInfo{}, false
	}
	defer syscall.CloseHandle(ph)
	var birth, exit, kernelTime, userTime syscall.Filetime
	if syscall.GetProcessTimes(ph, &birth, &exit, &kernelTime, &userTime) != nil || exit != (syscall.Filetime{}) {
		return processInfo{}, false
	}
	var path [32768]uint16
	size := uint32(len(path))
	ok, _, _ := imageName.Call(uintptr(ph), 0, uintptr(unsafe.Pointer(&path[0])), uintptr(unsafe.Pointer(&size)))
	if ok == 0 || size == 0 || size > uint32(len(path)) {
		return processInfo{}, false
	}
	p := processInfo{born: birth.Nanoseconds() / 1000000, image: syscall.UTF16ToString(path[:size])}
	if !strings.EqualFold(filepath.Base(p.image), "Claude.exe") {
		return processInfo{}, false
	}
	if needParent {
		// PROCESS_BASIC_INFORMATION: ExitStatus, PEB, affinity, base
		// priority, UniqueProcessId, InheritedFromUniqueProcessId.
		var basic [6]uintptr
		var used uint32
		if queryProcess.Find() != nil {
			return processInfo{}, false
		}
		status, _, _ := queryProcess.Call(uintptr(ph), 0, uintptr(unsafe.Pointer(&basic[0])), unsafe.Sizeof(basic), uintptr(unsafe.Pointer(&used)))
		if status != 0 || uintptr(used) != unsafe.Sizeof(basic) || basic[4] != uintptr(pid) || basic[5] == 0 || basic[5] > 0xffffffff {
			return processInfo{}, false
		}
		p.parent = int(basic[5])
	}
	return p, true
}

func verifiedDesktopProcesses(frame rootInventory) (map[int]processInfo, bool) {
	verified := map[int]processInfo{}
	rootPIDs := map[int]bool{}
	for _, r := range frame.roots {
		rootPIDs[r.PID] = true
		if r.Account < 1 || r.Account > 10 || r.Born <= 0 || !filepath.IsAbs(r.Image) || !strings.EqualFold(filepath.Base(r.Image), "Claude.exe") {
			continue
		}
		if p, ok := desktopProcess(r.PID, false); ok && p.born == r.Born && sameImage(p.image, r.Image) {
			verified[r.PID] = p
		}
	}
	pending := map[int]processCandidate{}
	partial := false
	for _, hint := range frame.candidates {
		if rootPIDs[hint.PID] || hint.PID <= 0 || hint.Parent <= 0 || hint.Born <= 0 {
			partial = true
			continue
		}
		if _, duplicate := pending[hint.PID]; duplicate {
			hint.Parent = 0 // Reject every hint for the duplicate PID.
			partial = true
		}
		pending[hint.PID] = hint
	}
	// Only open a child's limited-query handle after verifying its parent.
	// A missing intermediary leaves the entire branch unattributed.
	for depth := 0; depth < 16 && len(pending) > 0; depth++ {
		progress := false
		for pid, hint := range pending {
			parent, ok := verified[hint.Parent]
			if !ok {
				continue
			}
			delete(pending, pid)
			progress = true
			p, ok := desktopProcess(pid, true)
			if !ok || p.parent != hint.Parent || p.born != hint.Born || p.born <= parent.born || !sameImage(p.image, parent.image) {
				partial = true
				continue
			}
			verified[pid] = p
		}
		if !progress {
			break
		}
	}
	return verified, partial || len(pending) > 0
}
func ownerTable(proc *syscall.LazyProc, family, class int) ([]byte, error) {
	var size uint32
	for attempt := 0; attempt < 4; attempt++ {
		var b []byte
		var addr uintptr
		if size > 0 {
			if size > 32<<20 {
				return nil, fmt.Errorf("table limit")
			}
			b = make([]byte, size)
			addr = uintptr(unsafe.Pointer(&b[0]))
		}
		code, _, _ := proc.Call(addr, uintptr(unsafe.Pointer(&size)), 0, uintptr(family), uintptr(class), 0)
		if code == 0 {
			if len(b) < 4 {
				return nil, fmt.Errorf("missing header")
			}
			return b, nil
		}
		if code != 122 {
			return nil, syscall.Errno(code)
		}
	}
	return nil, fmt.Errorf("table changed")
}
func ipv6(b []byte, scope uint32) netip.Addr {
	var a [16]byte
	copy(a[:], b)
	ip := netip.AddrFrom16(a)
	if scope != 0 && ip.Is6() {
		ip = ip.WithZone(strconv.FormatUint(uint64(scope), 10))
	}
	return ip.Unmap()
}
func counters(row []byte, v6 bool) (*uint64, *uint64) {
	// TCP_ESTATS_DATA_ROD_v0 is 96 bytes under the Windows ABI.
	var data [12]uint64
	var enabled uint8
	proc := tcpStats
	record := row
	if v6 {
		proc = tcp6Stats
		// MIB_TCP6ROW, unlike MIB_TCP6ROW_OWNER_PID, starts with the state.
		record = make([]byte, 52)
		copy(record[0:4], row[48:52])
		copy(record[4:], row[:48])
	}
	if proc.Find() != nil {
		return nil, nil
	}
	ret, _, _ := proc.Call(uintptr(unsafe.Pointer(&record[0])), 1, uintptr(unsafe.Pointer(&enabled)), 0, 1, 0, 0, 0, uintptr(unsafe.Pointer(&data[0])), 0, unsafe.Sizeof(data))
	if ret != 0 || enabled == 0 {
		return nil, nil
	}
	return &data[2], &data[0]
}
func machineSnapshot(frame rootInventory) snapshot {
	s := snapshot{}
	var partial bool
	s.Processes, partial = verifiedDesktopProcesses(frame)
	tracked := owners(frame.roots, s.Processes)
	for _, family := range []int{2, 23} {
		for _, proto := range []string{"TCP", "UDP"} {
			proc := tcpTable
			class := 5
			size := 24
			if family == 23 {
				size = 56
			}
			if proto == "UDP" {
				proc = udpTable
				class = 1
				size = 12
				if family == 23 {
					size = 28
				}
			}
			// The TCP owner-module table additionally exposes each socket's creation
			// FILETIME. Ignore the opaque module words. Older systems can fall back
			// to the PID table and corroborate logs between consecutive observations.
			header, stride := 4, size
			var data []byte
			var er error
			if proto == "TCP" {
				data, er = ownerTable(proc, family, 8)
				if er == nil {
					header, stride = 8, size+8+16*8
				}
			}
			if data == nil {
				data, er = ownerTable(proc, family, class)
			}
			if er != nil {
				s.CoreUnavailable = true
				s.Gaps = append(s.Gaps, fmt.Sprintf("%s IPv%d 连接表不可用", proto, map[int]int{2: 4, 23: 6}[family]))
				continue
			}
			total := int(binary.LittleEndian.Uint32(data))
			if len(data) < header || total > (len(data)-header)/stride {
				s.CoreUnavailable = true
				s.Gaps = append(s.Gaps, "连接表不完整")
				continue
			}
			for n := 0; n < total; n++ {
				row := data[header+n*stride : header+(n+1)*stride]
				u := binary.LittleEndian.Uint32
				port := func(pos int) uint16 { return binary.BigEndian.Uint16(row[pos:]) }
				ip4 := func(pos int) netip.Addr { return netip.AddrFrom4([4]byte(row[pos : pos+4])) }
				f := flow{Proto: proto, State: "bound", PID: int(u(row[size-4:]))}
				if family == 2 {
					if proto == "TCP" {
						f.Local = netip.AddrPortFrom(ip4(4), port(8))
						f.Peer = netip.AddrPortFrom(ip4(12), port(16))
						f.State = winState(u(row))
					} else {
						f.Local = netip.AddrPortFrom(ip4(0), port(4))
					}
				} else {
					f.Local = netip.AddrPortFrom(ipv6(row[:16], u(row[16:])), port(20))
					if proto == "TCP" {
						f.Peer = netip.AddrPortFrom(ipv6(row[24:40], u(row[40:])), port(44))
						f.State = winState(u(row[48:]))
					}
				}
				f.Local = normalize(f.Local)
				f.Peer = normalize(f.Peer)
				if id, wanted := tracked[f.PID]; wanted && proto == "TCP" {
					if stride != size {
						const windowsEpoch = 116444736000000000
						ticks := binary.LittleEndian.Uint64(row[size:])
						if ticks >= windowsEpoch {
							ms := int64((ticks - windowsEpoch) / 10000)
							if ms >= id.born && ms <= time.Now().UnixMilli() {
								f.CreatedMS = ms
							}
						}
					}
					if f.State == "established" {
						f.In, f.Out = counters(row, family == 23)
					}
				}
				s.Flows = append(s.Flows, f)
			}
		}
	}
	if len(tracked) > 0 {
		after, partialAfter := verifiedDesktopProcesses(frame)
		s.verifyProcesses(after)
		partial = partial || partialAfter
	}
	retained := owners(frame.roots, s.Processes)
	for _, r := range frame.roots {
		if o, ok := retained[r.PID]; !ok || o.account != r.Account || o.born != r.Born {
			s.Gaps = append(s.Gaps, rootProofGap)
			break
		}
	}
	if len(frame.roots) > 0 && (frame.partial || frame.candidates == nil) {
		s.Gaps = append(s.Gaps, helperListGap)
	}
	if partial && len(frame.roots) > 0 {
		s.Gaps = append(s.Gaps, helperProofGap)
	}
	s.Environment = proxyEnvironment()
	s.completeListeners = !s.CoreUnavailable
	return s
}
func winState(n uint32) string {
	states := []string{"unknown", "closed", "listen", "syn-sent", "syn-received", "established", "fin-wait-1", "fin-wait-2", "close-wait", "closing", "last-ack", "time-wait", "delete-tcb"}
	if int(n) < len(states) {
		return states[n]
	}
	return "unknown"
}
func proxyEnvironment() string {
	name, _ := syscall.UTF16PtrFromString(`Software\Microsoft\Windows\CurrentVersion\Internet Settings`)
	var key syscall.Handle
	result := "系统代理状态未知"
	if syscall.RegOpenKeyEx(syscall.HKEY_CURRENT_USER, name, 0, syscall.KEY_QUERY_VALUE, &key) == nil {
		defer syscall.RegCloseKey(key)
		read := func(name string) ([]byte, uint32) {
			n, _ := syscall.UTF16PtrFromString(name)
			var typ, size uint32
			size = 4096
			b := make([]byte, size)
			if syscall.RegQueryValueEx(key, n, nil, &typ, &b[0], &size) != nil {
				return nil, 0
			}
			return b[:size], typ
		}
		v, t := read("ProxyEnable")
		if t == syscall.REG_DWORD && len(v) >= 4 && binary.LittleEndian.Uint32(v) != 0 {
			result = "系统显式代理已启用"
		} else {
			result = "未见已启用的系统显式代理"
		}
		if pac, t := read("AutoConfigURL"); (t == syscall.REG_SZ || t == syscall.REG_EXPAND_SZ) && len(pac) > 2 {
			result += " · 有 PAC 配置"
		}
	}
	if adapters, err := net.Interfaces(); err == nil {
		for _, i := range adapters {
			n := strings.ToLower(i.Name)
			if i.Flags&net.FlagUp != 0 && (strings.Contains(n, "tun") || strings.Contains(n, "mihomo") || strings.Contains(n, "wireguard") || strings.Contains(n, "vpn")) {
				result += " · 发现疑似活动隧道接口"
				break
			}
		}
	}
	return result
}

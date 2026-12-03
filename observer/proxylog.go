package main

import (
	"bytes"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net/netip"
	"os"
	"path/filepath"
	"regexp"
	"runtime"
	"strconv"
	"strings"
	"time"
)

var msgPattern = regexp.MustCompile(`\[(TCP|UDP)\] ([^ (]+)(?:\(([^\r\n]*?)\))? --> (\S+).*? using (.+)$`)
var failedPattern = regexp.MustCompile(`\[(TCP|UDP)\] dial .+? ([^ (]+)(?:\(([^\r\n]*?)\))? --> (\S+) error:`)
var rulePattern = regexp.MustCompile(`(?i)\bmatch\s+([A-Za-z0-9-]+)`)
var datePattern = regexp.MustCompile(`\d{4}-\d\d-\d\d[T ]\d\d:\d\d:\d\d(?:\.\d+)?(?:Z|[+-]\d\d:\d\d)?`)

func logTime(text string) time.Time {
	stamp := datePattern.FindString(text)
	if t, e := time.Parse(time.RFC3339Nano, strings.Replace(stamp, " ", "T", 1)); e == nil {
		return t
	}
	if t, e := time.ParseInLocation("2006-01-02 15:04:05", strings.Replace(stamp, "T", " ", 1), time.Local); e == nil {
		return t
	}
	return time.Time{}
}
func serviceEndpoint(s string) (string, uint16, bool) {
	i := strings.LastIndexByte(s, ':')
	if i < 1 {
		return "", 0, false
	}
	h := strings.Trim(s[:i], "[]")
	n, e := strconv.ParseUint(s[i+1:], 10, 16)
	if e != nil || n == 0 || len(h) > 253 {
		return "", 0, false
	}
	if _, e := netip.ParseAddr(h); e != nil {
		for _, r := range h {
			if !(r >= 'A' && r <= 'Z' || r >= 'a' && r <= 'z' || r >= '0' && r <= '9' || r == '.' || r == '-') {
				return "", 0, false
			}
		}
	}
	return h, uint16(n), true
}
func parseLine(raw []byte) (evidence, bool) {
	var ev evidence
	if len(raw) > 8192 {
		return ev, false
	}
	line := string(raw)
	if strings.HasPrefix(line, "{") {
		var record struct{ Time, Payload, Msg string }
		if json.Unmarshal(raw, &record) != nil {
			return ev, false
		}
		ev.When = logTime(record.Time)
		line = record.Payload
		if line == "" {
			line = record.Msg
		}
	} else {
		ev.When = logTime(line)
		if _, tail, ok := strings.Cut(line, "msg="); ok {
			if msg, e := strconv.Unquote(strings.TrimSpace(tail)); e == nil {
				line = msg
			}
		}
	}
	hit := msgPattern.FindStringSubmatch(line)
	if hit == nil {
		failed := failedPattern.FindStringSubmatch(line)
		if failed == nil {
			return ev, false
		}
		hit = append(failed, "未知")
		ev.Failed = true
	}
	src, e := netip.ParseAddrPort(hit[2])
	if e != nil || src.Port() == 0 {
		return ev, false
	}
	process, _, _ := strings.Cut(hit[3], ", uid=")
	if process != "" && !strings.HasPrefix(process, "uid=") {
		path := strings.ReplaceAll(strings.ToLower(process), "\\", "/")
		switch path[strings.LastIndexByte(path, '/')+1:] {
		case "claude.exe", "claude", "claude helper", "claude helper (renderer)", "claude helper (gpu)", "claude helper (plugin)":
			ev.ProcessHint = true
		default:
			ev.OtherProcess = true
		}
	}
	host, port, ok := serviceEndpoint(hit[4])
	if !ok {
		return ev, false
	}
	chain := strings.TrimSpace(hit[5])
	node := chain
	if strings.HasSuffix(chain, "]") {
		if pos := strings.IndexByte(chain, '['); pos > 0 {
			node = chain[pos+1 : len(chain)-1]
		}
	}
	if !validLabel(node) {
		return ev, false
	}
	if match := rulePattern.FindStringSubmatch(line); len(match) > 1 {
		ev.Rule = safeRule(match[1])
	}
	ev.Local = normalize(src)
	ev.Proto = hit[1]
	ev.Host = host
	ev.Port = port
	ev.Node = node
	return ev, true
}

// Persist the recognized family only. Rule arguments may contain a private name or path.
func safeRule(s string) string {
	switch strings.ToUpper(s) {
	case "DOMAIN", "DOMAINSUFFIX", "DOMAIN-SUFFIX", "DOMAIN-KEYWORD", "DOMAINKEYWORD", "IP-CIDR", "IPCIDR", "IP-CIDR6", "GEOIP", "GEOSITE", "PROCESSNAME", "PROCESS-NAME", "MATCH", "RULESET", "RULE-SET":
		return strings.ToUpper(s)
	}
	return ""
}

// Plain conntrack event output from a user-identified final gateway.
// The reply destination is the source address as translated at that gateway.
var natEvent = regexp.MustCompile(`\[(UPDATE|DESTROY)\]\s+(tcp|udp)\s`)
var natTuple = regexp.MustCompile(`\bsrc=(\S+) dst=(\S+) sport=(\d+) dport=(\d+)\b`)
var epochStamp = regexp.MustCompile(`^\s*\[(\d{10})(?:\.(\d{1,9}))?\]`)

func parseGateway(raw []byte) (evidence, bool) {
	if len(raw) > 8192 {
		return evidence{}, false
	}
	line := string(raw)
	at := natEvent.FindStringSubmatchIndex(line)
	if at == nil || !strings.Contains(line[at[1]:], "[ASSURED]") {
		return evidence{}, false
	}
	proto := strings.ToUpper(line[at[4]:at[5]])
	if proto == "TCP" && !strings.Contains(line[at[1]:], " ESTABLISHED ") {
		return evidence{}, false
	}
	stamp := line[:at[0]]
	when := logTime(stamp)
	if match := epochStamp.FindStringSubmatch(stamp); match != nil {
		sec, _ := strconv.ParseInt(match[1], 10, 64)
		ns, _ := strconv.ParseInt(match[2]+strings.Repeat("0", 9-len(match[2])), 10, 64)
		when = time.Unix(sec, ns)
	}
	tuples := natTuple.FindAllStringSubmatch(line[at[1]:], 3)
	if when.IsZero() || len(tuples) != 2 {
		return evidence{}, false
	}
	a, b := tuples[0], tuples[1]
	local, remote := endpoint(a[1], a[3]), endpoint(a[2], a[4])
	replyFrom, replyTo := endpoint(b[1], b[3]), endpoint(b[2], b[4])
	if !local.IsValid() || !replyTo.IsValid() || !publicPeer(remote.Addr()) || replyFrom != remote || !publicPeer(replyTo.Addr()) || local.Addr().BitLen() != replyTo.Addr().BitLen() {
		return evidence{}, false
	}
	return evidence{Proto: proto, Local: local, Remote: remote, Egress: replyTo.Addr(), When: when}, true
}

var unsafePath = errors.New("请选择本机普通文件或目录")

func checkedLocal(path string) (os.FileInfo, error) {
	if !filepath.IsAbs(path) || filepath.Clean(path) != path {
		return nil, unsafePath
	}
	vol := filepath.VolumeName(path)
	if strings.HasPrefix(vol, "\\\\") || !localVolume(path) {
		return nil, unsafePath
	}
	return checkAncestors(path)
}
func checkAncestors(path string) (os.FileInfo, error) {
	// Check the existing ancestors before following any user-selected path.
	parent := filepath.Dir(path)
	if parent != path {
		if _, err := checkAncestors(parent); err != nil {
			return nil, err
		}
	}
	st, e := os.Lstat(path)
	if e != nil {
		return nil, e
	}
	if !safeObject(path, st) {
		return nil, unsafePath
	}
	return st, nil
}

// Reject known Claude data before opening a selected log. Scope directory names
// to actual account roots; a Clash log stored under an unrelated "Claude" folder
// is still a valid input. Recognize the transcript layout in relocated Code roots.
var transcriptPath = regexp.MustCompile(`(?i)(?:^|/)projects/[^/]+/(?:[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\.jsonl|[0-9a-f-]{36}/subagents/agent-[a-z0-9]+\.jsonl)$`)

func privateInput(path string) bool {
	path = strings.ToLower(filepath.ToSlash(path))
	if transcriptPath.MatchString(path) {
		return true
	}
	within := func(base string, elements ...string) bool {
		if base == "" || !filepath.IsAbs(base) {
			return false
		}
		root := strings.ToLower(filepath.ToSlash(filepath.Join(base, filepath.Join(elements...))))
		return path == root || strings.HasPrefix(path, root+"/")
	}
	home, _ := os.UserHomeDir()
	if within(home, ".claude") || within(home, "Library", "Logs", "Claude") {
		return true
	}
	config, _ := os.UserConfigDir()
	bases := []string{config}
	if runtime.GOOS == "windows" {
		if strings.Contains(strings.TrimPrefix(path, strings.ToLower(filepath.ToSlash(filepath.VolumeName(path)))), ":") {
			return true // NTFS alternate data streams
		}
		local, _ := os.UserCacheDir()
		if within(local, "Claude-Data", "claude_pzs8sxrjxfjjc") {
			return true
		}
		if local != "" {
			bases = append(bases, filepath.Join(local, "Packages", "Claude_pzs8sxrjxfjjc", "LocalCache", "Roaming"))
		}
	}
	for _, base := range bases {
		if within(base, "Claude") || within(base, "Claude-Second") {
			return true
		}
		for account := 3; account <= 10; account++ {
			if within(base, "Claude-Profile-"+fmt.Sprintf("%02d", account)) {
				return true
			}
		}
	}
	return false
}

func openInput(path string) (*os.File, error) {
	if privateInput(path) {
		return nil, unsafePath
	}
	info, err := checkedLocal(path)
	if err != nil {
		return nil, err
	}
	if info == nil || !info.Mode().IsRegular() {
		return nil, unsafePath
	}
	f, err := openSharedInput(path)
	if err != nil {
		return nil, err
	}
	actual, e := f.Stat()
	if e != nil || !actual.Mode().IsRegular() || !os.SameFile(info, actual) || !safeInputHandle(f, actual) {
		f.Close()
		return nil, unsafePath
	}
	return f, nil
}

type logTail struct {
	fileID    string
	truncated bool
	path      string
	file      *os.File
	pos       int64
	pending   []byte
	skip      bool
	anchor    []byte
}

func newTail(path string) (*logTail, error) {
	if path == "" {
		return &logTail{}, nil
	}
	ext := strings.ToLower(filepath.Ext(path))
	if ext != ".log" && ext != ".jsonl" {
		return nil, unsafePath
	}
	f, err := openInput(path)
	if err != nil {
		return nil, err
	}
	st, err := f.Stat()
	if err != nil {
		f.Close()
		return nil, err
	}
	t := &logTail{path: path, file: f, fileID: clashFileIdentity(f), pos: st.Size()}
	t.baseline(st.Size())
	return t, nil
}

// On rotation or truncation the new bytes may be a copy of an unrelated old
// log. Only subsequent appends are live evidence for this input.
func (t *logTail) baseline(size int64) {
	t.pos, t.pending, t.skip = size, nil, false
	if t.pos > 0 {
		var last [1]byte
		_, err := t.file.ReadAt(last[:], t.pos-1)
		t.skip = err != nil || last[0] != '\n'
	}
	t.remember()
}
func (t *logTail) remember() {
	start := max(int64(0), t.pos-32)
	b := make([]byte, t.pos-start)
	if len(b) > 0 {
		_, _ = t.file.ReadAt(b, start)
	}
	t.anchor = b
}
func (t *logTail) close() {
	if t != nil && t.file != nil {
		t.file.Close()
		t.file = nil
	}
}
func (t *logTail) read(parse func([]byte) (evidence, bool)) ([]evidence, string) {
	if t == nil || t.path == "" {
		return nil, ""
	}
	t.truncated = false
	info, err := checkedLocal(t.path)
	if err != nil {
		return nil, "代理日志不可读"
	}
	old, err := t.file.Stat()
	if err != nil {
		return nil, "代理日志不可读"
	}
	gap := ""
	if !os.SameFile(info, old) {
		next, err := openInput(t.path)
		if err != nil {
			return nil, "代理日志轮换后不可读"
		}
		t.file.Close()
		t.file = next
		t.fileID = clashFileIdentity(next)
		st, err := next.Stat()
		if err != nil {
			return nil, "代理日志轮换后不可读"
		}
		t.baseline(st.Size())
		return nil, "代理日志已轮换，交接时段可能不完整"
	}
	changed := info.Size() < t.pos
	if len(t.anchor) > 0 && !changed {
		b := make([]byte, len(t.anchor))
		_, err = t.file.ReadAt(b, t.pos-int64(len(b)))
		changed = err != nil || !bytes.Equal(b, t.anchor)
	}
	if changed {
		t.truncated = true
		t.baseline(info.Size())
		return nil, "代理日志已截断，交接时段可能不完整"
	}
	if info.Size()-t.pos > 256<<10 {
		t.pos = info.Size() - (256 << 10)
		t.pending = nil
		t.skip = true
		gap = "代理日志增长超过单次读取上限"
	}
	n := min(max(int64(0), info.Size()-t.pos), int64(256<<10))
	if n == 0 {
		return nil, gap
	}
	buf := make([]byte, n)
	count, er := t.file.ReadAt(buf, t.pos)
	if er != nil && er != io.EOF {
		return nil, "代理日志读取中断"
	}
	t.pos += int64(count)
	t.remember()
	buf = append(t.pending, buf[:count]...)
	t.pending = nil
	var rows []evidence
	for {
		i := bytes.IndexByte(buf, '\n')
		if i < 0 {
			break
		}
		offset := t.pos - int64(len(buf))
		part := bytes.TrimSuffix(buf[:i], []byte("\r"))
		buf = buf[i+1:]
		if t.skip {
			t.skip = false
			continue
		}
		if r, ok := parse(part); ok {
			if r.When.IsZero() {
				gap = "日志记录缺少时间，路径无法核实"
			} else {
				r.FileID, r.Offset = t.fileID, offset
				rows = append(rows, r)
			}
		}
	}
	if len(buf) <= 8192 {
		t.pending = bytes.Clone(buf)
	} else {
		t.skip = true
	}
	return rows, gap
}

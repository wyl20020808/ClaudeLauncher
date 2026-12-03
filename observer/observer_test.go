package main

import (
	"bytes"
	"encoding/binary"
	"fmt"
	"net/netip"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

var instant = time.Date(2026, 11, 28, 4, 0, 0, 0, time.UTC)
var appImage = "/Applications/Claude.app/Contents/MacOS/Claude"
var helperPath = "/Applications/Claude.app/Contents/Frameworks/Claude Helper.app/Contents/MacOS/Claude Helper"

func address(s string) netip.AddrPort { return netip.MustParseAddrPort(s) }
func point(n uint64) *uint64          { return &n }
func localTemp(t *testing.T) string {
	t.Helper()
	path, err := filepath.EvalSymlinks(t.TempDir())
	if err != nil {
		t.Fatal(err)
	}
	return path
}
func fixture() ([]rootProcess, snapshot) {
	born := instant.Add(-time.Minute).UnixMilli()
	roots := []rootProcess{{1, 101, born, appImage}, {2, 201, born, appImage}}
	s := snapshot{Processes: map[int]processInfo{101: {1, born, appImage}, 102: {101, born + 10, helperPath}, 201: {1, born, appImage}, 202: {201, born + 20, helperPath}}, Flows: []flow{
		{PID: 102, Proto: "TCP", State: "established", Local: address("127.0.0.1:51001"), Peer: address("127.0.0.1:7890")},
		{PID: 202, Proto: "TCP", State: "established", Local: address("10.1.0.2:51002"), Peer: address("93.184.216.34:443")},
	}}
	return roots, s
}
func count(rows []entry, account int, kind string) int {
	n := 0
	for _, r := range rows {
		if r.Account == account && r.Kind == kind {
			n++
		}
	}
	return n
}
func logFact(t *testing.T, when time.Time, src, node string) evidence {
	t.Helper()
	str := fmt.Sprintf("time=%q level=info msg=%q", when.Format(time.RFC3339Nano), "[TCP] "+src+"(Claude Helper, uid=501) --> claude.ai:443 match DomainSuffix(claude.ai) using Group["+node+"]")
	v, ok := parseLine([]byte(str))
	if !ok {
		t.Fatalf("not parsed: %s", str)
	}
	return v
}
func TestTwoAccountsAndEvidence(t *testing.T) {
	roots, s := fixture()
	s.Flows[1].State = "syn-sent" // independent observation of this side initiating TCP
	c := freshEngine()
	p, e := parsePolicy("01=Node A\n02=Node B", "127.0.0.1:7890")
	if e != nil {
		t.Fatal(e)
	}
	rows := c.sample(instant, roots, s, []evidence{logFact(t, instant, "127.0.0.1:51001", "Node A")}, p)
	if count(rows, 1, "已走指定代理") != 1 || count(rows, 2, "跳过指定显式入口") != 1 || count(rows, 1, "跳过指定显式入口") != 0 {
		t.Fatal(rows)
	}
	n := instant.Add(time.Second)
	rows = c.sample(n, roots, s, []evidence{logFact(t, n, "127.0.0.1:51001", "DIRECT")}, p)
	if count(rows, 1, "代理规则选择直连") != 1 || count(rows, 2, "代理规则选择直连") != 0 {
		t.Fatal(rows)
	}
	n = n.Add(time.Second)
	rows = c.sample(n, roots, s, []evidence{logFact(t, n, "127.0.0.1:51001", "Node A")}, p)
	if count(rows, 1, "已走指定代理") != 1 {
		t.Fatal(rows)
	}
	// The end of an existing local connection is not proof of a new direct connection.
	s.Flows = nil
	rows = c.sample(n.Add(time.Second), roots, s, nil, p)
	if len(rows) != 2 || count(rows, 1, "连接不再可见") != 1 || count(rows, 2, "连接不再可见") != 1 {
		t.Fatal(rows)
	}
	s.Gaps = []string{"系统采集不可用"}
	rows = c.sample(n.Add(time.Minute), roots, s, nil, p)
	if count(rows, 0, "监测覆盖不足") != 1 || count(rows, 0, "监测空档") != 1 {
		t.Fatal(rows)
	}
}
func TestAmbiguityAgeAndCounters(t *testing.T) {
	roots, s := fixture()
	p, _ := parsePolicy("Node A", "")
	fact := logFact(t, instant, "127.0.0.1:51001", "Node A")
	roots[0].Born--
	r := freshEngine().sample(instant, roots, s, []evidence{fact}, p)
	if count(r, 1, "已走指定代理") != 0 || count(r, 0, "账号未知") != 0 {
		t.Fatal(r)
	}
	roots, s = fixture()
	s.Flows = append(s.Flows, s.Flows[0])
	r = freshEngine().sample(instant, roots, s, []evidence{fact}, p)
	if count(r, 1, "已走指定代理") != 0 {
		t.Fatal(r)
	}
	roots, s = fixture()
	s.Flows[0].In = point(100)
	s.Flows[0].Out = point(10)
	c := freshEngine()
	r = c.sample(instant.Add(time.Minute), roots, s, []evidence{fact}, p)
	if count(r, 1, "已走指定代理") != 0 {
		t.Fatal(r)
	}
	s.Flows[0].In = point(250)
	s.Flows[0].Out = point(20)
	r = c.sample(instant.Add(time.Minute+time.Second), roots, s, nil, p)
	if len(r) != 1 || r[0].Kind != "流量增量" || *r[0].In != 150 || *r[0].Out != 10 {
		t.Fatal(r)
	}
	fact.Node = "REJECT"
	r = freshEngine().sample(instant, roots, s, []evidence{fact}, p)
	if count(r, 1, "代理拒绝连接") != 1 {
		t.Fatal(r)
	}
	if _, err := parsePolicy("01=Alice\n01=Bob", ""); err == nil {
		t.Fatal("duplicate rules accepted")
	}
}
func TestLocalForwardingSignal(t *testing.T) {
	roots, s := fixture()
	addr := address("10.1.0.2:7000")
	listening := flow{PID: 102, Proto: "TCP", Local: addr, State: "listen"}
	in := flow{PID: 102, Proto: "TCP", Local: addr, Peer: address("10.1.0.8:50001"), State: "established"}
	first := s.Flows[0]
	first.PID = 102
	second := first
	second.Local = address("127.0.0.1:51003")
	facts := []evidence{logFact(t, instant, first.Local.String(), "Node"), logFact(t, instant, second.Local.String(), "Node")}
	for _, test := range []struct {
		extra  []flow
		expect int
	}{{[]flow{listening}, 0}, {[]flow{in}, 0}, {[]flow{listening, in}, 1}} {
		s.Flows = append([]flow{first, second}, test.extra...)
		r := freshEngine().sample(instant, roots, s, facts, policy{})
		if count(r, 1, "疑似本机转发") != test.expect {
			t.Fatalf("%v", r)
		}
	}
	s.Flows = []flow{first, second, listening, in}
	if rows := freshEngine().sample(instant, nil, s, facts, policy{}); len(rows) != 0 {
		t.Fatal("unowned service activity recorded", rows)
	}
	failed := append([]evidence(nil), facts...)
	failed[0].Failed = true
	if rows := freshEngine().sample(instant, roots, s, failed, policy{}); count(rows, 1, "疑似本机转发") != 0 {
		t.Fatal("failed outbound counted as relayed", rows)
	}
	s.Flows[3].Peer = address("10.1.0.2:50001")
	if rows := freshEngine().sample(instant, roots, s, facts, policy{}); count(rows, 1, "疑似本机转发") != 0 {
		t.Fatal("local client mistaken for another device", rows)
	}
}
func TestAppleTextAndSecretFiltering(t *testing.T) {
	text := " 102 101 Sat Nov 28 04:00:00 2026 " + helperPath + "\n"
	p := psTable(text)
	if p[102].born != instant.UnixMilli() || p[102].image != helperPath {
		t.Fatal(p)
	}
	raw := "time,,interface,state,bytes_in,bytes_out,\n04:00:00,Claude.101,,,123,12,\n04:00:00, tcp4 127.0.0.1:51001<->127.0.0.1:7890,lo0,Established,123,12,\n"
	rows, ok := nettopRows(raw)
	if !ok || len(rows) != 1 || rows[0].PID != 101 || *rows[0].In != 123 || rows[0].Interface != "lo0" {
		t.Fatal(rows)
	}
	raw = ",interface,state,bytes_in,bytes_out,\nClaude.101,,,123,12,\n tcp4 127.0.0.1:51001<->127.0.0.1:7890,lo0,Established,123,12,\n"
	rows, ok = nettopRows(raw)
	if !ok || len(rows) != 1 || rows[0].PID != 101 || rows[0].Interface != "lo0" {
		t.Fatal(rows)
	}
	rows = lsofRows("p101\nf14\nPTCP\nn[::1]:51001->[::1]:7890\nTST=ESTABLISHED\n")
	if len(rows) != 1 || rows[0].Peer != address("[::1]:7890") {
		t.Fatal(rows)
	}
	if _, ok := parseLine([]byte("[TCP] 127.0.0.1:51001 --> claude.ai/secret?token=value:443 using A")); ok {
		t.Fatal("URL with secrets accepted")
	}
	if _, ok := parseLine([]byte("[TCP] 127.0.0.1:51001 --> claude.ai:443 using http://secret@host")); ok {
		t.Fatal("credential-bearing node accepted")
	}
	if _, ok := parseLine([]byte("2026-11-28T04:00:00Z [TCP] dial US (match Domain/a) 127.0.0.1:51001 --> claude.ai:443 error: refused")); !ok {
		t.Fatal("genuine failure not parsed")
	}
}
func TestDarwinHandshakeAndListenerFamily(t *testing.T) {
	for _, tc := range []struct{ nettop, lsof, want string }{
		{"SynSent", "SYN_SENT", "syn-sent"}, {"SynReceived", "SYN_RCVD", "syn-received"},
	} {
		raw := ",interface,state,bytes_in,bytes_out,\nClaude.101,,,,,\n tcp4 127.0.0.1:51001<->127.0.0.1:7890,lo0," + tc.nettop + ",0,0,\n"
		rows, _ := nettopRows(raw)
		fallback := lsofRows("p101\nf3\ntIPv4\nPTCP\nn127.0.0.1:51001->127.0.0.1:7890\nTST=" + tc.lsof + "\n")
		if len(rows) != 1 || rows[0].State != tc.want || len(fallback) != 1 || fallback[0].State != tc.want {
			t.Errorf("%s / %s: %v, %v", tc.nettop, tc.lsof, rows, fallback)
		}
	}
	for _, tc := range []struct{ family, v4, v6 string }{
		{"tIPv6\n", listenerUnknown, listenerPresent}, {"tIPv4\n", listenerPresent, listenerUnknown},
		{"", listenerUnknown, listenerUnknown},
	} {
		s := snapshot{Flows: lsofRows("p101\nf3\n" + tc.family + "PTCP\nn*:7890\nTST=LISTEN\n")}
		if listenerState(s, address("127.0.0.1:7890")) != tc.v4 || listenerState(s, address("[::1]:7890")) != tc.v6 {
			t.Errorf("lsof wildcard family %q: %v", tc.family, s.Flows)
		}
	}
}

func ngBlock(typ uint32, body []byte) []byte {
	for len(body)%4 != 0 {
		body = append(body, 0)
	}
	b := make([]byte, len(body)+12)
	binary.LittleEndian.PutUint32(b, typ)
	binary.LittleEndian.PutUint32(b[4:], uint32(len(b)))
	copy(b[8:], body)
	binary.LittleEndian.PutUint32(b[len(b)-4:], uint32(len(b)))
	return b
}
func ngStart() []byte {
	section := make([]byte, 16)
	binary.LittleEndian.PutUint32(section, 0x1a2b3c4d)
	section[4] = 1
	iface := []byte{1, 0, 0, 0, 255, 255, 0, 0, 2, 0, 3, 0, 'e', 'n', '0', 0, 0, 0, 0, 0}
	return append(ngBlock(0x0a0d0d0a, section), ngBlock(1, iface)...)
}
func udpFrame(when time.Time) []byte {
	b := make([]byte, 14+40+8+8)
	b[12] = 0x86
	b[13] = 0xdd
	b[14] = 0x60
	b[19] = 16
	b[20] = 17
	b[21] = 64
	src := netip.MustParseAddr("2001:db8::2").As16()
	dst := netip.MustParseAddr("2606:4700::1111").As16()
	copy(b[22:38], src[:])
	copy(b[38:54], dst[:])
	binary.BigEndian.PutUint16(b[54:], 51004)
	binary.BigEndian.PutUint16(b[56:], 443)
	b[59] = 16
	copy(b[62:], "PASSWORD")
	meta := make([]byte, 20)
	t := uint64(when.UnixMicro())
	binary.LittleEndian.PutUint32(meta[4:], uint32(t>>32))
	binary.LittleEndian.PutUint32(meta[8:], uint32(t))
	binary.LittleEndian.PutUint32(meta[12:], uint32(len(b)))
	binary.LittleEndian.PutUint32(meta[16:], uint32(len(b)))
	return ngBlock(6, append(meta, b...))
}
func TestPassiveIPv6UDP(t *testing.T) {
	path := filepath.Join(localTemp(t), "interface.pcapng")
	os.WriteFile(path, ngStart(), 0600)
	trace, e := newTrace(path, "en0")
	if e != nil {
		t.Fatal(e)
	}
	defer trace.close()
	file, _ := os.OpenFile(path, os.O_APPEND|os.O_WRONLY, 0)
	file.Write(udpFrame(instant))
	file.Close()
	packets, gap := trace.read()
	if gap != "" || len(packets) != 1 {
		t.Fatal(packets, gap)
	}
	roots, s := fixture()
	s.Packets = packets
	s.Flows = append(s.Flows, flow{PID: 202, Proto: "UDP", Local: address("[::]:51004"), State: "bound"})
	rows := freshEngine().sample(instant, roots, s, nil, policy{})
	if count(rows, 2, "指定网卡已观察到外发") != 1 || strings.Contains(fmt.Sprint(rows), "PASSWORD") {
		t.Fatal(rows)
	}
	conflict := s.Flows[len(s.Flows)-1]
	conflict.PID = 333
	s.Flows = append(s.Flows, conflict)
	if count(freshEngine().sample(instant, roots, s, nil, policy{}), 2, "指定网卡已观察到外发") != 0 {
		t.Fatal("ambiguous UDP binding attributed")
	}
}
func TestFinalGatewayAndPortReuse(t *testing.T) {
	roots, s := fixture()
	clock := time.Now().UTC().Truncate(time.Second)
	for i := range roots {
		roots[i].Born += clock.Sub(instant).Milliseconds()
	}
	for pid, p := range s.Processes {
		p.born += clock.Sub(instant).Milliseconds()
		s.Processes[pid] = p
	}
	event := fmt.Sprintf("[%d.123456] [UPDATE] tcp 6 432000 ESTABLISHED src=10.1.0.2 dst=93.184.216.34 sport=51002 dport=443 src=93.184.216.34 dst=8.8.4.4 sport=443 dport=63245 [ASSURED] mark=0", clock.Unix())
	nat, ok := parseGateway([]byte(event))
	if !ok || nat.Egress.String() != "8.8.4.4" {
		t.Fatal(nat)
	}
	readAt := clock.Add(time.Second)
	e := freshEngine()
	e.sample(clock, roots, s, nil, policy{})
	rows := e.sample(readAt, roots, s, []evidence{nat}, policy{})
	if count(rows, 2, "末跳记录匹配公网源地址") != 1 {
		t.Fatal(rows)
	}
	j, err := openJournal(localTemp(t), true)
	if err != nil {
		t.Fatal(err)
	}
	defer j.close()
	for _, r := range rows {
		if err = j.append(r); err != nil {
			t.Fatal(err)
		}
	}
	report, err := j.report(2, 1, readAt.Add(time.Second))
	if err != nil || !strings.Contains(report, "公网源地址已打码") || strings.Contains(report, "8.8.4.4") {
		t.Fatal(report, err)
	}
	for _, invalid := range []string{
		strings.Replace(event, "dst=8.8.4.4", "dst=10.1.0.1", 1),
		strings.Replace(event, "src=93.184.216.34", "src=8.8.8.8", 1),
		strings.Replace(event, "[ASSURED]", "[UNREPLIED]", 1),
	} {
		if _, ok := parseGateway([]byte(invalid)); ok {
			t.Fatal("invalid last-hop evidence")
		}
	}
	s.Flows[1].PID = 102
	if rows := e.sample(readAt.Add(time.Second), roots, s, []evidence{nat}, policy{}); count(rows, 1, "末跳记录匹配公网源地址") != 0 {
		t.Fatal("reused source attributed", rows)
	}
	s.Flows[1].Local = address("127.0.0.1:51002")
	if rows := freshEngine().sample(readAt, roots, s, []evidence{nat}, policy{}); count(rows, 1, "末跳记录匹配公网源地址") != 0 {
		t.Fatal("proxy ingress mistaken for NAT uplink")
	}
}
func TestLocalResetNeedsPendingConnection(t *testing.T) {
	roots, s := fixture()
	p, _ := parsePolicy("", "127.0.0.1:7890")
	f := s.Flows[0]
	reset := wirePacket{when: instant, proto: "TCP", src: f.Peer, dst: f.Local, state: "TCP RST/ACK", iface: "lo0"}
	s.Packets = []wirePacket{reset}
	if rows := freshEngine().sample(instant, roots, s, nil, p); count(rows, 1, "本机代理入口拒绝连接") != 0 {
		t.Fatal("reset of an established socket called a refusal")
	}
	e := freshEngine()
	s.Packets = nil
	s.Flows[0].State = "syn-sent"
	e.sample(instant.Add(-time.Second), roots, s, nil, p)
	s.Flows = s.Flows[1:]
	s.Packets = []wirePacket{reset}
	rows := e.sample(instant, roots, s, nil, p)
	if count(rows, 1, "本机代理入口拒绝连接") != 1 || count(rows, 1, "跳过指定显式入口") != 0 {
		t.Fatal(rows)
	}
}
func TestMonitoringStartAndQuotaBoundaries(t *testing.T) {
	roots, s := fixture()
	e := freshEngine()
	e.started = instant
	proxy := logFact(t, instant.Add(-time.Millisecond), s.Flows[0].Local.String(), "A")
	if rows := e.sample(instant.Add(time.Second), roots, s, []evidence{proxy}, policy{}); count(rows, 1, "已观察到代理出站") != 0 {
		t.Fatal("accepted evidence predating consent", rows)
	}
	var replies []reply
	c := controller{base: localTemp(t), output: func(r reply) { replies = append(replies, r) }}
	c.handle(command{Op: "start"})
	if c.journal == nil {
		t.Fatal("journal unavailable")
	}
	c.journal.session = sessionLimit
	c.stop()
	last := replies[len(replies)-1]
	if c.journal != nil || last.Type != "stopped" || !strings.Contains(last.Text, "写入中断") {
		t.Fatal(replies)
	}
}
func TestJournalOnlyAndReport(t *testing.T) {
	base := localTemp(t)
	sentinel := filepath.Join(base, "unrelated.txt")
	os.WriteFile(sentinel, []byte("untouched"), 0600)
	proxy := filepath.Join(base, "core.log")
	old := "time=2026-11-27T04:00:00Z [TCP] 127.0.0.1:51001 --> claude.ai:443 using OLD\n"
	os.WriteFile(proxy, []byte(old), 0600)
	roots, s := fixture()
	shift := time.Since(instant).Milliseconds()
	for i := range roots {
		roots[i].Born += shift
	}
	for pid, p := range s.Processes {
		p.born += shift
		s.Processes[pid] = p
	}
	var replies []reply
	c := controller{base: base, output: func(r reply) { replies = append(replies, r) }, collect: func(rootInventory) snapshot { return s }}
	c.handle(command{Op: "preview", Hours: 24})
	c.tick()
	if _, err := os.Stat(filepath.Join(base, "Claude Master")); !os.IsNotExist(err) {
		t.Fatal("preview created storage")
	}
	c.handle(command{Op: "start", Log: proxy})
	if c.journal == nil {
		t.Fatalf("failed to start: %+v", replies)
	}
	truth := true
	c.handle(command{Op: "roots", Roots: roots, Healthy: &truth})
	c.tick() // socket observed before the independent proxy event
	now := time.Now().UTC()
	line := fmt.Sprintf("%s [TCP] 127.0.0.1:51001 --> claude.ai:443 using SecretNode\n", now.Format(time.RFC3339Nano))
	log, _ := os.OpenFile(proxy, os.O_WRONLY|os.O_APPEND, 0)
	log.WriteString(line)
	log.Close()
	c.tick()
	c.handle(command{Op: "mark", Account: 1})
	c.stop()
	c.handle(command{Op: "preview", Account: 1, Hours: 24})
	if !strings.Contains(c.preview, "收到停用通知") || !strings.Contains(c.preview, "节点已打码") || strings.Contains(c.preview, "SecretNode") || strings.Contains(c.preview, "claude.ai") {
		t.Fatalf("%s %+v", c.preview, replies)
	}
	c.handle(command{Op: "export", Account: 1, Hours: 24})
	dir := filepath.Join(base, "Claude Master", "Network Records")
	all, _ := os.ReadDir(dir)
	if len(all) != 2 {
		t.Fatal(all, replies)
	}
	for _, x := range all {
		data, _ := os.ReadFile(filepath.Join(dir, x.Name()))
		if strings.HasPrefix(x.Name(), "report-") && string(data) != c.preview {
			t.Fatal("export differs from preview")
		}
	}
	raw, _ := os.ReadFile(proxy)
	guard, _ := os.ReadFile(sentinel)
	if string(raw) != old+line || !bytes.Equal(guard, []byte("untouched")) {
		t.Fatal("source modified")
	}
	if _, err := newTail(sentinel); err == nil {
		t.Fatal("unexpected input extension")
	}
}

func TestLayerFailureReasonsRedactExternalText(t *testing.T) {
	facts := []string{rootProofGap, helperProofGap, helperListGap, "末跳日志记录缺少时间，路径无法核实", "代理日志已轮换，交接时段可能不完整", "网卡证据存在采集积压"}
	filtered := append(append([]string(nil), facts...), "代理日志不可读 /private/fixture")
	row := entry{Kind: "监测覆盖不足", Source: strings.Join(filtered, " · ")}
	if got := row.reportSource(); got != strings.Join(facts, " · ") {
		t.Fatalf("layer causes exported incorrectly: %q", got)
	}
}

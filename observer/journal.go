package main

import (
	"bufio"
	"crypto/rand"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"os"
	"path/filepath"
	"runtime"
	"sort"
	"strings"
	"time"
)

const journalLimit = 64 << 20
const sessionLimit = 8 << 20

type journal struct {
	dir           *os.Root
	path          string
	file          *os.File
	used, session int64
}

func storageBase() (string, error) {
	if runtime.GOOS == "windows" {
		return os.UserCacheDir()
	}
	return os.UserConfigDir()
}
func recordDirectory(base string, create bool) (*journal, error) {
	baseInfo, err := checkedLocal(base)
	if err != nil {
		return nil, err
	}
	root, err := os.OpenRoot(base)
	if err != nil {
		return nil, err
	}
	actual, err := root.Stat(".")
	if err != nil || !os.SameFile(baseInfo, actual) {
		root.Close()
		return nil, unsafePath
	}
	for _, part := range []string{"Claude Master", "Network Records"} {
		info, err := root.Lstat(part)
		if errors.Is(err, os.ErrNotExist) && create {
			err = root.Mkdir(part, 0700)
			if err == nil || errors.Is(err, os.ErrExist) {
				info, err = root.Lstat(part)
			}
		}
		if err != nil {
			root.Close()
			return nil, err
		}
		if !info.IsDir() || !safeObject(part, info) {
			root.Close()
			return nil, unsafePath
		}
		next, e := root.OpenRoot(part)
		root.Close()
		if e != nil {
			return nil, e
		}
		opened, e := next.Stat(".")
		if e != nil || !os.SameFile(opened, info) {
			next.Close()
			return nil, unsafePath
		}
		root = next
	}
	return &journal{dir: root, path: filepath.Join(base, "Claude Master", "Network Records")}, nil
}
func openJournal(base string, create bool) (*journal, error) {
	j, err := recordDirectory(base, create)
	if err != nil {
		return nil, err
	}
	if create {
		entries, err := j.entries()
		if err != nil {
			j.close()
			return nil, err
		}
		for _, s := range entries {
			j.used += s.Size()
		}
		if j.used >= journalLimit {
			j.close()
			return nil, errors.New("记录目录已达到上限")
		}
		j.file, _, err = j.newFile("session-", ".jsonl")
		if err != nil {
			j.close()
			return nil, err
		}
	}
	return j, nil
}
func (j *journal) newFile(prefix, suffix string) (*os.File, string, error) {
	var id [12]byte
	if _, err := rand.Read(id[:]); err != nil {
		return nil, "", err
	}
	name := prefix + time.Now().UTC().Format("20060102T150405Z") + "-" + hex.EncodeToString(id[:]) + suffix
	f, err := j.dir.OpenFile(name, os.O_WRONLY|os.O_CREATE|os.O_EXCL, 0600)
	return f, name, err
}
func (j *journal) entries() ([]os.FileInfo, error) {
	d, e := j.dir.Open(".")
	if e != nil {
		return nil, e
	}
	defer d.Close()
	var result []os.FileInfo
	for {
		chunk, err := d.ReadDir(128)
		for _, v := range chunk {
			name := v.Name()
			if !(strings.HasPrefix(name, "session-") && strings.HasSuffix(name, ".jsonl") || strings.HasPrefix(name, "report-") && strings.HasSuffix(name, ".txt")) {
				continue
			}
			i, e := j.dir.Lstat(name)
			if e != nil || !i.Mode().IsRegular() || !safeObject(name, i) {
				continue
			}
			result = append(result, i)
			if len(result) > 4096 {
				return nil, capacityError
			}
		}
		if err == io.EOF {
			break
		}
		if err != nil {
			return nil, err
		}
	}
	sort.Slice(result, func(i, k int) bool { return result[i].Name() < result[k].Name() })
	return result, nil
}
func (j *journal) close() {
	if j != nil {
		if j.file != nil {
			j.file.Close()
		}
		if j.dir != nil {
			j.dir.Close()
		}
	}
}
func (j *journal) append(r entry) error {
	b, err := json.Marshal(r)
	if err != nil {
		return err
	}
	b = append(b, '\n')
	if j.session+int64(len(b)) > sessionLimit || j.used+int64(len(b)) > journalLimit {
		return errors.New("本机记录容量已满")
	}
	n, err := j.file.Write(b)
	j.session += int64(n)
	j.used += int64(n)
	if err != nil {
		return err
	}
	if n != len(b) {
		return io.ErrShortWrite
	}
	return nil
}

const rootProofGap = "系统快照未复核到部分主进程，可能已退出、身份变化或权限不足"
const helperListGap = "宿主的桌面子进程候选清单不完整，其连接可能遗漏"
const helperProofGap = "部分桌面子进程的映像、创建时间或父链未通过系统复核，其连接归属未知"

func (r entry) text(mask bool) string {
	a := "系统"
	if r.Account > 0 {
		a = fmt.Sprintf("账号 %02d", r.Account)
	} else if r.Kind == "账号未知" || r.Kind == "疑似本机转发" {
		a = "账号未知"
	}
	parts := []string{r.Time.Local().Format("2006-01-02 15:04:05"), a, r.Kind}
	if r.ActionNo > 0 {
		parts = append(parts, fmt.Sprintf("操作 %d", r.ActionNo))
	}
	if r.Kind == launchKinds["returned"] && r.ReturnedPID > 0 && r.ReturnedBorn > 0 {
		parts = append(parts, fmt.Sprintf("调用回执 PID %d · 创建 %s；归属待核实", r.ReturnedPID, stamp(r.ReturnedBorn)))
	}
	if point := entryPoints[r.EntryPoint]; point != "" {
		parts = append(parts, point)
	}
	if r.Kind == "观察到运行实例" && r.BornMS > 0 && r.BornMS <= r.Time.UnixMilli() {
		parts = append(parts, "进程启动于 "+time.UnixMilli(r.BornMS).Local().Format("2006-01-02 15:04:05"))
	}
	if r.Protocol != "" {
		parts = append(parts, r.Protocol)
	}
	switch r.Direction {
	case "入站", "出站", "未知":
		parts = append(parts, "方向"+r.Direction)
	}
	if r.State != "" {
		switch r.State {
		case "closed", "listen", "syn-sent", "syn-received", "established", "fin-wait-1", "fin-wait-2", "close-wait", "closing", "last-ack", "time-wait", "delete-tcb", "observed", "bound":
			parts = append(parts, "套接字状态 "+r.State)
		default:
			parts = append(parts, "套接字状态未知")
		}
	}
	if rule := safeRule(r.Rule); rule != "" {
		parts = append(parts, "规则类型 "+rule)
	}
	if r.RouteChanged {
		parts = append(parts, "同一套接字的代理决策发生变化")
	}
	if r.USMatch != "" {
		if fact := startupFact(r); fact != "" {
			parts = append(parts, fact)
		}
	}
	if r.Endpoint != "" {
		if mask {
			parts = append(parts, "目标已打码")
		} else {
			parts = append(parts, r.Endpoint)
		}
	}
	if r.Node != "" {
		if mask {
			if r.NodeNo > 0 {
				parts = append(parts, fmt.Sprintf("节点已打码（本报告节点 #%d）", r.NodeNo))
			} else {
				parts = append(parts, "节点已打码")
			}
		} else {
			parts = append(parts, "节点 "+r.Node)
		}
	}
	if r.Egress != "" {
		if mask {
			parts = append(parts, "公网源地址已打码")
		} else {
			parts = append(parts, "末跳公网源地址 "+r.Egress)
		}
	}
	if r.In != nil {
		parts = append(parts, fmt.Sprintf("接收 %d B", *r.In))
	}
	if r.Out != nil {
		parts = append(parts, fmt.Sprintf("发送 %d B", *r.Out))
	}
	if mask {
		if source := r.reportSource(); source != "" {
			parts = append(parts, source)
		}
	} else if r.Source != "" {
		parts = append(parts, r.Source)
	}
	return strings.Join(parts, " · ")
}

// Accept only fixed collector diagnostics. Journal text and user-given
// paths must never reach an export as a side effect of a coverage error.
func logReadGap(s string) bool {
	if s == "日志记录缺少时间，路径无法核实" {
		return true
	}
	for _, prefix := range []string{"代理日志", "末跳日志"} {
		suffix, found := strings.CutPrefix(s, prefix)
		if found {
			switch suffix {
			case "不可读", "轮换后不可读", "已轮换，交接时段可能不完整", "已截断，交接时段可能不完整", "增长超过单次读取上限", "读取中断", "记录缺少时间，路径无法核实":
				return true
			}
		}
	}
	return false
}

func (r entry) reportSource() string {
	switch r.Kind {
	case ingressKind:
		switch r.Source {
		case ingressPresent, ingressAbsent, ingressAppeared, ingressLost:
			return r.Source
		}
	case "Master 发起过请求，创建来源未知":
		return "系统回调返回此账号的主进程；创建动作与该请求之间缺少独立证据"
	case "停止记录":
		for _, reason := range []string{"pause", "disabled", "close", "quit", ""} {
			if r.Source == stopExplanation(reason) {
				return r.Source
			}
		}
	case "Clash 日志读取有缺口":
		if logReadGap(r.Source) {
			return r.Source
		}
	case "监测时钟回拨":
		return "系统时间早于前一样本，重叠区间不计时"
	case "环境状态":
		var facts []string
		for _, s := range strings.Split(r.Source, " · ") {
			switch s {
			case "系统代理状态未知", "系统显式代理已启用", "未见已启用的系统显式代理", "有 PAC 配置", "发现疑似活动隧道接口":
				facts = append(facts, s)
			}
		}
		return strings.Join(facts, " · ")
	case "已走指定代理", "已观察到代理出站", "代理规则选择直连", "与预期节点不同", "代理连接失败", "代理拒绝连接":
		return "本地代理日志与系统端点匹配"
	case "本机代理入口拒绝连接":
		return "TCP 建连中，收到入口复位"
	case "末跳记录匹配公网源地址":
		return "本机连接与用户指定末跳的双向记录匹配"
	case "指定网卡已观察到外发":
		return "用户指定接口的包头与本机套接字匹配"
	case "跳过指定显式入口":
		return "系统连接表，外层隧道路径未知"
	case "连接指定本机代理入口", "对端为指定本机代理入口", "本机连接，上游未知":
		return "系统连接表，上游路径未知"
	case "疑似本机转发":
		return "同一进程的监听端口可见远端连接，同时有多条关联出站，也可能来自独立任务；来向与实际转发未知"
	case "外联路径待核验", "入站连接", "本地端点，目的地未知", "流量增量":
		return "本机系统套接字快照"
	case "收到停用通知":
		return "用户手动标记"
	case "监测空档":
		if raw, ok := strings.CutPrefix(r.Source, "两次采样间隔 "); ok {
			if gap, err := time.ParseDuration(raw); err == nil && gap > 0 {
				return "两次采样间隔 " + gap.String()
			}
		}
	case "监测覆盖不足":
		var facts []string
		for _, s := range strings.Split(r.Source, " · ") {
			if logReadGap(s) {
				facts = append(facts, s)
				continue
			}
			switch s {
			case "网卡证据文件不可读", "网卡证据文件已轮换或截断，需重新选择", "网卡证据格式中断", "网卡证据存在采集积压", "指定接口的链路格式不支持", "网卡记录未见指定接口":
				facts = append(facts, s)
			case rootProofGap, helperListGap, helperProofGap, "启动器实例清单不可用，归属未知", "进程列表不可用", "连接表不完整", "套接字表不可用", "套接字采样后的进程复核不可用", "读取套接字期间进程身份已变化或不可读", "部分进程创建时间无法复核", "TCP IPv4 连接表不可用", "TCP IPv6 连接表不可用", "UDP IPv4 连接表不可用", "UDP IPv6 连接表不可用", "网卡与字节计数不可用，使用套接字快照", "上次选择的 Clash 日志不可读", "所选 Clash 日志不可读，继续系统连接采样", "上次指定的代理基准无效", "上次选择的网卡记录不可读", "上次选择的末跳记录不可读":
				facts = append(facts, s)
			}
		}
		if len(facts) > 0 {
			return strings.Join(facts, " · ")
		}
		return "该时段有证据源不可用"
	case "连接不再可见":
		return "连续两次系统快照，关闭原因未知"
	}
	return ""
}
func (j *journal) report(account, hours int, now time.Time, clashPath ...string) (string, error) {
	return j.reportWithNodes(account, hours, now, nil, clashPath...)
}
func (j *journal) reportWithNodes(account, hours int, now time.Time, usNodes map[string]bool, clashPath ...string) (string, error) {
	if account < 0 || account > 10 || hours < 1 || hours > 24*31 {
		return "", errors.New("报告范围无效")
	}
	var list []os.FileInfo
	if j != nil {
		var err error
		list, err = j.entries()
		if err != nil {
			return "", err
		}
	}
	var timing timeReport
	var history runHistory
	attributed := map[string]int{}
	since := now.Add(-time.Duration(hours) * time.Hour)
	var rows []entry
	total := int64(0)
	for _, file := range list {
		if !strings.HasPrefix(file.Name(), "session-") {
			continue
		}
		if file.Size() > sessionLimit || total+file.Size() > journalLimit {
			return "", errors.New("记录文件超出读取上限")
		}
		f, err := j.dir.Open(file.Name())
		if err != nil {
			return "", err
		}
		st, err := f.Stat()
		if err != nil || !os.SameFile(st, file) || !safeInputHandle(f, st) {
			f.Close()
			return "", unsafePath
		}
		scan := bufio.NewScanner(io.LimitReader(f, file.Size()))
		var session recordingSpan
		// A failed last append can leave a partial line. Keep complete evidence
		// and explicitly mark the missing tail without repairing the source.
		var tail [1]byte
		torn := false
		if file.Size() > 0 {
			_, err = f.ReadAt(tail[:], file.Size()-1)
			torn = err == nil && tail[0] != '\n'
		}
		total += file.Size()
		for scan.Scan() {
			var r entry
			if json.Unmarshal(scan.Bytes(), &r) != nil {
				if torn && !scan.Scan() && scan.Err() == nil {
					rows = append(rows, entry{Time: now, Kind: "记录末尾不完整"})
					break
				}
				f.Close()
				return "", errors.New("记录不完整，报告无法核实")
			}
			if r.Time.After(now) {
				continue
			}
			if !knownKind(r.Kind) || r.Account < 0 || r.Account > 10 {
				f.Close()
				return "", errors.New("记录格式无法识别")
			}
			// Older snapshots classified a peer solely from ESTABLISHED or a
			// connected UDP endpoint. Retain the peer observation on replay.
			if r.Direction != "出站" {
				switch r.Kind {
				case "跳过指定显式入口":
					r.Kind, r.Direction = "外联路径待核验", "未知"
				case "连接指定本机代理入口":
					r.Kind, r.Direction = "对端为指定本机代理入口", "未知"
				}
			}
			session.add(r)
			history.add(r, since.UnixMilli())
			if r.Time.Before(since) {
				continue
			}
			// Early journals may have materialized unowned service-domain hints.
			// Do not reproduce their per-connection history in a customer's report.
			if r.Account == 0 && (r.Kind == "账号未知" || r.Kind == "疑似本机转发") {
				continue
			}
			timing.add(r, since)
			if r.Account > 0 && len(r.ClashKey) == 32 && len(r.ClashSource) == 32 {
				if _, err := hex.DecodeString(r.ClashKey); err == nil {
					if n, ok := attributed[r.ClashKey]; ok && n != r.Account {
						attributed[r.ClashKey] = -1
					} else {
						attributed[r.ClashKey] = r.Account
					}
				}
			}
			if r.Kind == "实例计时" || r.Kind == "监测计时区间" || r.Kind == "Clash 连接归属" || r.Kind == "记录心跳" || r.Kind == "Clash 可读区间" || r.Kind == "系统快照可读区间" || account != 0 && r.Account != 0 && r.Account != account {
				continue
			}
			// Never copy arbitrary strings from disk into an exported report.
			if r.Protocol != "TCP" && r.Protocol != "UDP" {
				r.Protocol = ""
			}
			rows = append(rows, r)
		}
		err = scan.Err()
		if session.last >= since.UnixMilli() {
			history.sessions = append(history.sessions, session)
		}
		f.Close()
		if err != nil {
			return "", err
		}
	}
	sort.SliceStable(rows, func(i, k int) bool { return rows[i].Time.Before(rows[k].Time) })
	var b strings.Builder
	accountText := "全部"
	if account > 0 {
		accountText = fmt.Sprintf("%02d（含系统与未知归属事件）", account)
	}
	fmt.Fprintf(&b, "Claude Master · 本机网络报告\n账号 %s　最近 %d 小时　%s 至 %s\n", accountText, hours, since.Local().Format(time.RFC3339), now.Local().Format(time.RFC3339))
	view := history.review(account, since.UnixMilli())
	type operation struct {
		account int
		attempt string
	}
	byAttempt := map[operation]runKey{}
	actionNumbers := map[string]int{}
	nodeNumbers := map[string]int{}
	for i, r := range rows {
		switch r.Kind {
		case "已观察到代理出站", "与预期节点不同", "已走指定代理":
			if r.Node != "" {
				if nodeNumbers[r.Node] == 0 {
					nodeNumbers[r.Node] = len(nodeNumbers) + 1
				}
				rows[i].NodeNo = nodeNumbers[r.Node]
			}
		}
		if attemptID.MatchString(r.Attempt) {
			if actionNumbers[r.Attempt] == 0 {
				actionNumbers[r.Attempt] = len(actionNumbers) + 1
			}
			rows[i].ActionNo = actionNumbers[r.Attempt]
		}
		if (r.Kind == launchKinds["created"] || r.Kind == launchKinds["activated"] || r.Kind == launchKinds["returned_instance"]) && r.runKey().valid() && attemptID.MatchString(r.Attempt) {
			op := operation{r.Account, r.Attempt}
			key := r.runKey()
			if previous, ok := byAttempt[op]; ok && previous != key {
				key = runKey{} // Conflicting historic operation IDs cannot bind other rows.
			}
			byAttempt[op] = key
		}
	}
	grouped := func(r entry) *runRecord {
		if runEvidence(r.Kind) && r.runKey().valid() {
			return history.runs[r.runKey()]
		}
		return history.runs[byAttempt[operation{r.Account, r.Attempt}]]
	}
	for _, r := range rows {
		if run := grouped(r); run != nil && r.Kind != "观察到运行实例" {
			run.events = append(run.events, r)
		}
	}
	times := timing.summary(account) // also normalizes the system sampling intervals
	view.describeOpenings(&b, since.UnixMilli(), now.UnixMilli(), timing.monitor)
	view.summary(&b, since.UnixMilli())
	b.WriteString(times)
	var selectedFile *string
	if len(clashPath) > 0 && clashPath[0] != "" {
		audit, id := auditClash(clashPath[0], account, since, now, timing.monitor, attributed, &history, usNodes)
		selectedFile = &id
		b.WriteString(audit)
		b.WriteByte('\n')
	}

	var down, up uint64
	var withDown, withUp, withEgress bool
	minutes := map[int64]bool{}
	flows := 0
	for _, r := range rows {
		if r.Kind == "流量增量" {
			if r.In != nil {
				withDown = true
				down += *r.In
			}
			if r.Out != nil {
				withUp = true
				up += *r.Out
			}
			minutes[r.Time.Unix()/60] = true
		}
		if r.Kind == "末跳记录匹配公网源地址" {
			withEgress = true
		}
		if r.NewFlow {
			flows++
			minutes[r.Time.Unix()/60] = true
		}
		if r.Kind == "指定网卡已观察到外发" || r.Kind == "末跳记录匹配公网源地址" || r.Kind == "已走指定代理" || r.Kind == "代理规则选择直连" || r.Kind == "已观察到代理出站" || r.Kind == "与预期节点不同" {
			minutes[r.Time.Unix()/60] = true
		}
	}
	fmt.Fprintf(&b, "观察到联网活动的分钟 %d　首次看见的有远端套接字 %d", len(minutes), flows)
	if withDown {
		fmt.Fprintf(&b, "　可核实接收 %d B", down)
	} else {
		b.WriteString("　接收字节数未知")
	}
	if withUp {
		fmt.Fprintf(&b, "　可核实发送 %d B", up)
	} else {
		b.WriteString("　发送字节数未知")
	}
	if withEgress {
		b.WriteString("\n公网源地址仅在已匹配的末跳事件中核实，导出已打码。")
	} else {
		b.WriteString("\n未核实公网出口。")
	}
	b.WriteString("\n套接字按进程、协议及两端地址首次可见计次，排除已识别入站；跨采集空档再次可见可能重复，短连接可能漏记。HTTP 请求数未知，用户发消息次数未知。代理决策只描述所匹配记录，外层 TUN/VPN 路径需额外证据。\n停用通知时间由用户标记。平台停用原因未知。没有结束记录的时段，结束时间未知。\n\n")
	history.describe(&b, view, selectedFile)
	if b.Len() > 4<<20 {
		return "", errors.New("结果过大，请缩短时段")
	}
	wroteHeader := false
	for _, r := range rows {
		if grouped(r) != nil {
			continue
		}
		if !wroteHeader {
			b.WriteString("\n系统记录与未绑定到单次运行的事件\n")
			wroteHeader = true
		}
		b.WriteString(auditedEventText(r, selectedFile))
		b.WriteByte('\n')
		if b.Len() > 4<<20 {
			return "", errors.New("结果过大，请缩短时段")
		}
	}
	return b.String(), nil
}
func knownKind(k string) bool {
	if runEvidence(k) {
		return true
	}
	for _, kind := range launchKinds {
		if k == kind {
			return true
		}
	}
	switch k {
	case "系统通知即将休眠", "系统通知已唤醒":
		return true
	case "记录心跳", "系统快照可读区间", "Clash 可读区间", "记录末尾不完整", "未选 Clash 日志", "Clash 日志可读", "Clash 日志读取有缺口", "Clash 日志不可读", "监测时钟回拨":
		return true
	case "监测计时区间", "开始记录", "停止记录", "监测空档", "环境状态", "监测覆盖不足", "采集恢复", "账号未知", "收到停用通知":
		return true
	}
	return false
}

func auditedEventText(e entry, selected *string) string {
	line := e.text(true)
	if selected == nil || e.ClashKey == "" {
		return line
	}
	switch {
	case *selected == "" || e.ClashSource == "":
		return line + " · 实时来源与事后文件的关系未知"
	case e.ClashSource == *selected:
		return line + " · 实时输入与事后所选为同一文件"
	default:
		return line + " · 这条逐流证据来自另一份实时输入"
	}
}

func describePeriods(b *strings.Builder, label string, spans []period) {
	b.WriteString(label)
	if len(spans) == 0 {
		b.WriteString("　无已核实区间")
	}
	for _, p := range spans {
		fmt.Fprintf(b, "　%s 至 %s", stamp(p.from), stamp(p.to))
		if b.Len() > 4<<20 {
			return
		}
	}
	b.WriteByte('\n')
}
func describeRunNetwork(b *strings.Builder, events []entry) {
	var sockets, rules, direct, failed, changed, mismatched, bypass, egress int
	var activated time.Time
	nodes := map[int]int{}
	for _, e := range events {
		if e.NewFlow {
			sockets++
		}
		switch e.Kind {
		case "通过 Master 激活已有实例":
			activated = e.Time
		case "代理规则选择直连":
			direct++
			rules++
		case "代理连接失败", "代理拒绝连接":
			failed++
			rules++
		case "已走指定代理", "与预期节点不同", "已观察到代理出站":
			rules++
			if e.NodeNo > 0 {
				nodes[e.NodeNo]++
			}
			if e.Kind == "与预期节点不同" {
				mismatched++
			}
		case "跳过指定显式入口":
			bypass++
		case "末跳记录匹配公网源地址":
			egress++
		}
		if e.RouteChanged {
			changed++
		}
	}
	if !activated.IsZero() {
		fmt.Fprintf(b, "最近一次核实通过 Master 激活已有实例　%s\n", stamp(activated.UnixMilli()))
	}
	fmt.Fprintf(b, "本次运行的网络证据　首次看见的有远端套接字 %d 个；实时 Clash 逐流匹配 %d 条", sockets, rules)
	var numbers []int
	for n := range nodes {
		numbers = append(numbers, n)
	}
	sort.Ints(numbers)
	for _, n := range numbers {
		fmt.Fprintf(b, "，节点 #%d 有 %d 条", n, nodes[n])
	}
	for _, fact := range []struct {
		label string
		n     int
	}{
		{"DIRECT", direct}, {"代理失败", failed}, {"偏离预期节点", mismatched}, {"同一套接字决策变化", changed}, {"跳过显式入口的系统观测", bypass},
	} {
		if fact.n > 0 {
			fmt.Fprintf(b, "，%s %d 条", fact.label, fact.n)
		}
	}
	if egress > 0 {
		fmt.Fprintf(b, "。已匹配末跳公网出口 %d 条。", egress)
	} else {
		b.WriteString("。未核实公网出口。")
	}
	b.WriteString("HTTP 请求数未知，用户发消息次数未知。\n")
}
func (v *runReview) summary(b *strings.Builder, since int64) {
	var preexisting, created, returned, masterWithoutSample int
	var master, sample [3]int
	for _, r := range v.runs {
		if r.key.born < since {
			preexisting++
		}
		switch r.origin.Kind {
		case launchKinds["created"]:
			created++
		case launchKinds["returned_instance"]:
			returned++
		}
		master[r.masterCoverage]++
		sample[r.sampleCoverage]++
		if len(r.masterWithoutSample) > 0 {
			masterWithoutSample++
		}
	}
	n := len(v.runs)
	fmt.Fprintf(b, "本时段运行摘要\n窗口内见过的可区分运行 %d 次\n系统创建时间在窗口内 %d 次，窗口前已存在 %d 次。\n", n, n-preexisting, preexisting)
	fmt.Fprintf(b, "启动来源　已核实由 Master 创建 %d 次，只有 Master 请求及返回 %d 次，来源未知 %d 次。\n", created, returned, n-created-returned)
	if returned > 0 {
		b.WriteString("请求回执能核对系统返回的实例，其创建方仍未知。\n")
	}
	b.WriteString("没有可核实的外部入口证据。点击和重复激活只计操作。\n")
	fmt.Fprintf(b, "有效采样覆盖　完整 %d 次，有可定位缺口 %d 次，资料不足 %d 次。\n", sample[coverageFull], sample[coverageGap], sample[coverageUnknown])
	fmt.Fprintf(b, "Master 存续证据　完整 %d 次，有可定位缺口 %d 次，资料不足 %d 次。\n", master[coverageFull], master[coverageGap], master[coverageUnknown])
	fmt.Fprintf(b, "有 Master 存续区间但缺少实例有效采样 %d 次。\n", masterWithoutSample)
	b.WriteString("按账号、主进程 PID 和系统创建时间区分运行。两项覆盖均从系统创建与窗口起点中较晚者算到最后看见，单点无法计算时长。\n")
	if v.unidentified > 0 {
		fmt.Fprintf(b, "旧记录缺少完整实例身份 %d 条，涉及的运行次数未知。\n", v.unidentified)
	}
	if v.legacyTiming {
		b.WriteString("账号级历史计时含无法归并到单次运行的记录。\n")
	}
	b.WriteString("Master 未运行或记录无留存时，完全没有证据的运行次数未知。记录空白无法确定当时 Master 的状态、启动入口或代理路径。\n\n")
}

func (h *runHistory) describe(b *strings.Builder, view runReview, selectedFile *string) {
	for _, s := range h.sessions {
		if s.start > 0 && !s.stopped {
			fmt.Fprintf(b, "\n记录始于 %s，最后保存证据 %s，尚无停止记录；之后采集状态未知。\n", stamp(s.start), stamp(s.last))
		}
	}
	var selectedReadable []period
	if selectedFile != nil {
		selectedReadable = merged(h.clashByFile[*selectedFile])
	}
	for _, r := range view.runs {
		k := r.key
		start, end := r.start, r.last
		fmt.Fprintf(b, "\n账号 %02d · 本次运行 PID %d · 系统创建 %s · 最后一次看见 %s（真实退出时间未知）\n", k.account, k.pid, stamp(k.born), stamp(end))
		switch r.origin.Kind {
		case launchKinds["created"]:
			fmt.Fprintf(b, "已核实由 Master 启动 · %s · 手动请求回执与官方主进程 PID、创建时间和账号匹配\n", stamp(r.origin.Time.UnixMilli()))
		case launchKinds["returned_instance"]:
			fmt.Fprintf(b, "Master 发起过请求，创建来源未知。%s 的系统回调与此账号、PID 和创建时间吻合。\n", stamp(r.origin.Time.UnixMilli()))
		default:
			b.WriteString("启动来源未知。当前记录缺少可核实创建来源的回执。\n")
		}
		fmt.Fprintf(b, "覆盖分类　Master 存续证据 %s　实例有效采样 %s\n", r.masterCoverage, r.sampleCoverage)
		covered := r.sample
		if end > start {
			fmt.Fprintf(b, "实例有效监测 %s。已覆盖 %d 毫秒 / 所选时段内已核实存续 %d 毫秒，分母截至最后一次看见。\n", hms(duration(covered)), duration(covered), end-start)
		} else {
			b.WriteString("仅有单次观测点，覆盖率未知。\n")
		}
		describeRunNetwork(b, r.events)
		describePeriods(b, "Master 进程存续", r.master)
		describePeriods(b, "记录开启（到最后持久化证据）", clipPeriods(view.recording, start, end))
		describePeriods(b, "系统有效采样", clipPeriods(view.system, start, end))

		describePeriods(b, "已覆盖此实例", covered)
		describePeriods(b, "录制当时的 Clash 输入可读", clipPeriods(view.clash, start, end))
		if selectedFile != nil {
			describePeriods(b, "其中可核实为本次事后所选文件", clipPeriods(selectedReadable, start, end))
		}
		describePeriods(b, "实例存续但缺少有效采集（代理路径和用户操作未知）", r.missing)
		if len(r.masterWithoutSample) > 0 {
			describePeriods(b, "Master 存续有据但缺少此实例有效采样", r.masterWithoutSample)
		}
		if len(r.events) > 0 {
			b.WriteString("本次运行的操作和网络证据\n")
			for _, e := range r.events {
				b.WriteString(auditedEventText(e, selectedFile))
				b.WriteByte('\n')
				if b.Len() > 4<<20 {
					return
				}
			}
		}
		if b.Len() > 4<<20 {
			return
		}
	}
}

func (v *runReview) describeOpenings(b *strings.Builder, since, now int64, monitor []period) {
	var counts [4]int
	var ready, absent, changed int
	var readyPath, warning int
	var lines strings.Builder
	names := [...]string{"证据不足", "命中指定美国路径（含仅选中节点）", "命中指定美国出口 IP", "观察到风险"}
	total := 0
	order := append([]reviewedRun(nil), v.runs...)
	sort.SliceStable(order, func(i, j int) bool { return order[i].key.born > order[j].key.born })
	for _, run := range order {
		if run.key.born < since {
			continue
		}
		total++
		result := reviewOpening(run, monitor, now)
		listener := "无启动前后成对的显式入口凭据"
		for _, e := range run.events {
			if e.Kind == ingressKind && e.reportSource() != "" {
				listener = e.reportSource()
				switch listener {
				case ingressPresent:
					ready++
				case ingressAbsent:
					absent++
				default:
					changed++
				}
				break
			}
		}
		counts[result.class]++
		switch {
		case listener == ingressAbsent || listener == ingressLost || listener == ingressAppeared || result.class == openRisk:
			warning++
		case result.class == openNode || result.class == openExit:
			readyPath++
		}
		fmt.Fprintf(&lines, "  %s · %s · %s · %s · %s\n", stamp(run.key.born), names[result.class], result.detail, listener, openingMasterEvidence(run))
		if lines.Len() > 4<<20 {
			b.WriteString(lines.String()) // the caller returns its existing size-limit error
			return
		}
	}
	b.WriteString("Claude 启动时的美国代理核验\n")
	if total > 0 {
		fmt.Fprintf(b, "启动检查：首批匹配美国清单且未见入口异常 %d 次，发现入口或路径异常 %d 次，资料不足 %d 次。检查可判定 %d/%d。\n", readyPath, warning, total-readyPath-warning, readyPath+warning, total)
	}
	fmt.Fprintf(b, "启动时指定 TCP 入口：前后均见监听 %d 次，前后均未见监听 %d 次，前后状态变化 %d 次，缺少成对证据 %d 次。监听不保证代理上游可用。\n", ready, absent, changed, total-ready-absent-changed)
	fmt.Fprintf(b, "窗口内可识别启动 %d 次：首批全部匹配指定出口 IP %d 次，命中美国清单但仅部分或全部只核实到节点 %d 次，观察到风险 %d 次，证据不足 %d 次。\n", total, counts[openExit], counts[openNode], counts[openRisk], counts[openUnknown])
	if total > 0 {
		resolved := total - counts[openUnknown]
		target := "低于目标"
		if resolved*10 >= total*9 {
			target = "达到目标"
		}
		fmt.Fprintf(b, "启动可判定率 %d/%d（%.1f%%，含已查明的风险），按本时段已知启动%s 90%%。首批全部有指定美国路径证据 %d/%d，其中全部核实到出口 IP %d/%d。\n", resolved, total, float64(resolved)*100/float64(total), target, counts[openExit]+counts[openNode], total, counts[openExit], total)
	} else {
		b.WriteString("没有可核对的启动，启动可判定率未知。\n")
	}
	b.WriteString("从桌面进程创建起找 30 秒内首次可归属的联网证据，核对随后 3 秒内观察到的连接。完全未留痕的启动和未被采到的流量数量未知。\n")
	b.WriteString("美国清单由用户指定。选中节点只证明 Clash 的决策；出口 IP 需独立末跳记录。DIRECT 或跳过显式入口仍可能经过外层 VPN。\n")
	b.WriteString(lines.String())
	b.WriteByte('\n')
}

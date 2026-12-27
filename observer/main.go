package main

import (
	"bufio"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"os"
	"strings"
	"sync/atomic"
	"time"
)

type processCandidate struct {
	PID, Parent int
	Born        int64
}

const maxProcessCandidates = 256

type rootInventory struct {
	roots      []rootProcess
	candidates []processCandidate
	partial    bool
}

type command struct {
	powerSeq                                           uint64
	WriteID, Scope, FileName, Failure                  string
	FileHandle                                         uint64
	Op, Log, Nodes, Ingress, Trace, Interface, Gateway string
	Roots                                              []rootProcess
	Candidates                                         []processCandidate
	CandidatePartial                                   bool
	Account, Hours                                     int
	Healthy                                            *bool
	Automatic                                          bool
	AsOfMS                                             int64
	Request                                            int
	Attempt, Stage, EntryPoint, Reason                 string
	PID                                                int
	Born, MasterBornMS                                 int64
}
type reply struct {
	Type        string   `json:"type"`
	WriteID     string   `json:"writeId,omitempty"`
	Scope       string   `json:"scope,omitempty"`
	Text        string   `json:"text"`
	Account     int      `json:"account,omitempty"`
	Kind        string   `json:"kind,omitempty"`
	Route       bool     `json:"route,omitempty"`
	Signals     []string `json:"signals,omitempty"`
	InputsOK    bool     `json:"inputsOK,omitempty"`
	Request     int      `json:"request,omitempty"`
	Elapsed     []int64  `json:"elapsed,omitempty"`
	MonitorMS   int64    `json:"monitorMs"`
	LastValidMS int64    `json:"lastValidMs,omitempty"`
}
type controller struct {
	brokered       bool
	writes         map[string]*writeRequest
	retired        map[string]retiredWrite
	base           string
	output         func(reply)
	collect        func(rootInventory) snapshot
	inventory      rootInventory
	healthy        bool
	rootsAt        time.Time
	clock          usageClock
	inputGaps      []string
	previewLog     string
	previewRequest int
	journal        *journal
	tail           *logTail
	gateway        *logTail
	trace          *traceTail
	policy         policy
	engine         *engine
	preview        string
	account, hours int
	notices        map[string]time.Time
	firstExit      [11]string
	attempts       map[string]launchAttempt
	clashSource    string
	clashState     string
	clashWindow    period
	systemWindow   period
	lastCheckpoint time.Time
	lastValidMS    int64
	suspended      bool
	powerReceived  atomic.Uint64
	powerHandled   uint64
}

func (c *controller) writeReply(cmd command, scope, kind, text string) {
	c.output(reply{Type: kind, Scope: scope, WriteID: cmd.WriteID, Text: text, Request: cmd.Request})
}
func (c *controller) say(kind, text string) { c.output(reply{Type: kind, Text: text}) }
func (c *controller) record(r entry) {
	if c.journal == nil {
		return
	}
	e := c.journal.append(r)
	if e != nil {
		c.close()
		c.say("stopped", "写入中断，记录已停止。请检查本工具记录目录的容量、磁盘空间和权限。")
		return
	}
	typ := "event"
	route := false
	switch r.Kind {
	case "实例计时", "监测计时区间", "Clash 连接归属", "记录心跳", "Clash 可读区间", "系统快照可读区间":
		return
	case "监测覆盖不足", "监测空档":
		typ = "alert"
	case "与预期节点不同", "代理规则选择直连", "跳过指定显式入口", "疑似本机转发", "代理连接失败", "代理拒绝连接", "本机代理入口拒绝连接":
		route = true
		key := fmt.Sprintf("%d/%s", r.Account, r.Kind)
		if last := c.notices[key]; last.IsZero() || r.Time.Sub(last) > 30*time.Second {
			typ = "alert"
			c.notices[key] = r.Time
		}
	case "连接指定本机代理入口", "对端为指定本机代理入口", "本机连接，上游未知", "已观察到代理出站", "已走指定代理", "指定网卡已观察到外发", "末跳记录匹配公网源地址", "外联路径待核验":
		route = true
	}
	text := r.text(false)
	if r.BornMS > 0 && r.Time.UnixMilli() >= r.BornMS && r.Time.UnixMilli()-r.BornMS < startupLimit.Milliseconds() {
		if r.Kind == "观察到运行实例" {
			text += " · 启动联网待核验，详见预览首页"
		} else if startupFact(r) != "" {
			text = "启动 30 秒内的连接证据 · " + text
		}
	}
	c.output(reply{Type: typ, Text: text, Account: r.Account, Kind: r.Kind, Route: route, Signals: c.privacySignals(r)})
}
func (c *controller) close() {
	c.cancelWrite("report")
	c.cancelWrite("session")
	c.releaseRecording()
}
func (c *controller) releaseRecording() {
	c.firstExit = [11]string{}
	c.trace.close()
	c.trace = nil
	c.gateway.close()
	c.gateway = nil
	if c.journal != nil {
		c.journal.close()
		c.journal = nil
	}
	if c.tail != nil {
		c.tail.close()
		c.tail = nil
	}
	c.engine = nil
}
func (c *controller) stop() {
	c.stopWithReason("")
}
func (c *controller) stopWithReason(reason string) {
	c.cancelWrite("session")
	if c.journal != nil {
		c.flushTime()
		c.record(entry{Time: time.Now().UTC(), Kind: "停止记录", Source: stopExplanation(reason)})
		if c.journal == nil {
			return
		}
		c.releaseRecording()
	}
	c.say("stopped", "记录已停止")
}
func (c *controller) flushTime() {
	if c.journal != nil {
		c.checkpoint(&c.clashWindow, "Clash 可读区间")
		c.checkpoint(&c.systemWindow, "系统快照可读区间")
		for _, r := range c.clock.flush() {
			c.record(r)
		}
	}
}
func (c *controller) checkpoint(p *period, kind string) {
	if p.to > p.from {
		r := entry{Time: time.UnixMilli(p.to).UTC(), Kind: kind, FromMS: p.from}
		if kind == "Clash 可读区间" {
			r.ClashSource = c.clashSource
		}
		c.record(r)
		p.from = p.to
	}
}
func (c *controller) observeInterval(now time.Time, valid bool, p *period, kind string) {
	ms := now.UnixMilli()
	if !valid || ms < p.to || ms-p.to > maxSampleGap.Milliseconds() {
		c.checkpoint(p, kind)
		*p = period{}
	}
	if valid {
		if p.from == 0 {
			p.from = ms
		}
		p.to = ms
		if ms-p.from >= checkpointPeriod.Milliseconds() {
			c.checkpoint(p, kind)
		}
	}
}
func (c *controller) handle(cmd command) {
	switch cmd.Op {
	case "write_file":
		c.receiveOutput(cmd)
	case "power":
		c.powerHandled = cmd.powerSeq
		if c.journal == nil || (cmd.Stage != "suspend" && cmd.Stage != "resume") {
			return
		}
		now := time.Now().UTC()
		ms := cmd.AsOfMS
		if ms < c.engine.started.UnixMilli() || ms > now.UnixMilli() {
			return
		}
		c.flushTime()
		c.clock.slots = [11]clockSlot{}
		c.clashWindow, c.systemWindow = period{}, period{}
		c.healthy = false
		c.suspended = cmd.Stage == "suspend"
		kind := "系统通知即将休眠"
		if !c.suspended {
			kind = "系统通知已唤醒"
			c.engine = freshEngine()
			c.engine.started = time.UnixMilli(ms).UTC()
		}
		c.record(entry{Time: time.UnixMilli(ms).UTC(), Kind: kind})
	case "launch":
		c.launch(cmd)
	case "roots":
		c.rootsAt = time.Now()
		if cmd.AsOfMS != 0 {
			c.rootsAt = time.UnixMilli(cmd.AsOfMS)
		}
		c.inventory = rootInventory{}
		if len(cmd.Roots) <= 10 {
			c.inventory.roots = cmd.Roots
			c.inventory.partial = cmd.CandidatePartial
			if len(cmd.Candidates) <= maxProcessCandidates {
				c.inventory.candidates = cmd.Candidates
			} else {
				c.inventory.partial = true
			}
		}
		c.healthy = len(cmd.Roots) <= 10 && cmd.Healthy != nil && *cmd.Healthy
	case "start":
		if c.journal != nil || c.writes["session"] != nil {
			c.writeReply(cmd, "session", "error", "已有记录或开始请求正在处理")
			return
		}
		c.inputGaps = nil
		p, err := parsePolicy(cmd.Nodes, cmd.Ingress)
		if err != nil {
			if !cmd.Automatic {
				c.writeReply(cmd, "session", "error", err.Error())
				return
			}
			c.inputGaps = append(c.inputGaps, "上次指定的代理基准无效")
			p, _ = parsePolicy("", "")
		}
		tail, err := newTail(strings.TrimSpace(cmd.Log))
		if err != nil {
			if !cmd.Automatic && !errors.Is(err, os.ErrNotExist) && !errors.Is(err, os.ErrPermission) {
				c.writeReply(cmd, "session", "error", "代理日志不可读取。请选择本机普通日志文件。")
				return
			}
			c.inputGaps = append(c.inputGaps, "所选 Clash 日志不可读，继续系统连接采样")
		}
		trace, err := newTrace(strings.TrimSpace(cmd.Trace), strings.TrimSpace(cmd.Interface))
		if err != nil {
			if !cmd.Automatic {
				tail.close()
				c.writeReply(cmd, "session", "error", "无法读取已有 pcapng 或指定接口无效。")
				return
			}
			c.inputGaps = append(c.inputGaps, "上次选择的网卡记录不可读")
		}
		gateway, err := newTail(strings.TrimSpace(cmd.Gateway))
		if err != nil {
			if !cmd.Automatic {
				tail.close()
				trace.close()
				c.writeReply(cmd, "session", "error", "末跳日志不可读。请选择本机已有的 conntrack 日志。")
				return
			}
			c.inputGaps = append(c.inputGaps, "上次选择的末跳记录不可读")
		}
		c.requestOutput(cmd, "session", 1, func(j *journal, _ string, err error) {
			if err != nil {
				tail.close()
				trace.close()
				gateway.close()
				c.writeReply(cmd, "session", "error", err.Error())
				return
			}
			c.journal = j
			c.tail = tail
			c.trace = trace
			c.gateway = gateway
			c.policy = p
			c.engine = freshEngine()
			c.clock = usageClock{}
			c.engine.started = time.Now().UTC()
			c.notices = map[string]time.Time{}
			c.attempts = map[string]launchAttempt{}
			c.clashSource, c.clashState = "", ""
			c.clashWindow = period{}
			c.systemWindow = period{}
			c.lastCheckpoint = time.Time{}
			c.lastValidMS = 0
			c.suspended = false
			status := "正在被动记录 · 等待 Claude 实际联网，启动前出口待核实"
			if len(c.inputGaps) > 0 {
				status += " · " + strings.Join(c.inputGaps, " · ")
			}
			c.output(reply{Type: "started", Scope: "session", WriteID: cmd.WriteID, Text: status + " · " + j.path, InputsOK: len(c.inputGaps) == 0})
			masterBorn := cmd.MasterBornMS
			if masterBorn < 0 || masterBorn > time.Now().UnixMilli() {
				masterBorn = 0
			}
			c.record(entry{Time: time.Now().UTC(), Kind: "开始记录", MasterBornMS: masterBorn, Source: "系统连接快照可能漏掉短连接。UDP 无远端、缺少逐流证据及公网出口一律标为未知。"})
		})
	case "stop":
		c.stopWithReason(cmd.Reason)
	case "mark":
		if c.journal == nil {
			c.say("error", "请先开始记录")
			return
		}
		if cmd.Account >= 0 && cmd.Account <= 10 {
			c.record(entry{Time: time.Now().UTC(), Kind: "收到停用通知", Account: cmd.Account, Source: "用户手动标记；平台原因未知"})
		}
	case "preview":
		c.cancelWrite("report")
		c.preview = ""
		c.flushTime()
		c.showReport(readReport(c.base, cmd, time.Now().UTC()))
	case "export":
		if c.preview == "" || cmd.Account != c.account || cmd.Hours != c.hours || strings.TrimSpace(cmd.Log) != c.previewLog || cmd.Request != c.previewRequest {
			c.writeReply(cmd, "report", "error", "请先预览选定范围的报告")
			return
		}
		text := c.preview
		c.requestOutput(cmd, "report", int64(len(text)), func(j *journal, name string, err error) {
			if err != nil {
				c.writeReply(cmd, "report", "error", err.Error())
				return
			}
			defer j.close()
			n, e := io.WriteString(j.file, text)
			closeErr := j.file.Close()
			j.file = nil
			if e != nil || closeErr != nil || n != len(text) {
				c.writeReply(cmd, "report", "error", "报告写入不完整")
				return
			}
			if c.journal != nil {
				c.journal.used = j.used + int64(n)
			}
			c.writeReply(cmd, "report", "saved", "脱敏报告已保存到 "+j.path+string(os.PathSeparator)+name)
		})
	}
}

type reportResult struct {
	cmd  command
	text string
	err  error
}

func readReport(base string, cmd command, now time.Time) reportResult {
	result := reportResult{cmd: cmd}
	path := strings.TrimSpace(cmd.Log)
	j, err := openJournal(base, false)
	if errors.Is(err, os.ErrNotExist) && path == "" {
		return result
	}
	if err != nil && !errors.Is(err, os.ErrNotExist) {
		result.err = errors.New("本机记录目录不可读")
		return result
	}
	defer j.close()
	p, err := parsePolicy(cmd.Nodes, "")
	if err != nil && path != "" {
		result.err = err
		return result
	}
	result.text, err = j.reportWithNodes(cmd.Account, cmd.Hours, now, p.usNodes, path)
	if err != nil {
		result.err = errors.New("读取报告失败，请检查记录完整性及选择的时段")
	}
	return result
}
func (c *controller) showReport(r reportResult) {
	c.previewRequest = r.cmd.Request
	c.account, c.hours = r.cmd.Account, r.cmd.Hours
	c.previewLog = strings.TrimSpace(r.cmd.Log)
	c.preview = r.text
	msg := reply{Type: "report", Text: r.text, Request: r.cmd.Request}
	if r.err != nil {
		c.preview = ""
		msg.Type = "error"
		msg.Text = r.err.Error()
	} else if r.text == "" {
		msg.Text = "所选时段暂无本机记录，启动时美国出口未知。可选择已有 Clash 日志事后核对。"
	}
	c.output(msg)
}
func (c *controller) freshRoots(now time.Time) bool {
	age := now.Sub(c.rootsAt)
	return c.healthy && !c.rootsAt.IsZero() && age >= 0 && age <= maxSampleGap
}
func (c *controller) observeClashInput(now time.Time, gap string) {
	clashStatus := "未选 Clash 日志"
	if c.tail != nil && c.tail.path != "" {
		clashStatus = "Clash 日志可读"
		if gap != "" {
			clashStatus = "Clash 日志读取有缺口"
		}
	} else if c.tail == nil {
		clashStatus = "Clash 日志不可读"
	}
	id := ""
	if c.tail != nil {
		id = c.tail.fileID
	}
	changed := id != c.clashSource
	if changed {
		c.checkpoint(&c.clashWindow, "Clash 可读区间")
		c.clashWindow = period{}
		c.clashSource = id
	}
	if changed || clashStatus != c.clashState || c.tail != nil && c.tail.truncated {
		c.clashState = clashStatus
		c.record(entry{Time: now.UTC(), Kind: clashStatus, Source: gap, ClashSource: id})
	}
	c.observeInterval(now, clashStatus == "Clash 日志可读", &c.clashWindow, "Clash 可读区间")
}
func (c *controller) tick() {
	if c.journal == nil || c.suspended || c.powerReceived.Load() != c.powerHandled {
		return
	}
	inventory := c.inventory
	healthy := c.freshRoots(time.Now())
	if !healthy {
		inventory = rootInventory{}
	}
	s := c.collect(inventory)
	roots := inventory.roots
	if c.powerReceived.Load() != c.powerHandled {
		return
	}
	healthy = healthy && c.freshRoots(time.Now())
	if !healthy {
		roots = nil
		s.Gaps = append(s.Gaps, "启动器实例清单不可用，归属未知")
	}
	packets, wireGap := c.trace.read()
	s.Packets = packets
	if wireGap != "" {
		s.Gaps = append(s.Gaps, wireGap)
	}
	logs, gap := c.tail.read(parseLine)
	clashGap := gap
	if gap != "" || c.tail != nil && c.tail.fileID != c.clashSource {
		c.engine.earlyClash = nil
	}
	if gap != "" {
		s.Gaps = append(s.Gaps, gap)
	}
	gateway, gap := c.gateway.read(parseGateway)
	if gap != "" {
		if gap == "日志记录缺少时间，路径无法核实" {
			gap = "末跳" + gap
		}
		s.Gaps = append(s.Gaps, strings.ReplaceAll(gap, "代理日志", "末跳日志"))
	}
	logs = append(logs, gateway...)
	s.Gaps = append(s.Gaps, c.inputGaps...)
	now := time.Now().UTC()
	if c.powerReceived.Load() != c.powerHandled {
		return
	}
	if healthy && !s.CoreUnavailable && now.UnixMilli() >= c.clock.lastObservationMS {
		c.lastValidMS = now.UnixMilli()
	}
	c.observeClashInput(now, clashGap)
	c.observeInterval(now, !s.CoreUnavailable, &c.systemWindow, "系统快照可读区间")
	if c.lastCheckpoint.IsZero() || now.Before(c.lastCheckpoint) || now.Sub(c.lastCheckpoint) >= checkpointPeriod {
		c.record(entry{Time: now, Kind: "记录心跳"})
		c.lastCheckpoint = now
	}
	for _, r := range c.clock.observe(now, roots, owners(roots, s.Processes), healthy && !s.CoreUnavailable) {
		c.record(r)
	}
	if c.journal == nil {
		return
	}
	engine := c.engine
	lastIngress := ""
	if samples := engine.ingressSamples; len(samples) > 0 {
		lastIngress = samples[len(samples)-1].state
	}
	for _, v := range engine.sample(now, roots, s, logs, c.policy) {
		c.record(v)
	}
	if c.journal != nil {
		if samples := engine.ingressSamples; len(samples) > 0 && samples[len(samples)-1].state != lastIngress {
			c.output(reply{Type: "event", Kind: "代理入口当前状态", Text: "代理入口当前状态 · " + samples[len(samples)-1].state})
		}
		c.output(reply{Type: "clock", Elapsed: append([]int64(nil), c.clock.elapsed[:]...), MonitorMS: c.clock.monitor, LastValidMS: c.lastValidMS})
	}
}
func run(in io.Reader, out io.Writer, base string) {
	runWithSources(in, out, base, machineSnapshot, readReport, brokerWindowsWrites)
}
func runWithSources(in io.Reader, out io.Writer, base string, collect func(rootInventory) snapshot, read func(string, command, time.Time) reportResult, brokered bool) {
	enc := json.NewEncoder(out)
	c := controller{brokered: brokered, base: base, collect: collect, output: func(v reply) { _ = enc.Encode(v) }}
	defer c.close()
	commands := make(chan command, 32)
	done := make(chan struct{})
	defer close(done)
	go func() {
		defer close(commands)
		s := bufio.NewScanner(in)
		s.Buffer(make([]byte, 4096), 65536)
		for s.Scan() {
			var cmd command
			if json.Unmarshal(s.Bytes(), &cmd) != nil {
				continue
			}
			if cmd.Op == "power" {
				// A wake notification can arrive while a platform snapshot is
				// blocked. Discard that snapshot before it reaches the journal.
				cmd.powerSeq = c.powerReceived.Add(1)
			}
			select {
			case commands <- cmd:
			case <-done:
				return
			}
		}
	}()
	var ticker *time.Ticker
	var ticks <-chan time.Time
	// One bounded disk reader leaves live sampling and stop commands responsive.
	// If the user changes ranges repeatedly, only the most recent pending view matters.
	var reading <-chan reportResult
	var pending *command
	beginReport := func(cmd command) {
		result := make(chan reportResult, 1)
		reading = result
		now := time.Now().UTC()
		go func() { result <- read(base, cmd, now) }()
	}
	defer func() {
		if ticker != nil {
			ticker.Stop()
		}
	}()
	for {
		if c.journal != nil && ticker == nil {
			ticker = time.NewTicker(3 * time.Second)
			ticks = ticker.C
			c.tick()
		} else if c.journal == nil && ticker != nil {
			ticker.Stop()
			ticker = nil
			ticks = nil
		}
		var sessionTimeout, reportTimeout <-chan time.Time
		if p := c.writes["session"]; p != nil {
			sessionTimeout = p.timeout
		}
		if p := c.writes["report"]; p != nil {
			reportTimeout = p.timeout
		}

		select {
		case <-sessionTimeout:
			c.retireWrite("session", errors.New("等待宿主创建记录文件超时"))
		case <-reportTimeout:
			c.retireWrite("report", errors.New("等待宿主创建报告文件超时"))
		case cmd, ok := <-commands:
			if !ok {
				if c.journal != nil {
					c.stop()
				}
				return
			}
			if cmd.Op == "preview" && (c.journal != nil || reading != nil) {
				c.cancelWrite("report")
				c.preview = ""
				c.flushTime()
				if reading == nil {
					beginReport(cmd)
				} else {
					pending = &cmd
				}
			} else {
				c.handle(cmd)
			}
		case r := <-reading:
			reading = nil
			if pending != nil {
				beginReport(*pending)
				pending = nil
			} else {
				c.showReport(r)
			}
		case <-ticks:
			c.tick()
		}
	}
}

// A platform may require a kernel restriction before the helper receives any input or opens files.
var prepareProcess func() error
var brokerWindowsWrites bool

func historyOnly(in io.Reader, out io.Writer, base, reason string) {
	scanner := bufio.NewScanner(in)
	scanner.Buffer(make([]byte, 4096), 65536)
	replies := json.NewEncoder(out)
	c := controller{base: base, output: func(r reply) { _ = replies.Encode(r) }}
	for scanner.Scan() {
		var cmd command
		if json.Unmarshal(scanner.Bytes(), &cmd) != nil || cmd.Op == "roots" {
			continue
		}
		if cmd.Op == "preview" {
			c.handle(cmd)
			continue
		}
		kind := "unavailable"
		if cmd.Op == "stop" {
			kind = "stopped"
		}
		response := reply{Type: kind, Text: reason, Request: cmd.Request}
		switch cmd.Op {
		case "start":
			response.Scope, response.WriteID = "session", cmd.WriteID
		case "export":
			response.Scope, response.WriteID = "report", cmd.WriteID
		}
		if replies.Encode(response) != nil {
			return
		}
	}
}

func main() {
	var restriction error
	if prepareProcess != nil {
		restriction = prepareProcess()
	}
	base, err := storageBase()
	if err != nil {
		fmt.Fprintln(os.Stderr, "Local application data unavailable")
		return
	}
	if restriction != nil {
		historyOnly(os.Stdin, os.Stdout, base, restriction.Error())
		return
	}
	run(os.Stdin, os.Stdout, base)
}

package main

import (
	"sort"
	"time"
)

type runKey struct {
	account, pid int
	born         int64
}

func (r entry) runKey() runKey { return runKey{r.Account, r.RootPID, r.BornMS} }
func (k runKey) valid() bool   { return k.account >= 1 && k.account <= 10 && k.born > 0 && k.pid > 0 }

// Use a single file as the recording boundary. A missing stop leaves the end
// open. The next file cannot extend its evidence, even for the same instance.
type recordingSpan struct {
	master, start, last int64
	stopped             bool
}

func (s *recordingSpan) add(r entry) {
	ms := r.Time.UnixMilli()
	if r.Kind == "开始记录" {
		s.start, s.master = ms, ms
		if r.MasterBornMS > 0 && r.MasterBornMS <= ms {
			s.master = r.MasterBornMS
		}
	}
	if ms > s.last {
		s.last = ms
	}
	if r.Kind == "停止记录" {
		s.stopped = true
	}
}

type runRecord struct {
	key     runKey
	last    int64
	covered []period
	events  []entry
}
type runHistory struct {
	runs              map[runKey]*runRecord
	origins           map[runKey]entry
	returned          map[runKey]entry
	sessions          []recordingSpan
	clash             []period
	clashByFile       map[string][]period
	clashFiles        map[string]bool
	clashUnidentified bool
	clashTruncated    map[string]int64
	system            []period
	unidentified      [11]int
	legacyTiming      [11]bool
}

// Only identity-bearing operations, observations and attributed network
// facts can establish that a Desktop instance was seen. A click, a raw
// system launch return or a user's time marker has no such meaning.
func runEvidence(kind string) bool {
	switch kind {
	case ingressKind, "已核实由 Master 启动", "Master 发起过请求，创建来源未知", "通过 Master 激活已有实例",
		"观察到运行实例", "实例计时", "Clash 连接归属", "末跳记录匹配公网源地址",
		"本机代理入口拒绝连接", "连接不再可见", "本地端点，目的地未知", "外联路径待核验",
		"入站连接", "连接指定本机代理入口", "对端为指定本机代理入口", "本机连接，上游未知",
		"跳过指定显式入口", "流量增量", "疑似本机转发", "已观察到代理出站", "代理连接失败",
		"代理规则选择直连", "与预期节点不同", "已走指定代理", "指定网卡已观察到外发", "代理拒绝连接":
		return true
	}
	return false
}

func (h *runHistory) add(r entry, since int64) {
	k := r.runKey()
	ms := r.Time.UnixMilli()
	if r.Kind == "Clash 日志读取有缺口" && r.Source == "代理日志已截断，交接时段可能不完整" && len(r.ClashSource) == 32 {
		if h.clashTruncated == nil {
			h.clashTruncated = map[string]int64{}
		}
		h.clashTruncated[r.ClashSource] = max(h.clashTruncated[r.ClashSource], ms)
	}
	if ms >= since && (r.Kind == "Clash 日志可读" || r.Kind == "Clash 可读区间" || r.ClashKey != "") {
		if len(r.ClashSource) == 32 {
			if h.clashFiles == nil {
				h.clashFiles = map[string]bool{}
			}
			h.clashFiles[r.ClashSource] = true
		} else {
			h.clashUnidentified = true
		}
	}
	if r.Kind == "Clash 可读区间" && r.FromMS > 0 && ms >= since {
		span := period{r.FromMS, ms}
		h.clash = append(h.clash, span)
		if len(r.ClashSource) == 32 {
			if h.clashByFile == nil {
				h.clashByFile = map[string][]period{}
			}
			h.clashByFile[r.ClashSource] = append(h.clashByFile[r.ClashSource], span)
		}
	}
	if r.Kind == "系统快照可读区间" && r.FromMS > 0 && ms >= since {
		h.system = append(h.system, period{r.FromMS, ms})
	}
	if !runEvidence(r.Kind) {
		return
	}
	if !k.valid() || k.born > ms {
		if ms >= since && r.Account >= 1 && r.Account <= 10 {
			h.unidentified[r.Account]++
			if r.Kind == "实例计时" && r.BornMS > 0 && r.FromMS >= r.BornMS && r.FromMS < ms {
				h.legacyTiming[r.Account] = true
			}
		}
		return
	}
	if r.Kind == launchKinds["created"] {
		if h.origins == nil {
			h.origins = map[runKey]entry{}
		}
		if first, ok := h.origins[k]; !ok || r.Time.Before(first.Time) {
			h.origins[k] = r
		}
	}
	if r.Kind == launchKinds["returned_instance"] {
		if h.returned == nil {
			h.returned = map[runKey]entry{}
		}
		if last, ok := h.returned[k]; !ok || r.Time.After(last.Time) {
			h.returned[k] = r
		}
	}
	if ms < since {
		return
	}
	if h.runs == nil {
		h.runs = map[runKey]*runRecord{}
	}
	run := h.runs[k]
	if run == nil {
		run = &runRecord{key: k}
		h.runs[k] = run
	}
	run.last = max(run.last, ms)
	if r.Kind == "实例计时" && r.FromMS >= k.born {
		run.covered = append(run.covered, period{r.FromMS, ms})
	}
}

func stamp(ms int64) string { return time.UnixMilli(ms).Local().Format("01-02 15:04:05.000") }
func clipPeriods(periods []period, start, end int64) []period {
	// periods are already sorted and merged.
	i := sort.Search(len(periods), func(i int) bool { return periods[i].to >= start })
	var result []period
	for _, p := range periods[i:] {
		if p.from >= end {
			break
		}
		from, to := max(start, p.from), min(end, p.to)
		if from < to {
			result = append(result, period{from, to})
		}
	}
	return result
}

type evidenceCoverage int

const (
	coverageFull evidenceCoverage = iota
	coverageGap
	coverageUnknown
)

func classifyCoverage(length int64, spans []period) evidenceCoverage {
	if length <= 0 {
		return coverageUnknown
	}
	if duration(spans) == length {
		return coverageFull
	}
	return coverageGap
}

func (v evidenceCoverage) String() string {
	return [...]string{"完整", "有可定位缺口", "资料不足"}[v]
}

type reviewedRun struct {
	*runRecord
	start                          int64
	origin                         entry
	master, sample, missing        []period
	masterWithoutSample            []period
	masterCoverage, sampleCoverage evidenceCoverage
}

type runReview struct {
	runs                     []reviewedRun
	recording, system, clash []period
	unidentified             int
	legacyTiming             bool
}

// Each run and both summary counts use the same clipped lifetime and
// persisted evidence. Do not extend an open record to the preview time.
func (h *runHistory) review(account int, since int64) runReview {
	view := runReview{system: merged(h.system), clash: merged(h.clash)}
	var master []period
	for _, session := range h.sessions {
		if session.start > 0 {
			master = append(master, period{session.master, session.last})
			view.recording = append(view.recording, period{session.start, session.last})
		}
	}
	master = merged(master)
	view.recording = merged(view.recording)
	for n := 1; n <= 10; n++ {
		if account == 0 || n == account {
			view.unidentified += h.unidentified[n]
			view.legacyTiming = view.legacyTiming || h.legacyTiming[n]
		}
	}
	for key, record := range h.runs {
		if account != 0 && key.account != account {
			continue
		}
		r := reviewedRun{runRecord: record, start: max(key.born, since)}
		r.origin = h.origins[key]
		if r.origin.Kind == "" {
			r.origin = h.returned[key]
		}
		r.master = clipPeriods(master, r.start, r.last)
		r.sample = clipPeriods(merged(record.covered), r.start, r.last)
		r.masterCoverage = classifyCoverage(r.last-r.start, r.master)
		r.sampleCoverage = classifyCoverage(r.last-r.start, r.sample)
		pos := r.start
		for _, p := range r.sample {
			if pos < p.from {
				r.missing = append(r.missing, period{pos, p.from})
			}
			pos = p.to
		}
		if pos < r.last {
			r.missing = append(r.missing, period{pos, r.last})
		}
		for _, gap := range r.missing {
			r.masterWithoutSample = append(r.masterWithoutSample, clipPeriods(r.master, gap.from, gap.to)...)
		}
		view.runs = append(view.runs, r)
	}
	sort.Slice(view.runs, func(i, j int) bool {
		a, z := view.runs[i].key, view.runs[j].key
		if a.account != z.account {
			return a.account < z.account
		}
		if a.born != z.born {
			return a.born < z.born
		}
		return a.pid < z.pid
	})
	return view
}

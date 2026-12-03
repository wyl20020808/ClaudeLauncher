package main

import (
	"fmt"
	"sort"
	"time"
)

const maxSampleGap = 15 * time.Second
const checkpointPeriod = time.Minute

// Slot zero measures the observer itself. Other slots require the same process
// identity at both ends of the interval, even when the account number is reused.
type clockSlot struct {
	pid              int
	born, from, last int64
	healthy          bool
}

type usageClock struct {
	slots             [11]clockSlot
	elapsed           [11]int64 // zero is the union of all monitored running accounts
	monitor           int64
	lastObservationMS int64
}

func (c *usageClock) flushSlot(n int) (entry, bool) {
	s := &c.slots[n]
	if s.last <= s.from {
		return entry{}, false
	}
	r := entry{Time: time.UnixMilli(s.last).UTC(), Account: n, Kind: "实例计时", BornMS: s.born, RootPID: s.pid}
	if s.healthy {
		r.FromMS = s.from
	}
	s.from = s.last
	if n == 0 {
		r.Kind = "监测计时区间"
		r.RootPID = 0
		r.BornMS = 0
	}
	return r, true
}

func (c *usageClock) flush() []entry {
	var out []entry
	for n := range c.slots {
		if r, ok := c.flushSlot(n); ok {
			out = append(out, r)
		}
	}
	return out
}

func (c *usageClock) observe(at time.Time, roots []rootProcess, owned map[int]owner, healthy bool) []entry {
	ms := at.UnixMilli()
	if ms < c.lastObservationMS {
		rows := c.flush()
		if c.slots[0].pid != 0 || len(rows) > 0 {
			rows = append(rows, entry{Time: at, Kind: "监测时钟回拨"})
		}
		c.slots = [11]clockSlot{}
		return rows
	}
	c.lastObservationMS = ms
	var next [11]clockSlot
	if healthy {
		next[0] = clockSlot{pid: -1, from: ms, last: ms, healthy: true}
	}
	for _, r := range roots {
		a, ok := owned[r.PID]
		if !ok || a.account != r.Account || a.born != r.Born || r.Born <= 0 || r.Born > ms {
			continue
		}
		next[r.Account] = clockSlot{pid: r.PID, born: r.Born, from: ms, last: ms, healthy: healthy}
	}
	var rows []entry
	var union int64
	for n, current := range next {
		old := &c.slots[n]
		delta := ms - old.last
		same := old.pid != 0 && old.pid == current.pid && old.born == current.born
		if same && current.healthy == old.healthy && delta > 0 && delta <= maxSampleGap.Milliseconds() {
			old.last = ms
			if current.healthy {
				if n == 0 {
					c.monitor += delta
				} else {
					c.elapsed[n] += delta
					if delta > union {
						union = delta
					}
				}
			}
			if ms-old.from >= checkpointPeriod.Milliseconds() {
				if r, ok := c.flushSlot(n); ok {
					rows = append(rows, r)
				}
			}
			continue
		}
		if r, ok := c.flushSlot(n); ok {
			rows = append(rows, r)
		}
		anchor := !same || delta > maxSampleGap.Milliseconds() || old.healthy != current.healthy
		*old = current
		if n != 0 && current.pid != 0 && anchor {
			rows = append(rows, entry{Time: at, Account: n, Kind: "观察到运行实例", BornMS: current.born, RootPID: current.pid})
		}
	}
	c.elapsed[0] += union
	return rows
}

type period struct{ from, to int64 }

func merged(periods []period) []period {
	sort.Slice(periods, func(i, j int) bool { return periods[i].from < periods[j].from })
	var out []period
	for _, p := range periods {
		if p.to <= p.from {
			continue
		}
		last := len(out) - 1
		if last < 0 || p.from > out[last].to {
			out = append(out, p)
		} else if p.to > out[last].to {
			out[last].to = p.to
		}
	}
	return out
}

func duration(periods []period) int64 {
	var ms int64
	for _, p := range periods {
		ms += p.to - p.from
	}
	return ms
}

func hms(ms int64) string {
	s := ms / 1000
	return fmt.Sprintf("%02d:%02d:%02d", s/3600, s/60%60, s%60)
}

type timeReport struct {
	monitor            []period
	covered, lifetimes [11][]period
}

func (t *timeReport) add(r entry, since time.Time) {
	end := r.Time.UnixMilli()
	if r.Kind == "监测计时区间" && r.Account == 0 && r.FromMS > 0 && r.FromMS < end {
		t.monitor = append(t.monitor, period{max(since.UnixMilli(), r.FromMS), end})
		return
	}
	if (r.Kind != "实例计时" && r.Kind != "观察到运行实例") || r.Account < 1 || r.Account > 10 || r.BornMS <= 0 || r.BornMS > end {
		return
	}
	t.lifetimes[r.Account] = append(t.lifetimes[r.Account], period{max(since.UnixMilli(), r.BornMS), end})
	if r.FromMS >= r.BornMS && r.FromMS < end {
		t.covered[r.Account] = append(t.covered[r.Account], period{max(since.UnixMilli(), r.FromMS), end})
	}
}

func (t *timeReport) summary(account int) string {
	t.monitor = merged(t.monitor)
	var any []period
	for n := 1; n <= 10; n++ {
		any = append(any, t.covered[n]...)
	}
	union := duration(merged(any))
	result := fmt.Sprintf("有效监测 %s　至少一个实例受监测 %s\n", hms(duration(t.monitor)), hms(union))
	if account != 0 {
		result = fmt.Sprintf("本机有效监测 %s\n", hms(duration(t.monitor)))
	}
	if len(t.monitor) == 0 {
		result = "所选时段缺少本机整体采样的计时凭据。\n"
		if account == 0 && union > 0 {
			result += fmt.Sprintf("至少一个实例受监测 %s\n", hms(union))
		}
	}
	for n := 1; n <= 10; n++ {
		if (account != 0 && n != account) || len(t.lifetimes[n]) == 0 {
			continue
		}
		seen := duration(merged(t.covered[n]))
		life := duration(merged(t.lifetimes[n]))
		result += fmt.Sprintf("账号 %02d　已监测运行 %s　实例存续但缺少计时凭据 %s\n", n, hms(seen), hms(max(int64(0), life-seen)))
	}
	return result + "计时只累计相邻有效样本。进程存续可跨休眠，无法据此还原操作或代理路径。未保存计时凭据的旧记录无法补算时长。\n"
}

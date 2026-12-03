package main

import (
	"encoding/json"
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

// Independent operator log. Seconds are relative to 12:00 UTC; no platform
// collector, report classifier or interval-union implementation computes the oracle.
//
// slot  PID   birth..last     verified intervals       actions
//
//	01   901     0..55        15..24 and 39..48         activate twice
//	02   902    17..50        18..24 and 43..49         Windows creation / macOS request + return
//	01   901    64..64        point only                reused PID, new birth
//	03   903    19..23        19..23                    no launch receipt
//	04   904    -2 days       point only                visible only in the seven-day filter
//
// The same Master process existed from +6 through +58, with recording
// sessions [12,30] and [36,58]. Another started at +62. The narrow filter
// starts at +20. First-lifetime sample unions are 9+10=19s (all) and
// 4+10=14s (narrow). A/B/D durations sum to 34s and 26s respectively.
var summaryEpoch = time.Date(2026, 4, 20, 12, 0, 0, 0, time.UTC)

func summaryAt(s int) time.Time { return summaryEpoch.Add(time.Duration(s) * time.Second) }

func summaryJournal(t *testing.T, base, name string, rows ...entry) {
	t.Helper()
	dir := filepath.Join(base, "Claude Master", "Network Records")
	if err := os.MkdirAll(dir, 0700); err != nil {
		t.Fatal(err)
	}
	f, err := os.OpenFile(filepath.Join(dir, "session-"+name+".jsonl"), os.O_WRONLY|os.O_CREATE|os.O_EXCL, 0600)
	if err != nil {
		t.Fatal(err)
	}
	defer f.Close()
	enc := json.NewEncoder(f)
	for _, row := range rows {
		if err := enc.Encode(row); err != nil {
			t.Fatal(err)
		}
	}
}

func summarySchedule(t *testing.T, base, platform string) {
	t.Helper()
	begin := func(start, birth int) entry {
		return entry{Time: summaryAt(start), Kind: "开始记录", MasterBornMS: summaryAt(birth).UnixMilli()}
	}
	end := func(s int) entry { return entry{Time: summaryAt(s), Kind: "停止记录"} }
	seen := func(slot, pid, born, second int, kind string) entry {
		return entry{Time: summaryAt(second), Kind: kind, Account: slot, RootPID: pid, BornMS: summaryAt(born).UnixMilli()}
	}
	covered := func(slot, pid, born, start, stop int) entry {
		row := seen(slot, pid, born, stop, "实例计时")
		row.FromMS = summaryAt(start).UnixMilli()
		return row
	}
	system := func(kind string, a, b int) entry {
		return entry{Time: summaryAt(b), Kind: kind, FromMS: summaryAt(a).UnixMilli()}
	}
	op := func(slot, second, number int, kind string) entry {
		return entry{Account: slot, Time: summaryAt(second), Kind: kind,
			Attempt: fmt.Sprintf("00000000-0000-4000-8000-%012d", number)}
	}
	receipt := func(slot, pid, born, when, number int, kind string) entry {
		r := seen(slot, pid, born, when, kind)
		r.Attempt = op(slot, when, number, "").Attempt
		return r
	}
	result := "已核实由 Master 启动"
	if platform == "macOS" {
		result = "Master 发起过请求，创建来源未知"
	}
	unverified := op(1, 51, 5, "启动调用已返回")
	unverified.ReturnedPID = 901 // A matching numeric PID alone is not a returned-instance identity.
	summaryJournal(t, base, "first", begin(12, 6),
		seen(1, 901, 0, 15, "观察到运行实例"),
		op(2, 16, 1, "通过 Master 点击账号"), op(2, 16, 1, "Master 发起启动请求"),
		receipt(2, 902, 17, 18, 1, result), seen(2, 902, 17, 18, "观察到运行实例"),
		seen(3, 903, 19, 19, "观察到运行实例"), covered(3, 903, 19, 19, 23),
		covered(1, 901, 0, 15, 24), covered(2, 902, 17, 18, 24),
		system("监测计时区间", 15, 24), system("系统快照可读区间", 15, 24), end(30))
	summaryJournal(t, base, "second", begin(36, 6),
		op(1, 39, 2, "通过 Master 点击账号"), op(1, 39, 2, "Master 发起激活请求"),
		receipt(1, 901, 0, 40, 2, "通过 Master 激活已有实例"),
		op(1, 43, 3, "通过 Master 点击账号"), op(1, 43, 3, "Master 发起激活请求"),
		receipt(1, 901, 0, 44, 3, "通过 Master 激活已有实例"),
		covered(1, 901, 0, 39, 48), covered(2, 902, 17, 43, 49),
		system("监测计时区间", 39, 49), system("系统快照可读区间", 39, 49),
		seen(2, 902, 17, 50, "观察到运行实例"), op(1, 51, 5, "通过 Master 点击账号"), op(1, 51, 5, "Master 发起启动请求"), unverified,
		seen(1, 901, 0, 55, "观察到运行实例"),
		op(5, 56, 4, "通过 Master 点击账号"), op(5, 56, 4, "Master 发起启动请求"),
		op(5, 57, 4, "Master 操作取消"), end(58))
	summaryJournal(t, base, "reused", begin(63, 62), seen(1, 901, 64, 64, "观察到运行实例"), end(65))
	summaryJournal(t, base, "historic", seen(4, 904, -172800, -172800, "观察到运行实例"))
}

func TestRunSummaryLegacyAndPostHoc(t *testing.T) {
	base := localTemp(t)
	logPath := filepath.Join(base, "comparison-only.log")
	content := auditLine(summaryAt(31), "127.0.0.1:54001", "(Claude)")
	if err := os.WriteFile(logPath, []byte(content), 0600); err != nil {
		t.Fatal(err)
	}
	t.Run("only-selected-log", func(t *testing.T) {
		got := readReport(base, command{Hours: 1, Log: logPath}, summaryAt(3620))
		if got.err != nil {
			t.Fatal(got.err)
		}
		assertSummary(t, got.text, summaryOracle{})
		if !strings.Contains(got.text, "缺少监测凭据 1 条") || !strings.Contains(got.text, "已由本机实例逐条核实 0 条") {
			t.Error("必须保留独立代理线索，且不能归为一次桌面运行")
		}
	})
	summaryJournal(t, base, "legacy",
		entry{Time: summaryAt(30), Account: 1, BornMS: summaryAt(29).UnixMilli(), Kind: "观察到运行实例"},
		entry{Time: summaryAt(33), Account: 2, RootPID: 907, Kind: "观察到运行实例"},
		entry{Time: summaryAt(34), Account: 1, BornMS: summaryAt(29).UnixMilli(), FromMS: summaryAt(30).UnixMilli(), Kind: "实例计时"},
		entry{Time: summaryAt(35), Account: 2, BornMS: summaryAt(32).UnixMilli(), Protocol: "UDP", Kind: "本地端点，目的地未知"})
	for _, tc := range []struct {
		name            string
		account, legacy int
	}{{"all", 0, 4}, {"account01", 1, 2}, {"account03", 3, 0}} {
		t.Run("legacy-"+tc.name, func(t *testing.T) {
			got := readReport(base, command{Account: tc.account, Hours: 1, Log: logPath}, summaryAt(3620))
			if got.err != nil {
				t.Fatal(got.err)
			}
			assertSummary(t, got.text, summaryOracle{})
			if tc.legacy > 0 && !strings.Contains(got.text, fmt.Sprintf("旧记录缺少完整实例身份 %d 条", tc.legacy)) {
				t.Errorf("缺少所选账号的旧记录条数 %d", tc.legacy)
			}
			if tc.legacy == 0 && strings.Contains(got.text, "旧记录缺少完整实例身份") {
				t.Error("未按账号过滤旧凭据")
			}
			if tc.legacy > 0 && (!strings.Contains(got.text, "账号 01　已监测运行 00:00:04") || !strings.Contains(got.text, "账号级历史计时含无法归并到单次运行的记录")) {
				t.Error("旧计时应单独留在账号级，不能丢弃或归并到一个猜测的实例")
			}
		})
	}
}

type summaryOracle struct {
	total, newRuns, existing   int
	created, returned, unknown int
	sampling, master           [3]int // complete / located gap / insufficient
	masterWithoutSampling      int
}

func TestRunSummaryOnlyTimingCrossesWindow(t *testing.T) {
	base := localTemp(t)
	// The observation anchor predates the filter. The instance checkpoint
	// alone still proves coverage even without a global timing checkpoint.
	summaryJournal(t, base, "checkpoint",
		entry{Time: summaryAt(11), Kind: "观察到运行实例", Account: 1, RootPID: 901, BornMS: summaryAt(10).UnixMilli()},
		entry{Time: summaryAt(30), Kind: "实例计时", Account: 1, RootPID: 901, BornMS: summaryAt(10).UnixMilli(), FromMS: summaryAt(11).UnixMilli()})
	got := readReport(base, command{Hours: 1}, summaryAt(3620))
	if got.err != nil {
		t.Fatal(got.err)
	}
	assertSummary(t, got.text, summaryOracle{1, 0, 1, 0, 0, 1, [3]int{1, 0, 0}, [3]int{0, 1, 0}, 0})
	if strings.Contains(got.text, "无已保存的观测") || !strings.Contains(got.text, "已覆盖 10000 毫秒 / 所选时段内已核实存续 10000 毫秒") {
		t.Error("窗口内的计时凭据应能单独证明实例存在并计算覆盖")
	}
	if !strings.Contains(got.text, "缺少本机整体采样的计时凭据") || !strings.Contains(got.text, "至少一个实例受监测 00:00:10") {
		t.Error("缺失全机计时仍应如实报告已核实的实例覆盖并集")
	}
}

func assertSummary(t *testing.T, text string, want summaryOracle) {
	t.Helper()
	sampling := fmt.Sprintf("完整 %d 次，有可定位缺口 %d 次，资料不足 %d 次", want.sampling[0], want.sampling[1], want.sampling[2])
	master := fmt.Sprintf("完整 %d 次，有可定位缺口 %d 次，资料不足 %d 次", want.master[0], want.master[1], want.master[2])
	expect := []string{
		"本时段运行摘要", fmt.Sprintf("窗口内见过的可区分运行 %d 次", want.total),
		fmt.Sprintf("系统创建时间在窗口内 %d 次，窗口前已存在 %d 次", want.newRuns, want.existing),
		fmt.Sprintf("已核实由 Master 创建 %d 次，只有 Master 请求及返回 %d 次，来源未知 %d 次", want.created, want.returned, want.unknown),
		"有效采样覆盖　" + sampling, "Master 存续证据　" + master,
		fmt.Sprintf("有 Master 存续区间但缺少实例有效采样 %d 次", want.masterWithoutSampling),
		"没有可核实的外部入口证据", "完全没有证据的运行次数未知",
	}
	for _, field := range expect {
		if !strings.Contains(text, field) {
			t.Errorf("摘要缺少 %q", field)
		}
	}
	if sections := strings.Count(text, " · 本次运行 PID "); sections != want.total {
		t.Errorf("摘要实例数须与可定位的运行段一致：导出 %d 段，预期 %d", sections, want.total)
	}
	start := strings.Index(text, "本时段运行摘要")
	for _, detail := range []string{"Clash 本地日志核对", "观察到联网活动的分钟", " · 本次运行 PID "} {
		if index := strings.Index(text, detail); index >= 0 && (start < 0 || start > index) {
			t.Errorf("运行摘要应在 %q 之前", detail)
		}
	}
	var actualMaster, actualSampling [3]int
	for _, line := range strings.Split(text, "\n") {
		if !strings.HasPrefix(line, "覆盖分类　") {
			continue
		}
		for i, category := range []string{"完整", "有可定位缺口", "资料不足"} {
			if strings.Contains(line, "Master 存续证据 "+category) {
				actualMaster[i]++
			}
			if strings.Contains(line, "实例有效采样 "+category) {
				actualSampling[i]++
			}
		}
	}
	if actualMaster != want.master || actualSampling != want.sampling {
		t.Errorf("逐段分类与预期不符，Master=%v、实例有效采样=%v", actualMaster, actualSampling)
	}
}

func TestRunSummaryOperationSchedule(t *testing.T) {
	for _, platform := range []string{"Windows", "macOS"} {
		t.Run(platform, func(t *testing.T) {
			base := localTemp(t)
			summarySchedule(t, base, platform)
			created, returned := 1, 0
			if platform == "macOS" {
				created, returned = 0, 1
			}
			for _, tc := range []struct {
				name        string
				hours, slot int
				want        summaryOracle
				durations   []string
			}{
				{"24h-all", 24, 0, summaryOracle{4, 4, 0, created, returned, 3, [3]int{1, 2, 1}, [3]int{2, 1, 1}, 2},
					[]string{"至少一个实例受监测 00:00:19", "已覆盖 18000 毫秒 / 所选时段内已核实存续 55000 毫秒", "已覆盖 12000 毫秒 / 所选时段内已核实存续 33000 毫秒", "已覆盖 4000 毫秒 / 所选时段内已核实存续 4000 毫秒", "仅有单次观测点"}},
				{"1h-all", 1, 0, summaryOracle{4, 1, 3, created, returned, 3, [3]int{1, 2, 1}, [3]int{3, 0, 1}, 2},
					[]string{"至少一个实例受监测 00:00:14", "已覆盖 13000 毫秒 / 所选时段内已核实存续 35000 毫秒", "已覆盖 10000 毫秒 / 所选时段内已核实存续 30000 毫秒", "已覆盖 3000 毫秒 / 所选时段内已核实存续 3000 毫秒"}},
				{"7d-all", 168, 0, summaryOracle{5, 5, 0, created, returned, 4, [3]int{1, 2, 2}, [3]int{2, 1, 2}, 2}, []string{"至少一个实例受监测 00:00:19"}},
				{"1h-reused", 1, 1, summaryOracle{2, 1, 1, 0, 0, 2, [3]int{0, 1, 1}, [3]int{1, 0, 1}, 1}, []string{"通过 Master 激活已有实例", "真实退出时间未知"}},
				{"1h-late-filter", 1, 2, summaryOracle{1, 0, 1, created, returned, 0, [3]int{0, 1, 0}, [3]int{1, 0, 0}, 1}, []string{"账号 02 · 本次运行 PID 902"}},
				{"1h-cancelled-only", 1, 5, summaryOracle{}, []string{"Master 操作取消"}},
			} {
				t.Run(tc.name, func(t *testing.T) {
					got := readReport(base, command{Hours: tc.hours, Account: tc.slot}, summaryAt(3620))
					if got.err != nil {
						t.Fatal(got.err)
					}
					assertSummary(t, got.text, tc.want)
					for _, fragment := range tc.durations {
						if !strings.Contains(got.text, fragment) {
							t.Errorf("证据明细缺少 %q", fragment)
						}
					}
					if platform == "macOS" && strings.Contains(got.text, "已核实由 Master 启动") {
						t.Error("系统回调被提升为创建证明")
					}
				})
			}
		})
	}
}

func TestRunSummaryMasterWithoutSamplingNeedsIntervalDifference(t *testing.T) {
	for _, tc := range []struct {
		label           string
		masterBirth     int
		sampled         bool
		master          [3]int
		intersectingGap int
	}{
		{"sample-covers-exactly-master", 20, true, [3]int{0, 1, 0}, 0},
		{"known-lifetime-no-sampling", 5, false, [3]int{1, 0, 0}, 1},
	} {
		t.Run(tc.label, func(t *testing.T) {
			base := localTemp(t)
			rows := []entry{{Time: summaryAt(20), Kind: "开始记录", MasterBornMS: summaryAt(tc.masterBirth).UnixMilli()}}
			seen := entry{Time: summaryAt(30), Kind: "观察到运行实例", Account: 1, RootPID: 901, BornMS: summaryAt(10).UnixMilli()}
			if tc.sampled {
				covered := seen
				covered.Kind = "实例计时"
				covered.FromMS = summaryAt(20).UnixMilli()
				rows = append(rows, covered)
			}
			rows = append(rows, seen, entry{Time: summaryAt(30), Kind: "停止记录"})
			summaryJournal(t, base, "difference", rows...)
			got := readReport(base, command{Hours: 24}, summaryAt(3620))
			if got.err != nil {
				t.Fatal(got.err)
			}
			assertSummary(t, got.text, summaryOracle{1, 1, 0, 0, 0, 1, [3]int{0, 1, 0}, tc.master, tc.intersectingGap})
			masterClass := "有可定位缺口"
			coveredMS := 10000
			if !tc.sampled {
				masterClass = "完整"
				coveredMS = 0
			}
			for _, detail := range []string{
				"覆盖分类　Master 存续证据 " + masterClass + "　实例有效采样 有可定位缺口",
				fmt.Sprintf("已覆盖 %d 毫秒 / 所选时段内已核实存续 20000 毫秒", coveredMS),
			} {
				if !strings.Contains(got.text, detail) {
					t.Errorf("缺少单次运行证据 %q", detail)
				}
			}
		})
	}
}

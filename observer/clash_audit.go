package main

import (
	"bufio"
	"bytes"
	"crypto/sha256"
	"fmt"
	"io"
	"os"
	"path/filepath"
	"sort"
	"strings"
	"time"
)

// This digest correlates a previously attributed local event without recording the
// raw Clash line, process name, local address or port in its attribution index.
func clashKey(e evidence) string {
	digest := sha256.Sum256([]byte(fmt.Sprintf("%d|%s|%s|%s|%d|%s|%t|%t|%t", e.When.UnixNano(), e.Proto, e.Local, strings.ToLower(e.Host), e.Port, e.Node, e.Failed, e.ProcessHint, e.OtherProcess)))
	return fmt.Sprintf("%x", digest[:16])
}

func privateSourceID(s string) string {
	digest := sha256.Sum256([]byte(s))
	return fmt.Sprintf("%x", digest[:16])
}

// Older journals had only a content digest. Preserve those events in their
// original run; they cannot establish which file was being read.
func sourceRecordKey(e evidence) string {
	if e.FileID == "" {
		return clashKey(e)
	}
	return privateSourceID(fmt.Sprintf("%s|%d|%s|%s", e.FileID, e.Offset, clashKey(e), e.Rule))
}

func within(intervals []period, ms int64) bool {
	i := sort.Search(len(intervals), func(i int) bool { return intervals[i].to >= ms })
	return i < len(intervals) && intervals[i].from <= ms
}

func auditClash(path string, account int, since, now time.Time, monitor []period, attributed map[string]int, history *runHistory, usNodes map[string]bool) (string, string) {
	const header = "\nClash 本地日志核对\n"
	ext := strings.ToLower(filepath.Ext(path))
	if ext != ".log" && ext != ".jsonl" {
		return header + "文件类型不支持，核对结果未知。\n", ""
	}
	f, err := openInput(path)
	if err != nil {
		return header + "所选本机日志不可读，核对结果未知。\n", ""
	}
	defer f.Close()
	st, err := f.Stat()
	if err != nil {
		return header + "无法取得日志大小，核对结果未知。\n", ""
	}
	fileID := clashFileIdentity(f)
	const limit = 16 << 20
	start := max(int64(0), st.Size()-limit)
	reader := bufio.NewReaderSize(io.NewSectionReader(f, start, st.Size()-start), 8192)
	skip := false
	if start > 0 {
		var prev [1]byte
		_, err := f.ReadAt(prev[:], start-1)
		skip = err != nil || prev[0] != '\n'
	}
	type candidate struct {
		when                      time.Time
		processHint, otherProcess bool
		account                   int
		decision                  string
	}
	seen := map[string]int{}
	var candidates []candidate
	offset := start
	var matched, hintOn, hintMissing, domainOnly, domainMissing, other, invalid, repeated int
	var examples, domainExamples []string
	for {
		lineOffset := offset
		raw, e := reader.ReadSlice('\n')
		offset += int64(len(raw))
		if e == bufio.ErrBufferFull {
			if !skip {
				invalid++
			}
			skip = true
			continue
		}
		if e == io.EOF {
			if len(raw) > 0 && !skip {
				invalid++
			}
			break
		}
		if e != nil {
			return header + "读取中断，核对结果未知。\n", ""
		}
		if skip {
			skip = false
			continue
		}
		raw = bytes.TrimSpace(raw)
		fact, ok := parseLine(raw)
		if !ok || fact.When.IsZero() {
			if bytes.Contains(raw, []byte("[TCP]")) || bytes.Contains(raw, []byte("[UDP]")) {
				invalid++
			}
			continue
		}
		if fact.When.Before(since) || fact.When.After(now) {
			continue
		}
		fact.FileID, fact.Offset = fileID, lineOffset
		n := 0
		if fileID != "" && (history == nil || fact.When.UnixMilli() > history.clashTruncated[fileID]) {
			n = attributed[sourceRecordKey(fact)]
		}
		if n <= 0 && !fact.ProcessHint && !isService(fact.Host) {
			continue
		}
		key := clashKey(fact)
		if idx, ok := seen[key]; ok {
			repeated++
			// The first occurrence may predate live recording. A separately
			// matched later occurrence can establish this same connection.
			if n > 0 {
				old := candidates[idx].account
				if old == 0 {
					candidates[idx].account = n
				} else if old != n {
					candidates[idx].account = -1
				}
			}
			continue
		}
		seen[key] = len(candidates)
		decision := "节点未核对"
		switch {
		case fact.Failed || strings.EqualFold(fact.Node, "REJECT") || strings.EqualFold(fact.Node, "REJECT-DROP"):
			decision = "失败或拒绝"
		case strings.EqualFold(fact.Node, "DIRECT"):
			decision = "DIRECT"
		case usNodes[fact.Node]:
			decision = "匹配本次指定美国节点"
		case len(usNodes) > 0:
			decision = "清单外节点"
		}
		candidates = append(candidates, candidate{fact.When, fact.ProcessHint, fact.OtherProcess, n, decision})
	}
	decisions := map[string]int{}
	var earliest time.Time
	for _, fact := range candidates {
		if n := fact.account; n > 0 {
			if account == 0 || account == n {
				matched++
			}
			continue
		}
		if fact.otherProcess {
			other++
			continue
		}
		if !fact.processHint {
			domainOnly++
			if !within(monitor, fact.when.UnixMilli()) {
				domainMissing++
				if len(domainExamples) < 5 {
					domainExamples = append(domainExamples, fact.when.Local().Format("01-02 15:04:05"))
				}
			}
			continue
		}
		if within(monitor, fact.when.UnixMilli()) {
			hintOn++
		} else {
			hintMissing++
			if len(examples) < 5 {
				examples = append(examples, fact.when.Local().Format("01-02 15:04:05"))
			}
		}
		decisions[fact.decision]++
		if earliest.IsZero() || fact.when.Before(earliest) {
			earliest = fact.when
		}
	}
	result := header
	if !earliest.IsZero() {
		result += fmt.Sprintf("未绑定桌面实例的 Claude 同名进程线索：最早 %s，DIRECT %d 条，匹配本次指定美国节点 %d 条，清单外节点 %d 条，失败或拒绝 %d 条，节点未核对 %d 条。仅说明所选日志记载的决策；可能来自 CLI，不能确定桌面启动时间或公网出口。\n",
			stamp(earliest.UnixMilli()), decisions["DIRECT"], decisions["匹配本次指定美国节点"], decisions["清单外节点"], decisions["失败或拒绝"], decisions["节点未核对"])
	}
	if fileID != "" && history != nil && history.clashFiles[fileID] {
		result += "有录制当时读取这份文件的凭据。逐流归属另按同一文件、行位置、连接字段和实例套接字核对。\n"
	} else {
		result += "缺少录制当时读取这份文件的凭据。本次为事后核对；时间落在系统监测区间只证明当时有系统采样。\n"
	}
	if history != nil && history.clashTruncated[fileID] > 0 {
		result += "曾观察到本文件被截断；截断及之前的旧行位置无法认领当前记录。\n"
	}
	if history != nil && history.clashUnidentified {
		result += "部分记录缺少实时文件标识，旧有逐流判断仅保留在原运行记录，无法追认本次文件。\n"
	}
	if account > 0 {
		result += fmt.Sprintf("账号 %02d 唯一匹配 %d 条。以下进程名线索属于全机，账号未知。\n", account, matched)
	} else {
		result += fmt.Sprintf("已由本机实例逐条核实 %d 条。\n", matched)
	}
	result += fmt.Sprintf("Clash 标有 Claude 进程名、账号未知：落在有效监测时段 %d 条；缺少监测凭据 %d 条。\n", hintOn, hintMissing)
	if account == 0 && matched+hintOn+hintMissing > 0 {
		result += fmt.Sprintf("本次文件的候选记录 %d/%d 有历史逐流匹配或同期系统采样。此比值的分母是候选条数，文件历史可读时段见各运行段。\n", matched+hintOn, matched+hintOn+hintMissing)
	}
	if matched+hintOn+hintMissing == 0 {
		result += "所选范围缺少可归属实例或标有 Claude 进程名的记录，桌面端覆盖率未知。\n"
	}
	if len(examples) > 0 {
		result += "缺少监测凭据的记录时间（最多五条） " + strings.Join(examples, "，") + "。\n"
	}
	result += fmt.Sprintf("仅服务域名 %d 条，其他进程 %d 条，重复 %d 条。以上区分连接记录和进程名线索，不能换算成使用时长。\n", domainOnly, other, repeated)
	if domainOnly > 0 {
		result += fmt.Sprintf("仅域名的记录中，%d 条位于有效监测时段，%d 条缺少监测凭据，来源应用未知。\n", domainOnly-domainMissing, domainMissing)
		if len(domainExamples) > 0 {
			result += "仅域名且缺少监测凭据的时间（最多五条） " + strings.Join(domainExamples, "，") + "。\n"
		}
	}
	if start > 0 {
		result += "日志较大，只核对文件末尾 16 MiB。\n"
	}
	if invalid > 0 {
		result += fmt.Sprintf("有 %d 条记录超长、缺少时间或无法解析，未纳入。\n", invalid)
	}
	end, e := f.Stat()
	current, pathErr := checkedLocal(path)
	if e != nil || pathErr != nil || !os.SameFile(current, st) || end.Size() < st.Size() {
		return header + "核对时所选日志已轮换、截断或不可读，结果未知，请重新预览。\n", ""
	}
	return result + "进程名可能包含同名 CLI。仅覆盖用户所选文件，未经过 Clash、未写日志或已轮换到其他文件的活动无法核对。休眠或采集失败也会缺少监测凭据。\n", fileID
}

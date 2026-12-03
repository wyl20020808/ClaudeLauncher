package main

import (
	"regexp"
	"time"
)

// Only the existing manual host paths send these facts. The observer has no
// outgoing command for requesting a launch or activating a window.
var attemptID = regexp.MustCompile("(?i)^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$")

type launchAttempt struct {
	account        int
	click, request int64
	point          string
	pid            int
	born           int64
	activationPID  int
	activationBorn int64
}

var launchKinds = map[string]string{
	"activate_request": "Master 发起激活请求",
	"click":            "通过 Master 点击账号", "request": "Master 发起启动请求",
	"failed": "Master 操作失败", "cancelled": "Master 操作取消",
	"returned": "启动调用已返回", "unverified": "Master 操作结果未核实",
	"returned_instance": "Master 发起过请求，创建来源未知",
	"created":           "已核实由 Master 启动", "activated": "通过 Master 激活已有实例",
}

var entryPoints = map[string]string{"window": "主窗口", "tray": "通知区域", "menu": "菜单栏", "sync": "同步窗口", "hotkey": "快捷键"}

func stopExplanation(reason string) string {
	switch reason {
	case "pause":
		return "用户暂停"
	case "disabled":
		return "用户关闭自动记录"
	case "quit":
		return "Master 退出"
	case "close":
		return "详情关闭"
	}
	return "记录结束，原因未知"
}

func (c *controller) launch(cmd command) {
	c.acceptLaunch(cmd, time.Now().UTC())
}
func (c *controller) acceptLaunch(cmd command, now time.Time) {
	if c.journal == nil || !attemptID.MatchString(cmd.Attempt) || cmd.Account < 1 || cmd.Account > 10 || launchKinds[cmd.Stage] == "" {
		return
	}
	// The pipe and attempt table belong to this recording session. Discard
	// callbacks left over from a previous authorization or another account.
	if cmd.AsOfMS <= 0 || cmd.AsOfMS < c.engine.started.UnixMilli() || cmd.AsOfMS > now.UnixMilli() {
		return
	}
	a, known := c.attempts[cmd.Attempt]
	if cmd.Stage == "click" {
		if known {
			return
		}
		for id, old := range c.attempts {
			if cmd.AsOfMS-old.click > time.Hour.Milliseconds() {
				delete(c.attempts, id)
			}
		}
		if len(c.attempts) >= 256 {
			return
		}
		a = launchAttempt{account: cmd.Account, click: cmd.AsOfMS}
		if entryPoints[cmd.EntryPoint] != "" {
			a.point = cmd.EntryPoint
		}
	} else if !known || a.account != cmd.Account || cmd.AsOfMS < a.click {
		return
	}
	row := entry{Time: time.UnixMilli(cmd.AsOfMS).UTC(), Account: cmd.Account, Kind: launchKinds[cmd.Stage], Attempt: cmd.Attempt, EntryPoint: a.point}
	switch cmd.Stage {
	case "activate_request":
		a.activationPID, a.activationBorn = cmd.PID, cmd.Born
	case "returned":
		if cmd.PID > 0 && cmd.Born > 0 && cmd.Born <= cmd.AsOfMS {
			a.pid, a.born = cmd.PID, cmd.Born
			row.ReturnedPID, row.ReturnedBorn = cmd.PID, cmd.Born
		}
	case "request":
		if a.request != 0 {
			return
		}
		a.request = cmd.AsOfMS
	case "created", "returned_instance", "activated":
		if cmd.PID <= 0 || cmd.Born <= 0 || cmd.Born > cmd.AsOfMS ||
			(cmd.Stage == "activated" && (cmd.PID != a.activationPID || cmd.Born != a.activationBorn)) ||
			(cmd.Stage != "activated" && (a.request == 0 || a.pid != cmd.PID || a.born != cmd.Born)) ||
			(cmd.Stage == "created" && cmd.Born < a.request) {
			row.Kind = launchKinds["unverified"]
		} else {
			row.RootPID, row.BornMS = cmd.PID, cmd.Born
		}
	}
	switch cmd.Stage {
	case "click", "request", "activate_request", "returned":
		c.attempts[cmd.Attempt] = a
	default:
		delete(c.attempts, cmd.Attempt)
	}
	c.record(row)
}

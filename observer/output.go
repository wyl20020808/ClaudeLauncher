package main

import (
	"errors"
	"os"
	"regexp"
	"time"
)

var capacityError = errors.New("本工具记录容量或文件数已达到上限")
var brokerFileName = regexp.MustCompile(`^(session|report)-[0-9]{8}T[0-9]{6}Z-[0-9a-f]{32}\.(jsonl|txt)$`)

var acceptBrokerHandle func(*journal, command) (*os.File, error)

type retiredWrite struct {
	scope string
	at    time.Time
}

type writeRequest struct {
	id, scope string
	bytes     int64
	ready     func(*journal, string, error)
	timeout   <-chan time.Time
}

func (j *journal) measureOutput(size int64, alreadyCreated bool) error {
	items, err := j.entries()
	if err != nil {
		return err
	}
	if !alreadyCreated && len(items) >= 4096 {
		return capacityError
	}
	j.used = 0
	for _, item := range items {
		j.used += item.Size()
	}
	if size <= 0 || size > journalLimit-j.used {
		return capacityError
	}
	return nil
}

func outputFailure(err error) error {
	switch {
	case errors.Is(err, capacityError):
		return capacityError
	case errors.Is(err, os.ErrPermission):
		return errors.New("没有所需的记录文件权限")
	case errors.Is(err, unsafePath):
		return errors.New("专属记录目录或文件身份无法核实")
	}
	return errors.New("无法使用本工具记录文件，请检查磁盘空间和目录状态")
}

// The Windows recorder never creates an output directory or opens a path for
// write. It continues to sample while the trusted host handles a user export.
func (c *controller) requestOutput(cmd command, scope string, size int64, ready func(*journal, string, error)) {
	if c.brokered {
		if c.writes[scope] != nil || !attemptID.MatchString(cmd.WriteID) {
			ready(nil, "", errors.New("缺少有效的单次写入授权，或上一次授权仍在处理"))
			return
		}
		j, err := recordDirectory(c.base, false)
		if err == nil {
			err = j.measureOutput(size, false)
			j.close()
		} else if errors.Is(err, os.ErrNotExist) {
			err = nil
		}
		if err != nil {
			ready(nil, "", outputFailure(err))
			return
		}
		if c.writes == nil {
			c.writes = map[string]*writeRequest{}
		}
		c.writes[scope] = &writeRequest{id: cmd.WriteID, scope: scope, bytes: size, ready: ready, timeout: time.After(20 * time.Second)}
		c.output(reply{Type: "write_request", Scope: scope, WriteID: cmd.WriteID})
		return
	}
	j, err := recordDirectory(c.base, true)
	name := ""
	if err == nil {
		err = j.measureOutput(size, false)
		if err == nil {
			suffix := ".jsonl"
			if scope == "report" {
				suffix = ".txt"
			}
			j.file, name, err = j.newFile(scope+"-", suffix)
		}
	}
	if err != nil {
		j.close()
		ready(nil, "", outputFailure(err))
		return
	}
	ready(j, name, nil)
}

func (c *controller) cancelWrite(scope string) {
	c.retireWrite(scope, errors.New("已取消本次写入授权"))
}

func (c *controller) retireWrite(scope string, cause error) {
	if p := c.writes[scope]; p != nil {
		delete(c.writes, scope)
		if c.retired == nil {
			c.retired = map[string]retiredWrite{}
		}
		now := time.Now()
		for id, r := range c.retired {
			if now.Sub(r.at) > time.Minute {
				delete(c.retired, id)
			}
		}
		if len(c.retired) < 256 {
			c.retired[p.id] = retiredWrite{p.scope, now}
		}
		p.ready(nil, "", cause)
	}
}

func (c *controller) receiveOutput(cmd command) {
	if !c.brokered {
		return
	}
	p := c.writes[cmd.Scope]
	matches := p != nil && cmd.WriteID == p.id && cmd.Scope == p.scope
	if !matches {
		// Never wrap or close a numeric handle from an unsolicited/replayed
		// response. An in-flight grant revoked locally may need disposal.
		if old, ok := c.retired[cmd.WriteID]; !ok || old.scope != cmd.Scope {
			return
		}
		delete(c.retired, cmd.WriteID)
	} else {
		delete(c.writes, cmd.Scope)
	}
	if cmd.FileHandle == 0 || cmd.Failure != "" {
		if !matches {
			return
		}
		err := errors.New("宿主未能提供授权的输出文件")
		switch cmd.Failure {
		case "cancelled":
			err = errors.New("宿主已取消本次写入授权")
		case "denied":
			err = outputFailure(os.ErrPermission)
		case "unsafe":
			err = outputFailure(unsafePath)
		case "capacity":
			err = capacityError
		case "io":
			err = outputFailure(os.ErrInvalid)
		}
		p.ready(nil, "", err)
		return
	}
	m := brokerFileName.FindStringSubmatch(cmd.FileName)
	if len(m) != 3 || m[1] != cmd.Scope || (cmd.Scope == "session") != (m[2] == "jsonl") || acceptBrokerHandle == nil {
		if matches {
			p.ready(nil, "", outputFailure(unsafePath))
		}
		return
	}
	j, err := recordDirectory(c.base, false)
	if err == nil {
		j.file, err = acceptBrokerHandle(j, cmd)
	}
	if !matches {
		j.close()
		return
	}
	if err == nil {
		err = j.measureOutput(p.bytes, true)
	}
	if err != nil {
		j.close()
		p.ready(nil, "", outputFailure(err))
		return
	}
	p.ready(j, cmd.FileName, nil)
}

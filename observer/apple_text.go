package main

import (
	"encoding/csv"
	"io"
	"net/netip"
	"strconv"
	"strings"
	"time"
)

func psTable(text string) map[int]processInfo {
	p := map[int]processInfo{}
	for _, line := range strings.Split(text, "\n") {
		fields := strings.Fields(line)
		if len(fields) < 8 {
			continue
		}
		pid, e := strconv.Atoi(fields[0])
		parent, pe := strconv.Atoi(fields[1])
		date, de := time.Parse("Mon Jan 2 15:04:05 2006", strings.Join(fields[2:7], " "))
		if e != nil || pe != nil || de != nil {
			continue
		}
		image := strings.Join(fields[7:], " ")
		if !strings.Contains(image, "/Claude.app/Contents/") {
			continue
		}
		p[pid] = processInfo{parent, date.UnixMilli(), image}
	}
	return p
}
func appleEndpoint(s string) netip.AddrPort {
	if ap, e := netip.ParseAddrPort(s); e == nil {
		return normalize(ap)
	}
	// nettop writes unbracketed IPv6 endpoints with a dot before the port.
	pos := strings.LastIndexByte(s, '.')
	if pos < 0 {
		return netip.AddrPort{}
	}
	return endpoint(s[:pos], s[pos+1:])
}

// nettop uses mixed case for TCP states; lsof uses BSD's underscore spelling.
func appleState(raw string) string {
	switch s := strings.ToLower(raw); s {
	case "synsent", "syn_sent":
		return "syn-sent"
	case "synreceived", "synrcvd", "syn_received", "syn_rcvd":
		return "syn-received"
	case "listen", "listening":
		return "listen"
	case "":
		return "observed"
	default:
		return s
	}
}

func nettopRows(text string) ([]flow, bool) {
	reader := csv.NewReader(strings.NewReader(text))
	reader.FieldsPerRecord = -1
	reader.TrimLeadingSpace = true
	cols := map[string]int{}
	pid := 0
	valid := false
	rows := []flow{}
	for {
		parts, err := reader.Read()
		if err == io.EOF {
			break
		}
		if err != nil || len(parts) < 2 {
			continue
		}
		header := false
		for _, v := range parts {
			if strings.TrimSpace(v) == "bytes_in" {
				for k, h := range parts {
					cols[strings.TrimSpace(h)] = k
				}
				valid = true
				header = true
				pid = 0
				break
			}
		}
		if header || !valid {
			continue
		}
		field := func(name string) string {
			if j, ok := cols[name]; ok && j < len(parts) {
				return strings.TrimSpace(parts[j])
			}
			return ""
		}
		label := ""
		// Log mode optionally inserts a timestamp before the process/flow column.
		index := 0
		if _, ok := cols["time"]; ok {
			index = 1
		}
		label = strings.TrimSpace(parts[index])
		if label == "" {
			pid = 0
			continue
		}
		f := strings.Fields(label)
		if len(f) < 2 || !strings.Contains(f[1], "<->") {
			pid = 0
			if pos := strings.LastIndexByte(label, '.'); pos > 0 {
				pid, _ = strconv.Atoi(label[pos+1:])
			}
			continue
		}
		if pid <= 0 {
			continue
		}
		proto := strings.ToUpper(f[0])
		switch proto {
		case "TCP4", "TCP6":
			proto = "TCP"
		case "UDP4", "UDP6":
			proto = "UDP"
		default:
			continue
		}
		left, right, _ := strings.Cut(f[1], "<->")
		item := flow{PID: pid, Proto: proto, Local: appleEndpoint(left), Peer: appleEndpoint(right), Interface: field("interface"), State: appleState(field("state"))}
		if !item.Local.IsValid() {
			continue
		}
		if n, e := strconv.ParseUint(field("bytes_in"), 10, 64); e == nil {
			item.In = &n
		}
		if n, e := strconv.ParseUint(field("bytes_out"), 10, 64); e == nil {
			item.Out = &n
		}
		rows = append(rows, item)
	}
	return rows, valid
}
func lsofRows(text string) []flow {
	var result []flow
	var f flow
	var family string
	pid := 0
	finish := func() {
		if f.PID > 0 && f.Local.IsValid() && (f.Proto == "TCP" || f.Proto == "UDP") {
			result = append(result, f)
		}
	}
	for _, line := range strings.Split(text, "\n") {
		if len(line) < 2 {
			continue
		}
		v := strings.TrimSpace(line[1:])
		switch line[0] {
		case 'p':
			finish()
			f = flow{}
			family = ""
			pid, _ = strconv.Atoi(v)
		case 'f':
			finish()
			f = flow{PID: pid, State: "observed"}
			family = ""
		case 't':
			family = v
		case 'P':
			f.Proto = v
		case 'n':
			left, right, _ := strings.Cut(v, "->")
			f.Local = appleEndpoint(left)
			f.Peer = appleEndpoint(right)
			if strings.HasPrefix(left, "*:") {
				port := strings.TrimPrefix(left, "*:")
				switch family {
				case "IPv4":
					f.Local = endpoint("0.0.0.0", port)
				case "IPv6":
					f.Local = endpoint("::", port)
				}
			}
		case 'T':
			if v, ok := strings.CutPrefix(v, "ST="); ok {
				f.State = appleState(v)
			}
		}
	}
	finish()
	return result
}

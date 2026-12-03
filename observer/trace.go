package main

import (
	"encoding/binary"
	"errors"
	"fmt"
	"io"
	"net/netip"
	"os"
	"strings"
	"time"
)

// Read an existing pcapng file. Skip frame payloads and historic packets.
// The interface label is user-selected; a capture point alone cannot prove a public NAT address.
type wirePacket struct {
	when         time.Time
	proto        string
	src, dst     netip.AddrPort
	iface, state string
}
type captureInterface struct {
	name   string
	link   uint16
	units  uint64
	offset int64
}
type traceTail struct {
	file         *os.File
	path, wanted string
	pos          int64
	order        binary.ByteOrder
	interfaces   []captureInterface
}

func newTrace(path, iface string) (*traceTail, error) {
	if path == "" && iface == "" {
		return nil, nil
	}
	if !strings.HasSuffix(strings.ToLower(path), ".pcapng") || !validLabel(iface) && !(strings.HasPrefix(iface, `\Device\NPF_`) && len(iface) < 100) {
		return nil, errors.New("请提供本机 pcapng 路径和准确接口名称")
	}
	f, err := openInput(path)
	if err != nil {
		return nil, unsafePath
	}
	t := &traceTail{file: f, path: path, wanted: iface}
	st, err := f.Stat()
	if err != nil || st.Size() > 64<<20 {
		f.Close()
		return nil, errors.New("抓包文件超过初始读取上限")
	}
	_, _, err = t.blocks(st.Size(), false, 1000000)
	if err != nil {
		f.Close()
		return nil, errors.New("无法读取 pcapng 接口描述")
	}
	return t, nil
}
func (t *traceTail) close() {
	if t != nil && t.file != nil {
		t.file.Close()
	}
}
func (t *traceTail) read() ([]wirePacket, string) {
	if t == nil {
		return nil, ""
	}
	st, e := checkedLocal(t.path)
	if e != nil {
		return nil, "网卡证据文件不可读"
	}
	current, e := t.file.Stat()
	if e != nil {
		return nil, "网卡证据文件不可读"
	}
	if !os.SameFile(st, current) || st.Size() < t.pos {
		return nil, "网卡证据文件已轮换或截断，需重新选择"
	}
	packets, more, err := t.blocks(st.Size(), true, 5000)
	if err != nil {
		return packets, "网卡证据格式中断"
	}
	if more {
		return packets, "网卡证据存在采集积压"
	}
	for _, iface := range t.interfaces {
		if iface.name == t.wanted {
			switch iface.link {
			case 0, 1, 108, 228, 229:
				return packets, ""
			}
			return packets, "指定接口的链路格式不支持"
		}
	}
	return packets, "网卡记录未见指定接口"
}
func (t *traceTail) blocks(limit int64, live bool, maxBlocks int) ([]wirePacket, bool, error) {
	var records []wirePacket
	h := make([]byte, 12)
	for count := 0; t.pos+12 <= limit && count < maxBlocks; count++ {
		if _, e := t.file.ReadAt(h, t.pos); e != nil {
			return records, false, e
		}
		if string(h[:4]) == "\x0a\x0d\x0d\x0a" {
			switch string(h[8:12]) {
			case "\x4d\x3c\x2b\x1a":
				t.order = binary.LittleEndian
			case "\x1a\x2b\x3c\x4d":
				t.order = binary.BigEndian
			default:
				return records, false, errors.New("invalid section")
			}
			t.interfaces = nil
		}
		b := t.order
		if b == nil {
			return records, false, errors.New("missing section")
		}
		typ := b.Uint32(h)
		length := int64(b.Uint32(h[4:]))
		if length < 12 || length > 16<<20 || length%4 != 0 {
			return records, false, errors.New("invalid block")
		}
		if t.pos+length > limit {
			return records, false, nil
		}
		var tail [4]byte
		if _, e := t.file.ReadAt(tail[:], t.pos+length-4); e != nil || int64(b.Uint32(tail[:])) != length {
			return records, false, errors.New("invalid trailer")
		}
		switch typ {
		case 1:
			if length < 20 || length > 16384 || len(t.interfaces) > 1024 {
				return records, false, errors.New("invalid interface")
			}
			body := make([]byte, length-12)
			if _, err := t.file.ReadAt(body, t.pos+8); err != nil {
				return records, false, err
			}
			iface := captureInterface{link: b.Uint16(body), units: 1000000}
			for opt := body[8:]; len(opt) >= 4; {
				code, n := b.Uint16(opt), int(b.Uint16(opt[2:]))
				if code == 0 {
					break
				}
				n4 := (n + 3) &^ 3
				if len(opt) < 4+n4 {
					return records, false, errors.New("invalid option")
				}
				val := opt[4 : 4+n]
				switch code {
				case 2:
					if n <= 255 {
						iface.name = string(val)
					}
				case 9:
					if n == 1 {
						value := val[0]
						base := uint64(10)
						if value&128 != 0 {
							base = 2
							value &= 127
						}
						iface.units = 1
						for j := byte(0); j < value; j++ {
							if iface.units > 1000000000/base {
								iface.units = 0
								break
							}
							iface.units *= base
						}
					}
				case 14:
					if n == 8 {
						iface.offset = int64(b.Uint64(val))
					}
				}
				opt = opt[4+n4:]
			}
			t.interfaces = append(t.interfaces, iface)
		case 6:
			if !live {
				break
			}
			if length < 32 {
				return records, false, errors.New("short packet")
			}
			var meta [20]byte
			if _, e := t.file.ReadAt(meta[:], t.pos+8); e != nil {
				return records, false, e
			}
			id := b.Uint32(meta[:])
			if int64(id) >= int64(len(t.interfaces)) {
				return records, false, errors.New("bad interface id")
			}
			iface := t.interfaces[id]
			caplen := int64(b.Uint32(meta[12:]))
			if caplen > length-32 {
				return records, false, errors.New("bad capture length")
			}
			if iface.name != t.wanted || iface.units == 0 {
				break
			}
			ts := uint64(b.Uint32(meta[4:]))<<32 | uint64(b.Uint32(meta[8:]))
			sec := int64(ts/iface.units) + iface.offset
			when := time.Unix(sec, int64(ts%iface.units)*1000000000/int64(iface.units))
			r := io.NewSectionReader(t.file, t.pos+28, caplen)
			if p, ok := readHeaders(r, iface.link); ok {
				p.when = when
				p.iface = iface.name
				records = append(records, p)
			}
		}
		t.pos += length
	}
	return records, t.pos+12 <= limit, nil
}
func readHeaders(r io.Reader, link uint16) (wirePacket, bool) {
	var p wirePacket
	read := func(n int) []byte {
		b := make([]byte, n)
		if _, e := io.ReadFull(r, b); e != nil {
			return nil
		}
		return b
	}
	var typ uint16
	switch link {
	case 0, 108: // DLT_NULL and DLT_LOOP, including Npcap loopback.
		family := read(4)
		if family == nil {
			return p, false
		}
		for _, order := range []binary.ByteOrder{binary.LittleEndian, binary.BigEndian} {
			switch order.Uint32(family) {
			case 2:
				typ = 0x800
			case 10, 24, 28, 30:
				typ = 0x86dd
			}
		}
		if typ == 0 {
			return p, false
		}
	case 1:
		eth := read(14)
		if eth == nil {
			return p, false
		}
		typ = binary.BigEndian.Uint16(eth[12:])
		for tag := 0; tag < 2 && (typ == 0x8100 || typ == 0x88a8); tag++ {
			v := read(4)
			if v == nil {
				return p, false
			}
			typ = binary.BigEndian.Uint16(v[2:])
		}
	case 228:
		typ = 0x800
	case 229:
		typ = 0x86dd
	default:
		return p, false
	}
	var src, dst netip.Addr
	var proto byte
	switch typ {
	case 0x800:
		ip := read(20)
		if ip == nil || ip[0]>>4 != 4 || ip[0]&15 < 5 || binary.BigEndian.Uint16(ip[6:8])&0x1fff != 0 {
			return p, false
		}
		if n := int(ip[0]&15)*4 - 20; n > 0 && read(n) == nil {
			return p, false
		}
		src = netip.AddrFrom4([4]byte(ip[12:16]))
		dst = netip.AddrFrom4([4]byte(ip[16:20]))
		proto = ip[9]
	case 0x86dd:
		ip := read(40)
		if ip == nil || ip[0]>>4 != 6 {
			return p, false
		}
		src = netip.AddrFrom16([16]byte(ip[8:24]))
		dst = netip.AddrFrom16([16]byte(ip[24:40]))
		proto = ip[6]
		for i := 0; i < 8 && (proto == 0 || proto == 43 || proto == 60 || proto == 44); i++ {
			ext := read(2)
			if ext == nil {
				return p, false
			}
			if proto == 44 {
				frag := read(6)
				if frag == nil || binary.BigEndian.Uint16(frag)&0xfff8 != 0 {
					return p, false
				}
			} else if _, e := io.CopyN(io.Discard, r, int64(ext[1])*8+6); e != nil {
				return p, false
			}
			proto = ext[0]
		}
	default:
		return p, false
	}
	switch proto {
	case 6:
		p.proto = "TCP"
	case 17:
		p.proto = "UDP"
	default:
		return p, false
	}
	ports := read(4)
	if ports == nil {
		return p, false
	}
	p.src = netip.AddrPortFrom(src, binary.BigEndian.Uint16(ports))
	p.dst = netip.AddrPortFrom(dst, binary.BigEndian.Uint16(ports[2:]))
	p.state = "发包"
	if proto == 6 {
		flags := read(10)
		if flags == nil {
			return p, false
		}
		if flags[9]&2 != 0 && flags[9]&16 == 0 {
			p.state = "TCP SYN"
		} else if flags[9]&0x14 == 0x14 {
			p.state = "TCP RST/ACK"
		}
	}
	return p, true
}

func localRefusals(now time.Time, packets []wirePacket, ingress netip.AddrPort, previous, current map[flowKey]flow, owners map[int]owner, seen map[string]time.Time) []entry {
	if !ingress.IsValid() || len(packets) == 0 {
		return nil
	}
	type pending struct {
		key       flowKey
		ambiguous bool
	}
	sources := map[netip.AddrPort]pending{}
	for _, table := range []map[flowKey]flow{previous, current} {
		for k, f := range table {
			if f.Peer != ingress || f.Proto != "TCP" || f.State != "syn-sent" {
				continue
			}
			other, exists := sources[f.Local]
			sources[f.Local] = pending{k, other.ambiguous || exists && other.key != k}
		}
	}
	var rows []entry
	for _, pkt := range packets {
		if pkt.proto != "TCP" || pkt.state != "TCP RST/ACK" || pkt.src != ingress || now.Sub(pkt.when) > 10*time.Second || pkt.when.Sub(now) > 2*time.Second {
			continue
		}
		p, ok := sources[pkt.dst]
		if !ok || p.ambiguous {
			continue
		}
		id, ok := owners[p.key.pid]
		if !ok || id.born != p.key.born || id.born > pkt.when.UnixMilli() {
			continue
		}
		key := fmt.Sprintf("refused/%d/%d/%s/%s", p.key.pid, id.born, pkt.src, pkt.dst)
		if _, logged := seen[key]; logged {
			continue
		}
		seen[key] = now
		rows = append(rows, entry{Time: pkt.when.UTC(), Account: id.account, Kind: "本机代理入口拒绝连接", Protocol: "TCP", Endpoint: ingress.String(), Source: "系统 SYN-SENT 与入口返回的 TCP RST/ACK 匹配"})
	}
	return rows
}
func packetEvidence(now time.Time, packets []wirePacket, flows []flow, own map[int]owner, cache map[string]time.Time) []entry {
	var out []entry
	if len(packets) == 0 {
		return nil
	}
	type portKey struct {
		protocol string
		port     uint16
	}
	index := map[portKey][]flow{}
	for _, f := range flows {
		if f.State != "listen" && f.Local.IsValid() {
			k := portKey{f.Proto, f.Local.Port()}
			index[k] = append(index[k], f)
		}
	}
	for _, p := range packets {
		if now.Sub(p.when) > 10*time.Second || p.when.Sub(now) > 2*time.Second || !publicPeer(p.dst.Addr()) {
			continue
		}
		var candidates []flow
		for _, f := range index[portKey{p.proto, p.src.Port()}] {
			if f.Local.Addr() != p.src.Addr() && !(f.Proto == "UDP" && f.Local.Addr().IsUnspecified() && f.Local.Addr().BitLen() == p.src.Addr().BitLen()) {
				continue
			}
			if f.Peer.IsValid() && f.Peer != p.dst {
				continue
			}
			candidates = append(candidates, f)
		}
		if len(candidates) != 1 {
			continue
		}
		f := candidates[0]
		id, ok := own[f.PID]
		if !ok || id.born > p.when.UnixMilli() {
			continue
		}
		k := fmt.Sprintf("wire/%d/%d/%s/%s/%s", f.PID, id.born, p.proto, p.src, p.dst)
		_, seen := cache[k]
		cache[k] = now
		if seen || listenerFor(f, flows) {
			continue
		}
		out = append(out, entry{Time: p.when.UTC(), Account: id.account, Kind: "指定网卡已观察到外发", Protocol: p.proto, Endpoint: p.dst.String(), Source: "本地 pcapng · " + p.iface + " · " + p.state})
	}
	return out
}

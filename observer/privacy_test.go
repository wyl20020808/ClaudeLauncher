package main

import (
	"strings"
	"testing"
)

func TestPrivacySignals(t *testing.T) {
	for _, tc := range []struct {
		account                                       int
		kind, direction, proto, endpoint, match, want string
	}{
		{1, "外联路径待核验", "出站", "TCP", "[2606:4700:4700::1111]:53", "", "ipv6,dns"},
		{1, "外联路径待核验", "出站", "TCP", "[::ffff:10.0.0.1]:853", "", "dns853"},
		{1, "跳过指定显式入口", "出站", "TCP", "8.8.8.8:443", "", "bypass"},
		{2, "指定网卡已观察到外发", "", "UDP", "[fd00::1]:443", "", "udp443"},
		{2, "指定网卡已观察到外发", "", "UDP", "10.0.0.1:3478", "", "stun"},
		{2, "外联路径待核验", "未知", "TCP", "8.8.8.8:53", "", ""},
		{2, "外联路径待核验", "入站", "TCP", "8.8.8.8:53", "", ""},
		{2, "本地端点，目的地未知", "", "UDP", "", "", ""},
		{2, "外联路径待核验", "出站", "TCP", "127.0.0.1:53", "", ""},
		{2, "外联路径待核验", "出站", "TCP", "bad:53", "", ""},
		{0, "代理规则选择直连", "出站", "TCP", "8.8.8.8:53", "", ""},
		{11, "本机代理入口拒绝连接", "", "", "", "", ""},
		{1, "代理规则选择直连", "出站", "TCP", "8.8.8.8:53", "", "direct"},
		{1, "本机代理入口拒绝连接", "", "", "", "", "failed"},
		{1, "已观察到代理出站", "出站", "TCP", "test.invalid:53", "node-other", "node-other"},
	} {
		r := entry{Account: tc.account, Kind: tc.kind, Direction: tc.direction, Protocol: tc.proto, Endpoint: tc.endpoint, USMatch: tc.match}
		if got := strings.Join(new(controller).privacySignals(r), ","); got != tc.want {
			t.Errorf("%+v: got %q, want %q", tc, got, tc.want)
		}
	}
}

func TestPrivacyExits(t *testing.T) {
	c := new(controller)
	check := func(account int, ip, match, want string) {
		r := entry{Account: account, Kind: "末跳记录匹配公网源地址", Egress: ip, USMatch: match}
		if got := strings.Join(c.privacySignals(r), ","); got != want {
			t.Fatalf("unexpected exit signals %q, want %q", got, want)
		}
	}
	check(1, "10.0.0.2", "", "")
	check(1, "8.8.8.8", "exit-match", "exit-match")
	check(2, "1.1.1.1", "", "exit")
	check(1, "::ffff:8.8.8.8", "", "exit")
	check(1, "1.1.1.1", "exit-other", "exit-other,exit-multiple")
	c.releaseRecording()
	check(1, "1.1.1.1", "", "exit")
}

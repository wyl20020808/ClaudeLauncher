using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ClaudeLauncher {
    // 只保留历史记录格式和合成树自检。禁止连接 Claude 的辅助功能树。
    public sealed class UsageMetric {
        public double Percent;
        public string Reset = "";
        public DateTime Observed; // 本机观察时间（本地时间），不是服务器采样时间
    }
    public sealed class UsageRecord {
        public string Status, Identity;
        public string Detail = ""; // 仅本次读取的原因与计数，不含控件文字，不写入观察缓存。
        public UsageMetric FiveHour, Weekly;
        public UsageRecord Copy() { return (UsageRecord)MemberwiseClone(); }
    }
    // 合成测试节点：自检只用它，不访问真实 Claude。
    public sealed class UsageNode {
        public string Type = "Group", Name = "", Url = "";
        public bool Expandable;
        public double? Range;
        public List<UsageNode> Children = new List<UsageNode>();
    }

    public static class UsageInterface {
        public const string Observed = "界面已读取";
        public static readonly string DefaultPath = Path.Combine(LauncherSettings.DataDirectory, "usage-observations.json");
        const int MaxNodes = 16000, MaxDepth = 40;
        // 这些分支是正文、输入框、列表、链接等，不进入、不读取。
        static readonly HashSet<string> Skipped = new HashSet<string> { "Text", "Edit", "Image", "Hyperlink", "Header", "HeaderItem", "Table", "Tree", "List", "DataGrid" };

        // 返回 ("fh"|"sd", 百分比, 重置说明)；未知格式、越界百分比返回 null。
        public static Tuple<string, double, string> ButtonMetric(string label) {
            if (String.IsNullOrEmpty(label) || label.Length > 512) return null;
            label = Regex.Replace(label.Trim(), @"\s+", " ");
            var patterns = new[] {
                Tuple.Create(@"^用量[：:]\s*5\s*小时限额的\s*([0-9]{1,3}(?:\.[0-9]+)?)%(.*)$", "fh"),
                Tuple.Create(@"^Usage: ([0-9]{1,3}(?:\.[0-9]+)?)% of (?:the )?5-hour limit(.*)$", "fh"),
                Tuple.Create(@"^用量[：:]\s*每周\s*·\s*所有模型[：:]\s*([0-9]{1,3}(?:\.[0-9]+)?)%(.*)$", "sd"),
                Tuple.Create(@"^Usage:\s*Weekly\s*·\s*all models:\s*([0-9]{1,3}(?:\.[0-9]+)?)%(.*)$", "sd") };
            foreach (var pattern in patterns) {
                Match match = Regex.Match(label, pattern.Item1, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!match.Success) continue;
                double percent = Double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                return percent >= 0 && percent <= 100 ? Tuple.Create(pattern.Item2, percent, match.Groups[2].Value.Trim()) : null;
            }
            return null;
        }
        // 只接受 Code 首页或对话页。
        public static bool CodeUrl(string value) {
            Uri url;
            if (String.IsNullOrEmpty(value) || !Uri.TryCreate(value, UriKind.Absolute, out url)) return false;
            string path = url.AbsolutePath;
            return url.Scheme == "https" && url.Host == "claude.ai" && url.IsDefaultPort && url.UserInfo == "" && url.Query == "" && url.Fragment == "" &&
                !value.Contains("?") && !value.Contains("#") && (path == "/epitaxy" || (path.StartsWith("/epitaxy/") && path.Length > 9));
        }

        // 弹窗面板里的指标名；模型专属周限额与上下文不是账号周限额。
        static string MetricKey(string label) {
            if (String.IsNullOrEmpty(label) || label.Length > 512) return null;
            label = Regex.Replace(label.Trim(), @"\s+", " ");
            if (Regex.IsMatch(label, @"^(?:5\s*小时限额|5-hour limit)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return "fh";
            if (Regex.IsMatch(label, @"^(?:每周\s*·\s*所有模型|Weekly\s*·\s*all models)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return "sd";
            return null;
        }
        static bool UsageSettingsUrl(string value) {
            Uri url;
            return !String.IsNullOrEmpty(value) && Uri.TryCreate(value, UriKind.Absolute, out url) && url.Scheme == "https" && url.Host == "claude.ai" &&
                url.IsDefaultPort && url.UserInfo == "" && url.AbsolutePath == "/settings/usage";
        }

        // 有界遍历（同 macOS UsageAXReader）；节点访问通过委托，便于用合成树自检。
        sealed class Walker<T> where T : class {
            public Func<T, string> Type, Name, Url;
            public Func<T, bool> Expandable;
            public Func<T, double?> Range;
            public Func<T, IList<T>> Children;
            public long Deadline;
            int count, codeAreas, windows, depthSkipped, unknownBars;
            bool limited, conflicted;
            readonly List<Tuple<string, UsageMetric>> buttons = new List<Tuple<string, UsageMetric>>();
            readonly List<Dictionary<string, UsageMetric>> panels = new List<Dictionary<string, UsageMetric>>();
            bool Budget() { if (++count > MaxNodes || Stopwatch.GetTimestamp() > Deadline) limited = true; return !limited; }
            IList<T> Kids(T node) {
                IList<T> children = Children(node);
                if (children != null && children.Count > 2000) { limited = true; return new T[0]; }
                return children ?? new T[0];
            }
            // 弹窗必须含官方用量设置链接，才读取其中的文字。
            bool HasUsageLink(T node, int depth) {
                if (depth > 12 || limited || !Budget()) return false;
                string type = Type(node);
                if (type == "Hyperlink") return UsageSettingsUrl(Url(node));
                if (type == "Document" || type == "Edit" || type == "Text" || type == "Image" || type == "Button" || type == "ProgressBar") return false;
                foreach (T child in Kids(node)) if (HasUsageLink(child, depth + 1)) return true;
                return false;
            }
            bool Panel(T node, Dictionary<string, UsageMetric> metrics, ref string reset, int depth) {
                if (depth > 12) { limited = true; return false; }
                if (!Budget()) return false;
                string type = Type(node);
                if (type == "Document" || type == "Edit") return false;
                if (type == "Hyperlink") return true;
                if (type == "Text") {
                    string text = Name(node) ?? "";
                    if (text.Length > 512) return false;
                    if (MetricKey(text) != null) reset = null;
                    else if (text.Contains("重置") || text.StartsWith("Resets ") || text.Contains("第一条消息")) reset = text;
                    return true;
                }
                if (type == "ProgressBar" || type == "Slider") {
                    string key = MetricKey(Name(node));
                    if (key == null) { unknownBars++; return true; }
                    double? value = Range(node);
                    if (value == null || Double.IsNaN(value.Value) || value < 0 || value > 100 || metrics.ContainsKey(key)) return false;
                    metrics[key] = new UsageMetric { Percent = value.Value, Reset = reset ?? "" }; reset = null;
                    return true;
                }
                foreach (T child in Kids(node)) if (!Panel(child, metrics, ref reset, depth + 1)) return false;
                return !limited;
            }
            void Walk(T node, bool inPage, int depth) {
                if (depth > MaxDepth) { depthSkipped++; return; }
                if (limited || !Budget()) return;
                string type = Type(node);
                if (type == "Document") {
                    if (inPage) return; // 不进入嵌套网页
                    if (!CodeUrl(Url(node))) return; // 原生外壳的其他 Document 与 Code 页是兄弟，不是祖先
                    inPage = true; codeAreas++;
                }
                if (type == "Button") {
                    if (!inPage || !Expandable(node)) return;
                    var shown = ButtonMetric(Name(node));
                    if (shown != null) buttons.Add(Tuple.Create(shown.Item1, new UsageMetric { Percent = shown.Item2, Reset = shown.Item3 }));
                    return;
                }
                if (type == "Window" && inPage) windows++;
                if (type == "Window" && inPage && HasUsageLink(node, 0)) {
                    var metrics = new Dictionary<string, UsageMetric>(); string reset = null;
                    if (Panel(node, metrics, ref reset, 0)) panels.Add(metrics); else conflicted = true;
                    return;
                }
                if (Skipped.Contains(type)) return;
                foreach (T child in Kids(node)) Walk(child, inPage, depth + 1);
            }
            UsageRecord Report(string status, string reason) {
                return new UsageRecord { Status = status, Detail = "reason=" + reason + "; nodes=" + count + "; pages=" + codeAreas + "; buttons=" + buttons.Count + "; windows=" + windows + "; panels=" + panels.Count + "; depthSkipped=" + depthSkipped + "; unknownBars=" + unknownBars };
            }
            public UsageRecord Result(T root) {
                Walk(root, false, 0);
                if (limited) return Report("界面读取未完成", "budget_or_unavailable");
                if (buttons.Count > 1) return Report("多个用量界面，待核对", "multiple_buttons");
                if (buttons.Count == 0) return Report(codeAreas > 0 ? "未观察到 Code 用量控件" : "未观察到 Code 用量页面", codeAreas > 0 ? "button_not_found" : "page_not_found");
                string key = buttons[0].Item1; UsageMetric shown = buttons[0].Item2;
                var found = new Dictionary<string, UsageMetric> { { key, shown } };
                if (conflicted || panels.Count > 1) return Report("界面数据待核对", conflicted ? "invalid_panel" : "multiple_panels");
                if (panels.Count == 1) {
                    UsageMetric same;
                    // 面板必须与按钮同项一致，才采用面板中的两项。
                    // 按钮文字是取整后的百分比，进度值可能带小数，相差不足 1 才算一致。
                    if (!panels[0].TryGetValue(key, out same)) return Report("界面数据待核对", "panel_missing_button_metric");
                    if (Math.Abs(same.Percent - shown.Percent) >= 1) return Report("界面数据待核对", "panel_button_mismatch");
                    found = panels[0];
                }
                UsageMetric fh, sd; found.TryGetValue("fh", out fh); found.TryGetValue("sd", out sd);
                var result = Report(Observed, panels.Count == 0 ? "panel_not_found" : fh == null || sd == null ? "panel_incomplete" : "complete");
                result.FiveHour = fh; result.Weekly = sd; return result;
            }
        }
        static long After(double seconds) { return Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency); }

        public static UsageRecord ReadSynthetic(UsageNode root, double seconds) {
            return new Walker<UsageNode> { Type = n => n.Type, Name = n => n.Name, Url = n => n.Url, Expandable = n => n.Expandable, Range = n => n.Range, Children = n => n.Children, Deadline = After(seconds) }.Result(root);
        }

        // 合并一次读取（同 macOS MergeUsageInterface）：按钮只给一项时，另一项沿用同一身份下的上次观察值和原时间。
        public static UsageRecord Merge(UsageRecord previous, UsageRecord snapshot, string identity, DateTime now) {
            bool same = previous != null && previous.Status == Observed && identity != null && previous.Identity == identity;
            if (snapshot == null || snapshot.Status != Observed || identity == null) {
                bool unavailable = snapshot != null && (snapshot.Status.StartsWith("未观察到") || snapshot.Status == "界面读取未完成");
                return unavailable && same ? previous : snapshot ?? new UsageRecord { Status = "未观察到 Code 用量" };
            }
            var result = new UsageRecord { Status = Observed, Identity = identity, Detail = snapshot.Detail };
            UsageMetric oldFive = same && previous.FiveHour != null && now - previous.FiveHour.Observed < TimeSpan.FromHours(5) ? previous.FiveHour : null; // 超过一个窗口的五小时值已失效
            result.FiveHour = Pick(snapshot.FiveHour, oldFive, now);
            result.Weekly = Pick(snapshot.Weekly, same ? previous.Weekly : null, now);
            // 官方按钮显示两项中较高的一项，只见周值时真实五小时值可能在 0 与周值之间；用户接受按 0% 显示（SPEC，2026-11-01）。
            if (result.FiveHour == null && snapshot.Weekly != null) result.FiveHour = new UsageMetric { Percent = 0, Reset = FiveHourEstimate, Observed = now };
            return result;
        }
        public const string FiveHourEstimate = "官方按钮未显示五小时，按 0% 显示";
        static UsageMetric Pick(UsageMetric fresh, UsageMetric old, DateTime now) {
            if (fresh != null) return new UsageMetric { Percent = fresh.Percent, Reset = fresh.Reset, Observed = now };
            return old != null && old.Observed <= now ? old : null;
        }
        public static string TimeLabel(UsageMetric metric, DateTime now) {
            if (metric == null || metric.Observed > now) return "尚未观察到";
            return metric.Observed.ToString(metric.Observed.Date == now.Date ? "HH:mm:ss" : "MM-dd HH:mm");
        }

        internal static string QuotaColor(double percent) {
            return percent < 60 ? "#3C8A68" : percent <= 80 ? "#B88619" : "#C64D40";
        }

        internal static string ResetCountdown(UsageMetric metric, DateTime now) {
            if (metric == null || metric.Observed > now || String.IsNullOrWhiteSpace(metric.Reset) || metric.Reset == FiveHourEstimate) return "";
            string text = metric.Reset.Trim();
            DateTime target;
            var relative = Regex.Match(text, @"^(?:Resets\s+in\s*|剩余\s*)(?:(\d{1,4})\s*(?:hours?|h|小时))?\s*(?:(\d{1,4})\s*(?:minutes?|m|分钟))?\s*(?:后?重置)?$", RegexOptions.IgnoreCase);
            if (relative.Success && (relative.Groups[1].Success || relative.Groups[2].Success)) {
                target = metric.Observed.AddHours(relative.Groups[1].Success ? Int32.Parse(relative.Groups[1].Value) : 0).AddMinutes(relative.Groups[2].Success ? Int32.Parse(relative.Groups[2].Value) : 0);
            } else {
                // Only known clock/weekday forms are safe to turn into a local deadline.
                if (!Regex.IsMatch(text, @"^(?:Resets\s+(?:at\s+)?)?(?:(?:(?:周|星期)[日天一二三四五六]|(?:Sun|Mon|Tue|Wed|Thu|Fri|Sat)(?:day|sday|nesday|rsday|urday)?)\s*)?(?:\d{1,2}:\d{2}\s*(?:am|pm)?|\d{1,2}\s*(?:am|pm))\s*(?:重置)?$", RegexOptions.IgnoreCase)) return "";
                var time = Regex.Match(text, @"(?<!\d)(\d{1,2})(?::(\d{2}))?\s*(am|pm)?", RegexOptions.IgnoreCase);
                int hour, minute;
                if (!time.Success || (!time.Groups[2].Success && !time.Groups[3].Success) || !Int32.TryParse(time.Groups[1].Value, out hour)) return "";
                minute = time.Groups[2].Success ? Int32.Parse(time.Groups[2].Value) : 0;
                if (minute > 59 || hour > 23 || (time.Groups[3].Success && (hour < 1 || hour > 12))) return "";
                if (time.Groups[3].Success) hour = hour % 12 + (time.Groups[3].Value.Equals("pm", StringComparison.OrdinalIgnoreCase) ? 12 : 0);
                target = metric.Observed.Date.AddHours(hour).AddMinutes(minute);
                var day = Regex.Match(text, @"(?:周|星期)([日天一二三四五六])|\b(Sun|Mon|Tue|Wed|Thu|Fri|Sat)(?:day|sday|nesday|rsday|urday)?\b", RegexOptions.IgnoreCase);
                if (day.Success) {
                    int index = day.Groups[1].Success ? "日一二三四五六".IndexOf(day.Groups[1].Value.Replace("天", "日")) : Array.FindIndex(new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" }, d => d.Equals(day.Groups[2].Value, StringComparison.OrdinalIgnoreCase));
                    target = target.AddDays((index - (int)target.DayOfWeek + 7) % 7);
                    if (target < metric.Observed) target = target.AddDays(7);
                } else if (target < metric.Observed) target = target.AddDays(1);
            }
            TimeSpan left = target - now;
            if (left <= TimeSpan.Zero) return "0m";
            if (left.TotalDays >= 1) return ((int)left.TotalDays) + "d " + left.Hours + "h";
            int minutes = (int)Math.Ceiling(left.TotalMinutes);
            return (minutes >= 60 ? (minutes / 60) + "h" : "") + (minutes % 60 > 0 ? (minutes >= 60 ? " " : "") + (minutes % 60) + "m" : "");
        }

        // 观察记录：只存百分比、重置说明、观察时间与身份；不存页面、会话、正文或凭据。
        public static void Save(string path, IEnumerable<UsageRecord> records) {
            var items = records.Where(r => r != null && r.Status == Observed && r.Identity != null && (r.FiveHour != null || r.Weekly != null)).Select(r => {
                var item = new Dictionary<string, object> { { "identity", r.Identity } };
                if (r.FiveHour != null) item["fh"] = Store(r.FiveHour);
                if (r.Weekly != null) item["sd"] = Store(r.Weekly);
                return item;
            }).ToList();
            LauncherSettings.WriteAtomic(path, new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "version", 1 }, { "records", items } }));
        }
        static Dictionary<string, object> Store(UsageMetric m) {
            return new Dictionary<string, object> { { "percent", m.Percent }, { "reset", m.Reset }, { "observed", new DateTimeOffset(m.Observed).ToUnixTimeMilliseconds() } };
        }
        // 逐项校验；损坏或版本不符返回空。同一账号重复的记录全部丢弃。
        public static Dictionary<int, UsageRecord> Load(string path, DateTime now) {
            var result = new Dictionary<int, UsageRecord>();
            try {
                if (!File.Exists(path)) return result;
                var values = new JavaScriptSerializer().DeserializeObject(LocalFiles.Read(path, 1024*1024)) as Dictionary<string, object>;
                object version, raw;
                if (values == null || !values.TryGetValue("version", out version) || !(version is int) || (int)version != 1 || !values.TryGetValue("records", out raw) || !(raw is object[]) || ((object[])raw).Length > 10) return result;
                var duplicates = new HashSet<int>();
                foreach (object entry in (object[])raw) {
                    var item = entry as Dictionary<string, object>;
                    object identity;
                    if (item == null || !item.TryGetValue("identity", out identity) || !(identity is string)) continue;
                    Match match = Regex.Match((string)identity, @"^(10|[1-9])\|[1-9][0-9]{0,9}\|[1-9][0-9]{0,18}\|[0-9]{1,19}\|.{1,400}$");
                    if (!match.Success) continue;
                    int number = Int32.Parse(match.Groups[1].Value);
                    var record = new UsageRecord { Status = Observed, Identity = (string)identity, FiveHour = Restore(item, "fh", now), Weekly = Restore(item, "sd", now) };
                    if (record.FiveHour == null && record.Weekly == null) continue;
                    if (result.ContainsKey(number) || duplicates.Contains(number)) { result.Remove(number); duplicates.Add(number); continue; }
                    result[number] = record;
                }
            } catch (Exception) { result.Clear(); }
            return result;
        }
        static UsageMetric Restore(Dictionary<string, object> item, string key, DateTime now) {
            object raw; if (!item.TryGetValue(key, out raw)) return null;
            var metric = raw as Dictionary<string, object>;
            object percent, reset, observed;
            if (metric == null || !metric.TryGetValue("percent", out percent) || !metric.TryGetValue("reset", out reset) || !metric.TryGetValue("observed", out observed)) return null;
            if (!(percent is int || percent is decimal || percent is double) || !(reset is string) || ((string)reset).Length > 512 || !(observed is int || observed is long)) return null;
            double value = Convert.ToDouble(percent, CultureInfo.InvariantCulture);
            long ms = Convert.ToInt64(observed);
            if (value < 0 || value > 100 || ms <= 0 || ms > 253402300799000) return null;
            DateTime at = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
            return at > now ? null : new UsageMetric { Percent = value, Reset = (string)reset, Observed = at };
        }
    }
}

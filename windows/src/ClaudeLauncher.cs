using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

namespace ClaudeLauncher {
    // Number 0 表示未管理目录的官方主进程；辅助进程不进入列表。
    public sealed class Instance {
        public int Number, ProcessId;
        public string Executable;
        public DateTime Started;
        internal string Identity { get { return Number + ":" + ProcessId + "@" + Started.ToString("o"); } }
        internal bool KnownDesktop, ImplicitDefault, ReopenedAfterUpdate, Startup, RestartedByApp;
        internal uint ParentProcessId;
        internal string PackageVersion {
            get {
                var match = Regex.Match(Executable ?? "", @"\\WindowsApps\\Claude_([0-9]{1,5}(?:\.[0-9]{1,5}){3})_", RegexOptions.IgnoreCase);
                return match.Success ? "，包版本 " + match.Groups[1].Value : "";
            }
        }
        internal List<MonitorChild> MonitorChildren;
        internal bool ChildScanComplete;
    }
    internal sealed class MonitorChild {
        internal int Pid, Parent;
        internal DateTime Started;
        internal string Image;
    }
    // 仅记录本次由启动器启动并带 CLAUDE_CONFIG_DIR 的进程；不读取进程环境变量。
    public sealed class LaunchRecord {
        public int ProcessId;
        public DateTime Requested, Started;

        internal bool Matches(Instance row) {
            // WMI CreationDate reports microseconds. A handle from CreateProcess has 100 ns precision.
            return row != null && Started != DateTime.MinValue && Started >= Requested &&
                row.ProcessId == ProcessId && row.Started.ToUniversalTime().Ticks / 10 == Started.Ticks / 10;
        }

        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr process, out long created,
            out long exited, out long kernel, out long user);
        internal static LaunchRecord FromChild(Process child, DateTime requested) {
            var receipt=new LaunchRecord { ProcessId=child.Id,Requested=requested };
            try {
                long created, exited, kernel, user;
                if(GetProcessTimes(child.Handle,out created,out exited,out kernel,out user))
                    receipt.Started=DateTime.FromFileTimeUtc(created);
            } catch(InvalidOperationException) { } catch(System.ComponentModel.Win32Exception) { }
            return receipt;
        }
    }

    internal sealed class IncompleteProcessInfoException : InvalidOperationException {
        internal IncompleteProcessInfoException() : base("Windows 暂未提供完整的 Claude 进程信息。请稍后刷新；若持续出现，请核对 Claude 和启动器是否都以普通用户身份运行。") {}
    }

    public static class Core {
        public static string Root { get { return KnownFolderPaths.Get(Environment.SpecialFolder.ApplicationData); } }
        public static string Folder(int number, string root) {
            if (number < 1 || number > 10) throw new ArgumentOutOfRangeException("number");
            return number == 1 ? null : Path.Combine(root, number == 2 ? "Claude-Second" : "Claude-Profile-" + number.ToString("00"));
        }
        public static bool IsDesktop(string path) {
            return !String.IsNullOrEmpty(path) && Regex.IsMatch(path,
                @"\b(WindowsApps\\Claude_[^\\]+\\app|AnthropicClaude(?:\\app-[^\\]+)?|Programs\\Claude|Program Files(?: \(x86\))?\\Claude)\\Claude\.exe$", RegexOptions.IgnoreCase);
        }
        public static int NumberFromCommand(string command, string root) {
            return NumberFromCommand(command, root, ProfileDeletion.Local);
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string line, out int count);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);
        public static string[] SplitCommand(string command) {
            if (String.IsNullOrWhiteSpace(command)) throw new IncompleteProcessInfoException();
            int count;
            IntPtr argv = CommandLineToArgvW(command, out count);
            if (argv == IntPtr.Zero) throw new InvalidOperationException("无法解析 Claude 启动参数，已停止操作。");
            try {
                var result = new string[count];
                for (int i = 0; i < count; i++) result[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size));
                return result;
            } finally { LocalFree(argv); }
        }
        // 返回 1～10；0 表示辅助进程或未管理目录。重复、缺值、相对路径一律拒绝。
        public static int NumberFromCommand(string command, string root, string local) {
            bool helper;
            string directory = ProfileArgument(SplitCommand(command), out helper);
            return helper ? 0 : NumberFromDirectory(directory, root, local);
        }
        // 主进程识别与删除保护必须对同一条命令行作出相同判断。无法解释的参数不能回退到 01。
        internal static string ProfileArgument(string[] args, out bool helper) {
            // 缺失程序名或引号吞掉后续参数时，不能把整行当成无目录的启动。
            if (args.Length == 0 || !Regex.IsMatch(args[0], @"\A(?![-/])(?:.*[\\/])?claude(?:-desktop)?(?:\.exe)?\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new IncompleteProcessInfoException();
            helper = false;
            bool positional = false;
            string directory = null;
            for (int i = 1; i < args.Length; i++) {
                string arg = args[i];
                if (arg == "--") { positional = true; continue; }
                if (!Regex.IsMatch(arg, @"^(?:--?|/)(?:user-data-dir|type)(?:$|[=:\s])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) continue;
                if (positional) throw new IncompleteProcessInfoException();
                if (!helper && arg.StartsWith("--type=", StringComparison.Ordinal) && !String.IsNullOrWhiteSpace(arg.Substring("--type=".Length))) {
                    helper = true;
                    continue;
                }
                if (directory != null) throw new IncompleteProcessInfoException();
                if (arg.StartsWith("--user-data-dir=", StringComparison.Ordinal)) directory = arg.Substring("--user-data-dir=".Length);
                else if (arg == "--user-data-dir" && i + 1 < args.Length) directory = args[++i];
                else throw new IncompleteProcessInfoException();
                if (!Regex.IsMatch(directory, @"^[A-Za-z]:[\\/]"))
                    throw new InvalidOperationException("无法识别 Claude 的账号目录参数，已停止操作。");
            }
            return directory == null ? null : Path.GetFullPath(directory).TrimEnd('\\');
        }
        static int NumberFromDirectory(string directory, string root, string local) {
            if (directory == null) return 1;
            for (int i = 1; i <= 10; i++)
                if (ProfileDeletion.Candidates(i, root, local).Contains(directory, StringComparer.OrdinalIgnoreCase)) return i;
            return 0;
        }
        public static string CodeConfig(string folder) { return Path.Combine(folder, "ClaudeCodeConfig"); }
        public static string[] InstallationCandidates(string local, string programFiles, string programFilesX86) {
            return new[] {
                Path.Combine(local, @"AnthropicClaude\Claude.exe"),
                Path.Combine(local, @"Programs\Claude\Claude.exe"),
                Path.Combine(programFiles, @"Claude\Claude.exe"),
                Path.Combine(programFilesX86, @"Claude\Claude.exe")
            }.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        public static List<Instance> Scan() { return Scan(false); }
        internal static List<Instance> Scan(bool monitorChildren) {
            int session;
            using(var master=Process.GetCurrentProcess())session=master.SessionId;
            using (var query = new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, ExecutablePath, CommandLine, CreationDate FROM Win32_Process WHERE Name='claude.exe' AND SessionId=" + session))
                return ScanWithRetry(() => {
                    using (var rows = query.Get()) return ParseScan(rows,Root,ProfileDeletion.Local,monitorChildren);
                });
        }
        internal static List<Instance> ScanWithRetry(Func<List<Instance>> read) {
            // WMI can list a process before its metadata is available or as it exits. Never merge snapshots.
            try { return read(); }
            catch (IncompleteProcessInfoException) { return read(); }
        }
        internal static List<Instance> ParseScan(ManagementObjectCollection rows,string roaming,string local,bool monitorChildren) {
            var result=new List<Instance>();
            var children=monitorChildren ? new List<MonitorChild>() : null;
            bool partial=false;
            foreach(ManagementObject row in rows)using(row) {
                var instance=ParseScanRow(row,roaming,local,children,ref partial);
                if(instance!=null)result.Add(instance);
            }
            if(children!=null) {
                var roots=result.Where(x=>x.KnownDesktop && x.Number>=1 && x.Number<=10 && x.Started!=DateTime.MinValue)
                    .GroupBy(x=>x.Number).Where(g=>g.Count()==1).Select(g=>g.First())
                    .GroupBy(x=>x.ProcessId).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First());
                var links=children.GroupBy(x=>x.Pid).Where(g=>g.Count()==1 && !roots.ContainsKey(g.Key)).ToDictionary(g=>g.Key,g=>g.First());
                var rootPids=new HashSet<int>(result.Select(x=>x.ProcessId));
                partial|=links.Count!=children.Count;
                foreach(var child in links.Values) {
                    var link=child;
                    for(int depth=0;depth<16;depth++) {
                        Instance root;
                        if(roots.TryGetValue(link.Parent,out root)) {
                            if(root.Started<=link.Started && String.Equals(child.Image,root.Executable,StringComparison.OrdinalIgnoreCase)) {
                                if(root.MonitorChildren==null)root.MonitorChildren=new List<MonitorChild>();
                                root.MonitorChildren.Add(child);
                            } else partial=true;
                            break;
                        }
                        MonitorChild parent;
                        if(!links.TryGetValue(link.Parent,out parent)) {
                            if(!rootPids.Contains(link.Parent))partial=true;
                            break;
                        }
                        if(parent.Started>link.Started || !String.Equals(child.Image,parent.Image,StringComparison.OrdinalIgnoreCase)) {
                            partial=true;break;
                        }
                        link=parent;
                        if(depth==15)partial=true;
                    }
                }
                foreach(var root in roots.Values)root.ChildScanComplete=!partial;
            }
            return result;
        }
        internal static Instance ParseProcess(ManagementObject row,string roaming,string local) {
            bool partial=false;
            return ParseScanRow(row,roaming,local,null,ref partial);
        }
        static Instance ParseScanRow(ManagementObject row,string roaming,string local,List<MonitorChild> children,ref bool partial) {
            string path = row["ExecutablePath"] as string;
            if (String.IsNullOrEmpty(path)) {
                string birth = row["CreationDate"] as string;
                if (birth == null) throw new IncompleteProcessInfoException();
                path = Native.ReadProcessImage(Convert.ToInt32(row["ProcessId"]), ManagementDateTimeConverter.ToDateTime(birth).ToUniversalTime());
            }
            if (!IsDesktop(path)) return null;
            bool helper;
            string[] args = SplitCommand(row["CommandLine"] as string);
            string directory = ProfileArgument(args, out helper);
            bool installed = IsInstalledDesktop(path, local);
            if (helper) {
                if(children!=null && installed) {
                    try {
                        string born=row["CreationDate"] as string;
                        if(children.Count>=256 || born==null || row["ParentProcessId"]==null)partial=true;
                        else children.Add(new MonitorChild { Pid=Convert.ToInt32(row["ProcessId"]),Parent=Convert.ToInt32(row["ParentProcessId"]),
                            Started=ManagementDateTimeConverter.ToDateTime(born).ToUniversalTime(),Image=path });
                    } catch(ManagementException) {partial=true;}
                      catch(ArgumentOutOfRangeException) {partial=true;}
                      catch(OverflowException) {partial=true;}
                }
                return null;
            }
            int number = NumberFromDirectory(directory, roaming, local);
            string created = row["CreationDate"] as string;
            if (!installed || String.IsNullOrEmpty(created)) throw new IncompleteProcessInfoException();
            var switches = args.Skip(1).TakeWhile(x => x != "--").ToArray();
            uint parentPid = 0;
            try { parentPid = row["ParentProcessId"] as uint? ?? 0; }
            catch (ManagementException) { } // 父 PID 仅供诊断，缺失不影响账号识别。
            return new Instance { Number=number, ProcessId=Convert.ToInt32(row["ProcessId"]), Executable=path,
                ParentProcessId=parentPid, ImplicitDefault=directory==null, ReopenedAfterUpdate=switches.Contains("--reopened-after-update"),
                Startup=switches.Contains("--startup"), RestartedByApp=switches.Contains("--restarted-by-app"),
                KnownDesktop=installed, Started=ManagementDateTimeConverter.ToDateTime(created).ToUniversalTime() };
        }
        // Narrow the observer's source set to known install locations. An arbitrary Programs\Claude suffix is insufficient.
        internal static bool IsInstalledDesktop(string path,string local) {
            var comparison=StringComparison.OrdinalIgnoreCase;
            string classic=Path.Combine(local,"AnthropicClaude")+Path.DirectorySeparatorChar;
            if(path.StartsWith(classic,comparison) && Regex.IsMatch(path.Substring(classic.Length),
                @"^(app-[^\\]+\\)?Claude\.exe$",RegexOptions.IgnoreCase))return true;
            foreach(string folder in new[]{Path.Combine(local,@"Programs\Claude"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Claude"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Claude")})
                if(String.Equals(path,Path.Combine(folder,"Claude.exe"),comparison))return true;
            return Regex.IsMatch(path,@"^[A-Z]:\\(?:Program Files\\)?WindowsApps\\Claude_[^\\]+__pzs8sxrjxfjjc\\app\\Claude\.exe$",RegexOptions.IgnoreCase);
        }
        internal static string ProcessState(IEnumerable<Instance> rows) {
            return String.Join(",", rows.OrderBy(x => x.Number).ThenBy(x => x.ProcessId).Select(x => x.Identity));
        }
        public static bool Running(int number, IEnumerable<Instance> running) { return running.Any(x => x.Number == number); }
        // 界面只显示本机已有账号：目录存在、运行中或正在启动/检查。
        public static bool Visible(int number, IEnumerable<Instance> running, IEnumerable<int> busy, Func<int, bool> hasData) {
            return Running(number, running) || busy.Contains(number) || hasData(number);
        }
        // “新建实例”取 01～10 中最小的未使用编号；0 表示全部已用。
        public static int NextFree(IEnumerable<Instance> running, IEnumerable<int> busy, Func<int, bool> hasData) {
            for (int n = 1; n <= 10; n++) if (!Visible(n, running, busy, hasData)) return n;
            return 0;
        }
        // 只有启动器本次启动、且此后仍是同一存活进程时，才显示“已指定”。
        public static string CodeState(int number, IEnumerable<Instance> running, LaunchRecord record) {
            if (number == 1) return "Code 默认";
            var found = running.Where(x => x.Number == number).ToList();
            if (found.Count == 0) return "Code 待启动";
            return found.Count == 1 && record != null && record.Matches(found[0]) ? "Code 已指定" : "Code 未确认";
        }
        public static string DeleteBlocker(int number, IEnumerable<Instance> running, bool busy, int protectedNumber) {
            if (number == 1) return "账号 01 是 Claude 默认目录，启动器不删除它。";
            if (number < 2 || number > 10) return "账号编号无效。";
            if (protectedNumber == number) return "该账号处于登录保护中，请先结束保护。";
            if (busy || Running(number, running)) return "该账号正在运行、启动或检查中。请先在 Claude 中正常退出（包括托盘图标），再删除。";
            return null;
        }
        public static string LoginBlocker(int number, IEnumerable<Instance> running, IEnumerable<int> busy) {
            if (running.Any(x => x.Number != number)) return "请先保存工作并正常退出其他 Claude 实例（包括未管理的实例和托盘中的实例），再进入登录保护。启动器不会替你退出或登出账号。";
            if (running.Count(x => x.Number == number) > 1) return "该账号有多个主进程，不能进入登录保护。";
            if (busy.Any(x => x != number)) return "其他账号正在检查或启动，请等待完成后重试。";
            return null;
        }
        // expectedPid 为后台检查前核实的 PID（0 表示当时未运行）；检查后它退出或被替换时不自动重启、不切换 PID。
        public static string OpeningBlocker(int number, int expectedPid, IEnumerable<Instance> running, int protectedNumber, IEnumerable<int> busy) {
            var found = running.Where(x => x.Number == number).ToList();
            if (expectedPid != 0 && (found.Count != 1 || found[0].ProcessId != expectedPid)) return "检查期间原实例已退出或被替换，未自动重启。请重新点击。";
            if (protectedNumber != 0 && (protectedNumber != number || LoginBlocker(number, running, busy) != null))
                return "登录保护中：请先完成目标账号登录并核对身份。外部启动的其他 Claude 需要你正常退出。";
            if (found.Count > 1) return "同一目录发现多个主进程，未激活或结束任何实例。请自行检查 Claude 窗口。";
            return null;
        }
        // 只读当前用户的包登记。仅接受唯一的主包，更新交替期不猜版本，不调用执行别名。
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int GetPackagesByPackageFamily(string family, ref uint count, out IntPtr name, ref uint length, StringBuilder names);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int GetPackagePathByFullName(string name, ref uint length, StringBuilder path);
        internal static string RegisteredDesktop(string local) {
            const string family = "Claude_pzs8sxrjxfjjc";
            uint count=1, length=512;
            var name=new StringBuilder((int)length);
            IntPtr first;
            int result=GetPackagesByPackageFamily(family, ref count, out first, ref length, name);
            if (result==0 && count==0) return null;
            if (result!=0 || count!=1 || !Regex.IsMatch(name.ToString(), @"^Claude_\d+\.\d+\.\d+\.\d+_(?:x64|arm64|x86|neutral)__pzs8sxrjxfjjc$", RegexOptions.IgnoreCase))
                throw new InvalidOperationException("无法唯一核实 Claude 安装包。请等待更新完成后再试。");
            length=32768;
            var directory=new StringBuilder((int)length);
            if (GetPackagePathByFullName(name.ToString(),ref length,directory)!=0)
                throw new InvalidOperationException("无法核实 Claude 安装位置，未启动。");
            string path=Path.Combine(directory.ToString(),@"app\Claude.exe");
            if (!IsInstalledDesktop(path,local) || !File.Exists(path))
                throw new InvalidOperationException("Claude 安装位置已变化，未启动。");
            return path;
        }
        public static string FindExecutable(List<Instance> running) {
            string local = KnownFolderPaths.Get(Environment.SpecialFolder.LocalApplicationData);
            var active = running.Where(x => x.KnownDesktop).Select(x => x.Executable).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (active.Length > 0) {
                if (active.Length != 1 || !IsInstalledDesktop(active[0],local) || !File.Exists(active[0]))
                    throw new InvalidOperationException("运行中的 Claude 安装位置不一致或已变化，未启动。");
                if (active[0].IndexOf(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)>=0 &&
                    !String.Equals(RegisteredDesktop(local), active[0], StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("运行中的 Claude 与当前安装包不一致，未启动。");
                return active[0];
            }
            string package=RegisteredDesktop(local);
            if (package!=null) return package;
            foreach (string path in InstallationCandidates(local, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86))) {
                if (File.Exists(path)) return path;
            }
            throw new InvalidOperationException("未找到 Claude 桌面版。请先安装，再重新点击账号。");
        }
        public static bool HasData(int number) {
            return ProfileDeletion.Candidates(number, Root, ProfileDeletion.Local).Any(Directory.Exists);
        }
        // 只有本次手动启动确认后的短窗口允许查安装位置和创建数据目录。
        internal static LaunchRecord LaunchWithReceipt(int number, List<Instance> confirmed, bool riskAccepted, string link, Action validate, Action dispatch) {
            validate();
            string executable = FindExecutable(confirmed);
            validate();
            if (DeletionJournal.IsPending(number, ProfileDeletion.Local)) throw new IOException("该账号删除未完成，请先重试删除。");
            Recheck(number, Root, ProfileDeletion.Local, riskAccepted);
            validate();
            EnsureColdStart(number, confirmed, Scan());
            validate();
            var info = PrepareLaunch(number, executable, Root, link);
            Recheck(number, Root, ProfileDeletion.Local, riskAccepted);
            validate();
            var latest = Scan();
            EnsureColdStart(number, confirmed, latest);
            if (!String.Equals(executable, FindExecutable(latest), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("启动期间安装位置已变化，未启动。");
            dispatch();
            DateTime requested = DateTime.UtcNow;
            using (var child = Process.Start(info)) {
                var receipt = LaunchRecord.FromChild(child, requested);
                Diagnostics.Write("account_launch", "slot=" + number + "; pid=" + receipt.ProcessId + "; started=" + receipt.Started.ToString("o"));
                return receipt;
            }
        }
        // 用户本次已接受隔离风险时，复核不再中止启动；路径不是文件夹仍然中止。
        internal static void Recheck(int number, string roaming, string local, bool riskAccepted) {
            try { Storage.Validate(number, roaming, local, false); }
            catch (StorageNotFolderException) { throw; }
            catch (Exception error) { if (!riskAccepted) throw; Diagnostics.Error("storage_risk_accepted", error); }
        }
        // 菜单中显示/复制的目录：优先已存在的候选目录。
        public static string DisplayFolder(int number) {
            string[] candidates = ProfileDeletion.Candidates(number, Root, ProfileDeletion.Local);
            string existing = candidates.FirstOrDefault(Directory.Exists);
            return existing ?? (number == 1 ? candidates.Last() : Folder(number, Root));
        }
        public static ProcessStartInfo PrepareLaunch(int number, string executable, string root, string link = null) {
            if (link != null && !SidebarGroups.ValidLink(link)) throw new ArgumentException("预填链接无效，未启动。");
            string folder = Folder(number, root);
            string arguments = folder == null ? "" : "--user-data-dir=\"" + folder + "\"";
            if (link != null) arguments = (arguments + " \"" + link + "\"").TrimStart();
            var info = new ProcessStartInfo(executable, arguments);
            // 设置子进程环境变量需要 UseShellExecute=false。
            info.UseShellExecute = false;
            if (folder != null) {
                Directory.CreateDirectory(CodeConfig(folder));
                info.EnvironmentVariables["CLAUDE_CONFIG_DIR"] = CodeConfig(folder);
            } else info.EnvironmentVariables.Remove("CLAUDE_CONFIG_DIR"); // 01 用官方默认，不继承启动器自身的变量。
            return info;
        }
        internal static void EnsureColdStart(int number, IEnumerable<Instance> confirmed, IEnumerable<Instance> snapshot) {
            if (Running(number, snapshot)) throw new InvalidOperationException("目标账号已在运行，本次未启动。");
            if (ProcessState(confirmed) != ProcessState(snapshot))
                throw new InvalidOperationException("Claude 进程已变化，本次未启动。请重新核对账号。");
        }
        public static bool NeedsLaunch(int number, IEnumerable<Instance> running) {
            Folder(number, Root);
            return !running.Any(x => x.Number == number);
        }
        // 该账号唯一的已核实主进程；未运行返回 null；多个主进程时报错，不结束任何进程。
        public static Instance Single(int number, IEnumerable<Instance> running) {
            var found = running.Where(x => x.Number == number).ToList();
            if (found.Count > 1) throw new InvalidOperationException("账号 " + number.ToString("00") + " 有多个 Claude 主进程（PID " + String.Join("、", found.Select(x => x.ProcessId)) + "），已停止操作，未激活或结束任何实例。");
            return found.FirstOrDefault();
        }
    }

    // 登录保护的账号编号保存在启动器自身目录，重开启动器仍保留；不保存任何身份信息。
    public static class LoginProtection {
        static string File(string local) { return Path.Combine(local, "Claude-MultiLauncher", "login-protection"); }
        public static int Read(string local) {
            try {
                int number;
                System.IO.File.GetAttributes(File(local)); // 仅文件不存在时按未设置处理。
                return Int32.TryParse(LocalFiles.Read(File(local), 64).Trim(), out number) && number >= 1 && number <= 10 ? number : 0;
            } catch (FileNotFoundException) { return 0; } catch (DirectoryNotFoundException) { return 0; }
        }
        public static void Save(string local, int number) {
            string path = File(local);
            if (number == 0) { System.IO.File.Delete(path); return; }
            Core.Folder(number, local);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            System.IO.File.WriteAllText(path, number.ToString());
        }
    }

    public static class Native {
        [DllImport("kernel32.dll", SetLastError=true)]
        static extern SafeFileHandle OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")]
        static extern bool GetProcessTimes(SafeFileHandle process, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(SafeFileHandle process, uint flags, StringBuilder path, ref int length);

        internal static string ReadProcessImage(int pid, DateTime startedUtc) {
            using (var process = OpenProcess(0x1000, false, pid)) { // PROCESS_QUERY_LIMITED_INFORMATION
                long created, exited, kernel, user;
                if (process.IsInvalid || !GetProcessTimes(process, out created, out exited, out kernel, out user) ||
                    exited != 0 || DateTime.FromFileTimeUtc(created).Ticks / 10 != startedUtc.Ticks / 10)
                    throw new IncompleteProcessInfoException();
                var path = new StringBuilder(32768);
                int length = path.Capacity;
                if (!QueryFullProcessImageName(process, 0, path, ref length) || length == 0) throw new IncompleteProcessInfoException();
                return path.ToString();
            }
        }
        delegate bool EnumProc(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr parameter);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect rectangle);
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
        public static IntPtr WindowFor(int processId) {
            IntPtr found = IntPtr.Zero; long area = -1;
            EnumWindows(delegate(IntPtr window, IntPtr unused) {
                uint process; GetWindowThreadProcessId(window, out process);
                if (process == processId && IsWindowVisible(window)) {
                    Rect rect;
                    if (GetWindowRect(window, out rect)) {
                        long size = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
                        if (size > area) { area = size; found = window; }
                    }
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }
        // 仅在手动核对时短暂查询。若原 PID 仍在却无法核对身份，拒绝将缺项当成已退出。
        internal static bool SameProcess(Instance expected) {
            if (expected.Started == DateTime.MinValue) return false;
            using (var process = OpenProcess(0x1000, false, expected.ProcessId)) {
                if (process.IsInvalid) {
                    if (Marshal.GetLastWin32Error() == 87) return false; // ERROR_INVALID_PARAMETER: PID no longer exists
                    throw new IncompleteProcessInfoException();
                }
                long created, exited, kernel, user;
                if (!GetProcessTimes(process, out created, out exited, out kernel, out user)) throw new IncompleteProcessInfoException();
                return exited == 0 && DateTime.FromFileTimeUtc(created).Ticks / 10 == expected.Started.ToUniversalTime().Ticks / 10;
            }
        }

    }

    public static class Program {
        // 再次打开启动器时通知已运行的实例显示窗口（窗口可能隐藏在通知区域）。
        public static string ShowSignalName { get { return @"Local\ClaudeProfileLauncher-show-" + WindowsIdentity.GetCurrent().User.Value; } }
        [STAThread]
        public static int Main(string[] args) {
            if (args.Length == 1 && args[0] == "--self-test") { Diagnostics.Disabled=true; return KnownFolderPaths.RunTest(SelfTest.Entry); }
            if (args.Contains("--usage-interface-check")) return 2; // 已停用，旧命令也不能打开窗口或读 Claude。
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e) { Diagnostics.Error("unhandled_exception", e.ExceptionObject as Exception); };
            TaskScheduler.UnobservedTaskException += delegate(object sender, UnobservedTaskExceptionEventArgs e) { Diagnostics.Error("unobserved_task", e.Exception); e.SetObserved(); };
            if (args.Length == 1 && args[0] == "--apply-update") return Updates.Install();

            if(args.Length==3 && args[0]=="--restart-launcher") {
                int pid; long ticks;
                if(!Int32.TryParse(args[1],out pid)||!Int64.TryParse(args[2],out ticks)) return 1;
                try { using(var parent=Process.GetProcessById(pid)) {
                    if(parent.StartTime.ToUniversalTime().Ticks!=ticks || !String.Equals(parent.MainModule.FileName,System.Reflection.Assembly.GetExecutingAssembly().Location,StringComparison.OrdinalIgnoreCase)) return 1;
                    if(!parent.WaitForExit(10000)) { MessageBox.Show("原启动器尚未退出，请稍后手动重新打开。","重新打开失败"); return 1; }
                } } catch(ArgumentException) { } catch(Exception error) { MessageBox.Show(error.Message,"重新打开失败"); return 1; }
            }
            string sid = WindowsIdentity.GetCurrent().User.Value;
            using (var mutex = new Mutex(false, @"Local\ClaudeProfileLauncher-" + sid)) {
                bool owns;
                try { owns = mutex.WaitOne(0); } catch (AbandonedMutexException) { owns = true; }
                if (!owns) {
                    try { using (var signal = EventWaitHandle.OpenExisting(ShowSignalName)) signal.Set(); return 0; }
                    catch (WaitHandleCannotBeOpenedException) { } // 旧版未提供启动器专用信号时不改变任何窗口。
                    return 0;
                }
                try {
                    var app = new Application();
                    app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e) { Diagnostics.Error("ui_unhandled_exception", e.Exception); };
                    var ui = new LauncherUI();
                    app.Dispatcher.BeginInvoke(new Action(() => { if (args.Length == 2 && args[0] == "--update-ready") Updates.Ready(args[1]); }));
                    ui.Show(); return 0;
                }
                catch (Exception error) { Diagnostics.Error("fatal", error); MessageBox.Show(error.Message + "\n日志：" + Diagnostics.DirectoryPath, "Claude 启动器", MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}

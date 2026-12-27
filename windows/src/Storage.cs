using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace ClaudeLauncher {
    public sealed class StorageNotFolderException : IOException {
        public StorageNotFolderException(string message) : base(message) { }
    }
    // 只读元数据（属性、所有者、硬链接数），从不打开文件内容。
    public static class Storage {
        public static readonly string[] Items = { "Cookies", "Cookies-journal", "Network", "Local Storage", "Session Storage", "IndexedDB",
            "Partitions", "Local State", "Preferences", "config.json", "Cache", "Code Cache", "Service Worker", "ClaudeCodeConfig" };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInfoByHandle info);
        [StructLayout(LayoutKind.Sequential)]
        struct FileInfoByHandle {
            // FILETIME 为两个 DWORD（4 字节对齐），不能用 long，否则字段错位。
            public uint Attributes, CreatedLow, CreatedHigh, AccessedLow, AccessedHigh, WrittenLow, WrittenHigh;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        // 扩展长度路径：Claude 缓存常超过 260 字符，且客户电脑多未开启系统长路径支持，遍历一律用 \\?\ 前缀。
        public static string Extended(string path) {
            return path.StartsWith(@"\\") ? path : @"\\?\" + Path.GetFullPath(path);
        }
        public static string Display(string path) {
            return path.StartsWith(@"\\?\") ? path.Substring(4) : path;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr FindFirstFileNameW(string name, uint flags, ref uint length, System.Text.StringBuilder link);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool FindNextFileNameW(IntPtr find, ref uint length, System.Text.StringBuilder link);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr find);
        // 硬链接的全部名字（卷内路径，不含盘符，如 \Users\me\x）；只读目录项，不打开内容。
        public static List<string> LinkNames(string path) {
            var names = new List<string>(); var buffer = new System.Text.StringBuilder(32768); uint length = 32768;
            IntPtr find = FindFirstFileNameW(Extended(path), 0, ref length, buffer);
            if (find == new IntPtr(-1)) throw new IOException("无法检查存储项：" + Display(path), Marshal.GetHRForLastWin32Error());
            try {
                do { names.Add(buffer.ToString()); buffer.Length = 0; length = 32768; } while (FindNextFileNameW(find, ref length, buffer));
                if (Marshal.GetLastWin32Error() != 38) throw new IOException("无法检查存储项：" + Display(path)); // 38 = ERROR_HANDLE_EOF
            } finally { FindClose(find); }
            return names;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetLongPathNameW(string shortPath, System.Text.StringBuilder longPath, uint length);
        // 只在确有外部别名时检查此目录；自检使用自己的临时目录。
        public static string TaskTemp = Path.Combine(Path.GetTempPath(), "claude");
        static string LongPath(string path) {
            string full = Path.GetFullPath(Display(path));
            if (Path.GetPathRoot(full).Length != 3 || full[1] != ':') throw new IOException("无法确认存储项所在的本地卷。");
            var buffer = new System.Text.StringBuilder(32768);
            uint length = GetLongPathNameW(Extended(full), buffer, (uint)buffer.Capacity);
            if (length == 0 || length >= buffer.Capacity) throw new IOException("无法规范化存储路径：" + Display(path));
            return Display(buffer.ToString()).TrimEnd('\\');
        }
        static string VolumeRelative(string full) { return full.Substring(Path.GetPathRoot(full).Length - 1); }
        const string SessionId = @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}";
        static readonly System.Text.RegularExpressions.Regex SessionName = new System.Text.RegularExpressions.Regex(
            @"\AClaudeCodeConfig\\projects\\[^\\]+\\" + SessionId + @"\.jsonl\z", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // 账号内子代理记录：ClaudeCodeConfig\projects\<项目>\<会话 ID>\subagents\agent-<代理 ID>.jsonl
        static readonly System.Text.RegularExpressions.Regex SubagentName = new System.Text.RegularExpressions.Regex(
            @"\AClaudeCodeConfig\\projects\\[^\\]+\\(" + SessionId + @")\\subagents\\agent-([0-9A-Za-z]+)\.jsonl\z", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static bool DataName(string name) {
            return name.StartsWith(@"ClaudeCodeConfig\file-history\", StringComparison.OrdinalIgnoreCase) || SessionName.IsMatch(name) || SubagentName.IsMatch(name);
        }
        static bool Inside(string path, string root) { return path.Equals(root, StringComparison.OrdinalIgnoreCase) || path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase); }
        [DllImport("advapi32.dll")] static extern uint GetSecurityInfo(SafeFileHandle handle, int type, uint information, out IntPtr owner, out IntPtr group, out IntPtr dacl, out IntPtr sacl, out IntPtr descriptor);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);
        static SafeFileHandle OpenMetadata(string path) {
            return CreateFile(Extended(path), 0x20080, 7, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero); // READ_CONTROL | FILE_READ_ATTRIBUTES，全共享、不跟随链接。
        }
        static FileInfoByHandle Metadata(SafeFileHandle handle, string path, bool directory, bool systemAncestor = false, bool reparse = false) {
            FileInfoByHandle info;
            if (handle.IsInvalid || !GetFileInformationByHandle(handle, out info)) throw new IOException("无法读取存储项元数据：" + Display(path));
            if (((info.Attributes & 0x400) != 0) != reparse || (info.Attributes & 0x40) != 0 || ((info.Attributes & 0x10) != 0) != directory) throw new IOException("存储路径含链接、重定向或类型异常：" + Display(path));
            IntPtr owner, group, dacl, sacl, descriptor;
            uint error = GetSecurityInfo(handle, 1, 1, out owner, out group, out dacl, out sacl, out descriptor);
            try {
                if (error != 0 || owner == IntPtr.Zero) throw new IOException("无法读取存储项所有者：" + Display(path));
                var sid = new SecurityIdentifier(owner);
                // 仅允许临时／账号根目录上方的系统祖先归 SYSTEM 或 TrustedInstaller；数据目录本身仍须本人所有。
                bool system = systemAncestor && (sid.Value == "S-1-5-18" || sid.Value == "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");
                if (!OwnedByMe(sid) && !system) throw new IOException("存储项不属于当前用户：" + Display(path));
            } finally { if (descriptor != IntPtr.Zero) LocalFree(descriptor); }
            return info;
        }
        static void CheckParents(string path, string root) {
            var parents = new Stack<string>();
            for (string entry = Path.GetDirectoryName(path); entry != null; entry = Path.GetDirectoryName(entry)) parents.Push(entry);
            while (parents.Count > 0) {
                string entry = parents.Pop();
                using (var handle = OpenMetadata(entry)) Metadata(handle, entry, true, !Inside(entry.TrimEnd('\\'), root));
            }
        }
        static bool SameFile(FileInfoByHandle a, FileInfoByHandle b) { return a.Volume == b.Volume && a.IndexHigh == b.IndexHigh && a.IndexLow == b.IndexLow; }
        internal static Action<string> AfterLinkEnumeration; // 自检制造链接增减、替换或读取失败；正式运行为空。
        // 硬链接放行规则（SPEC 存储校验硬链接例外）：
        // 1. 账号内的每个名字都必须是 file-history 或明确形状的会话／子代理记录，敏感名字不能借用豁免。
        // 2. 账号外的名字只能是 %TEMP%\claude\<一层目录>\<会话 ID>\tasks\<代理 ID>.output，且同一文件在本账号有对应的
        //    subagents\agent-<代理 ID>.jsonl（会话 ID、代理 ID 都相同）：Claude Code 把子代理记录硬链接成后台任务输出（2026-11-07 实测 12/12）。
        // 其他与账号目录外（含其他账号）共用的硬链接仍拒绝。
        public static bool LinksWithin(string path, string folder) {
            for (int attempt = 0; ; attempt++) {
                try {
                    using (var handle = OpenMetadata(path)) {
                        var before = Metadata(handle, path, false);
                        var names = LinkNames(path);
                        if (AfterLinkEnumeration != null) AfterLinkEnumeration(path);
                        if (names.Count != before.Links || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
                            throw new IOException("硬链接枚举数量与文件元数据不一致。");
                        bool allowed = NamesAllowed(names, LongPath(folder), before);
                        var after = Metadata(handle, path, false);
                        using (var current = OpenMetadata(path)) {
                            var now = Metadata(current, path, false);
                            if (!SameFile(before, now) || before.Links != after.Links || before.Links != now.Links)
                                throw new IOException("硬链接检查期间文件或链接数发生变化。");
                        }
                        return allowed;
                    }
                } catch (IOException error) {
                    if (attempt == 1) throw new IOException("无法确认存储项硬链接隔离（已检查两次），已停止：" + Display(path), error);
                }
            }
        }
        static bool NamesAllowed(List<string> names, string full, FileInfoByHandle expected) {
            string prefix = VolumeRelative(full) + "\\";
            var inside = names.Where(name => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
            if (inside.Count == 0 || inside.Any(name => !DataName(name.Substring(prefix.Length)))) return false;
            var outside = names.Where(name => !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
            string temp = outside.Count == 0 ? null : LongPath(TaskTemp);
            if (temp != null && (!string.Equals(Path.GetPathRoot(temp), Path.GetPathRoot(full), StringComparison.OrdinalIgnoreCase) || Inside(temp, full) || Inside(full, temp))) return false;
            var allowed = new List<System.Text.RegularExpressions.Regex>();
            foreach (string name in inside) {
                var match = SubagentName.Match(name.Substring(prefix.Length));
                if (temp != null && match.Success) allowed.Add(new System.Text.RegularExpressions.Regex(@"\A" + System.Text.RegularExpressions.Regex.Escape(VolumeRelative(temp) + "\\") + @"[^\\]+\\"
                    + match.Groups[1].Value + @"\\tasks\\" + match.Groups[2].Value + @"\.output\z", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            }
            if (outside.Any(name => !allowed.Any(rule => rule.IsMatch(name)))) return false;
            foreach (string name in names) {
                string alias = Path.GetPathRoot(full).TrimEnd('\\') + name;
                CheckParents(alias, name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? full : temp);
                using (var handle = OpenMetadata(alias)) {
                    var actual = Metadata(handle, alias, false);
                    if (!SameFile(expected, actual) || expected.Links != actual.Links) throw new IOException("硬链接检查期间别名或链接数发生变化。");
                }
            }
            return true;
        }
        public static int LinkCount(string path) {
            // FILE_READ_ATTRIBUTES，共享全部；BACKUP_SEMANTICS | OPEN_REPARSE_POINT 不跟随链接。
            using (SafeFileHandle handle = CreateFile(Extended(path), 0x80, 7, IntPtr.Zero, 3, 0x02000000 | 0x00200000, IntPtr.Zero)) {
                FileInfoByHandle info;
                if (handle.IsInvalid) {
                    int error = Marshal.GetLastWin32Error();
                    if (error == 2 || error == 3) return 0; // 检查期间被 Claude 删除的缓存文件。
                    throw new IOException("无法检查存储项：" + Display(path), Marshal.GetHRForLastWin32Error());
                }
                if (!GetFileInformationByHandle(handle, out info)) throw new IOException("无法检查存储项：" + Display(path), Marshal.GetHRForLastWin32Error());
                return (int)info.Links;
            }
        }
        static FileAttributes? Attributes(string path) {
            try { return File.GetAttributes(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }
        public static void Validate(int number, string roaming, string local) { Validate(number, roaming, local, true); }
        // recursive=false 只复查目录链与顶层存储项，用于后台递归检查完成后、启动前的快速复核。
        // 接受当前用户、令牌默认所有者，以及本机 Administrators 组：提权或关闭 UAC 时建的目录归该组，之后不提权运行也要认（该组本就能完全控制本人目录）。
        static readonly SecurityIdentifier Administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        public static bool OwnedByMe(SecurityIdentifier owner) {
            var me = WindowsIdentity.GetCurrent();
            return owner != null && (owner.Equals(me.User) || owner.Equals(me.Owner) || owner.Equals(Administrators));
        }
        public static void Validate(int number, string roaming, string local, bool recursive) {
            Validate(number, roaming, local, recursive, false);
        }
        internal static void ValidateForSessionSync(int number, string roaming, string local) {
            Validate(number, roaming, local, true, true);
        }
        static void Validate(int number, string roaming, string local, bool recursive, bool sessionSync) {
            string[] folders = ProfileDeletion.Candidates(number, roaming, local);
            // 不是文件夹时确实无法启动：先于其他原因报告，“仍然继续”不能越过（SPEC 存储校验）。
            foreach (string folder in folders)
                for (string entry = folder; entry != null; entry = Path.GetDirectoryName(entry)) {
                    FileAttributes? attributes = Attributes(entry);
                    if (attributes != null && (attributes.Value & FileAttributes.Directory) == 0) throw new StorageNotFolderException("账号目录路径不是文件夹，已停止：" + entry);
                }
            foreach (string folder in folders) {
                for (string entry = folder; entry != null; entry = Path.GetDirectoryName(entry)) {
                    FileAttributes? attributes = Attributes(entry);
                    if (attributes == null) continue;
                    if ((attributes.Value & FileAttributes.ReparsePoint) != 0) throw new IOException("账号目录路径含链接或重定向，已停止：" + entry);
                }
                if (Attributes(folder) == null) continue;
                foreach (string name in Items) Check(Path.Combine(folder, name), recursive, folder, sessionSync);
            }
        }
        // 逐项检查存储项及其内部：不跟随链接，检查期间消失的条目跳过，其余异常一律停止。
        static void Check(string root, bool recursive, string folder, bool sessionSync) {
            var pending = new Stack<string>(); pending.Push(Extended(root));
            while (pending.Count > 0) {
                string path = pending.Pop(), shown = Display(path);
                FileAttributes? attributes = Attributes(path);
                if (attributes == null) continue;
                if ((attributes.Value & FileAttributes.ReparsePoint) != 0) {
                    // 会话只写 projects 和侧栏记录。仅核对 skills 目录链接本身，不解析或访问其目标。
                    if (sessionSync && String.Equals(shown, Path.Combine(Core.CodeConfig(folder), "skills"), StringComparison.OrdinalIgnoreCase)) {
                        using (var link = OpenMetadata(path)) Metadata(link, shown, true, reparse:true);
                        continue;
                    }
                    bool shared;
                    try { shared = DebugLogLinkAllowed(shown,folder) || ConfigSync.SharedLinkAllowed(root, shown); }
                    catch (IOException error) { throw new IOException(error.Message.TrimEnd('。') + "：" + shown, error); }
                    if (shared) continue;
                    throw new IOException("存储项含链接或重定向，已停止：" + shown);
                }
                bool directory = (attributes.Value & FileAttributes.Directory) != 0;
                SecurityIdentifier owner;
                try {
                    FileSystemSecurity security = directory ? (FileSystemSecurity)Directory.GetAccessControl(path, AccessControlSections.Owner) : File.GetAccessControl(path, AccessControlSections.Owner);
                    owner = (SecurityIdentifier)security.GetOwner(typeof(SecurityIdentifier));
                } catch (FileNotFoundException) { continue; } catch (DirectoryNotFoundException) { continue; }
                catch (UnauthorizedAccessException) { throw new IOException("无法读取存储项所有者，已停止：" + shown); }
                if (!OwnedByMe(owner)) throw new IOException("存储项不属于当前用户，已停止：" + shown);
                if (!directory && LinkCount(path) > 1 && !LinksWithin(path, folder)) throw new IOException("存储项硬链接包含不允许的位置，已停止：" + shown);
                if (!directory || !recursive) continue;
                try { foreach (string entry in Directory.EnumerateFileSystemEntries(path)) pending.Push(entry); }
                catch (DirectoryNotFoundException) { }
                catch (UnauthorizedAccessException) { throw new IOException("无法读取存储目录，已停止：" + shown); }
            }
        }
        static bool DebugLogLinkAllowed(string path, string folder) {
            string debug = Path.Combine(folder, @"ClaudeCodeConfig\debug");
            if (!String.Equals(path, Path.Combine(debug,"latest"), StringComparison.Ordinal)) return false;
            string target = ConfigSync.LinkTarget(path, true);
            Guid session;
            if (Path.GetFileName(target).Length != 40 || Path.GetExtension(target) != ".txt" || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(target),"D",out session) ||
                !String.Equals(Path.GetDirectoryName(target),debug,StringComparison.Ordinal)) return false;
            CheckParents(path,folder);
            using (var link = OpenMetadata(path)) Metadata(link,path,false,reparse:true);
            using (var file = OpenMetadata(target)) return Metadata(file,target,false).Links == 1;
        }
    }
}

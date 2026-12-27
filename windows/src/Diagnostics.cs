using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace ClaudeLauncher {
    public static class Diagnostics {
        internal static string LastError;
        internal static bool Disabled;
        static readonly object Gate = new object();
        internal static string DirectoryOverride = null;
        public static string DirectoryPath { get { return DirectoryOverride ?? Path.Combine(KnownFolderPaths.Get(Environment.SpecialFolder.LocalApplicationData), "Claude-MultiLauncher", "logs"); } }
        static readonly string SessionFile = "launcher-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Process.GetCurrentProcess().Id + ".jsonl";
        internal static string CurrentFile { get { return Path.Combine(DirectoryPath, SessionFile); } }
        public static string Redact(string text) {
            string user = KnownFolderPaths.Get(Environment.SpecialFolder.UserProfile);
            return (text ?? "").Replace(user, "%USERPROFILE%");
        }
        public static void Write(string action, string detail) {
            if(Disabled) return;
            try {
                lock (Gate) {
                    using (var guard = new LocalFiles(DirectoryPath)) {
                    foreach (var old in new DirectoryInfo(DirectoryPath).GetFiles("launcher-*.jsonl").OrderByDescending(f => f.LastWriteTimeUtc).Skip(9)) { LocalFiles.Validate(old.FullName, 16 * 1024 * 1024); old.Delete(); }
                    string path = Path.Combine(DirectoryPath, SessionFile);
                    LocalFiles.Validate(path, 16 * 1024 * 1024);
                    if (File.Exists(path) && new FileInfo(path).Length > 1024 * 1024) File.WriteAllText(path, "", Encoding.UTF8);
                    string line = new JavaScriptSerializer().Serialize(new { utc = DateTime.UtcNow.ToString("o"), pid = Process.GetCurrentProcess().Id, version = Updates.Version, action = action, detail = Redact(detail) });
                    File.AppendAllText(path, line + Environment.NewLine, new UTF8Encoding(false));
                    }
                }
            } catch (Exception error) { LastError = error.Message; }
        }
        public static void Error(string action, Exception error) { Write(action, error == null ? "unknown" : error.ToString()); }
        public static void OpenFolder() {
            Directory.CreateDirectory(DirectoryPath);
            Process.Start(new ProcessStartInfo(DirectoryPath) { UseShellExecute = true });
        }
    }
}

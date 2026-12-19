using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace ReviewDesk {
    // Shared by the desktop settings page and the small, separate login helper.
    internal static class LaunchLink {
#if LINK_TEST
        const string RunKey = @"Software\BackToStudy\IsolatedTests\LaunchLink";
        internal const string WatchMutex = @"Local\BackToStudy.LaunchLink.Tests";
        internal const string StudyMutex = @"Local\BackToStudy.Study.Tests";
        internal const string ClientFile = "TestGravityWindow.exe";
#else
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        internal const string WatchMutex = @"Local\BackToStudy.LaunchLink.3";
        internal const string StudyMutex = @"Local\BackToStudy.a5573b3d";
        internal const string ClientFile = "Antigravity.exe";
#endif
        internal const string CloseEvent = WatchMutex + ".SaveAndClose";
        // The desktop app owns this per-session event for its entire lifetime.
        // Opening an existing handle never leaves a request for a future instance.
        internal static void RequestClose(bool requested) {
            try {
                using (var signal=EventWaitHandle.OpenExisting(CloseEvent, System.Security.AccessControl.EventWaitHandleRights.Modify)) {
                    if (requested) signal.Set(); else signal.Reset();
                }
            } catch (WaitHandleCannotBeOpenedException) { }
        }
        const string Name = "BackToStudy.Antigravity";
        internal static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
        internal static readonly string Assistant = Path.Combine(Folder,"回到这题3.0.exe");
        static readonly string Helper = Path.Combine(Folder,"AntigravityLink.exe");
        static readonly string Command = "\"" + Helper + "\" --watch";

        static string Read() {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) {
                return key == null ? null : key.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
            }
        }
        internal static bool Configured {
            get { return String.Equals(Read(), Command, StringComparison.OrdinalIgnoreCase); }
        }
        internal static bool Running(string name) {
            try { using (Mutex.OpenExisting(name, System.Security.AccessControl.MutexRights.Synchronize)) return true; }
            catch(WaitHandleCannotBeOpenedException) { return false; }
            catch(UnauthorizedAccessException) { return true; }
        }
        internal static string Status() {
            try {
                if (!Configured) return "off";
                return Running(WatchMutex) ? "on" : "stopped";
            } catch { return "unavailable"; }
        }
        internal static void Start(string path,string args) {
            var info = new ProcessStartInfo(path,args) { WorkingDirectory=Folder, UseShellExecute=false, CreateNoWindow=true };
            using (var process = Process.Start(info)) {
                if (process == null) throw new IOException("启动失败，请检查程序目录。");
            }
        }
        internal static void Set(bool enable) {
            string old = Read();
            bool ours = String.Equals(old, Command, StringComparison.OrdinalIgnoreCase);
            if (!enable) {
                if (!ours) return;
                using(var key=Registry.CurrentUser.OpenSubKey(RunKey,true)) {
                    if (key!=null && String.Equals(key.GetValue(Name) as string,Command,StringComparison.OrdinalIgnoreCase)) key.DeleteValue(Name,false);
                }
                return; // The helper checks the setting before every launch and exits on the next tick.
            }
            if (!File.Exists(Helper)||!File.Exists(Assistant)) throw new IOException("请将联动助手与主程序放在同一目录。");
            if (Command.Length>259) throw new IOException("文件夹路径过长，请将整套程序移至较短的本机路径。");
            if (old!=null && !ours && !(old.StartsWith("\"") && old.EndsWith("\\AntigravityLink.exe\" --watch",StringComparison.OrdinalIgnoreCase)))
                throw new IOException("已有同名启动项，为避免覆盖其他程序，未作更改。");
            if (ours && Running(WatchMutex)) return;
            using (var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
                key.SetValue(Name,Command,RegistryValueKind.String);
                try { Start(Helper,"--watch"); }
                catch {
                    if (old==null) key.DeleteValue(Name,false); else key.SetValue(Name,old,RegistryValueKind.String);
                    throw;
                }
            }
        }
    }
}

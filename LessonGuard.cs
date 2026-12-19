using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace ReviewDesk
{
    // UI-thread lifetime. WinEvents are hints only: always inspect the current
    // foreground HWND again before acting. The caller also polls for missed events.
    internal sealed class LessonGuard : IDisposable
    {
        const uint ForegroundChanged = 0x0003, NameChanged = 0x800C;
        const uint SkipOwnProcess = 0x0002;  // WINEVENT_OUTOFCONTEXT is zero.
        const int SW_MINIMIZE = 6, SW_RESTORE = 9, SW_FORCEMINIMIZE = 11;
        const uint GW_OWNER = 4;
        readonly Dispatcher dispatcher;
        readonly Action changed;
        readonly WinEventProc callback;
        IntPtr foregroundHook, titleHook, lastAgent, lastTarget;
        uint agentPid, targetPid;
        int lastAttempt;
        bool queued, disposed, checking, pendingMinimize;

        static readonly HashSet<string> SystemProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "System", "Idle", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost",
            "explorer", "dwm", "sihost", "taskhostw", "taskmgr", "consent", "LogonUI", "LockApp",
            "SearchHost", "SearchApp", "ShellExperienceHost", "ShellHost", "StartMenuExperienceHost",
            "TextInputHost", "ctfmon", "RuntimeBroker", "SystemSettings", "ApplicationFrameHost",
            "CredentialUIBroker", "SecurityHealthSystray", "SecHealthUI", "UserOOBEBroker", "mmc",
            "regedit", "WerFault", "WUDFHost", "rundll32", "dllhost", "msiexec"
        };
        static readonly HashSet<string> SystemClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "TaskSwitcherWnd",
            "MultitaskingViewFrame", "Windows.UI.Core.CoreWindow", "#32768", "#32769", "#32770",
            "tooltips_class32", "NotifyIconOverflowWindow"
        };

        internal bool Soft;
        internal string[] Allowed=new string[0];
        internal string Hit="";
        internal string ExceptLabel="";
        internal DateTime Expiry;
        string blockedText,exceptText;
        IntPtr blockedWindow,exceptWindow;
        uint blockedPid,exceptPid;
        internal bool AllowLast(){
            if(blockedWindow==IntPtr.Zero||OwnerPid(blockedWindow)!=blockedPid)return false;
            exceptWindow=blockedWindow;exceptPid=blockedPid;exceptText=blockedText;
            if(exceptText==null){var raw=new StringBuilder(4096);GetWindowText(exceptWindow,raw,raw.Capacity);exceptText=raw.ToString();}
            Expiry=DateTime.Now.AddMinutes(30);ExceptLabel=Hit;return true;
        }
        internal void Revoke(){exceptWindow=IntPtr.Zero;ExceptLabel="";}
        internal LessonGuard(Action onChanged)
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            changed = onChanged;
            callback = Receive;
            dispatcher.ShutdownStarted += Shutdown;
            if (onChanged == null) return;
            foregroundHook = SetWinEventHook(ForegroundChanged, ForegroundChanged, IntPtr.Zero, callback, 0, 0, SkipOwnProcess);
            titleHook = SetWinEventHook(NameChanged, NameChanged, IntPtr.Zero, callback, 0, 0, SkipOwnProcess);
        }

        void Receive(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time)
        {
            try
            {
                if (disposed || queued || hwnd == IntPtr.Zero || dispatcher.HasShutdownStarted) return;
                if (evt == NameChanged && (obj != 0 || child != 0)) return;
                if ((evt != ForegroundChanged && evt != NameChanged) || hwnd != GetForegroundWindow()) return;
                queued = true;
                dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate {
                    try { if (!disposed && !checking && changed != null) changed(); }
                    finally { queued = false; }
                }));
            }
            catch { queued = false; }  // Never unwind across a native event callback.
        }

        void Shutdown(object sender, EventArgs args) { Dispose(); }
        public void Dispose()
        {
            if (disposed) return;
            if (!dispatcher.CheckAccess())
            {
                if (!dispatcher.HasShutdownStarted) dispatcher.BeginInvoke(new Action(Dispose));
                return;
            }
            disposed = true;
            dispatcher.ShutdownStarted -= Shutdown;
            if (foregroundHook != IntPtr.Zero) UnhookWinEvent(foregroundHook);
            if (titleHook != IntPtr.Zero) UnhookWinEvent(titleHook);
            foregroundHook = titleHook = lastAgent = lastTarget = IntPtr.Zero;
            GC.KeepAlive(callback);
        }

        static uint OwnerPid(IntPtr window)
        {
            uint pid;
            return window != IntPtr.Zero && GetWindowThreadProcessId(window, out pid) != 0 ? pid : 0;
        }
        static string ProcessName(uint pid)
        {
            if (pid == 0) return "";
            IntPtr process = OpenProcess(0x1000, false, pid);
            if (process == IntPtr.Zero) return "";
            try
            {
                var path = new StringBuilder(1024);
                int count = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref count) ?
                    Path.GetFileNameWithoutExtension(path.ToString()) : "";
            }
            finally { CloseHandle(process); }
        }
        static string WindowClass(IntPtr hwnd)
        {
            var name = new StringBuilder(256);
            return GetClassName(hwnd, name, name.Capacity) > 0 ? name.ToString() : "";
        }
        static bool Agent(string process)
        {
            // A tab mentioning Antigravity is still a browser, never a trusted client.
            return String.Equals(process, "Antigravity", StringComparison.OrdinalIgnoreCase);
        }
        static bool Protected(string process, string cls)
        {
            return String.IsNullOrEmpty(process) || String.IsNullOrEmpty(cls) || Agent(process) ||
                SystemProcesses.Contains(process) || SystemClasses.Contains(cls);
        }
        static bool Listed(string process, IEnumerable<string> apps)
        {
            if (apps == null) return false;
            foreach (string item in apps)
            {
                if (String.IsNullOrWhiteSpace(item)) continue;
                string name = item.Trim();
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length-4).Trim();
                if (String.Equals(name, process, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
        static bool TitleMatch(string title, IEnumerable<string> keywords)
        {
            if (String.IsNullOrWhiteSpace(title) || keywords == null) return false;
            foreach (string key in keywords)
                if (!String.IsNullOrWhiteSpace(key) && title.IndexOf(key.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }
        static bool CaptionIsListed(IntPtr hwnd, IEnumerable<string> keywords)
        {
            if (keywords == null) return false;
            var name = new StringBuilder(4096);
            return GetWindowText(hwnd, name, name.Capacity) > 0 && TitleMatch(name.ToString(), keywords);
        }
        static bool VisibleTarget(IntPtr hwnd, uint pid)
        {
            return hwnd != IntPtr.Zero && hwnd == GetForegroundWindow() && OwnerPid(hwnd) == pid &&
                IsWindowVisible(hwnd) && !IsIconic(hwnd);
        }

        internal string Check(IEnumerable<string> keywords, IEnumerable<string> apps, bool block)
        {
            if (disposed || checking || !dispatcher.CheckAccess()) return "other";
            checking = true;
            bool matched = false;
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                uint pid = OwnerPid(hwnd);
                if (pid != targetPid || hwnd != lastTarget || !block) lastTarget = IntPtr.Zero;
                if (pid == 0) return "other";
                if (pid == GetCurrentProcessId()) return "self";
                string process = ProcessName(pid);
                if (Agent(process))
                {
                    if (VisibleTarget(hwnd, pid) && GetWindow(hwnd, GW_OWNER) == IntPtr.Zero &&
                        !SystemClasses.Contains(WindowClass(hwnd)))
                    { lastAgent = hwnd; agentPid = pid; }
                    return "agent";
                }
                if (!block || Protected(process, WindowClass(hwnd)) || !VisibleTarget(hwnd, pid)) return "other";
                if (hwnd == GetShellWindow() || hwnd == GetDesktopWindow() || Signals.DesktopLocked()) return "other";
                bool byProcess = Listed(process, apps) || (Allowed.Length>0 && !Listed(process,Allowed));
                string name=null;
                if(!byProcess || (hwnd==exceptWindow&&pid==exceptPid&&DateTime.Now<Expiry)){
                    var buf=new StringBuilder(4096);GetWindowText(hwnd,buf,buf.Capacity);name=buf.ToString();
                    if(hwnd==exceptWindow&&pid==exceptPid&&exceptText==name&&DateTime.Now<Expiry)return "other";
                    if(!byProcess&&!TitleMatch(name,keywords)){lastTarget=IntPtr.Zero;return "other";}
                }
                // Re-check ownership and title in case of a rapid tab switch or HWND reuse.
                if ((!byProcess && !CaptionIsListed(hwnd, keywords)) || !VisibleTarget(hwnd, pid)) return "other";
                blockedWindow=hwnd;blockedPid=pid;blockedText=name;Hit=process;
                if(!byProcess)foreach(string keyword in keywords)if(!String.IsNullOrWhiteSpace(keyword)&&name.IndexOf(keyword,StringComparison.OrdinalIgnoreCase)>=0){Hit=keyword;break;}
                if(Soft)return "warn";
                matched = true;
                uint age = unchecked((uint)(Environment.TickCount - lastAttempt));
                if (lastTarget == hwnd && targetPid == pid && age < 500) return pendingMinimize && age < 125 ? "blocked" : "failed";
                lastTarget = hwnd; targetPid = pid; lastAttempt = Environment.TickCount; pendingMinimize = false;
                // SW_FORCEMINIMIZE is specifically for another thread's window. Its return value
                // describes *previous* visibility, so verify state instead of treating it as success.
                ShowWindow(hwnd, SW_FORCEMINIMIZE);
                bool away = !VisibleTarget(hwnd, pid);
                pendingMinimize = !away && ShowWindowAsync(hwnd, SW_MINIMIZE);
                BackToAgent();
                if (away || !VisibleTarget(hwnd, pid)) { lastTarget = IntPtr.Zero; return "blocked"; }
                if (pendingMinimize) return "blocked";
                return "failed";
            }
            catch { return matched ? "failed" : "other"; }
            finally { checking = false; }
        }

        static bool UsableAgent(IntPtr hwnd, uint pid)
        {
            return hwnd != IntPtr.Zero && pid != 0 && OwnerPid(hwnd) == pid && IsWindowVisible(hwnd) &&
                GetWindow(hwnd, GW_OWNER) == IntPtr.Zero && !SystemClasses.Contains(WindowClass(hwnd)) &&
                Agent(ProcessName(pid));
        }
        static bool Activate(IntPtr hwnd)
        {
            if (IsIconic(hwnd)) ShowWindowAsync(hwnd, SW_RESTORE);
            return GetForegroundWindow() == hwnd || SetForegroundWindow(hwnd);
        }
        internal bool BackToAgent()
        {
            if (disposed || !dispatcher.CheckAccess()) return false;
            try
            {
                if (Signals.DesktopLocked()) return false;
                if (UsableAgent(lastAgent, agentPid)) return Activate(lastAgent);
                Process[] candidates = Process.GetProcessesByName("Antigravity");
                try
                {
                    foreach (var candidate in candidates)
                    {
                        try
                        {
                            IntPtr w = candidate.MainWindowHandle;
                            uint pid = (uint)candidate.Id;
                            if (!UsableAgent(w, pid)) continue;
                            lastAgent = w; agentPid = pid;
                            return Activate(w);
                        }
                        catch (InvalidOperationException) { }
                        catch (System.ComponentModel.Win32Exception) { }
                    }
                }
                finally { foreach (var candidate in candidates) candidate.Dispose(); }
            }
            catch { }
            return false;
        }

        delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr dll, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int mode);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int mode);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int len);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int len);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr process);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int len);
    }
}


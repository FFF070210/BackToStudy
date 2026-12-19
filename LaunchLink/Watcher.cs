using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Forms=System.Windows.Forms;
[assembly:AssemblyTitle("回到这题 · 反重力启动联动")]
[assembly:AssemblyProduct("回到这题")]
[assembly:AssemblyVersion("3.0.2.0")]
namespace ReviewDesk {
    // No keyboard hooks, conversation access, window titles, or network traffic.
    internal sealed class LinkWatcher : IDisposable {
        delegate bool Visitor(IntPtr window, IntPtr param);
        delegate void WinEvent(IntPtr hook,uint evt,IntPtr window,int obj,int child,uint thread,uint moment);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr mod,WinEvent callback,uint pid,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visitor,IntPtr param);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint kind);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint kind);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process,out uint code);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int count);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        readonly WinEvent onWindow;
        readonly Forms.Timer timer=new Forms.Timer {Interval=1000};
        readonly HashSet<uint> clients=new HashSet<uint>();
        readonly IntPtr showHook, focusHook;
        readonly Stopwatch sessionAge=new Stopwatch();
        readonly Stopwatch missingWindows=new Stopwatch();
        int ticks;
        bool stopped;
        static bool ClientWindow(IntPtr window,out uint id) {
            id=0;
            // Only visible top-level application windows on this interactive desktop.
            if (window==IntPtr.Zero || !IsWindowVisible(window) || GetAncestor(window,2)!=window ||
                GetWindow(window,4)!=IntPtr.Zero || (GetWindowLong(window,-20)&0x80)!=0 ||
                GetWindowThreadProcessId(window,out id)==0) return false;
            var process=OpenProcess(0x1000,false,id);
            if (process==IntPtr.Zero) return false;
            try {
                int count=1024;var path=new StringBuilder(count);
                return QueryFullProcessImageName(process,0,path,ref count) &&
                    String.Equals(Path.GetFileName(path.ToString()),LaunchLink.ClientFile,StringComparison.OrdinalIgnoreCase);
            } finally { CloseHandle(process); }
        }
        void AttemptLaunch() {
            try {
                if (!stopped && LaunchLink.Configured && !LaunchLink.Running(LaunchLink.StudyMutex) && File.Exists(LaunchLink.Assistant))
                    LaunchLink.Start(LaunchLink.Assistant,"--from-antigravity");
            } catch (Exception ex) { Trace.TraceError(ex.Message); }
        }
        bool Remember(uint pid) {
            if (!sessionAge.IsRunning || missingWindows.IsRunning) LaunchLink.RequestClose(false);
            sessionAge.Start();
            missingWindows.Reset();
            return clients.Add(pid);
        }
        void OnWindow(IntPtr hook,uint evt,IntPtr window,int obj,int child,uint thread,uint moment) {
            if (stopped || obj!=0 || child!=0) return;
            try {
                uint pid;
                if (ClientWindow(window,out pid) && Remember(pid)) AttemptLaunch();
            } catch (Exception ex) { Trace.TraceError(ex.Message); }
        }
        void Scan() {
            // Catch a client that was open at login and recover missed native events.
            // Antigravity destroys its startup window before creating the real one.
            // Keep the process marked even across an interval with zero windows.
            clients.RemoveWhere(delegate(uint pid){
                var handle=OpenProcess(0x1000,false,pid);
                if (handle==IntPtr.Zero) return Marshal.GetLastWin32Error()==87;
                try {
                    // An exited process can remain queryable while its parent holds a handle.
                    uint exitCode;
                    if (GetExitCodeProcess(handle,out exitCode) && exitCode!=259) return true;
                    int count=1024;var path=new StringBuilder(count);
                    return QueryFullProcessImageName(handle,0,path,ref count) &&
                        !String.Equals(Path.GetFileName(path.ToString()),LaunchLink.ClientFile,StringComparison.OrdinalIgnoreCase);
                } finally { CloseHandle(handle); }
            });
            bool start=false, visible=false, uncertain=false;
            bool complete=EnumWindows(delegate(IntPtr window, IntPtr unused){
                try {
                    uint pid;
                    if (ClientWindow(window,out pid)) {
                        visible=true;
                        if (Remember(pid)) start=true;
                    }
                } catch { uncertain=true; }
                return true;
            },IntPtr.Zero);
            if (start) AttemptLaunch();
            if (visible || !sessionAge.IsRunning) return;
            if (!complete || uncertain || Signals.DesktopLocked()) {
                missingWindows.Reset();
                return;
            }
            // Minimized windows are still visible to Win32. Allow a startup
            // splash to be replaced and a quickly reopened window to cancel exit.
            missingWindows.Start();
            if (missingWindows.ElapsedMilliseconds<2000 ||
                (clients.Count>0 && sessionAge.ElapsedMilliseconds<12000)) return;
            if (LaunchLink.Configured) LaunchLink.RequestClose(true);
            clients.Clear();
            sessionAge.Reset();
            missingWindows.Reset();
        }
        void Tick(object sender,EventArgs e) {
            try {
                if (!LaunchLink.Configured) { stopped=true; Forms.Application.ExitThread(); return; }
                if (sessionAge.IsRunning || ++ticks%5==0 || showHook==IntPtr.Zero || focusHook==IntPtr.Zero) Scan();
            } catch (Exception ex) { Trace.TraceError(ex.Message); }
        }
        LinkWatcher() {
            onWindow=OnWindow;
            showHook=SetWinEventHook(0x8002,0x8002,IntPtr.Zero,onWindow,0,0,2);
            focusHook=SetWinEventHook(3,3,IntPtr.Zero,onWindow,0,0,2);
            timer.Tick+=Tick;timer.Start();Scan();
        }
        public void Dispose() {
            stopped=true;timer.Dispose();
            if (showHook!=IntPtr.Zero) UnhookWinEvent(showHook);
            if (focusHook!=IntPtr.Zero) UnhookWinEvent(focusHook);
            GC.KeepAlive(onWindow);
        }
        [STAThread] static int Main(string[] args) {
            try {
                if (args.Length==0) {
                    bool on=LaunchLink.Configured;
                    string text=on?"关闭反重力启动联动？当前的学习窗口会保留。":"启用反重力启动联动？登录 Windows 后，联动助手会在后台等待。打开 Antigravity 时同步打开回到这题，关闭最后一个窗口时保存进度并退出。";
                    if (Forms.MessageBox.Show(text,"回到这题",Forms.MessageBoxButtons.YesNo,Forms.MessageBoxIcon.Question)==Forms.DialogResult.Yes) LaunchLink.Set(!on);
                    return 0;
                }
                if (args.Length!=1) return 2;
                if (args[0]=="--enable"||args[0]=="--disable") { LaunchLink.Set(args[0]=="--enable"); return 0; }
                if (args[0]=="--status") return !LaunchLink.Configured?1:LaunchLink.Running(LaunchLink.WatchMutex)?0:3;
                if (args[0]!="--watch" || !LaunchLink.Configured) return 2;
                using(var single=new Mutex(false,LaunchLink.WatchMutex)) {
                    try { if (!single.WaitOne(2200)) return 0; } catch(AbandonedMutexException) { }
                    try { if (LaunchLink.Configured) using(var watch=new LinkWatcher()) Forms.Application.Run(); }
                    finally { single.ReleaseMutex(); }
                }
                return 0;
            } catch (Exception ex) {
                if (args.Length==0) Forms.MessageBox.Show(ex.Message,"回到这题");
                return 4;
            }
        }
    }
}

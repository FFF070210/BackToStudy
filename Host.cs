using System;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Forms=System.Windows.Forms;
using Microsoft.Win32;
[assembly:AssemblyTitle("回到这题 3.0")]
[assembly:AssemblyVersion("3.0.0.0")]
[assembly:AssemblyFileVersion("3.0.3.0")]
[assembly:AssemblyProduct("回到这题")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
namespace ReviewDesk {
 internal partial class Host {
#if QA
    static readonly bool qa=true;
#else
    static readonly bool qa=Environment.GetCommandLineArgs().Skip(1).SequenceEqual(new[]{"--self-test"});
    async void CheckRelease(){
        try{
            await Task.Delay(500);
            var ok=await big.CoreWebView2.ExecuteScriptAsync("!!document.querySelector('.win') && D.Cards.length>=60 && !S.live && !S.armed");
            if(ok!="true")throw new InvalidDataException("Main UI check failed");
            Begin(new Command{subject="数据结构",n=60,flag=true});
            Submit(false);Advance(45);await Task.Delay(500);
            var test=await small.CoreWebView2.ExecuteScriptAsync("S.waiting && S.flipped && !!document.querySelector('.fc-a') && !!document.querySelector('[data-act=toggle]')");
            if(test!="true"||!lesson.Waiting||lesson.CurrentWait<45)throw new InvalidDataException("Waiting UI check failed");
            Finish(false);db.Armed=false;Sync(true);
            File.WriteAllText(Path.Combine(store.Dir,"passed.txt"),"3.0 main window, timer, native bridge, waiting card and persistence OK");
            Close(true);
        }catch(Exception ex){Fatal(ex);}
    }
#endif
    EventWaitHandle linkedExit;
    Window main,cap;WebView2 big,small;
    IntPtr hwnd,mini;CoreWebView2Environment env;
    DispatcherTimer timer;
    bool ready,closing,hot,capReady,positioned;
    int cw=440,ch=60;double viewScale;
    string shortcut="",latestId="",listening="";
    long bindUntil;
    Store store;Data db;
    readonly Stopwatch clock=Stopwatch.StartNew();
    long ms{get{return clock.ElapsedMilliseconds;}}
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RectI r);
    [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr h,IntPtr r,bool redraw);
    [DllImport("gdi32.dll")]static extern IntPtr CreateRoundRectRgn(int a,int b,int c,int d,int rx,int ry);
    [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    [StructLayout(LayoutKind.Sequential)]struct RectI{public int left,top,right,bottom;}
    static readonly bool linked=Environment.GetCommandLineArgs().Skip(1).SequenceEqual(new[]{"--from-antigravity"});
    [StructLayout(LayoutKind.Sequential)]struct FlashInfo{public uint size;public IntPtr hwnd;public uint flags,count,timeout;}
    [DllImport("user32.dll")]static extern bool FlashWindowEx(ref FlashInfo info);
    void IndicateLinkedWindow(){
        if(!linked||qa||main.IsActive)return;
        var info=new FlashInfo{size=(uint)Marshal.SizeOf(typeof(FlashInfo)),hwnd=hwnd,flags=2,count=2,timeout=0};
        FlashWindowEx(ref info);
    }
    [STAThread] static void Main(){
        bool first;
        using(var lockApp=new Mutex(true,qa?@"Local\BackToStudy.QA3":LaunchLink.StudyMutex,out first)){
            if(!first){if(!qa&&!linked)MessageBox.Show("回到这题已在运行。请先打开现有窗口，或先退出旧版。","回到这题");return;}
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            using(var closeEvent=qa ? null : new EventWaitHandle(false,EventResetMode.AutoReset,LaunchLink.CloseEvent)){
                var h=new Host{linkedExit=closeEvent};
                app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;h.Error(e.Exception);};
                app.SessionEnding+=(s,e)=>h.Close(true);
                app.Startup+=async(s,e)=>{try{await h.Open();}catch(Exception ex){h.Fatal(ex);}};
                app.Run();
            }
        }
    }
    void Fatal(Exception ex){
        if(qa)File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fatal.txt"),ex.ToString());
        else MessageBox.Show("启动失败，请确认程序文件完整且已安装 Microsoft Edge WebView2 Runtime。\n"+ex.Message,"回到这题");
        Application.Current.Shutdown(1);
    }
    void Error(Exception e){
        if(qa)File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"errors.txt"),e+"\n");
        if(ready)Toast("操作未完成。"+e.Message);else Fatal(e);
    }
    static string Resource(string name){
        using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var r=new StreamReader(f,Encoding.UTF8))return r.ReadToEnd();
    }
    async Task Open(){
        string baseDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BackToStudy");
        #if QA
        store=new Store(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QAData"));
#else
        store=new Store(qa?Path.Combine(Path.GetTempPath(),"BackToStudyVerification-"+Process.GetCurrentProcess().Id):Path.Combine(baseDir,"v3"));
#endif
        db=store.Load(qa?null:Path.Combine(baseDir,"lessons.json"));
        big=new WebView2();small=new WebView2();
        main=new Window{Title="回到这题 3.0",Content=big,Width=Math.Min(1136,SystemParameters.WorkArea.Width),Height=Math.Min(800,SystemParameters.WorkArea.Height),MinWidth=Math.Min(920,SystemParameters.WorkArea.Width),MinHeight=Math.Min(620,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=System.Windows.Media.Brushes.FloralWhite};
        main.Closing+=(s,e)=>{if(!closing){e.Cancel=true;main.Dispatcher.BeginInvoke(new Action(()=>Close(false)));}};
        cap=new Window{Title="回到这题 · 置顶胶囊",Width=440,Height=60,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Topmost=!qa,ShowInTaskbar=false,ShowActivated=false,Content=small,Left=-20000,Top=-20000};
        cap.Closing+=(s,e)=>{if(!closing){e.Cancel=true;ShowMain();}};
        main.ShowActivated=!qa&&!linked;
        if(qa){main.Left=50;main.Top=-3500;main.WindowStartupLocation=WindowStartupLocation.Manual;}
        main.Show();cap.Show();
        hwnd=new WindowInteropHelper(main).Handle;mini=new WindowInteropHelper(cap).Handle;
        HwndSource.FromHwnd(hwnd).AddHook(MainHook);
        env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(store.Dir,"WebView"));
        await Task.WhenAll(Prepare(big,false),Prepare(small,true));
        if(!ready){await Task.Delay(20000);if(!ready&&!closing)throw new TimeoutException("界面未能及时就绪，请关闭后重试。");}
    }
    async Task Prepare(WebView2 view,bool pill){
        await view.EnsureCoreWebView2Async(env);
        var w=view.CoreWebView2;
        var settings=w.Settings;settings.AreDevToolsEnabled=false;settings.IsStatusBarEnabled=false;
        settings.AreDefaultContextMenusEnabled=false;settings.AreBrowserAcceleratorKeysEnabled=false;settings.IsZoomControlEnabled=false;settings.IsPinchZoomEnabled=false;
        settings.AreHostObjectsAllowed=false;settings.IsPasswordAutosaveEnabled=false;settings.IsGeneralAutofillEnabled=false;
        w.NewWindowRequested+=(s,e)=>e.Handled=true;
        w.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
        bool initial=true;w.NavigationStarting+=(s,e)=>{if(qa)File.AppendAllText(AppDomain.CurrentDomain.BaseDirectory+"trace.log","starting "+e.Uri.Substring(0,Math.Min(62,e.Uri.Length))+"\n");if(initial&&(e.Uri=="about:blank"||e.Uri.StartsWith("data:text/html;charset=utf-8;base64,",StringComparison.OrdinalIgnoreCase)))initial=false;else e.Cancel=true;};
#if QA
        w.NavigationCompleted+=async(s,e)=>{
            File.AppendAllText(qpath+"trace.log","nav "+e.IsSuccess+" "+e.WebErrorStatus+" "+w.Source.Substring(0,Math.Min(w.Source.Length,50))+"\n");
            var ans=await w.ExecuteScriptAsync("[location.href.slice(0,60), typeof start,typeof chrome.webview,document.body?.innerText.slice(0,100),window.problem,document.readyState]");
            File.AppendAllText(qpath+"trace.log",ans+"\n");
        };
#endif
        w.DownloadStarting+=(s,e)=>e.Cancel=true;
        w.WebMessageReceived+=(s,e)=>{
            if(qa)File.AppendAllText(AppDomain.CurrentDomain.BaseDirectory+"trace.log","msg "+e.Source.Substring(0,Math.Min(e.Source.Length,50))+" "+e.WebMessageAsJson.Substring(0,Math.Min(100,e.WebMessageAsJson.Length))+"\n");if(e.Source!="about:blank"||closing)return;
            var body=e.WebMessageAsJson;
            main.Dispatcher.BeginInvoke(new Action(()=>{try{
                var msg=Store.Json().Deserialize<Command>(body);
                if(msg.action=="ready"){
                    if(pill){capReady=true;cap.Hide();}else mainReady=true;
                    if(mainReady&&capReady&&!ready)Init();return;
                }
                if(msg.action=="clientError"){if(qa)throw new Exception(msg.text);Toast("显示异常，请重新打开程序。");return;}
                if(ready&&!closing)CommandFrom(msg,pill);
            }catch(Exception err){Error(err);}}));
        };
        w.ProcessFailed+=(s,e)=>{if(!closing&&(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited||e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited)){
            Save();if(!qa)MessageBox.Show("界面进程退出，已尝试保存进度，请重新启动。");Close(true);}};
        string page="<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'><meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; script-src 'nonce-r3'; style-src 'unsafe-inline'; img-src data:; base-uri 'none'; form-action 'none'\"><style>"
        +Resource("tokens.css")+Resource("review.css")+Resource("app.css")+"</style></head><body class='"+(pill?"pill":"desktop")+"'><script nonce='r3'>window.onerror=function(m,u,l){window.problem=[m,l]};"+Resource("icons.js")+"</script><div id='root'></div><div id='modal'></div><div id='toast' role='status'></div><script nonce='r3'>const pill="+(pill?"true":"false")+";\n"+Resource("app.js")+"\n"+Resource("pages.js")+"\n"+Resource("capsule.js")+"\nstart();</script></body></html>";
        w.NavigateToString(page);
    }
    bool mainReady;
    void Send(WebView2 w,object msg){if(ready&&!closing&&w.CoreWebView2!=null)w.CoreWebView2.PostWebMessageAsJson(Store.Json().Serialize(msg));}
    void Toast(string text){Send(big,new{type="toast",text});if(cap.IsVisible)Send(small,new{type="toast",text});}
    void Route(string route){ShowMain();Send(big,new{type="route",route});}
    void ShowMain(){if(qa)return;main.Show();main.WindowState=WindowState.Normal;main.Activate();}
    void HideMain(){if(!qa)main.WindowState=WindowState.Minimized;}
    void Place(int width,int height){
        if(!ShowCap||closing)return;
        cw=Math.Max(300,Math.Min(460,width));ch=Math.Max(48,Math.Min(540,height));
        var sc=Forms.Screen.AllScreens.FirstOrDefault(z=>z.DeviceName==db.P.Screen)??Forms.Screen.PrimaryScreen;
        if(db.X.HasValue&&db.Y.HasValue)sc=Forms.Screen.FromPoint(new System.Drawing.Point(db.X.Value,db.Y.Value));
        var area=sc.WorkingArea;
        if(!cap.IsVisible)cap.Show();
        if(!positioned){
            SetWindowPos(mini,IntPtr.Zero,qa?area.Left+100:area.Left+20,qa?-3500:area.Top+20,100,70,0x14);positioned=true;
        }
        double scale=1;try{scale=GetDpiForWindow(mini)/96.0;}catch{}
        if(viewScale>=.75&&viewScale<=5)scale=viewScale;
        if(scale<.75)scale=1;
        int w=(int)Math.Ceiling(cw*scale),h=(int)Math.Ceiling(ch*scale),pad=(int)(18*scale);
        int x=db.X??(db.P.Anchor.StartsWith("左")?area.Left+pad:area.Right-w-pad);
        int y=db.Y??(db.P.Anchor.EndsWith("上")?area.Top+pad:area.Bottom-h-pad);
        if(db.Y.HasValue&&y+h>area.Bottom-4)y=y+(int)(60*scale)-h;
        x=Math.Max(area.Left,Math.Min(x,area.Right-w));y=Math.Max(area.Top,Math.Min(y,area.Bottom-h));
        SetWindowPos(mini,qa?IntPtr.Zero:new IntPtr(-1),qa?area.Left+100:x,qa?-3500:y,w,h,0x10);
        int r=(int)(30*scale);SetWindowRgn(mini,CreateRoundRectRgn(0,0,w+1,h+1,r,r),true);
    }
    void MovePill(){
        if(qa)return;
        ReleaseCapture();SendMessage(mini,0xA1,(IntPtr)2,IntPtr.Zero);
        RectI r;if(GetWindowRect(mini,out r)){db.X=r.left;db.Y=r.top;positioned=false;viewScale=0;Place(cw,ch);Save();}
    }
    IntPtr MainHook(IntPtr h,int code,IntPtr w,IntPtr l,ref bool handled){
        if(code==0x312&&w.ToInt32()==301&&hot){
            handled=true;main.Dispatcher.BeginInvoke(new Action(()=>{if(!closing&&Live&&!lesson.Paused)Toggle();}));
        }return IntPtr.Zero;
    }
    void Shortcut(){
        if(hot){UnregisterHotKey(hwnd,301);hot=false;}
        shortcut="";if(qa||!Live||lesson.Paused||db.P.Hot=="关闭")return;
        foreach(string z in new[]{db.P.Hot,"F8","空格"}.Distinct()){
            if(RegisterHotKey(hwnd,301,0x4003,z=="空格"?32u:z=="F9"?120u:119u)){hot=true;shortcut="Ctrl + Alt + "+z;return;}
        }
        shortcut="快捷键已占用，请点胶囊";
    }
    void Pipe(){
        var thread=new Thread(delegate(){
            try{
                var acl=new PipeSecurity();
                acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
                while(!closing)using(var server=new NamedPipeServerStream("BackToStudy3."+Process.GetCurrentProcess().SessionId,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,256,256,acl)){
                    server.WaitForConnection();
                    try{
                        byte[] bytes=new byte[33];int off=0;
                        while(off<33){
                            var read=server.ReadAsync(bytes,off,33-off);if(!read.Wait(800)||read.Result==0)break;off+=read.Result;
                        }
                        Guid id;
                        if(off==33&&Guid.TryParseExact(Encoding.ASCII.GetString(bytes,1,32),"N",out id)&&(bytes[0]==83||bytes[0]==82)){
                            var token=id.ToString("N");bool send=bytes[0]==83;
                            main.Dispatcher.BeginInvoke(new Action(()=>{if(ready&&!closing)Signal(token,send);}));
                        }
                    }catch{}
                }
            }catch{if(!closing)main.Dispatcher.BeginInvoke(new Action(()=>Toast("自动联动不可用，仍可手动标记。")));}
        });thread.IsBackground=true;thread.Start();
    }
    void Close(bool forced){
        if(closing)return;
        if(!forced&&ready&&(Live||db.Armed||Rest>0||db.Result!="")&&MessageBox.Show(main,"退出会停止守护。未完成的模块将保留，下次打开时可继续。确定退出？","退出回到这题",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(!forced&&ready&&!Save()&&MessageBox.Show(main,"记录没有保存成功，仍要退出？","回到这题",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        if(forced&&ready)Save();
        ShutDownWindows();
    }
    void CloseWithStudyProgress(){
        if(!ready || closing)return;
        if(Live && !Paused){
            long elapsed=(ms-last)/1000;
            if(elapsed>0 && elapsed<=6 && (qa || !Signals.DesktopLocked()))Advance((int)elapsed);
            last=ms;
            lesson.Pause();
            pauseReason="反重力已关闭";
            Log("暂停 · "+pauseReason);
            compact=false;
            Shortcut();
        }
        while(!Save()){
            Sync();
            if(qa)return;
            ShowMain();
            var choice=Forms.MessageBox.Show(new WindowOwner(hwnd),
                "请检查磁盘空间和数据目录的写入权限。重试成功后将自动退出。取消可保留当前学习窗口。",
                "联动退出 · 保存失败",Forms.MessageBoxButtons.RetryCancel,Forms.MessageBoxIcon.Warning);
            if(choice!=Forms.DialogResult.Retry || closing)return;
        }
        ShutDownWindows();
    }
    sealed class WindowOwner : Forms.IWin32Window {
        public IntPtr Handle {get; private set;}
        public WindowOwner(IntPtr handle){Handle=handle;}
    }
    void ShutDownWindows(){
        closing=true;if(timer!=null)timer.Stop();if(hot)UnregisterHotKey(hwnd,301);
        if(guard!=null)guard.Dispose();if(web!=null)web.Dispose();if(small!=null)small.Dispose();if(big!=null)big.Dispose();
        Application.Current.Shutdown();
    }
 }
}


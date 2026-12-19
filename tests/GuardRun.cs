using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using ReviewDesk;
class GuardRun {
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr w);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr w,int m,IntPtr x,IntPtr y);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out uint p);
 [STAThread] static int Main(){
    var psi=new ProcessStartInfo("WindowSample.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
    using(var p=Process.Start(psi)){
        var hwnd=new IntPtr(long.Parse(p.StandardOutput.ReadLine()));uint pid;
        if(GetWindowThreadProcessId(hwnd,out pid)==0||pid!=p.Id)throw new Exception("wrong isolated target");
        try{
            LessonGuard.Simulated=hwnd;
            using(var g=new LessonGuard(null)){
                var kw=new[]{"抖音"};var apps=new string[0];Thread.Sleep(90);
                if(IsIconic(hwnd)||g.Check(kw,apps,false)!="other"||IsIconic(hwnd))throw new Exception("rest guard");
                if(g.Check(new[]{"非触发"},apps,true)!="other"||IsIconic(hwnd))throw new Exception("keyword");
                var start=Stopwatch.StartNew();
                string code=g.Check(kw,apps,true);
                for(int i=0;i<100&&!IsIconic(hwnd);i++)Thread.Sleep(5);
                Console.WriteLine("Isolated window: "+code+" minimized="+IsIconic(hwnd)+" in "+start.ElapsedMilliseconds+" ms");
                if(code!="blocked"||!IsIconic(hwnd))return 1;
            }
        }finally{if(GetWindowThreadProcessId(hwnd,out pid)>0&&pid==p.Id)PostMessage(hwnd,16,IntPtr.Zero,IntPtr.Zero);}
    }
    return 0;
 }
}

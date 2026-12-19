#if LINK_TEST
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ReviewDesk;
class LinkTests : Form {
    protected override bool ShowWithoutActivation { get {return true;} }
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000;return p;}}
    static string LogPath { get {return Path.Combine(LaunchLink.Folder,"started.log");} }
    static int Count { get {try{return File.Exists(LogPath)?File.ReadAllLines(LogPath).Length:0;}catch(IOException){return -1;}} }
    static void Require(bool ok,string state){if(!ok)throw new Exception(state); Console.WriteLine("OK "+state);}
    static void Wait(Func<bool> test,string state,int max=4500){
        var time=Stopwatch.StartNew();
        while(!test() && time.ElapsedMilliseconds<max){ Application.DoEvents(); Thread.Sleep(20); }
        Require(test(),state+" ("+time.ElapsedMilliseconds+"ms)");
    }
    static void Pump(int ms){var t=Stopwatch.StartNew();while(t.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(15);}}
    static LinkTests Window(){return new LinkTests { Text="Antigravity",Opacity=0,Left=-28000,Top=-28000,Width=400,Height=360,StartPosition=FormStartPosition.Manual };}
    static Process OpenClient(){return Process.Start(new ProcessStartInfo(Path.Combine(LaunchLink.Folder,LaunchLink.ClientFile),"--client"){UseShellExecute=false,CreateNoWindow=true});}
    static void CloseClient(Process p){if(p!=null){if(!p.HasExited){p.CloseMainWindow();if(!p.WaitForExit(2500))throw new Exception("Sample client did not close");}p.Dispose();}}
    [STAThread]static int Main(string[] args){
        if(args.SequenceEqual(new[]{"--from-antigravity"})) { File.AppendAllText(LogPath,"launch\n"); return 0; }
        if(args.SequenceEqual(new[]{"--client"})) {
            using(var splash=Window()) using(var f=Window()) using(var second=Window()) using(var timer=new System.Windows.Forms.Timer{Interval=350}) {
                // Reproduce the native client: destroy the splash, leave no windows,
                // then show a new main window from the same process.
                splash.Show();
                f.FormClosed+=delegate { Application.ExitThread(); };
                second.FormClosed+=delegate { if(!f.IsDisposed) f.Close(); };
                int n=0;
                timer.Tick+=delegate {
                    if(++n==1)splash.Close();else if(n==2)f.Show();else if(n==3)second.Show();
                    else if(n==4)second.Hide();else if(n==5)second.Show();else if(n==70)f.Close();
                };
                timer.Start();Application.Run();
            }return 0;
        }
        Process client=null,other=null;
        using(var closeRequest=new EventWaitHandle(false,EventResetMode.AutoReset,LaunchLink.CloseEvent)){
        string self=Application.ExecutablePath;
        File.Copy(self,LaunchLink.Assistant,true);File.Copy(self,Path.Combine(LaunchLink.Folder,LaunchLink.ClientFile),true);
        if(File.Exists(LogPath))File.Delete(LogPath);
        try {
            Require(!LaunchLink.Running(LaunchLink.WatchMutex),"no test already running");
            LaunchLink.Set(true);Wait(()=>LaunchLink.Status()=="on","helper enabled");LaunchLink.Set(true);
            using(var unrelated=Window()){unrelated.Show();Pump(450);Require(Count==0,"no launch for another app with an Antigravity title");}
            client=OpenClient();Wait(()=>Count==1,"launch on first real window");Pump(5500);Require(Count==1,"one launch across splash destruction, replacement window, hiding and rescan");
            Require(!closeRequest.WaitOne(0),"splash and window changes keep assistant open");
            using(var active=new Mutex(true,LaunchLink.StudyMutex)){
                other=OpenClient();
                Pump(2200);
                CloseClient(other);other=null;
                Pump(3800);
                Require(!closeRequest.WaitOne(0),"another client is still open");
            }
            CloseClient(client);client=null;
            Require(closeRequest.WaitOne(6500),"last client requests save and exit");
            Pump(1200);
            Require(!closeRequest.WaitOne(0),"only one request per exit");
            using(var guard=new Mutex(true,LaunchLink.StudyMutex)){
                client=OpenClient();Pump(1800);Require(Count==1,"already running assistant is untouched");
            }
            Pump(900);Require(Count==1,"manual close is respected");
            CloseClient(client);client=OpenClient();Wait(()=>Count==2,"fresh client relaunches assistant");Pump(1000);
            Require(!closeRequest.WaitOne(0),"immediate restart cancels exit");
            LaunchLink.Set(false);Wait(()=>!LaunchLink.Running(LaunchLink.WatchMutex),"disable stops helper");
            CloseClient(client);Pump(3200);
            Require(!closeRequest.WaitOne(0),"disabled link leaves study open");
            client=OpenClient();Pump(1250);Require(Count==2,"no launch while disabled");
            LaunchLink.Set(true);Wait(()=>Count==3,"already-open client at helper startup");
            Require(LaunchLink.Status()=="on","registered and running");
            // Retain a process handle after exit as some launchers do.
            Require(client.CloseMainWindow() && client.WaitForExit(3000),"short client session ended");
            Require(closeRequest.WaitOne(5000),"closed client with retained handle exits promptly");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{LaunchLink.Set(false);CloseClient(other);CloseClient(client);Wait(()=>!LaunchLink.Running(LaunchLink.WatchMutex),"test helper stopped");}
        }
    }
}
#endif

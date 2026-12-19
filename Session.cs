using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;
using System.IO;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
namespace ReviewDesk {
 internal partial class Host {
    LessonEngine lesson;LessonGuard guard;BrowserGate web;Card card;
    bool compact=true,flipped,hold,scored,idle,passNotice,hit,inspecting,away,exam;
    string knownWeb="";
    Trace recentHit;TurnRecord hitTurn;bool hitInWait;
    void MarkFalsePositive(){
        if(recentHit==null||hitTurn==null||recentHit.Mistake||!Live||!lesson.Record.Events.Contains(recentHit))return;
        recentHit.Mistake=true;var r=lesson.Record;
        r.Blocks=Math.Max(0,r.Blocks-1);hitTurn.Blocks=Math.Max(0,hitTurn.Blocks-1);
        if(hitInWait)hitTurn.WaitingBlocks=Math.Max(0,hitTurn.WaitingBlocks-1);
    }
    string alarm="",rule="",pauseReason="",source="",note="",idleMark="",lastDay="",lastGrade="",bindCandidate="";
    long last,seen,idleAfter,noticeUntil,lastSave,lastSync,lastTone,submitTime=-5000,blockTime,coolUntil;
    int nudge=60,restOld;
    DateTime restEnd;
    readonly Random rng=new Random();readonly List<string> used=new List<string>();
    string[] keys={},apps={};
    bool Live{get{return lesson!=null&&!lesson.Finished;}}
    int Rest{get{return restEnd==DateTime.MinValue?0:Math.Max(0,(int)Math.Ceiling((restEnd-DateTime.Now).TotalSeconds));}}
    bool ShowCap{get{return Live||db.Armed||Rest>0||db.Result!="";}}
    bool Paused{get{return Live&&lesson.Paused;}}
    bool GuardOn{get{return db.Armed&&Rest==0;}}
    void Init(){
        ready=true;
        if(db.Running!=""){
            var rec=db.Sessions.Find(x=>x.Id==db.Running);
            if(rec!=null){
                lesson=new LessonEngine(rec);
                card=db.Cards.Find(c=>c.Id==db.SavedCard);
                exam=db.ExamMode;
                compact=false;
                pauseReason="重新打开程序，计时暂已停止";
                scored=db.SavedMode=="rated";
                flipped=scored||db.SavedMode=="back";
                hold=db.SavedMode=="front";
                nudge=db.SavedNudge>0?db.SavedNudge:60;
                if(scored && card!=null && card.History!=null && card.History.Count>0)lastGrade=card.History.Last().Label;
            }else db.Running="";
        }
        bool restoringBreak=db.RestUntil!="";
        if(restoringBreak){
            if(DateTime.TryParseExact(db.RestUntil,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out restEnd)&&Rest>0){db.Armed=false;restOld=Rest;}
            else{db.RestUntil="";db.Armed=true;restEnd=DateTime.MinValue;}
        }
        if(!Live&&!restoringBreak&&db.Result=="")db.Armed=false;
        lastDay=Store.Now.Substring(0,10);last=ms;seen=-999999;
        Setup();Refresh(false);Sync();Save();
        if(!qa){
            Pipe();IndicateLinkedWindow();
            if(Environment.GetCommandLineArgs().Skip(1).Contains("--connect-study-hub"))ConnectStudyHub(false);
            PollIndex();
        }
        timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(230)};timer.Tick+=(s,e)=>Pulse();timer.Start();
        if(store.Warning!="")Toast(store.Warning);
#if QA
        RunQA();
#else
        if(qa)CheckRelease();
#endif
    }
    bool Save(){
        try{
            db.SavedNudge=nudge;
            db.ExamMode=exam;
            db.SavedCard=card==null?"":card.Id;
            db.SavedMode=scored?"rated":flipped?"back":hold?"front":"";
            store.Save(db);
            lastSave=ms;
            return true;
        }
        catch(Exception ex){Toast("保存失败，请检查磁盘空间。"+ex.Message);return false;}
    }
    void Setup(){
        keys=Store.Words(db.P.Keywords);apps=Store.Words(db.P.Apps);
        if(!qa&&db.P.Web&&web==null){web=new BrowserGate();if(!web.Start()){web.Dispose();web=null;Toast("浏览器连接端口不可用，桌面功能仍可使用。");}}
        if(!db.P.Web&&web!=null){web.Dispose();web=null;}
        if(web!=null)web.Set(GuardOn&&db.P.Strength!="温和",keys.Any(k=>k=="抖音"||k.IndexOf("douyin",StringComparison.OrdinalIgnoreCase)>=0),keys.Any(k=>k=="哔哩哔哩"||k.IndexOf("bilibili",StringComparison.OrdinalIgnoreCase)>=0));
        if(GuardOn&&!qa){
            if(guard==null)guard=new LessonGuard(Inspect);
            guard.Soft=db.P.Strength=="温和";guard.Allowed=db.P.Strength=="冲刺"?Store.Words(db.P.Allowed):new string[0];
        }else if(guard!=null){guard.Dispose();guard=null;}
        hit=false;Shortcut();
    }
    void Sound(){if(!qa&&db.P.Sound)Signals.Chime();lastTone=ms;}
    void Log(string text){if(Live)lesson.Record.Events.Add(new Trace{At=Store.Now,Turn=lesson.RoundNumber,Text=text});}
    bool Dark(){
        if(db.P.Theme!="系统")return db.P.Theme=="深色";
        try{return (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0;}catch{return false;}
    }
    string WebStatus(){return !db.P.Web?"未开启":web==null?"服务不可用":!web.Connected?"未连接":web.Applied?"规则已生效":"已连接 · 未拦截";}
    object ClockData(){return new{at=Store.Now,sec=Live?lesson.Seconds:0,think=Live?lesson.CurrentThink:0,wait=Live?lesson.CurrentWait:0,rest=Rest,cooling=Math.Max(0,(coolUntil-ms+999)/1000)};}
    string testLink="off";
    object State(){return new{launchLink=qa?testLink:LaunchLink.Status(),live=Live,paused=Paused,waiting=Live&&lesson.Waiting,arrived=Live&&lesson.Arrived,pass=Live&&lesson.CanPass,round=Live?lesson.RoundNumber:0,
        exam,compact,flipped,scored,lastGrade,hold,idle,away,rule,alarm,nudge,shortcut,pauseReason,note,source,web=WebStatus(),armed=GuardOn,seen=seen>0?source:"",listening,bindCandidate,hubHint,
        exception=guard==null?"":guard.ExceptLabel,expiry=guard==null?"":guard.Expiry.ToString("HH:mm"),reduced=db.P.Reduced||!SystemParameters.ClientAreaAnimation,
        card=card==null||exam?null:card,dark=Dark(),active=Live?lesson.Record:null,result=db.Result,restEnd=db.RestUntil,now=ClockData(),prefs=db.P};}
    void Sync(bool persist=false){
        if(persist)Save();if(!ready||closing)return;
        var status=State();Send(big,new{type="state",s=status,db,chats,subjects=Store.Subjects,screens=Forms.Screen.AllScreens.Select(x=>x.DeviceName).ToArray(),dir=store.Dir});
        if(ShowCap)Send(small,new{type="state",s=status});else if(cap.IsVisible)cap.Hide();
    }
    void OnlyPill(){if(ShowCap)Send(small,new{type="state",s=State()});}
    void Note(string t){note=t;noticeUntil=ms+5500;}
    void Begin(Command m){
        if(Live||Rest>0||db.Result!=""||!m.flag||!Store.Subjects.Contains(m.subject))return;
        bool tiny=m.n==5;
        int minutes=tiny?5:Store.Choice(m.n,60,50,60,75,90);
        lesson=new LessonEngine(m.subject,minutes);
        tracking.Reset(DateTime.UtcNow);hubHint=false;nextPoll=0;revision++;
        var r=lesson.Record;r.Id=Guid.NewGuid().ToString("N");r.Events=new List<Trace>();r.Topic=Clean(m.text,150);r.Step=Clean(m.value,320);
        r.Mode=m.id=="成果"&&!tiny?"成果":"时间";r.Short=tiny;r.Exam="未验收";r.Start=Store.Now;
        if(r.Topic=="")r.Topic=tiny?"五分钟热身":"自主复习";
        db.Sessions.Add(r);db.Running=r.Id;db.P.Subject=r.Subject;if(!tiny)db.P.Minutes=minutes;
        db.Armed=true;card=null;alarm=note=idleMark=pauseReason=lastGrade="";compact=true;exam=idle=passNotice=scored=hold=flipped=false;
        coolUntil=0;last=idleAfter=ms;used.Clear();if(guard!=null)guard.Revoke();Setup();Log("确认手机放远，开始"+(tiny?"热身":"模块"));
        Sync(true);Route("today");HideMain();Inspect();
    }
    void Pick(bool paper){
        card=null;flipped=hold=scored=false;lastGrade="";
        if(!paper&&!exam){
            var all=db.Cards.Where(x=>!x.Disabled&&!x.Pending&&
                (x.Subject==lesson.Record.Subject || (db.P.Mixed && lesson.RoundNumber%3==0 && (x.Errors>0||x.Due!="")))).ToList();
            var pool=all.Where(x=>!used.Contains(x.Id)).ToList();
            if(pool.Count==0){used.Clear();pool=all;}
            string now=Store.Now;var step=lesson.Record.Topic+" "+lesson.Record.Step;
            var eligible=pool.Where(x=>x.Due==""||String.CompareOrdinal(x.Due,now)<=0).ToList();
            if(eligible.Count==0){
                used.Clear();
                eligible=all.Where(x=>x.Due==""||String.CompareOrdinal(x.Due,now)<=0).ToList();
            }
            card=eligible.OrderByDescending(x=>Math.Min(6,x.Errors)*5+(x.Subject==lesson.Record.Subject?1:0)+(x.Source=="学习记忆"?7:0)+(x.Due!=""?6:0)+(x.Source!="内置题库"?3:0)+(x.Star?2:0)+(x.Topic!=""&&step.Contains(x.Topic)?4:0)).ThenBy(x=>rng.Next()).FirstOrDefault();
            if(card!=null)used.Add(card.Id);
        }
        if(lesson.Waiting)lesson.Current.CardName=card==null?"纸笔动作":card.Subject+" · "+(card.Topic!=""?card.Topic:card.Source);
    }
    void Submit(bool auto){
        if(!Live||Paused)return;
        if(lesson.Waiting){
            if(auto&&!lesson.Current.Auto&&lesson.CurrentWait<4){lesson.Current.Auto=true;Sync(true);}
            else if(auto&&lesson.CurrentWait>=4){Ack(false);Submit(true);}
            return;
        }
        if(!lesson.Submit(auto))return;
        submitTime=ms;lesson.Current.Sent=Store.Now;compact=false;nudge=60;note=alarm="";idle=hubHint=false;
        Pick(lesson.Seconds>2700&&lesson.RoundNumber%3==0);Log(auto?"联动发送":"手动标记发送");Sync(true);
    }
    void Ack(bool real){
        if(!Live||!lesson.Waiting||Paused)return;
        int w=lesson.CurrentWait;lesson.Current.Back=Store.Now;Log(real?"已切回教学窗口":"手动确认回看");
        lesson.Acknowledge();card=null;scored=flipped=hold=idle=hubHint=false;alarm="";compact=!lesson.CanPass;idleAfter=ms;
        Note((real?"回答已到":"已回看")+" · 等了 "+w+" 秒");Sync(true);
    }
    void Toggle(){if(!Live||Paused)return;if(lesson.Waiting){if(ms-submitTime<800)return;Ack(false);}else Submit(false);}
    void Reply(){
        if(!Live||!lesson.Waiting||lesson.Arrived)return;
        lesson.Reply();lesson.Current.Stopped=Store.Now;Log("收到本会话结束信号");compact=false;
        if(!Paused){Sound();if(!qa&&guard!=null){Inspect();if(!lesson.Waiting)return;Sync(true);return;}if(!away&&alarm==""){Ack(true);return;}}
        Sync(true);
    }
    void Signal(string id,bool send){
        latestId=id;source=DateTime.Now.ToString("HH:mm:ss");seen=ms;
        if(listening!=""&&send){bindCandidate=id;bindUntil=ms+120000;Sync();return;}
        if(!Live||!db.Binds.ContainsKey(lesson.Record.Subject)||db.Binds[lesson.Record.Subject]!=id){if(!Live)Sync();return;}
        if(send)Submit(true);else Reply();
    }
    void Pause(string why){
        if(!Live||Paused)return;lesson.Pause();pauseReason=why;Log("暂停 · "+why);compact=false;Shortcut();Sync(true);
    }
    void Resume(){
        if(!Paused)return;tracking.Reset(DateTime.UtcNow);revision++;nextPoll=0;lesson.Resume();last=idleAfter=ms;idle=false;Log("继续学习");Shortcut();compact=!(lesson.Waiting||lesson.CanPass||exam);if(lesson.Arrived)Sound();Sync(true);
    }
    void Finish(bool pass){
        if(!Live||!lesson.Finish(pass))return;
        var r=lesson.Record;r.End=Store.Now;db.Running="";db.Result=pass&&!r.Short?r.Id:"";card=null;exam=idle=false;compact=false;
        alarm=note="";hubHint=false;if(guard!=null)guard.Revoke();Setup();Sync(true);Route(pass&&!r.Short?"result":"today");Sound();
        if(r.Short)Toast("五分钟热身已结束，不计通关。可以接着开始正式模块。");
    }
    void StartRest(int min){
        if(Live||db.Result=="")return;db.Result="";db.Armed=false;db.P.Break=Store.Choice(min,10,10,12,15);
        restEnd=DateTime.Now.AddMinutes(db.P.Break);db.RestUntil=Store.Time(restEnd);restOld=Rest;compact=false;
        Setup();Sync(true);Route("today");HideMain();Sound();
    }
    void Rearm(){
        restEnd=DateTime.MinValue;db.RestUntil="";db.Armed=true;compact=false;note=alarm="";Setup();Sync(true);Sound();Inspect();
    }
    void Inspect(){
        if(inspecting||guard==null||!GuardOn||qa||closing)return;
        inspecting=true;
        try{
            string fg=guard.Check(keys,apps,true);bool match=fg=="blocked"||fg=="failed"||fg=="warn";away=fg!="agent";
            if(match&&!hit){
                rule=guard.Hit;alarm=fg;compact=false;blockTime=ms;
                recentHit=null;hitTurn=null;
                if(Live&&!Paused){lesson.Block();Log((fg=="warn"?"提醒":fg=="failed"?"未能拦截":"触发拦截")+" · "+rule);recentHit=lesson.Record.Events.Last();hitTurn=lesson.Current;hitInWait=lesson.Waiting;}
                Sound();Sync(true);
            }
            hit=match;
            if(Live&&!Paused&&lesson.Arrived&&!away&&alarm==""&&ms-blockTime>750)Ack(true);
        }finally{inspecting=false;}
    }
    void Advance(int delta){
        if(!Live||Paused||delta<=0)return;
        int prev=lesson.CurrentWait;lesson.Tick(delta);bool changed=false;
        if(lesson.Waiting&&!lesson.Arrived&&!hubHint){
            if(prev<45&&lesson.CurrentWait>=45&&!hold&&!flipped&&card!=null&&!String.IsNullOrEmpty(card.A)){flipped=true;Log("闪卡自动翻面");changed=true;}
            if(prev<nudge&&lesson.CurrentWait>=nudge){Log("等待到时，尚无结束信号");compact=false;changed=true;Sound();}
        }
        if(lesson.CanPass&&!passNotice){passNotice=true;compact=false;changed=true;Sound();Log("满足通关条件");}
        if(changed)Sync(true);
    }
    void Pulse(){
        if(!ready||closing)return;
        // A file picker or an existing confirmation owns the window until it returns.
        if(linkedExit!=null && IsWindowEnabled(hwnd) && linkedExit.WaitOne(0) && LaunchLink.Configured){
            CloseWithStudyProgress();
            return;
        }
        int delta=(int)((ms-last)/1000);last+=delta*1000L;
        if(db.RestUntil!=""){
            int r=Rest;if(r==0){Rearm();return;}
            if((restOld>120&&r<=120)||(restOld>30&&r<=30)){Sound();compact=false;OnlyPill();}restOld=r;
        }
        if(GuardOn)Inspect();
        if(delta<1)return;
        PollIndex();
        if(listening!=""&&ms>bindUntil){listening=bindCandidate="";Sync();}
        if(note!=""&&ms>noticeUntil){note="";OnlyPill();}
        if(Live&&!Paused){
            if(delta>6||(!qa&&Signals.DesktopLocked()))Pause("系统锁屏、休眠或离开桌面");
            else{
                Advance(delta);
                if(lesson.Waiting&&(lesson.Arrived||hubHint||lesson.CurrentWait>=nudge)&&away&&ms-lastTone>=20000&&lesson.CurrentWait<Math.Max(nudge,lesson.Current.ReplyAt??0)+65*1L)Sound();
                if(!qa&&!lesson.Waiting&&!idle&&!exam&&!lesson.CanPass&&db.P.Idle>0&&ms-idleAfter>db.P.Idle*60000L&&Signals.IdleSeconds()>=db.P.Idle*60){idle=true;compact=false;OnlyPill();}
                if(ms-lastSave>=15000)Save();
            }
        }
        if(guard!=null&&guard.ExceptLabel!=""&&DateTime.Now>=guard.Expiry){guard.Revoke();Sync();}
        if(web!=null&&knownWeb!=WebStatus()){knownWeb=WebStatus();Sync();}
        if(ms-lastSync>15000){lastSync=ms;if(Refresh(false))Sync(true);}
        if(lastDay!=Store.Now.Substring(0,10)){lastDay=Store.Now.Substring(0,10);Sync();}
        if(ShowCap||coolUntil>0){var m=new{type="tick",now=ClockData()};Send(big,m);Send(small,m);}
    }
 }
}


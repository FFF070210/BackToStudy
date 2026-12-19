#if QA
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace ReviewDesk {
 internal partial class Host {
    string qpath=AppDomain.CurrentDomain.BaseDirectory;
    void Test(bool val,string label){if(!val)throw new Exception(label);File.AppendAllText(qpath+"qa.log","OK "+label+"\r\n");}
    async Task Click(WebView2 w,string selector){
        var r=await w.CoreWebView2.ExecuteScriptAsync("(()=>{let b=document.querySelector("+Store.Json().Serialize(selector)+");if(!b||b.disabled)return false;b.click();return true})()");
        if(r!="true")throw new Exception("Missing "+selector+" / "+await w.CoreWebView2.ExecuteScriptAsync("document.body.innerText.slice(0,220)"));
        await Task.Delay(150);
    }
    async Task Snap(WebView2 w,string tag){
        await Task.Delay(210);
        string info=await w.CoreWebView2.ExecuteScriptAsync("JSON.stringify({width:innerWidth,height:innerHeight,ratio:devicePixelRatio,content:document.body.innerText.slice(0,180),bad:[...document.querySelectorAll('.btn,.cap,.capx,.l1,.l2,.hd,.ft,.win,.bar,.hero,.page,.nav,.ttl,.fc-q,.seg,.option')].filter(e=>e.clientWidth&&(e.scrollWidth>e.clientWidth+2||e.scrollHeight>e.clientHeight+3)).map(e=>[e.className,e.clientWidth,e.scrollWidth,e.clientHeight,e.scrollHeight])})");
        File.AppendAllText(qpath+"view.log",tag+" "+info+"\r\n");
        using(var f=File.Create(qpath+tag+".png"))await w.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
    }
    async Task TestHub(){
        Data savedData=db;
        db=new Data();db.P.Subject="大学物理";
        db.Files["大学物理"]=new Memory{File="大学物理项目记忆.md",Sync=Store.Now};
        db.Files["大学物理"].Parse("> 开始大物 2 模块 M03（第 15 章 电磁感应）。先画出回路。","大学物理");
        db.Follow.Add("大学物理");db.BuiltIns("大学物理");
        var input=new ChatRow{Id="a",Title="电磁感应复习",Subject="大学物理",Step=1,Count=3,Busy=true};
        chats=new ChatIndex();chats.Rows.Add(input);
        Sync();Route("today");await Snap(big,"hub-today");
        Test(await big.CoreWebView2.ExecuteScriptAsync("document.body.innerText.includes('M03') && !!document.querySelector('[data-act=opening]')")=="true","course note and opening");
        Route("settings");await Snap(big,"hub-connection");
        await Click(big,"[data-act=selectChat][data-id='大学物理']");await Snap(big,"hub-pick");
        await Click(big,"[data-act=follow][data-id='大学物理|a']");Test(db.Pins["大学物理"]=="a","only pin an existing course chat");
        chats.Rows.Add(input);
        Begin(new Command{subject="大学物理",flag=true,n=60});
        var now=DateTime.UtcNow.AddSeconds(1);
        input.Input=now.AddMinutes(-2);HandleIndex(chats,now);
        Test(!lesson.Waiting,"ignore an old chat");
        input.Input=now;HandleIndex(chats,now);Advance(6);HandleIndex(chats,now.AddSeconds(6));
        Test(lesson.Waiting&&lesson.RoundNumber==1&&lesson.CurrentWait==6,"a new submission triggers one wait");
        chats.Rows[0]=new ChatRow{Id="a",Title=input.Title,Subject=input.Subject,Step=1,Count=7,Input=now,Idle=true};
        HandleIndex(chats,now.AddSeconds(8));
        Test(hubHint&&!lesson.Arrived&&!lesson.Current.ReplyAt.HasValue,"idle is a reminder, not a verified response");
        await Snap(small,"hub-idle");
        Ack(false);Finish(false);db=savedData;lesson=null;ResetIndex();Setup();Sync();Route("today");await Task.Delay(250);
    }
    async void RunQA(){
      try{
        timer.Stop();File.WriteAllText(qpath+"qa.log","");File.WriteAllText(qpath+"view.log","");
        if(File.Exists(qpath+"errors.txt"))File.WriteAllText(qpath+"errors.txt","");
        db=new Data();foreach(var z in Store.Subjects)db.BuiltIns(z);
        lesson=null;db.Armed=false;restEnd=DateTime.MinValue;Setup();Sync();Route("today");await Task.Delay(500);
        Test(db.Cards.Count==60,"six decks");
        await Snap(big,"first");
        await TestHub();
        db.Files["总控"]=new Memory{Sync=Store.Now};db.Files["总控"].Parse("# 今日计划\n- 理论力学 | 刚体平面运动 | 60 分钟\n- 近代史 | 五四运动 | 50 分钟","总控");
        db.Files["理论力学"]=new Memory{Sync=Store.Now};db.Files["理论力学"].Parse("当前模块：刚体平面运动\n卡点：瞬心和速度方向\n下一步：分别过 A 和 B 作垂线\n- 正方向？ :: 逆时针为正","理论力学");
        Test(db.Files["总控"].Plans.Count==2&&db.Files["理论力学"].Leads.Count==1,"memory");Sync();await Snap(big,"today");
        await Click(big,"[data-act=start]");await Snap(big,"start");
        Test(await big.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-act=begin]').disabled")=="true","phone required");
        await Click(big,"#phone");await Click(big,"[data-act=begin]");Test(Live&&lesson.Record.Subject=="理论力学"&&lesson.Record.Target==3600,"start");
        await Snap(small,"compact");
        last=ms-1000;Pulse();Test(lesson.Seconds==1,"desktop tick");
        Advance(129);last=ms-1000;Pulse();await Task.Delay(120);
        Test(await small.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-clock=minutes]').textContent")=="\"2\"","live minutes in capsule");await Click(small,"[data-act=toggle]");Test(lesson.Waiting,"wait");
        card=db.Cards.First(c=>c.Id=="base-3-0");Sync();Advance(32);Sync();await Snap(small,"waiting");await Snap(big,"active");
        Advance(13);Test(flipped,"auto flip");await Snap(small,"back");await Click(small,"[data-act=rate][data-id='0']");Test(card.Errors==1&&scored,"rate");await Click(small,"[data-act=undo]");Test(card.Errors==0,"undo");
        Advance(15);Test(!lesson.Arrived&&lesson.Alert,"do not infer reply");await Snap(small,"timeout");await Click(small,"[data-act=later]");Test(nudge==90,"same turn");
        db.Binds["理论力学"]="test";away=true;Signal("other",false);Test(!lesson.Arrived,"ignore other conversation");Advance(7);Signal("test",false);Test(lesson.Arrived,"bound reply");await Snap(small,"arrived");
        Advance(10);Ack(true);Test(lesson.Record.Turns[0].Wait==77&&lesson.Record.Turns[0].ReplyAt==67,"response and return");Advance(10);Signal("test",true);Pause("测试锁屏");Signal("test",false);Advance(60);Test(Paused&&lesson.Arrived&&lesson.CurrentWait==0,"pause preserves reply");Resume();Ack(true);
        Advance(40);await Click(big,"[data-act=exam]");Test(exam,"closed book");Submit(false);Test(card==null,"exam hides answers");await Snap(small,"exam");
        Ack(false);exam=false;Advance(50);Test(!lesson.CanPass,"no early pass");Advance(3600-lesson.Seconds);Test(lesson.CanPass,"target");await Snap(small,"pass");
        await Click(small,"[data-act=pass]");Test(!Live&&db.Result!=""&&db.Armed,"manual completion");await Snap(big,"result");
        await Click(big,"[data-act=rest]");Test(Rest>0&&!db.Armed,"rest");await Snap(small,"rest");restEnd=DateTime.Now.AddSeconds(-1);Pulse();Test(db.Armed&&Rest==0,"rearm");await Snap(small,"armed");
        db.Armed=false;Sync(true);Route("today");await Task.Delay(250);
        await Click(big,"[data-act=warm]");await Click(big,"[data-act=warmOne]");await Click(big,"[data-act=choice]");
        Test(await big.CoreWebView2.ExecuteScriptAsync("document.body.innerText.includes('你选了 A')")=="true","history multiple choice feedback");
        Route("courses");await Snap(big,"courses");Route("cards");await Snap(big,"cards");
        await Click(big,"[data-act=practiceStart]");await Click(big,"[data-act=practiceFlip]");await Snap(big,"practice");
        Route("records");await Snap(big,"records");await Click(big,"[data-act=detail]");await Snap(big,"detail");await Click(big,"[data-act=turn]");await Snap(big,"turn");Route("report");await Snap(big,"report");
        Route("settings");await Snap(big,"settings");
        await Click(big,"[data-act=launchOn]");Test(testLink=="on","enable launch link without changing Windows");await Snap(big,"link-on");
        await Click(big,"[data-act=launchOff]");Test(testLink=="off","disable launch link");
        testLink="stopped";db.P.Theme="深色";Sync();await Snap(big,"link-stopped");testLink="off";db.P.Theme="系统";Sync();
        foreach(string z in new[]{"保护强度","拦截规则","使用偏好","隐私与数据"}){await Click(big,"[data-act=tab][data-id='"+z+"']");await Snap(big,z);}
        db.P.Theme="深色";db.P.Mini=true;Sync();Route("today");await Snap(big,"dark");
        Begin(new Command{subject="理论力学",n=50,flag=true});await Snap(small,"mini");
        Advance(23);Submit(true);Advance(32);card=db.Cards.First(c=>c.Id=="base-3-0");Sync(true);await Snap(small,"darkcap");foreach(var sc in System.Windows.Forms.Screen.AllScreens){db.X=db.Y=null;db.P.Screen=sc.DeviceName;positioned=false;viewScale=0;Place(440,430);await Task.Delay(500);Sync();await Snap(small,"screen"+(sc.Primary?"A":"B"));}
        var read=new Store(store.Dir).Load(null);var resume=new LessonEngine(read.Sessions.Last());
        Test(resume.Paused&&resume.Waiting&&resume.CurrentWait==32&&resume.CurrentThink==23,"recovery");
        alarm="blocked";rule="视频";Sync();await Snap(small,"block");
        alarm="";lesson.Block();Log("触发拦截 · 测试");recentHit=lesson.Record.Events.Last();hitTurn=lesson.Current;hitInWait=true;
        Ack(false);Advance(6);MarkFalsePositive();MarkFalsePositive();
        Test(lesson.Record.Blocks==0&&hitTurn.WaitingBlocks==0&&recentHit.Mistake,"reverse only current false positive");
        lesson.Block();Pause("测试");recentHit=null;MarkFalsePositive();
        Test(lesson.Record.Blocks==1,"pause cannot reverse previous block");Resume();
        Submit(false);Advance(21);CommandFrom(new Command{action="cancel"},true);Test(!lesson.Waiting&&lesson.CurrentWait==0,"cancel accidental submit");
        Finish(false);Begin(new Command{subject="近代史",n=5,flag=true});Submit(false);await Task.Delay(250);
        await Snap(small,"history");await Click(small,"[data-act=choice]");Test(flipped,"choice in capsule");await Snap(small,"choice");
        Ack(false);Advance(300);Finish(true);Test(!Live&&db.Result==""&&db.Armed,"five-minute warmup grants no break");
        Begin(new Command{subject="数理方法",id="成果",n=50,flag=true});Advance(80);CommandFrom(new Command{action="evidence",n=1},false);
        Test(!lesson.CanPass,"unarchived evidence incomplete");CommandFrom(new Command{action="evidence",n=1,flag=true},false);Test(lesson.CanPass,"confirmed evidence");
        Finish(true);StartRest(12);Test(Rest>=719&&!db.Armed,"twelve-minute break");Rearm();
        CommandFrom(new Command{action="endGuard",flag=true},false);Test(!db.Armed&&!ShowCap,"day closed without guard");
        Begin(new Command{subject="数据结构",n=60,flag=true});
        Advance(83);
        Submit(false);
        Advance(61);
        CommandFrom(new Command{action="later"},true);
        var savedId=lesson.Record.Id;
        var savedCardId=card.Id;
        last=ms;
        store.Prevent=true;
        CloseWithStudyProgress();
        Test(Paused && !closing && lesson.Waiting && !lesson.Record.Passed,"failed save keeps window and module open");
        store.Prevent=false;
        CloseWithStudyProgress();
        var saved=new Store(store.Dir).Load(null);
        var restored=new LessonEngine(saved.Sessions.Single(r=>r.Id==savedId));
        Test(closing && saved.Running==savedId && !restored.Record.Passed && string.IsNullOrEmpty(restored.Record.End),
            "linked exit saved an unfinished module");
        Test(restored.Paused && restored.Waiting && restored.CurrentThink==83 && restored.CurrentWait==61 &&
            saved.SavedCard==savedCardId && saved.SavedNudge==91 && saved.SavedMode=="back",
            "resume same card, round, times and delayed reminder");
        Test(restored.Record.Events.Count(x=>x.Text=="暂停 · 反重力已关闭")==1,"retry pauses only once");
        Test(!File.Exists(qpath+"errors.txt")||new FileInfo(qpath+"errors.txt").Length==0,"no UI errors");File.AppendAllText(qpath+"qa.log","PASS");
      }catch(Exception ex){File.AppendAllText(qpath+"qa.log","FAILED "+ex.ToString());}
      finally{Close(true);}
    }
 }
}
#endif

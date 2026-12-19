using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
namespace ReviewDesk {
 public class Command {
    public string action{get;set;} public string id{get;set;} public string subject{get;set;}
    public string text{get;set;} public string value{get;set;} public string extra{get;set;}
    public bool flag{get;set;} public int n{get;set;} public int h{get;set;} public double scale{get;set;}
    public Prefs prefs{get;set;} public TaskPlan plan{get;set;}
 }
 internal partial class Host {
    List<Card> preview;int skipped;
    static string Clean(string s,int len){s=(s??"").Trim();return s.Substring(0,Math.Min(s.Length,len));}
    bool Refresh(bool force){
        bool changed=false;
        foreach(var pair in db.Files)if(pair.Value.Refresh(pair.Key,force))changed=true;
        return changed;
    }
    string PickFile(string filter){
        var picker=new OpenFileDialog{Filter=filter,CheckFileExists=true,Multiselect=false};
        if(qa||picker.ShowDialog(main)!=true)return "";
        string f=Path.GetFullPath(picker.FileName);
        if(f.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(f)).DriveType==DriveType.Network)throw new IOException("请选择本机文件。");
        return f;
    }
    void Export(string text,bool data){
        var dialog=new SaveFileDialog{Filter=data?"JSON|*.json":"Markdown|*.md",DefaultExt=data?".json":".md",FileName=data?"学习记录备份.json":"复习日报-"+Store.Now.Substring(0,10)+".md",OverwritePrompt=true};
        if(qa||dialog.ShowDialog(main)!=true)return;
        string f=Path.GetFullPath(dialog.FileName);
        if(db.Files.Values.Any(t=>string.Equals(t.File,f,StringComparison.OrdinalIgnoreCase))||f.StartsWith(store.Dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("请另选一个独立的导出位置，不能覆盖学习记忆或内部数据。");
        if(File.Exists(f))throw new IOException("为保护现有文件，请使用新的文件名。");
        using(var stream=new FileStream(f,FileMode.CreateNew,FileAccess.Write))using(var writer=new StreamWriter(stream,new UTF8Encoding(true)))writer.Write(text);
        Toast("已保存到 "+f);
    }
    void Preview(string subject,IEnumerable<Flash> raw,string src,string path,bool pending){
        preview=new List<Card>();skipped=0;
        foreach(var f in raw){
            if(String.IsNullOrWhiteSpace(f.Q)||preview.Any(c=>c.Q==f.Q)){skipped++;continue;}
            var old=db.Cards.FirstOrDefault(c=>c.Subject==subject&&c.Q==f.Q&&!c.Id.StartsWith("base-"));
            if(old!=null&&(pending||old.A==f.A)){skipped++;continue;}
            var next=new Card{Subject=subject,Source=src,Q=f.Q,A=f.A??"",From=path,Pending=pending};
            if(old!=null)next.Id=old.Id;
            preview.Add(next);
        }
        Send(big,new{type="preview",cards=preview,skipped,subject,src});
    }
    void AcceptImport(bool readyForWait){
        if(preview==null)return;
        var orig=db.Cards;var copy=Store.Json().Deserialize<List<Card>>(Store.Json().Serialize(orig));
        foreach(var c in preview){
            var old=copy.Find(x=>x.Id==c.Id);
            if(old==null)copy.Add(c);
            else{old.A=c.A;old.Source=c.Source;old.From=c.From;old.Pending=c.Pending;}
        }
        db.Cards=copy;
        if(!Save()){db.Cards=orig;return;}
        if(card!=null)card=copy.Find(c=>c.Id==card.Id);
        Toast(readyForWait?"已加入等待复习，下次发送时优先抽取。":"已处理 "+preview.Count+" 张，跳过 "+skipped+" 张。");preview=null;Sync();if(!readyForWait)Route("cards");
    }
    async void ChangeLaunchLink(bool enabled){
        try {
            if(qa) testLink=enabled?"on":"off";
            else {
                LaunchLink.Set(enabled);
                if(enabled) for(int i=0;i<20&&LaunchLink.Status()=="stopped";i++) await System.Threading.Tasks.Task.Delay(100);
            }
            if(closing)return;
            Sync();
            string status=qa?testLink:LaunchLink.Status();
            Toast(status=="on"?"启动和退出联动已开启。":status=="off"?"启动和退出联动已关闭。":"联动助手未运行，请检查 Windows 启动应用设置。");
        }catch(Exception error){Sync();Toast("无法更改联动设置。"+error.Message);}
    }
    void CommandFrom(Command m,bool pill){
        string a=m.action,s=m.subject??"",id=m.id??"";
        bool subject=Store.Subjects.Contains(s);
        if(!pill&&HubCommand(m,s,id))return;
        if(a=="launchLink"&&!pill){ChangeLaunchLink(m.flag);return;}
        if(a=="size"){if(pill){viewScale=m.scale;Place(m.n,m.h);}return;}
        if(a=="drag"){if(pill)MovePill();return;}
        if(a=="show"){Route(m.text=="settings"?"settings":m.text=="result"?"result":"today");return;}
        if(a=="hide"){if(ShowCap)HideMain();return;}
        if(a=="exit"){Close(false);return;}
        if(a=="back"){
            bool ok=guard!=null&&guard.BackToAgent();alarm="";idle=false;
            if(ok){if(Live&&lesson.Arrived&&!Paused)Ack(true);else{compact=Live&&!lesson.Waiting&&!Paused;Sync();}}
            else{Sync();Toast("没能自动切回，请用 Alt + Tab，回看后点确认。");}
            return;
        }
        if(a=="revoke"){if(guard!=null)guard.Revoke();Sync();return;}
        if(a=="allow"){
            if(guard!=null&&alarm!=""&&guard.AllowLast()){
                MarkFalsePositive();
                Log("确认课程内容，临时放行当前窗口和标题");alarm="";Note("仅放行该窗口的当前标题 30 分钟");Sync(true);
            }else Toast("此前的窗口已关闭，请在设置中核对关键词。");
            return;
        }
        if(a=="dismiss"){alarm="";if(Live&&!lesson.Waiting&&!Paused)compact=true;Sync();return;}
        if(a=="fold"){compact=!compact;OnlyPill();return;}
        if(a=="start"){Begin(m);return;}
        if(a=="rest"){StartRest(m.n);return;}
        if(a=="rearm"){if(db.RestUntil!="")Rearm();return;}
        if(a=="endGuard"&&!Live&&Rest==0&&m.flag){db.Result="";db.Armed=false;alarm="";Setup();Sync(true);Route("today");return;}
        if(a=="emergency"&&m.flag){
            if(Live)Finish(false);db.Armed=false;db.Result=db.RestUntil="";restEnd=DateTime.MinValue;alarm="";Setup();Sync(true);Route("today");Toast("已解除守护。");return;
        }
        if(Live){
            if(a=="continue"){compact=true;passNotice=true;OnlyPill();return;}
            if(a=="pause"){Pause(m.flag?"短暂离席":"手动暂停");return;}
            if(a=="resume"){Resume();return;}
            if(a=="abort"&&m.flag){
                if(db.P.Strength=="冲刺"&&(coolUntil==0||ms>coolUntil+60000)){coolUntil=ms+20000;Sync();Toast("20 秒后可放弃。紧急退出始终可用。");return;}
                if(ms>=coolUntil)Finish(false);return;
            }
            if(a=="pass"&&lesson.CanPass&&m.flag){Finish(true);return;}
            if(a=="step"){lesson.Record.Step=Clean(m.text,320);Sync(true);return;}
            if(!Paused){
                if(a=="toggle"){Toggle();return;}
                if(a=="mark"){Log(m.flag?"标记为纸笔推导":"离开后回来");idle=false;idleAfter=ms;compact=true;OnlyPill();return;}
                if(a=="exam"&&!lesson.Waiting){exam=!exam;compact=false;Log(exam?"进入闭卷验收":"退出闭卷验收");Sync(true);return;}
                if(a=="evidence"){lesson.Record.Archived=m.flag;lesson.Record.Exam=m.n==1?"通过":m.n==2?"未通过":"未验收";exam=false;Log("手动核对验收与归档状态");Sync(true);return;}
                if(lesson.Waiting&&!lesson.Arrived){
                    if(a=="cancel"){tracking.ClearWait();hubHint=false;lesson.CancelWait();card=null;compact=true;Log("撤销发送标记，时间并回作答");Sync(true);return;}
                    if(a=="flip"&&!exam&&card!=null){flipped=!flipped;hold=!flipped;OnlyPill();return;}
                    if(a=="later"){hubHint=false;nudge=lesson.CurrentWait+30;Note("同一回合继续等 30 秒");Sync();return;}
                    if(a=="paper"||a=="another"){Pick(a=="paper");if(lesson.CurrentWait>=60)nudge=lesson.CurrentWait+30;Log(a=="paper"?"切换到纸笔动作":"切换等待卡");Sync(true);return;}
                }
            }
        }
        if(a=="bindListen"&&subject){listening=s;bindCandidate="";bindUntil=ms+120000;Sync();return;}
        if(a=="bindCancel"){listening=bindCandidate="";Sync();return;}
        if(a=="bindConfirm"&&subject&&s==listening&&bindCandidate!=""){
            if(db.Binds.Any(p=>p.Key!=s&&p.Value==bindCandidate)){Toast("这段会话已绑定另一门课程，请先解除原绑定。");return;}
            db.Follow.Remove(s);db.Pins.Remove(s);ResetIndex();db.Binds[s]=bindCandidate;listening=bindCandidate="";Sync(true);return;
        }
        if(a=="unbind"&&subject){db.Binds.Remove(s);Sync(true);return;}
        if(a=="plugin"){
            using(var dir=new Forms.FolderBrowserDialog{Description="选择 Antigravity 复习项目的根目录",ShowNewFolderButton=false}){
                if(!qa&&dir.ShowDialog()==Forms.DialogResult.OK)Toast(m.flag?Bridge.Install(dir.SelectedPath):Bridge.Remove(dir.SelectedPath));
            }return;
        }
        if(a=="memory"&&(subject||s=="总控")){
            string f=PickFile("Markdown 学习记录|*.md;*.markdown");if(f=="")return;
            var mem=new Memory{File=f};mem.Refresh(s,true);if(mem.Error!=""){Toast(mem.Error);return;}
            db.Files[s]=mem;db.Pins.Remove(s);ResetIndex();Sync(true);PollIndex();Toast("已连接，只读识别到 "+mem.Plans.Count+" 条记录。");return;
        }
        if(a=="forget"&&(subject||s=="总控")){db.Files.Remove(s);db.Pins.Remove(s);db.Follow.Remove(s);ResetIndex();Sync(true);store.PurgeBackup();return;}
        if(a=="refresh"){Refresh(true);nextPoll=0;PollIndex();Sync(true);Toast("已重新核对学习记忆。");return;}
        if(a=="plan"&&subject){if(m.plan==null)db.Custom.Remove(s);else{m.plan.Subject=s;m.plan.Day=Store.Now.Substring(0,10);db.Custom[s]=m.plan;}Sync(true);Route("today");return;}
        if(a=="import"&&subject){
            preview=null;
            try{
                if(m.flag){if(db.Files.ContainsKey(s))Preview(s,db.Files[s].Leads,"学习记忆",db.Files[s].File,true);}
                else{string f=PickFile("闪卡文件|*.json;*.md;*.markdown");if(f!="")Preview(s,LessonCards.ReadFile(f),"导入题库",f,false);}
            }catch(Exception e){Send(big,new{type="importError",error=e.Message,subject=s});}
            return;
        }
        if(a=="accept"){
            if(m.flag&&preview!=null&&!exam)foreach(var c in preview)if(c.Source=="学习记忆"&&!string.IsNullOrWhiteSpace(c.A))c.Pending=false;
            AcceptImport(m.flag&&!exam);return;
        }
        if(a=="restore"&&subject){db.BuiltIns(s);Sync(true);Toast("已恢复该科 10 张内置题，保留评分记录。");return;}
        var chosen=db.Cards.Find(x=>x.Id==id);
        if(a=="edit"&&subject&&!string.IsNullOrWhiteSpace(m.text)){
            if(chosen==null){chosen=new Card{Subject=s};db.Cards.Add(chosen);}
            chosen.Q=Clean(m.text,500);chosen.A=Clean(m.value,800);chosen.Topic=Clean(m.extra,80);chosen.Pending=false;
            if(m.plan!=null)chosen.Kind=Clean(m.plan.Weak,40);
            Sync(true);Toast("卡片已保存。");return;
        }
        if(chosen!=null){
            if(a=="star")chosen.Star=!chosen.Star;
            else if(a=="disable")chosen.Disabled=!chosen.Disabled;
            else if(a=="rate"||a=="undo"){
                if(exam||chosen.Disabled||chosen.Pending||chosen.A==""||(pill&&(!Live||!lesson.Waiting||lesson.Arrived||Paused||card!=chosen)))return;
                if(a=="rate"){
                    if(pill&&(!flipped||scored))return;
                    chosen.Grade(m.n);if(chosen.History.Count==0)return;
                    if(pill){scored=true;lastGrade=chosen.History.Last().Label;Log("等待卡自评 · "+lastGrade);}
                }else{if(pill&&!scored)return;chosen.Undo();if(pill){scored=false;Log("撤销等待卡自评");}}
            }else return;
            Sync(true);return;
        }
        if(a=="settings"&&m.prefs!=null){
            var p=m.prefs;var old=db.P;
            p.Idle=Math.Max(0,Math.Min(120,p.Idle));p.Break=Store.Choice(p.Break,10,10,12,15);
            if(old.Anchor!=p.Anchor||old.Screen!=p.Screen){db.X=db.Y=null;positioned=false;}
            db.P=p;Setup();Sync(true);Toast("偏好已保存。");return;
        }
        if(a=="resetPos"){db.X=db.Y=null;positioned=false;Sync(true);if(ShowCap)Place(cw,ch);return;}
        if(a=="bell"){if(!qa)Signals.Chime();return;}
        if(a=="export"){Export(m.flag?Store.Json().Serialize(db):m.text,m.flag);return;}
        if(a=="clear"&&m.flag&&!Live&&Rest==0&&!db.Armed){
            if(m.text=="记录")db.Sessions.Clear();
            if(m.text=="闪卡"){db.Cards.Clear();foreach(var sub in Store.Subjects)db.BuiltIns(sub);}
            if(m.text=="连接"){db.Files.Clear();db.Binds.Clear();db.Pins.Clear();db.Follow.Clear();db.Custom.Clear();ResetIndex();}
            if(Save()){store.PurgeBackup();Sync();Route("today");Toast("已清空所选范围。");}return;
        }
    }
 }
}

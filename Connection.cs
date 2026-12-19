using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using Forms=System.Windows.Forms;
namespace ReviewDesk {
 internal partial class Host {
    ChatIndex chats=new ChatIndex();
    readonly ChatTracking tracking=new ChatTracking();
    bool querying,hubHint;
    int revision;
    long nextPoll;
    void ResetIndex(){
        revision++;nextPoll=0;hubHint=false;chats=new ChatIndex();
        tracking.Reset(DateTime.UtcNow);
    }
    void ConnectStudyHub(bool browse){
        try{
            string root=null;
            if(!browse)root=HubNotes.Find();
            if(root==null&&browse){
                using(var picker=new Forms.FolderBrowserDialog{Description="选择包含总计划和六科目录的 study hub 文件夹",ShowNewFolderButton=false}){
                    if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
                    root=picker.SelectedPath;
                }
            }
            int n=HubNotes.Connect(db,root);
            if(n==0){Toast("没有找到可读的复习记忆。请点「选择目录」指定 study hub 文件夹。");return;}
            ResetIndex();
            Sync(true);PollIndex();
            Toast("已读取 "+n+" 份学习记忆。可以在「今天」复制开场白。");
        }catch(IOException){Toast("暂时无法读取复习目录，请检查文件是否已下载到本机。");}
        catch(UnauthorizedAccessException){Toast("无法访问此目录，请选择可读取的复习目录。");}
    }
    async void PollIndex(){
        if(qa||querying||closing||db.Follow.Count==0||ms<nextPoll)return;
        int rev=revision;
        bool active=Live&&!Paused&&db.Follow.Contains(lesson.Record.Subject);
        nextPoll=ms+(active?950:15000);
        var roots=db.Files.Where(x=>x.Key!="总控"&&db.Follow.Contains(x.Key))
            .ToDictionary(x=>x.Key,x=>Path.GetDirectoryName(x.Value.File));
        querying=true;
        try{
            var result=await Task.Run(()=>ChatIndex.Read(ChatIndex.LocalPath,roots));
            if(closing||rev!=revision)return;
            bool changed=chats.Error!=result.Error||!result.Rows.Select(x=>x.Subject+x.Id+x.Title).SequenceEqual(chats.Rows.Select(x=>x.Subject+x.Id+x.Title));
            chats=result;
            if(active&&result.Error=="")HandleIndex(result,DateTime.UtcNow);
            if(changed)Sync();
        }catch(Exception){if(!closing&&rev==revision){chats=new ChatIndex{Error="会话暂不可用，请手动切换等待。"};Sync();}}
        finally{querying=false;}
    }
    void HandleIndex(ChatIndex index,DateTime now){
        if(!Live||Paused||listening!="")return;
        string s=lesson.Record.Subject;
        if(!db.Follow.Contains(s)||db.Binds.ContainsKey(s))return;
        string pin;db.Pins.TryGetValue(s,out pin);
        string eventName=tracking.Check(index,s,pin??"",now);
        if(eventName=="send"){
            // Let a recent manual toggle and a delayed index update describe the same turn.
            if(lesson.Waiting&&!lesson.Current.Auto&&lesson.CurrentWait<10){
                Log("会话索引已匹配手动标记");Sync(true);return;
            }
            if(lesson.Waiting)Ack(false);
            Submit(true);
        }else if(eventName=="idle"&&lesson.Waiting&&!lesson.Arrived){
            // Idle may mean cancel or an error. Never stamp a verified reply time.
            hubHint=true;compact=false;Log("会话已空闲，提示核对回复");Sound();Sync(true);
        }
    }
    bool HubCommand(Command m,string s,string id){
        if(m.action=="connectHub"){if(!qa)ConnectStudyHub(m.flag);return true;}
        if(!Store.Subjects.Contains(s))return false;
        if(m.action=="opening"){
            Memory f;
            if(!db.Files.TryGetValue(s,out f)||f.Error!=""||f.Opening==""||exam)return true;
            try{if(!qa)Clipboard.SetText(f.Opening);Toast("开场白已复制。在反重力的"+s+"项目里粘贴后发送。");}
            catch{Toast("剪贴板正忙，请再试一次。");}
            return true;
        }
        if(m.action!="follow")return false;
        if(id!="off"&&!db.Files.ContainsKey(s)){Toast("请先连接这门课的项目记忆。");return true;}
        if(id!="off"&&id!="auto"&&!chats.Rows.Any(x=>x.Subject==s&&x.Id==id)){Toast("请刷新后重新选择该科会话。");return true;}
        db.Pins.Remove(s);db.Binds.Remove(s);db.Follow.Remove(s);
        listening=bindCandidate="";
        if(id!="off"){
            db.Follow.Add(s);
            if(id!="auto")db.Pins[s]=id;
        }
        ResetIndex();Sync(true);PollIndex();return true;
    }
 }
}

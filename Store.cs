using System;
using System.Text;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Globalization;
namespace ReviewDesk {
 public class Trace { public string At,Text;public int Turn;public bool Mistake; }
 public class Review {public string At,Label,Before;public int Streak,Errors;}
 public class Card {
    public string Id=Guid.NewGuid().ToString("N"),Subject,Q,A="",Topic="",Kind="待归类",Source="手动添加",Due="",From="";
    public bool Star,Disabled,Pending;
    public int Errors,Streak;
    public List<Review> History=new List<Review>();
    public void Grade(int grade){
        if(grade<0||grade>3||Disabled||Pending||String.IsNullOrEmpty(A))return;
        History.Add(new Review{At=Store.Now,Label=new[]{"忘了","模糊","掌握","太简单"}[grade],Before=Due,Streak=Streak,Errors=Errors});
        if(grade==0)Errors++;Streak=grade>=2?Streak+1:0;
        Due=Store.Time(grade==0?DateTime.Now.AddMinutes(10):DateTime.Today.AddDays(new[]{0,1,3,7}[grade]));
    }
    public void Undo(){if(History.Count==0)return;var r=History.Last();Due=r.Before;Streak=r.Streak;Errors=r.Errors;History.RemoveAt(History.Count-1);}
 }
 public class TaskPlan {
    public string Subject="",Topic="",Step="",Weak="",Exam="",Progress="",Day="";public int Minutes=60;
 }
 public class Memory {
    public string File="",Sync="",Error="",Stamp="";
    public string Opening="",Summary="";
    public List<TaskPlan> Plans=new List<TaskPlan>();
    public List<Flash> Leads=new List<Flash>();
    public bool Refresh(string subject,bool force){
        try{
            var f=new FileInfo(File);
            if(!f.Exists)throw new IOException("文件已移动或无法读取，请重新选择。");
            if(f.Length>3*1024*1024)throw new IOException("请选用 3 MB 以内的 Markdown 摘要。");
            string mark=f.LastWriteTimeUtc.Ticks+"/"+f.Length;
            if(!force&&mark==Stamp&&Error=="")return false;
            string body;
            using(var stream=new FileStream(File,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(stream,new UTF8Encoding(false,true),true))body=reader.ReadToEnd();
            Parse(body,subject);Sync=Store.Now;Stamp=mark;Error="";return true;
        }catch(Exception ex){var msg=ex is DecoderFallbackException?"请使用 UTF-8 保存学习记忆。":ex.Message;if(msg==Error)return false;Error=msg;return true;}
    }
    static string Trim(string s){return s.Trim(' ','-','*','#','|','：',':','·','\t','>',(char)96);}
    static string Value(string s,string label){
        var m=Regex.Match(s,@"(?:^|[|；;])\s*(?:"+label+@")\s*[:：]\s*([^|；;]+)");
        return m.Success?Trim(m.Groups[1].Value):"";
    }
    public void Parse(string body,string subject){
        var list=new List<TaskPlan>();var leads=new List<Flash>();TaskPlan current=null;
        if(subject!="总控"){current=new TaskPlan{Subject=subject};list.Add(current);}
        string pending="",section="";bool code=false;
        foreach(var line in body.Split('\n')){
            if(line.TrimStart().StartsWith("```")||line.TrimStart().StartsWith("~~~")){code=!code;pending="";continue;}
            if(code||line.Length>2048)continue;
            var t=Trim(line.Replace("\r","").Replace("**","").Replace("｜","|"));
            if(t.Length<2||t.StartsWith("[x]",StringComparison.OrdinalIgnoreCase))continue;
            t=Regex.Replace(t,@"^(?:\[ \]|\d+[.、)])\s*","");
            var date=Regex.Match(t,@"20\d\d-\d\d-\d\d");
            if(line.TrimStart().StartsWith("#")&&date.Success)section=date.Value;
            string found=Store.Subjects.FirstOrDefault(z=>t.StartsWith(z,StringComparison.Ordinal)||t.StartsWith("科目："+z)||t.StartsWith("科目: "+z));
            if(found!=null&&(subject=="总控"||found==subject) ){
                string rest=Trim(t.Substring(t.IndexOf(found,StringComparison.Ordinal)+found.Length));
                if(rest.StartsWith("复习记录")||rest.StartsWith("学习记忆"))rest="";
                string topic=Trim(rest.Split('|','；',';')[0]);
                topic=Regex.Replace(topic,@"^(?:模块名|任务|主题|当前模块)[:：]\s*","");
                topic=Regex.Replace(topic,@"\s*(?:50|60|75|90)\s*分(?:钟)?$","").Trim();
                if(current==null||current.Subject!=found||current.Topic!=""){current=new TaskPlan{Subject=found};list.Add(current);}
                if(list.Count>100)list.RemoveAt(0);
                current.Topic=topic;current.Day=section;
            }
            if(current==null)continue;
            if(current.Day==""&&section!="")current.Day=section;
            var tm=Regex.Match(t,@"(?<!\d)(50|60|75|90)\s*(?:分钟|分|min)");
            if(tm.Success)current.Minutes=int.Parse(tm.Groups[1].Value);
            string a=Value(t,"今日任务|学习模块|当前模块|模块|任务|主题|下一模块|今日计划");if(a!="")current.Topic=a;
            a=Value(t,"下一步|下次任务|继续|接着做");if(a!="")current.Step=a;
            a=Value(t,"易错点|卡点|薄弱点|上次卡点");if(a!="")current.Weak=a;
            a=Value(t,"考试日期|考试时间");if(a!="")current.Exam=a;
            a=Value(t,"章节进度|进度");if(a!="")current.Progress=a;
            if(subject=="总控")continue;
            // Keep algebraic signs, C++ scopes, bitwise OR and semicolons verbatim.
            string raw=Regex.Replace(line.Trim(),@"^(?:[-+*]|\d+[.、)])\s+","").Trim();
            if(raw.StartsWith("#")){pending="";continue;}
            string value=Regex.Replace(raw,@"^\*\*(问|闪卡|错题|问题|题目|答|答案|正确答案|Q|A)([:：]?)\*\*","$1$2").Trim();
            var sep=Regex.Match(value,@"\s+(?:::|：：)\s+");
            if(!sep.Success)sep=Regex.Match(value,@"(?<![a-zA-Z_0-9])::|：：|::(?![a-zA-Z_0-9])");
            if(sep.Success){
                string q=Regex.Replace(value.Substring(0,sep.Index).Trim(),@"^(?:问|闪卡|错题|问题|题目|Q)[:：]\s*","");
                string ans=value.Substring(sep.Index+sep.Length).Trim();
                if(q!=""&&ans!="")leads.Add(new Flash{Q=q,A=ans});
                pending="";
            }else{
                var label=Regex.Match(value,@"^(Q|问|问题|题目|错题|A|答|答案|正确答案)\s*[:：]\s*(.+)$");
                if(label.Success){
                    if(Regex.IsMatch(label.Groups[1].Value,@"^(?:A|答|答案|正确答案)$")){
                        if(pending!="")leads.Add(new Flash{Q=pending,A=label.Groups[2].Value.Trim()});
                        pending="";
                    }else pending=label.Groups[2].Value.Trim();
                }else if(raw!="")pending="";
            }
            if(leads.Count>100)leads.RemoveAt(0);
        }
        Plans=list.Where(x=>x.Topic!=""||x.Step!=""||x.Weak!=""||x.Progress!=""||x.Exam!="").ToList();
        Leads=leads.Where(x=>x.Q.Length>0&&x.Q.Length<=500&&x.A.Length<=800).ToList();
        Opening=Summary="";
        HubNotes.Extract(this,body,subject);
    }
 }
 public class Prefs {
    public string Subject="数据结构",Keywords="抖音, Douyin, 哔哩哔哩, Bilibili, 视频",Apps="douyin, 抖音, bilibili, TikTok, cs2, League of Legends, VALORANT-Win64-Shipping, YuanShen, GenshinImpact, StarRail, ZenlessZoneZero, Overwatch, r5apex, TslGame, Dota2, FortniteClient-Win64-Shipping, Marvel-Win64-Shipping, DeltaForceClient-Win64-Shipping";
    public string Strength="严格",Theme="系统",Hot="空格",Anchor="右上",Screen="",Allowed="";
    public int Minutes=60,Break=10,Idle=14;
    public bool Sound=true,Web,Reduced,Mini,Mixed;
 }
 public class Data {
    public int Version=3;public Prefs P=new Prefs();
    public List<LessonRecord> Sessions=new List<LessonRecord>();
    public List<Card> Cards=new List<Card>();
    public Dictionary<string,Memory> Files=new Dictionary<string,Memory>();
    public Dictionary<string,string> Binds=new Dictionary<string,string>();
    public Dictionary<string,string> Pins=new Dictionary<string,string>();
    public List<string> Follow=new List<string>();
    public Dictionary<string,TaskPlan> Custom=new Dictionary<string,TaskPlan>();
    public string Running="",Result="",RestUntil="",SavedCard="",SavedMode="";
    public int SavedNudge=60;
    public bool ExamMode,Armed;public int? X,Y;
    public void BuiltIns(string subject){
        var builtin=LessonCards.BuiltIn(subject);
        for(int i=0;i<builtin.Count;i++){
            string id="base-"+Array.IndexOf(Store.Subjects,subject)+"-"+i;
            var c=Cards.Find(x=>x.Id==id);if(c==null){c=new Card{Id=id};Cards.Add(c);}
            c.Subject=subject;c.Q=builtin[i].Q;c.A=builtin[i].A;c.Topic="基础练习";c.Source="内置题库";c.Disabled=false;c.Pending=false;
        }
    }
    public void Migrate(string file){
        var old=Store.Json().Deserialize<Old>(File.ReadAllText(file,Encoding.UTF8));
        if(old==null)throw new InvalidDataException();
        if(Store.Subjects.Contains(old.Subject))P.Subject=old.Subject;
        if(old.Keywords!=null)P.Keywords=old.Keywords;if(old.Apps!=null)P.Apps=old.Apps;
        P.Sound=old.Sound;P.Minutes=Store.Choice(old.Minutes,60,50,60,75,90);P.Break=Store.Choice(old.Break,10,10,12,15);
        if(old.Sessions!=null)foreach(var l in old.Sessions.Where(x=>x!=null&&x.Turns!=null&&x.Start!=null&&x.Start.Length>=16)){
            l.Id=Guid.NewGuid().ToString("N");l.Events=new List<Trace>();l.Topic="2.0 历史记录";Sessions.Add(l);
        }
        if(old.Decks!=null)foreach(var s in Store.Subjects)if(old.Decks.ContainsKey(s)&&old.Decks[s]!=null)
            foreach(var c in old.Decks[s])if(c!=null&&!String.IsNullOrWhiteSpace(c.Q))Cards.Add(new Card{Subject=s,Q=c.Q,A=c.A??"",Source="2.0 导入"});
    }
    public class Old:Prefs {public List<LessonRecord> Sessions{get;set;}public Dictionary<string,List<Flash>> Decks{get;set;}}
 }
 public class Store {
    public static string[] Subjects={"数据结构","大学物理","数理方法","理论力学","电工学","近代史"};
    public static string Time(DateTime t){return t.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);}
    public static string Now{get{return Time(DateTime.Now);}}
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=64*1024*1024,RecursionLimit=48};}
    public static int Choice(int n,int fallback,params int[] values){return values.Contains(n)?n:fallback;}
    public static string[] Words(string s){return (s??"").Split(',', '，', ';','；','\r','\n').Select(x=>x.Trim()).Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}
    public readonly string Dir;readonly string file;
    public string Warning=""; public bool Prevent;
    public Store(string root){Dir=root;file=Path.Combine(root,"study-v3.json");}
    public Data Load(string old){
        Directory.CreateDirectory(Dir);
        foreach(string path in new[]{file,file+".bak"})if(File.Exists(path)){
            try{var d=Json().Deserialize<Data>(File.ReadAllText(path,Encoding.UTF8));if(d==null||d.Version!=3||d.P==null||d.Cards==null||d.Sessions==null)throw new InvalidDataException();
                if(path!=file){Warning="已从上一个备份恢复。";if(File.Exists(file))File.Move(file,file+"."+DateTime.Now.Ticks+".invalid");}
                return d;
            }catch{Warning="本地记录无法读取，已保留原文件。";}
        }
        if(File.Exists(file)||File.Exists(file+".bak")){Prevent=true;throw new InvalidDataException(Warning+"请备份后检查 "+Dir);}
        var data=new Data();foreach(var s in Subjects)data.BuiltIns(s);
        if(old!=null&&File.Exists(old))try{data.Migrate(old);Warning="已复制 2.0 的设置、卡片与记录，旧文件未改动。";}catch{Warning="无法迁移 2.0 记录，原文件已保留。";}
        return data;
    }
    public void Save(Data d){
        if(Prevent)throw new InvalidDataException("数据只读。");
        string body=Json().Serialize(d);File.WriteAllText(file+".tmp",body,new UTF8Encoding(false));
        if(File.Exists(file))File.Replace(file+".tmp",file,file+".bak");else File.Move(file+".tmp",file);
    }
    public void PurgeBackup(){if(File.Exists(file+".bak"))File.Delete(file+".bak");}
 }
}


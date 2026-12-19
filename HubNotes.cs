using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace ReviewDesk {
 internal static class HubNotes {
    internal static string Find(){
        var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var dirs=new[]{Path.Combine(home,"Documents"),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)};
        return dirs.Where(x=>!String.IsNullOrWhiteSpace(x)).Select(x=>Path.Combine(x,"study hub"))
            .FirstOrDefault(x=>Directory.Exists(x)&&Discover(x).Count>0);
    }
    static string SubjectOf(string name){
        if(name.Contains("近现代史"))return "近代史";
        return Store.Subjects.FirstOrDefault(z=>name.StartsWith(z,StringComparison.Ordinal));
    }
    internal static Dictionary<string,string> Discover(string root){
        var result=new Dictionary<string,string>();
        if(String.IsNullOrEmpty(root)||!Directory.Exists(root))return result;
        var plan=Directory.GetFiles(root,"*统筹复习总计划.md").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if(plan!=null)result["总控"]=plan;
        foreach(var dir in Directory.GetDirectories(root)){
            string s=SubjectOf(Path.GetFileName(dir));
            if(s==null||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
            var matches=Directory.GetFiles(dir,"*项目记忆.md").Where(x=>SubjectOf(Path.GetFileName(x))==s).ToArray();
            if(matches.Length==1&&!result.ContainsKey(s))result[s]=matches[0];
        }
        return result;
    }
    internal static int Connect(Data db,string root){
        int n=0;
        foreach(var pair in Discover(root)){
            Memory old;
            if(db.Files.TryGetValue(pair.Key,out old)&&!String.Equals(old.File,pair.Value,StringComparison.OrdinalIgnoreCase)&&File.Exists(old.File))continue;
            if(!db.Binds.ContainsKey(pair.Key)&&pair.Key!="总控"&&!db.Follow.Contains(pair.Key))db.Follow.Add(pair.Key);
            var mem=old??new Memory();
            if(mem.File!=pair.Value)mem=new Memory{File=pair.Value};
            mem.Refresh(pair.Key,true);
            db.Files[pair.Key]=mem;
            if(mem.Error=="")n++;
        }
        return n;
    }
    static string Match(string text,string pattern){
        return Regex.Match(text,pattern,RegexOptions.Multiline).Groups[1].Value.Trim();
    }
    static string Short(string text,int n){
        text=text.Trim(' ','。','：','；','，','-','>');
        return text.Length>n?text.Substring(0,n-1)+"…":text;
    }
    static void ReadGuide(Memory mem,string text){
        // The exam table is a reference, never six assignments for today.
        var exams=new List<TaskPlan>();
        foreach(Match row in Regex.Matches(text,@"^\| *第 *\d+ *场 *\| *([^|\n]+)\| *(\d\d-\d\d)",RegexOptions.Multiline)){
            string z=SubjectOf(row.Groups[1].Value.Trim());
            if(z!=null)exams.Add(new TaskPlan{Subject=z,Exam=row.Groups[2].Value});
        }
        if(exams.Count==0)return;
        var dated=mem.Plans.Where(x=>x.Topic!=""&&x.Day!=""&&x.Topic.Length<110).ToList();
        mem.Plans=exams.Concat(dated).ToList();
        var phases=Regex.Matches(text,@"^\d+\. *(阶段[一二三四五六七八九十]+（(\d\d?)\.(\d\d?) *[–—-] *(\d\d?)\.(\d\d?)[^）\n]*）)[：: ]*\n[ \t]*- *([^\n]{1,300})",RegexOptions.Multiline);
        int day=DateTime.Today.Month*100+DateTime.Today.Day;
        foreach(Match m in phases){
            int a=int.Parse(m.Groups[2].Value)*100+int.Parse(m.Groups[3].Value),b=int.Parse(m.Groups[4].Value)*100+int.Parse(m.Groups[5].Value);
            if(a<=b?day>=a&&day<=b:day>=a||day<=b){
                mem.Summary=m.Groups[1].Value+"　"+m.Groups[6].Value.Trim();break;
            }
        }
        if(mem.Summary=="")mem.Summary="考试顺序　"+String.Join(" → ",exams.Select(x=>x.Subject+" "+x.Exam));
    }
    static void Mistakes(Memory mem,string opening,string text){
        // Only propose a cue when its answer is present in the selected note.
        var cards=mem.Leads.Where(x=>!x.Q.Contains("**")&&!x.Q.Contains("`")&&!x.Q.Contains("::")).ToList();
        if(opening.Contains("无自由电流")&&opening.Contains("B_{1n}=B_{2n}")&&opening.Contains("H_{1t}=H_{2t}"))
            cards.Add(new Flash{Q="界面上没有自由面电流时，B 和 H 分别哪个分量连续？",A="B 的法向分量连续，H 的切向分量连续。"});
        if(opening.Contains(@"\mu_0\mu_r")&&opening.Contains("在分子而非分母"))
            cards.Add(new Flash{Q="从 H 求线性各向同性介质中的 B，μ₀μᵣ 应该乘还是除？",A="乘。B = μ₀μᵣ H，磁导率在分子。"});
        if(opening.Contains("内表面磁化电流")&&opening.Contains(@"\vec{M}\times\hat{e}_n"))
            cards.Add(new Flash{Q="圆筒内表面的磁化电流怎么判断方向？先确定哪根法线？",A="取磁介质的外法线 n，内表面指向筒腔。用 M × n 判断方向，留意叉乘次序。"});
        string code=Match(text,@"开场[^\n]{0,45}循环队列[^\n]{0,50}(if *\(\(rear *\+ *1\) *% *maxSize *== *front\) *doubleSpace\(\);)");
        if(code!="")cards.Add(new Flash{Q="循环队列入队前，如何用一行 C++ 判断队满并扩容？",A=code});
        mem.Leads=cards.GroupBy(x=>x.Q).Select(g=>g.First()).Take(100).ToList();
    }
    public static void Extract(Memory mem,string body,string subject){
        bool guide=subject=="总控";
        if(!Path.GetFileName(mem.File??"").EndsWith(guide?"统筹复习总计划.md":"项目记忆.md",StringComparison.OrdinalIgnoreCase))return;
        bool code=false;
        var lines=new List<string>();
        foreach(string raw in body.Split('\n')){
            string s=raw.Trim();
            if(s.StartsWith("```")||s.StartsWith("~~~")){code=!code;continue;}
            if(!code&&s.Length>0&&s.Length<=2048)lines.Add(s.Replace("**","").Replace("`",""));
        }
        var text=String.Join("\n",lines);
        if(guide){ReadGuide(mem,text);return;}
        var p=new TaskPlan{Subject=subject};
        p.Exam=Match(text,@"期末考试时间与地点[：: ]+(\d{4}-\d\d-\d\d)");
        string opening=Match(text,@"^> *(开始[^\n]{1,1000})$");
        string cue=Match(text,@"^[- ]*下次你说([^\n]+)");
        string module=Match(opening,@"模块 *([A-Z]\d{2,3}（[^）\n]+）)");
        if(module=="")module=Match(cue,@"直接启动[^A-Z\n]{0,16}([A-Z]\d{2,3}（[^）\n]+）)");
        if(module!=""){
            string title=module.Split('（')[1].Split('，','）')[0];
            p.Topic=module.Split('（')[0]+" · "+title;
            if(opening!="")p.Step=Match(opening,@"）。([^（。\n]+)");
            if(p.Step=="")p.Step=Match(text,@"直接启动[^\n]+\n1\. *([^\n；]+)");
            if(p.Step.Contains("微复核"))p.Step=Short(p.Step.Split(new[]{" if "},StringSplitOptions.None)[0],65);
        }else{
            string id=Match(cue,@"开始[^A-Z\n]{0,8}([A-Z]\d{2,3})");
            if(id!=""){
                string section=Match(text,@"^- *\[ \] *"+id+@"[：: ]+([^\n]+)");
                var names=Regex.Matches(section,@"([\u4e00-\u9fa5]{2,18})(?:\[\d+\])?\.pdf").Cast<Match>().Select(x=>x.Groups[1].Value);
                p.Topic=(id+" · "+String.Join("与",names)).TrimEnd(' ','·');
                p.Step=Match(cue,@"[：:](先[^。，\n]+)");
            }else{
                var todo=Regex.Match(text,@"^- *\[ \] *([A-Z]\d{2,3})(?:（当前起点）)?[：: ]+([^（\n]+)",RegexOptions.Multiline);
                if(todo.Success){
                    p.Topic=todo.Groups[1].Value+" · "+todo.Groups[2].Value.Trim();
                    p.Step=Match(text,@"^"+Regex.Escape(todo.Value)+@"（[^：\n]*：([^\\\n]{3,55})");
                    if(p.Step.Contains("“"))p.Step="先复习"+p.Step.Split('“')[0].Trim()+"的判断条件";
                }else{
                    p.Topic=Match(text,@"^- *\[ \] *(第[一二三四五六七八九十]+轮[^（\n]*)");
                    p.Step=Match(text,@"^- *\[ \] *第[一二三四五六七八九十]+轮[^\n]*\n1\. *([^\n；]+)");
                }
            }
        }
        p.Progress=Match(text,@"当前断点[：: ]+(已完成 *模块 *[A-Z]\d{2,3})");
        string weak=Match(opening,@"抽查 *([^（\n]{1,35}实错)");
        if(weak!="")p.Weak=weak;
        foreach(string line in lines){
            var field=Regex.Match(line,@"^[- ]*(当前模块|下一模块|下一步|进度|卡点|易错点|考试日期)[：: ]+(.+)");
            if(!field.Success)continue;
            string v=field.Groups[2].Value;
            switch(field.Groups[1].Value){
                case "当前模块":case "下一模块":p.Topic=v;break;
                case "下一步":p.Step=v;break;
                case "进度":p.Progress=v;break;
                case "卡点":case "易错点":p.Weak=v;break;
                case "考试日期":p.Exam=v;break;
            }
        }
        if(p.Topic==""&&p.Exam=="")return;
        p.Step=Short(p.Step,105);p.Topic=Short(p.Topic,90);
        if(p.Progress==""&&p.Topic!="")p.Progress="下一次 · "+p.Topic.Split('·')[0].Trim();
        mem.Opening=opening!=""&&module!=""&&p.Topic.StartsWith(module.Split('（')[0],StringComparison.Ordinal)?opening:
            (p.Topic==""?"":"请读取本项目的学习记忆，接着复习"+subject+"「"+p.Topic+"」。"+(p.Step==""?"":p.Step+"。")+"请先问我一道热身题，等我作答。");
        mem.Plans=new List<TaskPlan>{p};
        Mistakes(mem,opening,text);
    }
 }
}

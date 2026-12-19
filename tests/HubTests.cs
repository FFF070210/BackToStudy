using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using ReviewDesk;
class HubTests {
 static void Check(bool valid,string label){if(!valid)throw new Exception(label);Console.WriteLine("OK "+label);}
 static void Main(){
    string root=Path.Combine(Path.GetTempPath(),"study hub "+Guid.NewGuid().ToString("N"));
    string physics=Path.Combine(root,"大学物理2");
    Directory.CreateDirectory(physics);
    string f=Path.Combine(physics,"大学物理2项目记忆.md");
    File.WriteAllText(Path.Combine(root,"测试统筹复习总计划.md"),"| **第 1 场** | **大学物理** | **01-08（周五）** |");
    string body="- **期末考试时间与地点**：**2027-01-08**\n- 当前断点：已完成 模块 M02\n> 开始大物 2 模块 M03（第 15 章 电磁感应，课件）。先抽查 M02 的 3 处实错（无自由电流界面 B_{1n}=B_{2n}, H_{1t}=H_{2t}）。\n";
    File.WriteAllText(f,body);
    var data=new Data();
    Check(HubNotes.Connect(data,root)==2&&data.Follow.SequenceEqual(new[]{"大学物理"}),"discover study notes");
    Memory m=data.Files["大学物理"];
    var p=m.Plans.Single();
    Check(p.Topic.StartsWith("M03")&&p.Progress.Contains("M02")&&p.Exam=="2027-01-08"&&m.Opening.StartsWith("开始"),"separate next lesson from completed one");
    Check(m.Leads.Count==1&&File.ReadAllText(f)==body,"preview a grounded cue without modifying notes");
    Check(data.Files["总控"].Plans.All(x=>x.Topic==""),"exam schedule is not a daily todo");
    File.WriteAllText(f,body.Replace("M03","M04"));
    Check(m.Refresh("大学物理",true)&&m.Plans.Single().Topic.StartsWith("M04"),"reread next task");
    var store=new Store(Path.Combine(root,"local"));store.Load(null);store.Save(data);
    var restored=store.Load(null);Check(restored.Follow.Single()=="大学物理"&&restored.Files["大学物理"].Opening.Contains("M04"),"persist course association");
    var roots=new Dictionary<string,string>{{"大学物理",@"C:\study hub\大学物理2"}};
    string uri="file:///c%3A/study%20hub/"+Uri.EscapeDataString("大学物理2");
    Check(ChatIndex.Resolve("[\""+uri+"\"]",roots)=="大学物理"&&ChatIndex.Resolve("[\""+uri+"-other\"]",roots)==null,"exact escaped workspace");
    var index=ChatIndex.Read(Path.Combine(root,"missing.db"),roots);
    Check(index.Error!=""&&!File.Exists(Path.Combine(root,"missing.db")),"missing database stays missing");
    var clock=DateTime.UtcNow;var watch=new ChatTracking();watch.Reset(clock);
    var row=new ChatRow{Subject="大学物理",Id="a",Step=1,Input=clock.AddSeconds(-1),Busy=true,Count=10};
    index=new ChatIndex();index.Rows.Add(row);
    Check(watch.Check(index,"大学物理","",clock)=="","no replay");
    row.Input=clock.AddSeconds(1);clock=clock.AddSeconds(2);
    Check(watch.Check(index,"数据结构","",clock)==""&&watch.Check(index,"大学物理","b",clock)=="","ignore other subjects and unpinned dialogs");
    Check(watch.Check(index,"大学物理","a",clock)=="send"&&watch.Check(index,"大学物理","a",clock)=="","send exactly once");
    var other=new ChatRow{Subject="大学物理",Id="b",Step=1,Idle=true,Input=clock.AddSeconds(-20)};
    index.Rows[0]=other;
    Check(watch.Check(index,"大学物理","",clock)=="","other conversation idle does not finish wait");
    other.Id="a";
    Check(watch.Check(index,"大学物理","",clock)=="idle"&&watch.Check(index,"大学物理","",clock)=="","matching idle only once");
    watch.Reset(clock);
    Check(watch.Check(index,"大学物理","",clock)=="","resume skips paused messages");
 }
}

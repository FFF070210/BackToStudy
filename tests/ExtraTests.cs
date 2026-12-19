using System;
using System.Text;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Diagnostics;
using ReviewDesk;
class ExtraTests {
 static void Check(bool ok,string caption){if(!ok)throw new Exception(caption);Console.WriteLine("OK "+caption);}
 static void TestPipe(string arg,bool ignore){
    using(var pipe=new NamedPipeServerStream("BackToStudy3."+Process.GetCurrentProcess().SessionId,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
        var a=pipe.BeginWaitForConnection(null,null);
        var p=Process.Start(new ProcessStartInfo(Path.GetFullPath("StudyHook.exe"),arg){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true});
        var id=Guid.NewGuid().ToString("D");
        p.StandardInput.Write(Store.Json().Serialize(new{conversationId=id,rootConversationId=ignore?Guid.NewGuid().ToString("D"):id,lastUserInput="PRIVATE PROMPT"}));p.StandardInput.Close();
        if(ignore)Check(p.WaitForExit(9000),"hook exit");
        if(ignore){Check(!a.AsyncWaitHandle.WaitOne(120),"subagent ignored");return;}
        Check(a.AsyncWaitHandle.WaitOne(9000),"pipe received");pipe.EndWaitForConnection(a);
        var b=new byte[64];int n=pipe.Read(b,0,64);Check(Encoding.ASCII.GetString(b,0,n)==(arg=="submit"?"S":"R")+id.Replace("-",""),"only signal and ID "+arg);Check(p.WaitForExit(9000),"hook exit");
    }
 }
 static int Main(){try{Run();return 0;}catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message+" "+e.StackTrace);return 1;}} static void Run(){
    var store=new Store(Path.GetFullPath("qa-data"));var file=Path.GetFullPath("old.json");var text="{\"Subject\":\"电工学\",\"Sound\":false,\"Decks\":{\"电工学\":[{\"Q\":\"甲\",\"A\":\"乙\"}]},\"Sessions\":[]}";
    File.WriteAllText(file,text);var db=store.Load(file);Check(db.P.Subject=="电工学"&&!db.P.Sound&&db.Cards.Count==61&&text==File.ReadAllText(file),"read only migration");
    var c=db.Cards.Last();c.Grade(0);var d=c.Due;c.Grade(2);Check(c.Errors==1&&c.Streak==1&&d!=c.Due,"spaced review");c.Undo();Check(c.Streak==0&&c.Errors==1&&c.Due==d,"rollback");
    c.Pending=true;c.Grade(3);Check(c.Streak==0,"unverified cards excluded");store.Save(db);store.Save(db);
    File.WriteAllText(Path.Combine(store.Dir,"study-v3.json"),"{");var restored=new Store(store.Dir).Load(null);Check(restored.Cards.Count==61,"backup recovery");
    var e=new LessonEngine("大学物理",50);e.Tick(3);e.Submit(false);e.Tick(4);e.Block();e.CancelWait();Check(e.Seconds==7&&e.CurrentThink==7&&!e.Waiting&&!e.Current.Submitted,"cancel wait");e.Record.Mode="成果";e.Record.Exam="通过";Check(!e.CanPass,"need evidence");e.Record.Archived=true;Check(e.CanPass,"manual evidence");
    var mem=new Memory();mem.Parse("# 课程\n当前模块：链表\n卡点：漏改指针\n问：先保存什么？\n答：后继\n- 测试 :: OK","数据结构");Check(mem.Plans[0].Topic=="链表"&&mem.Leads.Count==2,"markdown notes");
    mem.Parse("# 错题\n- 力矩是多少？ :: -6 N·m\n- std::vector 的元素数？ :: v.size()\n问：插入新结点？\n答：s->next=p->next; p->next=s;\n```cpp\n- 代码 :: 跳过\n```","数据结构");
    Check(mem.Leads.Count==3&&mem.Leads[0].A=="-6 N·m"&&mem.Leads[1].Q=="std::vector 的元素数？"&&mem.Leads[2].A=="s->next=p->next; p->next=s;","preserve signs and C++ code");
    string path=Path.GetFullPath("test-project");Directory.CreateDirectory(path);
    Check(Bridge.Install(path).Contains("已装"),"install scoped plugin");Check(Bridge.Install(path).Contains("已安装"),"idempotent");
    Check(Bridge.Remove(path).Contains("已移除"),"remove scoped plugin");
    TestPipe("submit",false);TestPipe("stop",false);TestPipe("stop",true);
 }
}



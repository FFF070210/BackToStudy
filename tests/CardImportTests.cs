using ReviewDesk;
using System;
using System.Text;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal class CardImportTests
{
    private static int count;
    private static string dir;
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
        Console.WriteLine("OK " + reason);
        count++;
    }
    static string Temp(string ext)
    {
        return Path.Combine(dir, "CardTmp_" + Guid.NewGuid().ToString("N") + "." + ext);
    }
    static List<Flash> Read(string text, string ext="json")
    {
        string file=Temp(ext);
        try
        {
            File.WriteAllText(file,text,new UTF8Encoding(true));
            return LessonCards.ReadFile(file);
        }
        finally { if(File.Exists(file))File.Delete(file); }
    }
    static void Bad(string name, string text, string ext="json")
    {
        try {Read(text,ext);}
        catch (InvalidDataException e) {Check(e.Message.Any(c=>c>=0x4e00&&c<0x9fa5),name);return;}
        throw new Exception("Expected validation error "+name);
    }
    static int Main()
    {
        dir=AppDomain.CurrentDomain.BaseDirectory;
        try {
            string[] subjects={"数据结构","大学物理","数理方法","理论力学","电工学","近代史"};
            int total=0,maxQ=0,maxA=0;
            foreach(string name in subjects)
            {
                var cards=LessonCards.BuiltIn(name);
                total+=cards.Count;
                Check(cards.Count==10&&cards.Select(c=>c.Q).Distinct().Count()==cards.Count&&cards.All(c=>c.Q.Length<=96&&c.Q.Length>0&&c.A.Length>0&&c.A.Length<=120),"deck "+name);
                maxQ=Math.Max(maxQ,cards.Max(c=>c.Q.Length));
                maxA=Math.Max(maxA,cards.Max(c=>c.A.Length));
                var again=Read(new JavaScriptSerializer().Serialize(cards));
                Check(again.Count==cards.Count && again.Zip(cards,(x,y)=>x.Q==y.Q&&x.A==y.A).All(s=>s),"round trip "+name);
                cards.First().Q="CHANGED";
                Check(LessonCards.BuiltIn(name)[0].Q!="CHANGED","fresh "+name);
            }
            Console.WriteLine("Cards="+total+" longest Q="+maxQ+" longest A="+maxA);
            Check(LessonCards.ReadFile(Path.Combine(dir,"示例闪卡.json")).Count==3,"sample JSON");
            Check(LessonCards.ReadFile(Path.Combine(dir,"示例闪卡.md")).Count==4,"sample Markdown");
            Check(LessonCards.BuiltIn("通用").Count>0, "unknown subject");
            Check(Read("{\"cards\":[{\"question\":\"Why\",\"answer\":\"A\"},\"Take a breath\"]}").Count==2,"json wrapper");
            Check(Read("{\"问题\":\" 1 + 1 是多少？\",\"答案\":\"2\"}").Single().A=="2","single json");
            Check(Read("[{\"Q\":\"Line \\n  q\",\"a\":null}]").Single().Q=="Line \n  q","preserves code whitespace");
            Check(Read("- std::vector 自带下标检查吗？ :: operator[] 不检查边界。\r\n1. 仅动作\r\nQ: q\r\nA: a\r\n问：问\r\n答：答","md").Count==4,"Markdown mixed");
            Check(Read("- 一个题目::答案","md").Single().A=="答案","Markdown compact");
            Check(Read("- 请举例 std::map 的操作。","md").Single().Q.Contains("std::map"),"C++ scope");
            Check(Read("- <script>test</script> :: <b>x</b>","md").Single().A=="<b>x</b>", "markup preserved as plain text");
            Check(Read("["+String.Join(",",Enumerable.Repeat("\"q\"",300))+"]").Count==300,"300 cards");
            Bad("invalid json","[{}");
            Bad("bad type answer","[{\"q\":\"q\",\"a\":[1,2]}]");
            Bad("unknown shape","[{\"field\":42}]");
            Bad("blank question","[{\"q\":\"  \"}]");
            Bad("empty json","[]");
            Bad("only headings","# Title\r\n---", "md");
            Bad("missing question","答：答案","md");
            Bad("too many cards","["+String.Join(",",Enumerable.Repeat("\"q\"",301))+"]");
            Bad("too long Q","- "+new String('q',501),"md");
            Bad("too long A","- 问题 :: "+new String('a',801),"md");
            Bad("unknown extension","- question","exe");
            Bad("too large",new string('x',256*1024+1),"md");
            Bad("too deep",new String('[',20)+"1"+new String(']',20));
            Bad("control characters","[{\"q\":\"A\\u0000B\"}]");
            string file=Temp("md");
            try {
                File.WriteAllBytes(file,new byte[]{0xff,0xfe,0xda,0x00});
                try {LessonCards.ReadFile(file);throw new Exception("bad encoding accepted");}
                catch(InvalidDataException e){ Check(e.Message.Contains("UTF-8"),"encoding"); }
            } finally {if(File.Exists(file))File.Delete(file);}
            Console.WriteLine("PASSED "+count);
            return 0;
        }
        catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}


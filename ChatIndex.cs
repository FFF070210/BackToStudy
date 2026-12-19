using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
namespace ReviewDesk {
 internal class ChatRow {
    public string Id,Title,Subject;
    internal DateTime Input;
    internal int Step,Count;
    internal bool Idle,Busy;
 }
 internal class ChatIndex {
    public List<ChatRow> Rows=new List<ChatRow>();
    public string Error="";
    internal static string LocalPath{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".gemini\antigravity\conversation_summaries.db");}}
    const string Lib="winsqlite3.dll";
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] query,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text(IntPtr stmt,int index,byte[] value,int length,IntPtr destructor);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr stmt,int n);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr stmt,int n);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    static string Col(IntPtr stmt,int column){
        IntPtr ptr=sqlite3_column_text(stmt,column);
        if(ptr==IntPtr.Zero)return "";
        int n=sqlite3_column_bytes(stmt,column);
        if(n<=0||n>65536)return "";
        byte[] bytes=new byte[n];Marshal.Copy(ptr,bytes,0,n);
        return Encoding.UTF8.GetString(bytes);
    }
    internal static string Resolve(string encoded,Dictionary<string,string> roots){
        var uris=Store.Json().Deserialize<string[]>(encoded);
        if(uris==null)return null;
        string found=null;
        foreach(var uri in uris){
            if(uri==null||!uri.StartsWith("file:///",StringComparison.OrdinalIgnoreCase))continue;
            var path=Uri.UnescapeDataString(uri.Substring(8)).Replace('/','\\').TrimEnd('\\');
            foreach(var entry in roots)if(String.Equals(path,entry.Value,StringComparison.OrdinalIgnoreCase)){
                if(found!=null&&found!=entry.Key)return null;
                found=entry.Key;
            }
        }
        return found;
    }
    internal static ChatIndex Read(string path,Dictionary<string,string> roots){
        var result=new ChatIndex();
        if(!File.Exists(path)){result.Error="未找到会话索引，请先打开 Antigravity。";return result;}
        IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
        // Filter by the selected parent folder before reading titles. Match exact project paths again below.
        var names=roots.Values.Where(x=>!String.IsNullOrWhiteSpace(x)).Select(x=>Path.GetFileName(Path.GetDirectoryName(x)))
            .Where(x=>!String.IsNullOrEmpty(x)).SelectMany(x=>new[]{x,Uri.EscapeDataString(x)}).Distinct().ToList();
        string filter=String.Concat(names.Select(x=>" OR instr(lower(workspace_uris),lower(?))>0"));
        string query="SELECT conversation_id,title,workspace_uris,status,not_fully_idle,last_user_input_time,last_user_input_step_index,step_count "+
          "FROM conversation_summaries WHERE nesting_depth=0 AND killed=0 AND last_user_input_step_index>=0 "+
          "AND (title='期末复习总控'"+filter+") ORDER BY last_user_input_time DESC LIMIT 200";
        try{
            if(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,1,IntPtr.Zero)!=0||
               sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(query+"\0"),-1,out stmt,IntPtr.Zero)!=0)
                throw new IOException();
            for(int i=0;i<names.Count;i++){
                byte[] value=Encoding.UTF8.GetBytes(names[i]);
                if(sqlite3_bind_text(stmt,i+1,value,value.Length,new IntPtr(-1))!=0)throw new IOException();
            }
            int rc;
            while((rc=sqlite3_step(stmt))==100){
                try{
                    Guid id;DateTimeOffset time;int step,count;
                    if(!Guid.TryParse(Col(stmt,0),out id)||!DateTimeOffset.TryParse(Col(stmt,5),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out time)
                        ||!int.TryParse(Col(stmt,6),out step)||!int.TryParse(Col(stmt,7),out count))continue;
                    string title=Col(stmt,1);
                    string subject=title=="期末复习总控"?"总控":Resolve(Col(stmt,2),roots);
                    if(subject==null)continue;
                    string status=Col(stmt,3);
                    result.Rows.Add(new ChatRow{Id=id.ToString("N"),Title=title.Length>100?title.Substring(0,100):title,Subject=subject,
                        Input=time.UtcDateTime,Step=step,Count=count,Idle=status=="CASCADE_RUN_STATUS_IDLE"&&Col(stmt,4)=="0",
                        Busy=status=="CASCADE_RUN_STATUS_RUNNING"||Col(stmt,4)=="1"});
                }catch(ArgumentException){}catch(InvalidOperationException){}catch(FormatException){}
            }
            if(rc!=101)throw new IOException();
        }catch(Exception){result.Rows.Clear();result.Error="暂时读不到会话索引，仍可用快捷键切换等待。";}
        finally{if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);if(db!=IntPtr.Zero)sqlite3_close(db);}
        return result;
    }
 }
 // A fresh input can start a wait. Only a transition on that same conversation can suggest a return.
 internal class ChatTracking {
    DateTime since;ChatRow current;
    public void Reset(DateTime start){since=start;current=null;}
    public void ClearWait(){current=null;}
    public string Check(ChatIndex index,string subject,string pinned,DateTime now){
        var row=index.Rows.FirstOrDefault(r=>r.Subject==subject&&(pinned==""||pinned==r.Id));
        if(row==null)return "";
        if(row.Input>since&&row.Input<=now.AddSeconds(2)&&row.Input>=now.AddSeconds(-35)){
            since=row.Input;
            if(current!=null&&row.Id==current.Id&&row.Step==current.Step)return "";
            current=row;return "send";
        }
        if(current!=null){
            var next=index.Rows.FirstOrDefault(r=>r.Subject==subject&&r.Id==current.Id&&r.Step==current.Step);
            if(next!=null){
                if(next.Idle&&(current.Busy||next.Count>current.Count)){current=null;return "idle";}
                if(next.Busy)current.Busy=true;
            }
        }
        return "";
    }
 }
}

using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;
class StudyHook {
 static int Main(string[] args){
  try {
   if(args.Length!=1||(args[0]!="submit"&&args[0]!="stop")||!Console.IsInputRedirected)return 0;
   using(var input=Console.OpenStandardInput())using(var buf=new MemoryStream()){
    int n;var bytes=new byte[8192];while((n=input.Read(bytes,0,bytes.Length))>0)if(buf.Length<=4194304)buf.Write(bytes,0,n);
    if(buf.Length>4194304)return 0;
    var o=new JavaScriptSerializer{MaxJsonLength=4194304}.DeserializeObject(Encoding.UTF8.GetString(buf.ToArray())) as IDictionary<string,object>;
    Guid id,root;
    if(o==null||!o.ContainsKey("conversationId")||!Guid.TryParse(o["conversationId"] as string,out id))return 0;
    if(o.ContainsKey("rootConversationId")&&Guid.TryParse(o["rootConversationId"] as string,out root)&&root!=id)return 0;
    using(var p=new NamedPipeClientStream(".","BackToStudy3."+Process.GetCurrentProcess().SessionId,PipeDirection.Out,PipeOptions.None,System.Security.Principal.TokenImpersonationLevel.Identification)){
     p.Connect(150);byte[] msg=Encoding.ASCII.GetBytes((args[0]=="submit"?"S":"R")+id.ToString("N"));p.Write(msg,0,msg.Length);
    }
   }
  }catch{}
  return 0;
 }
}

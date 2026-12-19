using System;
using ReviewDesk;
class GateProbe {
 static int Main(){
  using(var gate=new BrowserGate()){
   if(!gate.Start()){Console.WriteLine("BUSY");return 2;}
   Console.WriteLine("READY");
   string line;
   while ((line=Console.ReadLine())!=null && line!="exit"){
    if(line=="on")gate.Set(true);
    else if(line=="one")gate.Set(true,true,false);
    else if(line=="off")gate.Set(false);
    Console.WriteLine(gate.Connected?"CONNECTED":"WAIT");
   }
  }
  return 0;
 }
}

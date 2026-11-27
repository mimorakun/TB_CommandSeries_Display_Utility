using System;using System.IO;using System.Linq;using System.Threading;using System.Collections.Generic;
namespace DeviceDesk {
 internal static class NativeClockRingTests {
  static void Check(bool value,string message){if(!value)throw new IOException("Clock ring: "+message);}
  internal static void Run(string directory){
   DateTime local=new DateTime(2026,11,27,10,0,0);foreach(int seconds in new[]{0,14,15,29,30,44,45,59})Check(NativeTimerCodec.ClockRing(local.AddSeconds(seconds),"seconds")==1+seconds/15,"15 second boundary "+seconds);
   foreach(int minute in new[]{0,14,15,29,30,44,45,59})Check(NativeTimerCodec.ClockRing(local.AddMinutes(minute),"hour")==1+minute/15,"minute boundary");
   for(int h=0;h<24;h++){Check(NativeTimerCodec.ClockRing(local.Date.AddHours(h),"halfday")==1+(h%12)/3,"12 hour mode");Check(NativeTimerCodec.ClockRing(local.Date.AddHours(h),"day")==1+h/6,"24 hour mode");}Check(NativeTimerCodec.ClockRing(local,null)==0,"old clock stays fixed");
   foreach(int remaining in new[]{0,1,24,25,49,50,74,75,100})Check(NativeTimerCodec.CountdownRing(remaining,100)==(remaining>=75?1:remaining>=50?2:remaining>=25?3:4),"remaining fraction");
   foreach(string color in new[]{"auto","white","red"})for(int state=0;state<5;state++)for(int ring=0;ring<5;ring++){
    var p=NativeTimerCodec.Packet(1,7,new NativeTimerValue{State=state,Value=300,TextColor=color,RingState=ring});bool red=color=="red"||color=="auto"&&state==4;Check((p[6]==4)==red,"label colour independent from progress");Check((p[2]==2?p[15]:p[6])==ring,"final ring reference");Check(p[0]==0xa3&&p[3]==2&&p[4]==7&&(p[2]!=2||p[12]==2&&p[13]==7&&p[14]==4),"same target and no image packet");
   }
   var ringOnly=NativeTimerCodec.Packet(0,2,new NativeTimerValue{State=0,Value=615,TextColor="red",RingState=3,RingOnly=true});Check(ringOnly[2]==1&&ringOnly[5]==4&&ringOnly[6]==3&&ringOnly.Skip(7).All(v=>v==0),"ring-only update does not rewrite time or colour");
   NativeTimerService.RingRuntimeTests(directory);
   JsonFiles.Write(Path.Combine(directory,"native-clock-ring-tests.json"),new{Passed=true,HardwareIo=false,ExternalRequests=0,ImageUploads=0,ConfigurationWrites=0,ClockSecondsStep=15,ClockRingOnlyBetweenMinutes=true,CountdownFollowsRemainingFraction=true,TextColourIndependent=true,LegacyFixedDefault=true,ContinuousAngle=false});
  }
 }
 internal sealed partial class NativeTimerService {
  internal static void RingRuntimeTests(string directory){
   string file=Path.Combine(directory,"ring-fixture-"+Guid.NewGuid().ToString("N")+".json");DateTime clock=new DateTime(2026,11,27,10,15,0,DateTimeKind.Utc);var sent=new List<DisplayRequest>();var current=new DisplayResult{Success=true,Device="KB7",EndpointId="fixture",Profile=0,ActiveProfile=0,Raw="layout",Pages=Enumerable.Range(0,3).Select(_=>new int[12]).ToArray()};current.Pages[0][0]=70;
   try{using(var gate=new SemaphoreSlim(1,1))using(var service=new NativeTimerService(gate,file,true,q=>current,c=>new PresenceCounter(v=>{}).Acquire(),q=>{NativeTimerCodec.Packet(q.Page,q.Slot,q.NativeTimer);sent.Add(q);return new DisplayResult{Success=true};},()=>clock)){
    var q=new NativeTimerRequest{Action="save",HasTarget=true,Profile=0,Page=0,Slot=0,Mode="clock",Seconds=300,TextColor="red",ClockRingMode="seconds"};service.Execute(q);q.Action="enable";service.Execute(q);service.TickTest();CheckRing(sent.Count==1&&!sent.Last().NativeTimer.RingOnly&&sent.Last().NativeTimer.RingState==1,"initial full clock update");
    clock=clock.AddSeconds(14);service.TickTest();CheckRing(sent.Count==1,"no update within same 15-second segment");clock=clock.AddSeconds(1);service.TickTest();CheckRing(sent.Count==2&&sent.Last().NativeTimer.RingOnly&&sent.Last().NativeTimer.RingState==2,"quarter-minute updates only ring");clock=clock.AddSeconds(15);service.TickTest();CheckRing(sent.Last().NativeTimer.RingState==3&&sent.Last().NativeTimer.RingOnly,"half minute");clock=clock.AddSeconds(15);service.TickTest();CheckRing(sent.Last().NativeTimer.RingState==4&&sent.Last().NativeTimer.RingOnly,"three quarter minute");clock=clock.AddSeconds(15);service.TickTest();CheckRing(!sent.Last().NativeTimer.RingOnly&&sent.Last().NativeTimer.RingState==1,"next minute updates both text and ring");
    q.Action="save";q.Mode="countdown";q.Seconds=100;q.TextColor="auto";service.Execute(q);q.Action="enable";service.Execute(q);q.Action="toggle";service.Execute(q);service.TickTest();CheckRing(sent.Last().NativeTimer.RingState==1,"timer starts full");clock=clock.AddSeconds(26);service.TickTest();CheckRing(sent.Last().NativeTimer.RingState==2&&sent.Last().NativeTimer.Value==74,"timer ring moves below 75 percent");clock=clock.AddSeconds(25);service.TickTest();CheckRing(sent.Last().NativeTimer.RingState==3,"timer ring moves below 50 percent");clock=clock.AddSeconds(25);service.TickTest();CheckRing(sent.Last().NativeTimer.RingState==4&&sent.Last().NativeTimer.State==1,"last quarter ring does not mark timer expired");clock=clock.AddSeconds(24);service.TickTest();CheckRing(sent.Last().NativeTimer.State==4&&sent.Last().NativeTimer.Value==0,"timer expiry separate from progress");
   }}finally{if(File.Exists(file))File.Delete(file);}
  }
  static void CheckRing(bool value,string message){if(!value)throw new IOException("Ring runtime: "+message);}
 }
}

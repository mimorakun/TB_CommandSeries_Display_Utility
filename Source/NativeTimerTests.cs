using System;using System.IO;using System.Linq;
namespace DeviceDesk {
 internal static class NativeTimerTests {
  static void Check(bool value,string message){if(!value)throw new InvalidDataException("Native timer: "+message);}
  static void Reject(Action action,string message){bool caught=false;try{action();}catch(InvalidDataException){caught=true;}Check(caught,message);}
  internal static void Run(string directory){
   var v=new NativeTimerValue{State=1,Value=300};byte[] p=NativeTimerCodec.Packet(2,11,v);Check(p.Length==64&&p[0]==0xa3&&p[1]==0&&p[2]==1&&p[3]==3&&p[4]==11&&p[5]==11&&p[6]==1&&p[7]==0&&p[8]==44&&p[9]==1&&p.Skip(10).All(x=>x==0),"A3/0B fixture and little endian time");
   foreach(int status in Enumerable.Range(0,5)){v.State=status;Check(NativeTimerCodec.Packet(0,0,v)[6]==status,"bounded states");}v.State=5;Reject(()=>NativeTimerCodec.Packet(0,0,v),"unknown state rejected");v.State=0;v.Value=6000;Reject(()=>NativeTimerCodec.Packet(0,0,v),"large time rejected");v.Value=0;Reject(()=>NativeTimerCodec.Packet(3,0,v),"invalid page rejected");Reject(()=>NativeTimerCodec.Packet(0,12,v),"invalid slot rejected");
   foreach(var local in new[]{new DateTime(2026,11,27,0,0,0),new DateTime(2026,11,27,12,34,0),new DateTime(2026,11,27,23,59,59)}){int value=NativeTimerCodec.ClockValue(local);Check(value/60==local.Hour&&value%60==local.Minute&&value<=1439,"HH:MM via native formatter");}
   var now=DateTime.UtcNow;Check(NativeTimerCodec.Remaining(now.AddMilliseconds(100),now)==1&&NativeTimerCodec.Remaining(now.AddSeconds(-1),now)==0&&NativeTimerCodec.Remaining(now.AddSeconds(3),now.AddSeconds(2))==1,"elapsed-time countdown, ceiling and no underflow");
   var request=new DisplayRequest{Device="KB7",Action="timer",Profile=0,EndpointId="fixture",Baseline="fixture",Page=0,Slot=0,Widget=70,NativeTimer=new NativeTimerValue{State=1,Value=300}};var wire=new TelemetryWireRequest{Id=Guid.NewGuid().ToString("N"),Operation="timer",Request=request};TelemetryWorker.Validate(wire);request.Rgba="not an image channel";Reject(()=>TelemetryWorker.Validate(wire),"image data refused by numeric worker");request.Rgba=null;request.Device="MC7";Reject(()=>TelemetryWorker.Validate(wire),"non KB7 timer refused");request.Device="KB7";request.Widget=58;Reject(()=>TelemetryWorker.Validate(wire),"non timer widget refused");
   var touch=IconActionCodec.Decode("KB7",new byte[]{0x33,2,3,70,0,0,1,1});Check(touch!=null&&touch.Page==1&&touch.Slot==3&&touch.Function==70&&touch.Pressed,"timer vendor notification fixture");Check(IconActionCodec.Decode("KB7",new byte[]{0x33,2,3,71,0,0,1,1})==null,"unrelated native touch ignored");
   NativeTimerService.RuntimeTests(directory);
   JsonFiles.Write(Path.Combine(directory,"native-timer-tests.json"),new{Passed=true,HardwareIo=false,FirmwareModified=false,ImageUploads=0,ConfigurationWrites=0,Checks=new[]{"A3 command 0B fixture","State and payload bounds","24 hour native formatting","Elapsed countdown","Dedicated worker allowlist","Native timer touch fixture"},HardwareTouchVerified=false});
  }
 }
}

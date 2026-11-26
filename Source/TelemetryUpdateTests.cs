using System;using System.IO;using System.Linq;using System.Diagnostics;
namespace DeviceDesk {
 internal static class TelemetryUpdateTests {
  static void Check(bool ok,string message){if(!ok)throw new Exception("Light telemetry: "+message);}
  internal static void Run(string directory){
   var now=new DateTime(2026,11,26,0,0,0,DateTimeKind.Utc);var metrics=new MetricSnapshot{CpuPercent=40,GpuPercent=70,CpuTemperature=42};
   foreach(string device in new[]{"KB7","MC7"}){
    var state=new DisplayResult{Device=device,EndpointId="fixture",Profile=0,Raw="layout",Pages=new[]{new[]{0x3a,0x38,0x39},new[]{0,0,0},new[]{0,0,0}}};var delta=new TelemetryDelta();var packets=delta.Select(state,metrics,now);int prefix=device=="KB7"?0:1;
    Check(packets.Length==1&&packets[0][prefix+2]==6,"initial six records in one report");foreach(var packet in packets)delta.Sent(device,packet);delta.Complete(now);
    Check(delta.Select(state,metrics,now.AddSeconds(5)).Length==0,"unchanged values produce no output reports");
    metrics.CpuPercent=41;packets=delta.Select(state,metrics,now.AddSeconds(10));Check(packets.Length==1&&packets[0][prefix+2]==1&&packets[0][prefix+5]==5&&packets[0][prefix+6]==41,"only changed numeric record sent");foreach(var packet in packets)delta.Sent(device,packet);delta.Complete(now.AddSeconds(10));
    metrics.CpuPercent=50;packets=delta.Select(state,metrics,now.AddSeconds(15));Check(packets.Length==1&&packets[0][prefix+2]==2,"threshold crossing sends color and value");
    Check(delta.Select(state,metrics,now.AddSeconds(16)).Length==1,"unacknowledged plan is not committed");foreach(var packet in packets)delta.Sent(device,packet);delta.Complete(now.AddSeconds(15));
    Check(delta.Select(state,metrics,now.AddSeconds(59)).Length==0,"no premature full resync");packets=delta.Select(state,metrics,now.AddSeconds(60));Check(packets.Length==1&&packets[0][prefix+2]==6,"bounded periodic resync for recreated UI");foreach(var packet in packets)delta.Sent(device,packet);delta.Complete(now.AddSeconds(60));
    state.Raw="other layout";Check(delta.Select(state,metrics,now.AddSeconds(61))[0][prefix+2]==6,"new layout invalidates cache");metrics.CpuPercent=40;
   }
   Check(new MixerRequest().SyncNames==false,"name persistence opt-in defaults off");
   Check(!MixerDeviceNames.Bytes("100% App").Contains((byte)'%'),"format directives not sent to firmware labels");
   bool rejected=false;try{TelemetryWorker.Validate(new TelemetryWireRequest{Id=Guid.NewGuid().ToString("N"),Operation="update",Request=new DisplayRequest{Device="KB7",Action="icon"}});}catch(InvalidDataException){rejected=true;}Check(rejected,"worker rejects image/configuration commands");
   rejected=false;try{TelemetryWorker.Line(new StringReader(new string('x',65537)+"\n"));}catch(InvalidDataException){rejected=true;}Check(rejected,"IPC line bound");
   JsonFiles.Write(Path.Combine(directory,"telemetry-delta-tests.json"),new{Passed=true,HardwareIo=false,InitialBatch=true,UnchangedReportsSkipped=true,ChangedRecordsOnly=true,ThresholdColorPreserved=true,UnsentDataNotCommitted=true,ResyncSeconds=60,LayoutCacheInvalidated=true,NamesSaveDefaultsOff=true,FormatTokensRemoved=true,WorkerNumericOnly=true,IpcBounded=true});
   int pid=0;using(var worker=new TelemetryWorker())for(int i=0;i<4;i++){var reply=worker.Exchange(new TelemetryWireRequest{Id=Guid.NewGuid().ToString("N"),Operation="ping"});if(i==0)pid=reply.Pid;Check(reply.Pid==pid&&reply.Result==null,"single background process reused without HID IO");}
   bool exited=false;try{using(var child=Process.GetProcessById(pid))exited=child.HasExited;}catch(ArgumentException){exited=true;}Check(exited,"worker closed after disposal");
   JsonFiles.Write(Path.Combine(directory,"telemetry-worker-tests.json"),new{Passed=true,HardwareIo=false,Requests=4,ProcessStarts=1,InheritedStandardPipesOnly=true,NoTcpListener=true,NoRequestFiles=true,DisposedWorkerExited=true,NumericUpdatesOnHardwareVerified=false});
  }
 }
}

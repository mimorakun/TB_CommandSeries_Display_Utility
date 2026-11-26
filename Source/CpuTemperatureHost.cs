// Elevated temperature-only host: fixed SMN read, local outbound pipe only.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;
namespace DeviceDesk {
 internal static class CpuTemperatureHost {
  internal static int Run(string token,int ownerId,long ownerStart,string userSid){
   if(token.Length!=32||token.Any(c=>!Uri.IsHexDigit(c)))return 2;
   var security=new PipeSecurity();security.SetAccessRuleProtection(true,false);
   security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
   security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(userSid),PipeAccessRights.Read|PipeAccessRights.Synchronize,AccessControlType.Allow));
   foreach(var sid in new[]{WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinAdministratorsSid})security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(sid,null),PipeAccessRights.FullControl,AccessControlType.Allow));
   using(var owner=Process.GetProcessById(ownerId)){
    if(owner.StartTime.ToUniversalTime().Ticks!=ownerStart)return 2;
    using(var active=EventWaitHandle.OpenExisting("Local\\DeviceDeskCpuActive_"+token,EventWaitHandleRights.Synchronize))
    using(var stop=EventWaitHandle.OpenExisting("Local\\DeviceDeskCpuStop_"+token,EventWaitHandleRights.Synchronize))
    using(var pipe=new NamedPipeServerStream("DeviceDeskCpu_"+token,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,1024,1024,security)){
     var connection=pipe.BeginWaitForConnection(null,null);try{if(!connection.AsyncWaitHandle.WaitOne(30000))return 2;pipe.EndWaitForConnection(connection);}finally{connection.AsyncWaitHandle.Close();}
     using(var writer=new StreamWriter(pipe,new UTF8Encoding(false),1024)){writer.AutoFlush=true;using(var cpu=new DirectCpuTemperature())while(!stop.WaitOne(0)&&!owner.HasExited){
      if(!active.WaitOne(0)){stop.WaitOne(500);continue;}
      var sample=cpu.Read();sample.CapturedAt=DateTimeOffset.UtcNow.ToString("o");writer.WriteLine(new JavaScriptSerializer().Serialize(sample));stop.WaitOne(2000);
     }}
    }
   }
   return 0;
  }
 }
}

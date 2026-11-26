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
 internal sealed class CpuTemperatureBridgeStatus {public bool Enabled {get;set;}public bool Pending {get;set;}public string Status {get;set;}}
 internal static class CpuTemperatureBridge {
  static readonly object sync=new object();static Process helper;static NamedPipeClientStream pipe;static EventWaitHandle active,stop;static CpuTemperatureSample latest;static DateTime received;static string status="CPU温度の取得は停止中です。";static bool sampling,connected,pending;static DateTime prepared;
  [DllImport("kernel32.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint processId);
  internal static object Execute(MetricRequest q){if(q==null||!new[]{"enable","prepare","disable","status"}.Contains(q.Action))throw new InvalidDataException("CPU温度の操作が不正です。");if(q.Action=="disable")Shutdown();if(q.Action=="enable"||q.Action=="prepare")Enable(q.Action=="enable");lock(sync)return new CpuTemperatureBridgeStatus{Enabled=connected,Pending=pending,Status=status};}
  static void Enable(bool automatic){lock(sync){if(connected||pending&&DateTime.UtcNow-prepared<TimeSpan.FromMinutes(2))return;}Shutdown();string token=Guid.NewGuid().ToString("N");using(var self=Process.GetCurrentProcess()){
   var activeEvent=new EventWaitHandle(false,EventResetMode.ManualReset,"Local\\DeviceDeskCpuActive_"+token);var stopEvent=new EventWaitHandle(false,EventResetMode.ManualReset,"Local\\DeviceDeskCpuStop_"+token);
   string hostPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DeviceDesk-CPU-Host.exe");if(!File.Exists(hostPath)){activeEvent.Dispose();stopEvent.Dispose();throw new IOException("CPU温度補助のファイルがありません。更新版を展開し直してください。");}
   string context=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","cpu-host-request.json");Directory.CreateDirectory(Path.GetDirectoryName(context));JsonFiles.Write(context,new{Token=token,OwnerId=self.Id,OwnerStart=self.StartTime.ToUniversalTime().Ticks,UserSid=WindowsIdentity.GetCurrent().User.Value});
   Process child=null;string launchStatus="専用のCPU温度補助を直接開き、Windowsの管理者承認をしてください。";try{if(automatic)child=Process.Start(new ProcessStartInfo(hostPath){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden});}catch(System.ComponentModel.Win32Exception ex){launchStatus=ex.NativeErrorCode==1223?"管理者承認がキャンセルされました。CPU温度補助を直接開くと再試行できます。":"補助の自動起動ができません（"+ex.NativeErrorCode+"）。DeviceDesk-CPU-Host.exeを直接開いてください。";}
   lock(sync){helper=child;active=activeEvent;stop=stopEvent;pending=true;prepared=DateTime.UtcNow;status=launchStatus;if(sampling)active.Set();}

   new Thread(()=>Read(token,child)){IsBackground=true,Name="DeviceDesk temperature reader"}.Start();
  }}
  static void Read(string token,Process child){NamedPipeClientStream client=null;try{
   client=new NamedPipeClientStream(".","DeviceDeskCpu_"+token,PipeDirection.In,PipeOptions.Asynchronous,TokenImpersonationLevel.Anonymous);lock(sync){if(!pending)return;pipe=client;}client.Connect(120000);uint server;if(!GetNamedPipeServerProcessId(client.SafePipeHandle,out server)||child!=null&&server!=child.Id||!IsHost(server))throw new IOException("CPU温度の接続先を検証できません。");lock(sync){helper=Process.GetProcessById((int)server);connected=true;pending=false;}
   using(var reader=new StreamReader(client,new UTF8Encoding(false),false,1024)){string line;while((line=reader.ReadLine())!=null){if(line.Length>2048)throw new IOException("CPU温度の応答が大きすぎます。");var sample=new JavaScriptSerializer().Deserialize<CpuTemperatureSample>(line);if(sample==null||sample.Celsius.HasValue&&(double.IsNaN(sample.Celsius.Value)||sample.Celsius<=0||sample.Celsius>125||sample.Value!=(int)Math.Round(sample.Celsius.Value,MidpointRounding.AwayFromZero)))throw new IOException("CPU温度の応答が不正です。");lock(sync){if(!connected)return;latest=sample;received=DateTime.UtcNow;status=sample.Status;}}}
  }catch(Exception ex){lock(sync)if(pipe==client)status="CPU温度の補助機能との接続が終了しました。"+ex.Message;}finally{if(client!=null)client.Dispose();lock(sync)if(pipe==client){pipe=null;latest=null;connected=false;pending=false;}}}
  [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder name,ref uint size);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
  static bool IsHost(uint id){IntPtr process=OpenProcess(0x1000,false,id);if(process==IntPtr.Zero)return false;try{var name=new StringBuilder(32768);uint size=32768;return QueryFullProcessImageName(process,0,name,ref size)&&string.Equals(Path.GetFullPath(name.ToString()),Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DeviceDesk-CPU-Host.exe"),StringComparison.OrdinalIgnoreCase);}finally{CloseHandle(process);}}
  internal static void SetSampling(bool enabled){lock(sync){sampling=enabled;if(active!=null){if(enabled)active.Set();else active.Reset();}}}
  internal static CpuTemperatureSample Current {get{lock(sync){if(!sampling)return new CpuTemperatureSample{Status="CPU温度の計測は待機中です。"};if(latest!=null&&DateTime.UtcNow-received<TimeSpan.FromSeconds(7))return latest;return new CpuTemperatureSample{Status=status};}}}
  internal static void Shutdown(){lock(sync){if(stop!=null)stop.Set();if(active!=null)active.Reset();if(pipe!=null){pipe.Dispose();pipe=null;}if(active!=null){active.Dispose();active=null;}if(stop!=null){stop.Dispose();stop=null;}if(helper!=null){helper.Dispose();helper=null;}connected=false;pending=false;latest=null;status="CPU温度の取得は停止中です。";}}
 }
}

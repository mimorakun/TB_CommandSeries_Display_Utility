using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DeviceDesk {
 public sealed class MetricRequest {public string Action {get;set;}}
 public sealed class MetricSnapshot {public bool Running {get;set;}public double? CpuPercent {get;set;}public int? RamPercent {get;set;}public int? GpuPercent {get;set;}public int? GpuTemperature {get;set;}public int? CpuTemperature {get;set;}public string CpuTemperatureSource {get;set;}public string CpuTemperatureStatus {get;set;}public string Source {get;set;}public string Error {get;set;}public string CapturedAt {get;set;}public long ReadMilliseconds {get;set;}}
 internal static class HostMetrics {
  [StructLayout(LayoutKind.Sequential)]struct Memory {public uint Length,Load;public ulong Total,Available,TotalPage,AvailablePage,TotalVirtual,AvailableVirtual,Extended;}
  [DllImport("kernel32.dll")][return:MarshalAs(UnmanagedType.Bool)]static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
  [DllImport("kernel32.dll")][return:MarshalAs(UnmanagedType.Bool)]static extern bool GlobalMemoryStatusEx(ref Memory memory);
  static readonly object sync=new object();static readonly AutoResetEvent wake=new AutoResetEvent(false);static Thread thread;static bool stopping,device;static DateTime lease;static MetricSnapshot latest=new MetricSnapshot();
  internal static object Execute(MetricRequest q){if(q==null || !new[]{"start","status","stop"}.Contains(q.Action))throw new InvalidDataException("監視の指定が不正です。");if(q.Action=="stop"){lock(sync)lease=DateTime.MinValue;}else Ensure(true);lock(sync)return latest;}
  internal static void Ensure(bool browserLease){lock(sync){if(browserLease)lease=DateTime.UtcNow.AddSeconds(10);if(thread==null||!thread.IsAlive){stopping=false;thread=new Thread(Loop){IsBackground=true,Name="DeviceDesk measurements"};thread.Start();}}wake.Set();}
  internal static void DeviceActive(bool enabled){lock(sync)device=enabled;if(enabled)Ensure(false);else wake.Set();}
  internal static MetricSnapshot Current {get{lock(sync)return latest;}}
  internal static void Shutdown(){Thread t;lock(sync){stopping=true;t=thread;}wake.Set();if(t!=null)t.Join(2500);}
  static void Loop(){ulong priorIdle=0,priorTotal=0;using(var gpu=new GpuWorker())try{while(true){bool running;lock(sync){if(stopping)return;running=device||DateTime.UtcNow<lease;}if(!running){gpu.Close();lock(sync){latest=new MetricSnapshot{Running=false};thread=null;}return;}
   CpuTemperatureBridge.SetSampling(true);var timer=Stopwatch.StartNew();var sample=new MetricSnapshot{Running=true,CapturedAt=DateTimeOffset.Now.ToString("o"),Source="Windows / AMD ADL shared memory"};
   ulong idle,kernel,user;if(GetSystemTimes(out idle,out kernel,out user)){ulong total=kernel+user;if(priorTotal>0 && total>priorTotal && idle>=priorIdle)sample.CpuPercent=Math.Round(Math.Max(0,Math.Min(100,100.0*(1.0-(idle-priorIdle)/(double)(total-priorTotal)))),1);priorIdle=idle;priorTotal=total;}
   var memory=new Memory{Length=(uint)Marshal.SizeOf(typeof(Memory))};if(GlobalMemoryStatusEx(ref memory))sample.RamPercent=(int)memory.Load;
   var g=gpu.Read();sample.GpuPercent=g.GpuPercent;sample.GpuTemperature=g.GpuTemperature;var cpu=CpuTemperatureBridge.Current;sample.CpuTemperature=cpu.Value;sample.CpuTemperatureSource=cpu.Source;sample.CpuTemperatureStatus=cpu.Status;sample.Error=g.Error;if(!string.IsNullOrEmpty(g.Source))sample.Source="Windows / "+g.Source;if(!g.GpuPercent.HasValue&&!g.GpuTemperature.HasValue)sample.Source="Windows";sample.ReadMilliseconds=timer.ElapsedMilliseconds;lock(sync)latest=sample;
   // Requests renew a lease without increasing the sampling frequency.
   var until=DateTime.UtcNow.AddMilliseconds(2000);while(DateTime.UtcNow<until){wake.WaitOne(Math.Max(1,(int)(until-DateTime.UtcNow).TotalMilliseconds));lock(sync)if(stopping)return;}
  }}finally{CpuTemperatureBridge.SetSampling(false);lock(sync){thread=null;latest.Running=false;}}}
  sealed class GpuWorker : IDisposable {
   Process process;DateTime retryAfter;
   internal MetricSnapshot Read(){if(DateTime.UtcNow<retryAfter)return new MetricSnapshot{Error="計測処理は一時停止しています。"};try{
    if(process==null||process.HasExited){Close();process=Process.Start(new ProcessStartInfo(HostProcess.ExecutablePath,"--gpu-metrics-worker"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=new System.Text.UTF8Encoding(false)});}
    byte[] request=System.Text.Encoding.UTF8.GetBytes("read\n");process.StandardInput.BaseStream.Write(request,0,request.Length);process.StandardInput.BaseStream.Flush();Task<string> pending=process.StandardOutput.ReadLineAsync();if(!pending.Wait(1500)||pending.Result==null)throw new TimeoutException("GPU情報取得を時間制限で停止しました。");return new JavaScriptSerializer().Deserialize<MetricSnapshot>(pending.Result);
   }catch(Exception){Close();retryAfter=DateTime.UtcNow.AddSeconds(30);return new MetricSnapshot{Error="計測情報を取得できません。"};}}
   internal void Close(){if(process!=null){try{if(!process.HasExited){process.StandardInput.Close();if(!process.WaitForExit(500)){process.Kill();process.WaitForExit(500);}}}catch(InvalidOperationException){}finally{process.Dispose();process=null;}}}
   public void Dispose(){Close();}
  }
 }
 internal sealed class AmdGpuMetrics : IDisposable {
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate IntPtr Alloc(int bytes);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Create(Alloc allocate,int connected,out IntPtr context);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Destroy(IntPtr context);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Count(IntPtr context,out int count);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Info(IntPtr context,IntPtr info,int size);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Support(IntPtr context,int adapter,out int supported,int option);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Start(IntPtr context,int adapter,int rate,int count,int[] sensors,ref uint device,out IntPtr shared,int option);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Read(IntPtr context,int adapter,int count,int[] sensors,ref IntPtr shared,IntPtr output);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Query(IntPtr context,int adapter,IntPtr output);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Stop(IntPtr context,int adapter,ref uint device);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibraryEx(string path,IntPtr file,uint flags);
  [DllImport("kernel32.dll",CharSet=CharSet.Ansi)]static extern IntPtr GetProcAddress(IntPtr module,string name);
  [DllImport("kernel32.dll")]static extern bool FreeLibrary(IntPtr module);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int DeviceCreate(IntPtr context,int adapter,out uint device);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int DeviceDestroy(IntPtr context,uint device);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int SensorList(IntPtr context,int adapter,out int count,out IntPtr values);
  DeviceDestroy destroyDevice;Query query;DateTime fallbackDue=DateTime.MinValue;MetricSnapshot fallback;
  IntPtr library,context,shared,output;uint device;int adapter;bool started;Alloc allocate;Destroy destroy;Read read;Stop stop;readonly List<IntPtr> allocations=new List<IntPtr>();int[] sensors={8,19};
  T Function<T>(string name)where T:class {IntPtr fn=GetProcAddress(library,name);if(fn==IntPtr.Zero)throw new IOException("AMD監視APIがありません: "+name);return Marshal.GetDelegateForFunctionPointer(fn,typeof(T)) as T;}
  internal AmdGpuMetrics(){try{
   string path=null;using(var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")){if(root!=null)foreach(string n in root.GetSubKeyNames().Where(n=>n.Length==4&&n.All(char.IsDigit))){using(var key=root.OpenSubKey(n)){string[] drivers=key.GetValue("UserModeDriverName") as string[];if(drivers==null)continue;foreach(string driver in drivers){string candidate=Path.Combine(Path.GetDirectoryName(driver),"atiadlxx.dll");if(candidate.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"System32","DriverStore"),StringComparison.OrdinalIgnoreCase)&&File.Exists(candidate)){path=candidate;break;}}}if(path!=null)break;}}
   if(path==null)throw new IOException("対応するAMDドライバーが見つかりません。");library=LoadLibraryEx(path,IntPtr.Zero,0x1100);if(library==IntPtr.Zero)throw new IOException("AMD監視ライブラリを開けません。");
   IntPtr queryAddress=GetProcAddress(library,"ADL2_New_QueryPMLogData_Get");if(queryAddress!=IntPtr.Zero)query=(Query)Marshal.GetDelegateForFunctionPointer(queryAddress,typeof(Query));
   allocate=n=>{IntPtr p=Marshal.AllocHGlobal(n);allocations.Add(p);return p;};destroy=Function<Destroy>("ADL2_Main_Control_Destroy");
   if(Function<Create>("ADL2_Main_Control_Create")(allocate,1,out context)!=0)throw new IOException("AMD監視を初期化できません。");
   int count;if(Function<Count>("ADL2_Adapter_NumberOfAdapters_Get")(context,out count)!=0 || count<1 || count>32)throw new IOException("GPU一覧を取得できません。");
   IntPtr info=Marshal.AllocHGlobal(count*1572);try{byte[] blank=new byte[count*1572];Marshal.Copy(blank,0,info,blank.Length);for(int i=0;i<count;i++)Marshal.WriteInt32(info,i*1572,1572);if(Function<Info>("ADL2_Adapter_AdapterInfo_Get")(context,info,count*1572)!=0)throw new IOException("GPU情報を取得できません。");
    var support=Function<Support>("ADL2_Overdrive8_PMLog_ShareMemory_Support");var start=Function<Start>("ADL2_Overdrive8_PMLog_ShareMemory_Start");read=Function<Read>("ADL2_Overdrive8_PMLog_ShareMemory_Read");stop=Function<Stop>("ADL2_Overdrive8_PMLog_ShareMemory_Stop");
    var createDevice=Function<DeviceCreate>("ADL2_Device_PMLog_Device_Create");destroyDevice=Function<DeviceDestroy>("ADL2_Device_PMLog_Device_Destroy");
    for(int i=0;i<count;i++){int a=Marshal.ReadInt32(info,i*1572+4),supported;if(support(context,a,out supported,0)!=0||supported==0)continue;int sensorCount;IntPtr sensorPtr;if(Function<SensorList>("ADL2_Overdrive8_PMLogSenorType_Support_Get")(context,a,out sensorCount,out sensorPtr)==0 && sensorCount>0&&sensorCount<256){int[] supportedTypes=new int[sensorCount];Marshal.Copy(sensorPtr,supportedTypes,0,sensorCount);sensors=new[]{8,19}.Where(supportedTypes.Contains).ToArray();}if(sensors.Length==0)continue;if(createDevice(context,a,out device)!=0)continue;int code=start(context,a,2000,sensors.Length,sensors,ref device,out shared,0);if(code==0){adapter=a;started=true;break;}destroyDevice(context,device);device=0;}
   }finally{Marshal.FreeHGlobal(info);}if(!started)throw new IOException("GPUの共有メモリ監視を開始できません。");output=Marshal.AllocHGlobal(2052);
  }catch{Dispose();throw;}}
  internal MetricSnapshot Sample(){byte[] blank=new byte[2052];Marshal.Copy(blank,0,output,blank.Length);Marshal.WriteInt32(output,2052);int code=read(context,adapter,sensors.Length,sensors,ref shared,output);var s=ParseValues(output);s.Source="AMD ADL shared memory";if(code!=0||!s.GpuPercent.HasValue||!s.GpuTemperature.HasValue){if(query!=null&&DateTime.UtcNow>=fallbackDue){fallbackDue=DateTime.UtcNow.AddSeconds(5);Marshal.Copy(blank,0,output,blank.Length);Marshal.WriteInt32(output,2052);fallback=query(context,adapter,output)==0?ParseValues(output):null;}if(fallback!=null){if(!s.GpuPercent.HasValue)s.GpuPercent=fallback.GpuPercent;if(!s.GpuTemperature.HasValue)s.GpuTemperature=fallback.GpuTemperature;if(fallback.GpuPercent.HasValue||fallback.GpuTemperature.HasValue)s.Source="AMD ADL compatibility (5s)";}}if(!s.GpuPercent.HasValue&&!s.GpuTemperature.HasValue)s.Error="GPUセンサーから有効な使用率・温度を取得できません。";return s;}
  internal static void Tests(string directory){IntPtr buffer=Marshal.AllocHGlobal(2052);try{
   Marshal.Copy(new byte[2052],0,buffer,2052);var empty=ParseValues(buffer);if(empty.GpuPercent.HasValue||empty.GpuTemperature.HasValue)throw new IOException("Unsupported GPU sensors became zero");
   Marshal.WriteInt32(buffer,4+8*8,1);Marshal.WriteInt32(buffer,8+8*8,38);Marshal.WriteInt32(buffer,4+19*8,1);Marshal.WriteInt32(buffer,8+19*8,0);var valid=ParseValues(buffer);if(valid.GpuTemperature!=38||valid.GpuPercent!=0)throw new IOException("GPU sensor offsets or idle usage incorrect");
   Marshal.WriteInt32(buffer,8+8*8,151);Marshal.WriteInt32(buffer,8+19*8,101);var invalid=ParseValues(buffer);if(invalid.GpuTemperature.HasValue||invalid.GpuPercent.HasValue)throw new IOException("Invalid GPU readings accepted");
   JsonFiles.Write(Path.Combine(directory,"gpu-sensor-tests.json"),new{Passed=true,HardwareIo=false,UnsupportedSensorsRemainMissing=true,ZeroUsageValid=true,SensorOffsetsVerified=true,InvalidRangesRejected=true});
  }finally{Marshal.FreeHGlobal(buffer);}}
  internal static MetricSnapshot ParseValues(IntPtr buffer){var s=new MetricSnapshot();foreach(int type in new[]{8,19}){int supported=Marshal.ReadInt32(buffer,4+type*8),value=Marshal.ReadInt32(buffer,8+type*8);if(supported!=1)continue;if(type==8&&value>=0&&value<=150)s.GpuTemperature=value;if(type==19&&value>=0&&value<=100)s.GpuPercent=value;}return s;}
  public void Dispose(){if(started&&stop!=null){stop(context,adapter,ref device);started=false;if(destroyDevice!=null)destroyDevice(context,device);device=0;}if(output!=IntPtr.Zero){Marshal.FreeHGlobal(output);output=IntPtr.Zero;}if(context!=IntPtr.Zero&&destroy!=null){destroy(context);context=IntPtr.Zero;}foreach(var p in allocations)Marshal.FreeHGlobal(p);allocations.Clear();if(library!=IntPtr.Zero){FreeLibrary(library);library=IntPtr.Zero;}}
  internal static int Worker(){Console.SetIn(new StreamReader(Console.OpenStandardInput(),new System.Text.UTF8Encoding(false)));Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)){AutoFlush=true});AmdGpuMetrics metrics=null;try{string command;while((command=Console.ReadLine())!=null){var result=new MetricSnapshot();if(command!="read")result.Error="計測要求が不正です。";else{try{if(metrics==null)metrics=new AmdGpuMetrics();result=metrics.Sample();}catch(Exception ex){result.Error=ex.Message;}}Console.WriteLine(new JavaScriptSerializer().Serialize(result));Console.Out.Flush();}}finally{if(metrics!=null)metrics.Dispose();}return 0;}

 }
}

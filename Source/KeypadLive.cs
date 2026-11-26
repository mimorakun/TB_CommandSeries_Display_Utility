// KP7 direct lighting framing adapted from OpenRGB, Joe Peterson, GPL-2.0-or-later.
// Uses volatile output reports only; never writes the stored lighting record.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DeviceDesk {
 public sealed class KeypadLiveRequest {public string Action {get;set;}public int[] Colors {get;set;}public int Brightness {get;set;}public string Effect {get;set;}public int Speed {get;set;}}
 internal static class KeypadLive {
  static readonly object sync=new object();static Thread worker;static volatile bool stop;static KeypadLiveRequest look;static string error;static bool active;static readonly ManualResetEvent started=new ManualResetEvent(false);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint sharing,IntPtr security,uint mode,uint flags,IntPtr template);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool CancelIoEx(SafeFileHandle handle,IntPtr operation);
  [DllImport("hid.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool HidD_SetFeature(SafeFileHandle handle,byte[] data,uint length);
  internal static object Status(){lock(sync)return new{Active=active,Error=error,Effect=look==null?null:look.Effect};}
  internal static object Execute(KeypadLiveRequest request) {
   if(request==null)throw new InvalidDataException("KP7照明の操作指定がありません。");
   if(request.Action=="status")return Status();
   if(request.Action=="stop"){Stop();return Status();}
   if(request.Action!="start" || request.Colors==null || request.Colors.Length!=33 || request.Colors.Any(c=>c<0||c>0xffffff) || request.Brightness<0 || request.Brightness>100 || request.Speed<1 || request.Speed>10 || !new[]{"static","breath","wave"}.Contains(request.Effect))throw new InvalidDataException("KP7照明の指定が不正です。");
   if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0 || Process.GetProcessesByName("OpenRGB").Length>0)throw new IOException("Swarm IIとOpenRGBを終了してから照明を開始してください。");
   lock(sync){if(worker!=null&&worker.IsAlive){if(!active)throw new IOException("KP7照明を停止してから再開してください。");look=request;return Status();}stop=false;error=null;active=false;look=request;started.Reset();worker=new Thread(Loop){IsBackground=true,Name="KP7 lighting"};worker.Start();}
   if(!started.WaitOne(3500)) {stop=true;throw new TimeoutException("KP7照明の開始確認がタイムアウトしました。");}
   lock(sync){if(!active)throw new IOException(error??"KP7照明を開始できません。");return Status();}
  }
  internal static void Stop(){Thread thread;lock(sync){stop=true;thread=worker;}if(thread!=null && !thread.Join(3000))throw new TimeoutException("KP7照明を停止中です。数秒後に状態を確認してください。");}
  internal static byte[][] Frames(int[] colors,int brightness) {
   if(colors==null||colors.Length!=33||colors.Any(c=>c<0||c>0xffffff)||brightness<0||brightness>100)throw new InvalidDataException("KP7照明フレームの値が不正です。");
   var data=new byte[99];for(int i=0;i<33;i++){data[3*i]=(byte)(((colors[i]>>16)&255)*brightness/100);data[3*i+1]=(byte)(((colors[i]>>8)&255)*brightness/100);data[3*i+2]=(byte)((colors[i]&255)*brightness/100);}
   var a=new byte[64];var b=new byte[64];a[0]=b[0]=0xef;b[1]=1;Array.Copy(data,0,a,2,62);Array.Copy(data,62,b,2,37);return new[]{a,b};
  }
  static void Write(FileStream stream,SafeFileHandle handle,byte[] packet) {
   IAsyncResult task=stream.BeginWrite(packet,0,packet.Length,null,null);try{if(!task.AsyncWaitHandle.WaitOne(500)){CancelIoEx(handle,IntPtr.Zero);try{stream.EndWrite(task);}catch(IOException){}catch(OperationCanceledException){}throw new TimeoutException("KP7の照明送信がタイムアウトしました。");}stream.EndWrite(task);}finally{task.AsyncWaitHandle.Close();}
  }
  static void Loop() {
   SafeFileHandle handle=null;FileStream stream=null;Mutex gate=null;bool own=false,activated=false;
   try {
    var scan=HidInventory.Scan();var targets=scan.Endpoints.Where(e=>e.Device=="KP7"&&e.ProductId=="503A"&&e.UsagePage=="FF10"&&e.Usage=="0001"&&e.OutputBytes==64&&e.FeatureBytes==1044).ToList();if(targets.Count!=1)throw new IOException("KP7の照明接続口を1つに絞れません。");var target=targets[0];
    gate=new Mutex(false,"Local\\DeviceDesk.Keyboard."+target.EndpointId);try{own=gate.WaitOne(0);}catch(AbandonedMutexException){own=true;}if(!own)throw new IOException("KP7は別の設定処理で使用中です。");
    handle=CreateFile(target.DevicePath,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);if(handle.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error(),"KP7の照明口を開けません。");
    stream=new FileStream(handle,FileAccess.ReadWrite,64,true);activated=true;if(!HidD_SetFeature(handle,new byte[]{14,0,1,0,0},5))throw new Win32Exception(Marshal.GetLastWin32Error(),"KP7の照明制御を開始できません。");
    var timer=Stopwatch.StartNew();bool first=true;
    while(!stop) {
     KeypadLiveRequest q;lock(sync)q=look;int[] colors=(int[])q.Colors.Clone();int brightness=q.Brightness;
     double phase=timer.Elapsed.TotalSeconds*(q.Speed/10.0+0.1);
     if(q.Effect=="breath")brightness=(int)(brightness*(0.15+0.85*(Math.Sin(phase*Math.PI)+1)/2));
     if(q.Effect=="wave")for(int i=0;i<33;i++){double factor=0.15+0.85*(Math.Sin(phase*Math.PI-i*0.35)+1)/2;int c=colors[i];colors[i]=(int)(((c>>16)&255)*factor)<<16|(int)(((c>>8)&255)*factor)<<8|(int)((c&255)*factor);}
     foreach(byte[] frame in Frames(colors,brightness))Write(stream,handle,frame);
     if(first){lock(sync)active=true;first=false;started.Set();}Thread.Sleep(50);
    }
   }catch(Exception ex){lock(sync)error=ex.Message;}
   finally {
    if(activated && handle!=null && !handle.IsInvalid)try{if(!HidD_SetFeature(handle,new byte[]{14,0,0,0,0},5))throw new IOException("KP7の本体照明への復帰送信を確認できません。");}catch(Exception ex){lock(sync)error=ex.Message;}
    if(stream!=null)stream.Dispose();else if(handle!=null)handle.Dispose();if(own)gate.ReleaseMutex();if(gate!=null)gate.Dispose();lock(sync)active=false;started.Set();
   }
  }
 }
}

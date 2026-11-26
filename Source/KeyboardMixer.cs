using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DeviceDesk {
 internal sealed class MixerRequest {public string Action {get;set;}public string EndpointId {get;set;}public string[] Apps {get;set;}public bool SyncNames {get;set;}public bool Apply {get;set;}public bool Master {get;set;}}
 internal sealed class KeyboardMixerState {
  public bool NamesSynced {get;set;}public string NameError {get;set;}public bool Active {get;set;}public bool Applying {get;set;}public bool MasterEnabled {get;set;}public string LastIgnored {get;set;}public string Error {get;set;}
  public string LastTouch {get;set;}public string LastAction {get;set;}public int Touches {get;set;}public int Applied {get;set;}
  public MixerSnapshot Audio {get;set;}public string[] Apps {get;set;}
 }
 internal sealed class MixerTouch {internal int Channel;internal int? Volume;internal bool? Muted;}
 internal static class MixerCodec {
  // COMMAND_KB7: 2f3d00 -> 2eeed0 / 2efe90. Mixer page is zero, separate from custom tiles.
  internal static MixerTouch Decode(byte[] bytes){
   if(bytes==null||bytes.Length!=12&&bytes.Length!=8||bytes[0]!=0x33||bytes[1]!=0||bytes[5]>6)return null;
   if(bytes[6]==3&&bytes[7]<=100)return new MixerTouch{Channel=bytes[5],Volume=bytes[7]};
   if(bytes[6]==4&&bytes[7]<=1)return new MixerTouch{Channel=bytes[5],Muted=bytes[7]==0};
   return null;
  }
  internal static string Target(int channel,string[] apps,bool masterEnabled){if(apps==null||apps.Length!=6||channel<0||channel>6)throw new InvalidDataException("ミキサーの対象が不正です。");return channel==0?(masterEnabled?"master":null):apps[channel-1];}
  // Original A3/0D and A3/0E frames. Only transient controls, never image/configuration writes.
  internal static byte[][] Frames(MixerSnapshot audio,string[] apps){
   if(audio==null||audio.Master==null||apps==null||apps.Length!=6)throw new InvalidDataException("ミキサーの状態が不正です。");
   var result=new List<byte[]>();var master=audio.Master;
   if(master.Volume<0||master.Volume>100)throw new InvalidDataException("音量の範囲が不正です。");
   var b=new byte[64];b[0]=0xa3;b[2]=1;b[5]=13;b[6]=(byte)master.Volume;b[8]=(byte)(master.Muted?0:1);b[10]=(byte)master.Volume;result.Add(b);
   for(int group=0;group<3;group++){
    var pair=Enumerable.Range(group*2,2).Select(i=>audio.Apps.FirstOrDefault(x=>x.Id==apps[i])).ToArray();
    if(pair.All(x=>x==null))continue;
    b=new byte[64];b[0]=0xa3;b[2]=1;b[4]=(byte)(3+group*3);b[5]=14;
    for(int i=0;i<2;i++){int value=pair[i]==null?0:pair[i].Volume;if(value<0||value>100)throw new InvalidDataException("音量の範囲が不正です。");b[7+3*i]=(byte)value;b[8+3*i]=(byte)value;}result.Add(b);
   }
   return result.ToArray();
  }
 }
 internal sealed class KeyboardMixer : IDisposable {
  sealed class Pipe {internal SafeFileHandle Handle;internal Thread Thread;internal Endpoint Endpoint;}
  sealed class RunState {
   internal CancellationTokenSource Cancel=new CancellationTokenSource();internal AutoResetEvent Wake=new AutoResetEvent(false);
   internal ConcurrentQueue<MixerTouch> Queue=new ConcurrentQueue<MixerTouch>();internal List<Pipe> Pipes=new List<Pipe>();
   internal Thread Worker;internal Endpoint Output,Control;internal IDisposable Presence;internal string AudioEndpoint;internal string[] Apps;internal bool Applying,Master,SyncNames;
  }
  readonly object sync=new object();readonly SemaphoreSlim operation;RunState current;
  KeyboardMixerState state=new KeyboardMixerState{Apps=new string[6]};
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint sharing,IntPtr security,uint mode,uint flags,IntPtr template);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool CancelIoEx(SafeFileHandle handle,IntPtr overlapped);
  internal KeyboardMixer(SemaphoreSlim gate){operation=gate;}
  static void CheckSwarm(){if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0)throw new IOException("Swarm IIを終了してからミキサーを開始してください。");}
  internal KeyboardMixerState Execute(MixerRequest q){
   if(q==null||!new[]{"read","status","start","stop"}.Contains(q.Action))throw new InvalidDataException("ミキサーの操作が不正です。");
   if(q.Action=="stop")Stop();
   if(q.Action=="read"){var audio=WindowsMixer.Read();lock(sync)state.Audio=audio;}
   if(q.Action=="start")Start(q);
   lock(sync)return new KeyboardMixerState{NamesSynced=state.NamesSynced,NameError=state.NameError,Active=state.Active,Applying=state.Applying,MasterEnabled=state.MasterEnabled,LastIgnored=state.LastIgnored,Audio=state.Audio,Apps=(string[])state.Apps.Clone(),Error=state.Error,LastTouch=state.LastTouch,LastAction=state.LastAction,Touches=state.Touches,Applied=state.Applied};
  }
  void Start(MixerRequest q){
   bool stale;lock(sync)stale=current!=null&&!state.Active;if(stale)Stop();
   lock(sync)if(current!=null)throw new IOException("いったんミキサーを停止してから設定してください。");
   CheckSwarm();var audio=WindowsMixer.Read();var apps=q.Apps??new string[6];
   if(apps.Length!=6||apps.Where(x=>!string.IsNullOrEmpty(x)).Distinct().Count()!=apps.Count(x=>!string.IsNullOrEmpty(x)))throw new InvalidDataException("アプリは6枠以内で重複なく選んでください。");
   if(q.Apply&&!q.Master&&apps.All(string.IsNullOrEmpty))throw new InvalidDataException("対象アプリか「全体音量も操作する」を選んでください。");
   if(audio.EndpointId!=q.EndpointId||apps.Any(x=>!string.IsNullOrEmpty(x)&&!audio.Apps.Any(a=>a.Id==x)))throw new IOException("出力先かアプリが変わりました。一覧を読み直してください。");
   var scan=HidInventory.Scan();var inputs=scan.Endpoints.Where(e=>e.Device=="KB7"&&(e.UsagePage=="FF01"&&e.InputBytes==8||e.UsagePage=="FF02"&&e.InputBytes==12)).ToArray();
   if(inputs.Length!=2)throw new IOException("KB7のミキサー通知口を確認できません。KB7を1台接続してください。");
   var output=scan.Endpoints.Single(e=>e.Device=="KB7"&&e.UsagePage=="FF00"&&e.OutputBytes==65&&e.InputBytes==65);
   var control=scan.Endpoints.Single(e=>e.Device=="KB7"&&e.UsagePage=="FF03"&&e.FeatureBytes==1044);
   var run=new RunState{Control=control,AudioEndpoint=audio.EndpointId,Apps=(string[])apps.Clone(),Applying=q.Apply,Master=q.Master,SyncNames=q.SyncNames,Output=output};
   try{foreach(var e in inputs){var h=CreateFile(e.DevicePath,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);if(h.IsInvalid){h.Dispose();throw new IOException("KB7の通知を受信できません。");}run.Pipes.Add(new Pipe{Handle=h,Endpoint=e});}run.Presence=KB7HostPresence.Acquire(control);}
   catch{DisablePresence(run);foreach(var p in run.Pipes)p.Handle.Dispose();run.Wake.Dispose();run.Cancel.Dispose();throw;}
   lock(sync){current=run;state=new KeyboardMixerState{Active=true,Applying=q.Apply,MasterEnabled=q.Master,Audio=audio,Apps=(string[])apps.Clone()};}
   foreach(var item in run.Pipes){var pipe=item;pipe.Thread=new Thread(()=>ReadPipe(run,pipe)){IsBackground=true,Name="DeviceDesk mixer input"};pipe.Thread.Start();}
   run.Worker=new Thread(()=>Loop(run)){IsBackground=true,Name="DeviceDesk mixer"};run.Worker.SetApartmentState(ApartmentState.MTA);run.Worker.Start();
  }
  void Fail(RunState run,string error){run.Cancel.Cancel();run.Wake.Set();lock(sync)if(current==run){state.Active=false;state.Error=error;}}
  void ReadPipe(RunState run,Pipe pipe){
   try{using(var stream=new FileStream(pipe.Handle,FileAccess.ReadWrite,pipe.Endpoint.InputBytes.Value,true)){
    while(!run.Cancel.IsCancellationRequested){var b=new byte[pipe.Endpoint.InputBytes.Value];IAsyncResult pending=stream.BeginRead(b,0,b.Length,null,null);
     try{if(!pending.AsyncWaitHandle.WaitOne(500)){CancelIoEx(pipe.Handle,IntPtr.Zero);try{stream.EndRead(pending);}catch(IOException){}catch(OperationCanceledException){}continue;}
      int n=stream.EndRead(pending);if(n==0)throw new IOException("KB7が切断されました。");if(n!=b.Length)continue;var touch=MixerCodec.Decode(b);if(touch==null)continue;
      lock(sync)if(current==run){state.Touches++;state.LastTouch=(touch.Channel==0?"全体":"アプリ"+touch.Channel)+"："+(touch.Volume.HasValue?touch.Volume+"%":touch.Muted.Value?"ミュート":"ミュート解除");}
      if(run.Queue.Count<64){run.Queue.Enqueue(touch);run.Wake.Set();}
     }finally{pending.AsyncWaitHandle.Close();}
    }
   }}catch(Exception ex){if(!run.Cancel.IsCancellationRequested)Fail(run,ex.Message);}finally{pipe.Handle.Dispose();}
  }
  void Loop(RunState run){
   var labels=new MixerLabelSync();string lastFrames=null;DateTime next=DateTime.MinValue;var pending=new Dictionary<int,MixerTouch>();
   try{while(!run.Cancel.IsCancellationRequested){run.Wake.WaitOne(100);MixerTouch touch;while(run.Queue.TryDequeue(out touch)){
     MixerTouch previous;if(pending.TryGetValue(touch.Channel,out previous)){if(touch.Volume.HasValue)previous.Volume=touch.Volume;if(touch.Muted.HasValue)previous.Muted=touch.Muted;}else pending[touch.Channel]=touch;
    }
    if(DateTime.UtcNow<next&&pending.Count==0)continue;if(!operation.Wait(0))continue;
    try{
     CheckSwarm();var audio=WindowsMixer.Read();if(audio.EndpointId!=run.AudioEndpoint)throw new IOException("Windowsの出力先が変わったためミキサーを停止しました。");if(run.Apps.Any(x=>!string.IsNullOrEmpty(x)&&!audio.Apps.Any(a=>a.Id==x)))throw new IOException("割り当てたアプリが終了したため停止しました。一覧を読み直してください。");
     foreach(var e in pending.Values){string id=MixerCodec.Target(e.Channel,run.Apps,run.Master);if(string.IsNullOrEmpty(id)){lock(sync)if(current==run)state.LastIgnored=(e.Channel==0?"全体音量":"アプリ"+e.Channel)+"は対象外のため変更しません。";continue;}
      if(id!="master"&&!audio.Apps.Any(x=>x.Id==id))throw new IOException("割り当てたアプリが終了しました。一覧を読み直して開始してください。");
      if(!run.Applying)continue;if(run.Cancel.IsCancellationRequested)return;
      audio=WindowsMixer.Set(run.AudioEndpoint,id,e.Volume,e.Muted);lock(sync)if(current==run){state.Applied++;state.LastAction=DateTime.Now.ToString("HH:mm:ss")+" "+(e.Channel==0?"全体":"アプリ"+e.Channel)+"へ反映";}
     }
     pending.Clear();lock(sync)if(current==run)state.Audio=audio;
     // Confirm this is still the same physical connection before sending display-only updates.
     if(run.Pipes.Any(x=>x.Handle.IsClosed||x.Handle.IsInvalid))throw new IOException("KB7の接続が変わったため停止しました。");
     bool namesChanged=run.SyncNames&&labels.Update(audio,run.Apps,packet=>{run.Cancel.Token.ThrowIfCancellationRequested();using(var control=new KeyboardSession(run.Control))control.WriteMixerLabels(packet);});
     lock(sync)if(current==run){state.NamesSynced=labels.Synced;state.NameError=labels.Error;}
     var frames=MixerCodec.Frames(audio,run.Apps);string signature=string.Join("|",frames.Select(Convert.ToBase64String));
     if(namesChanged||signature!=lastFrames||DateTime.UtcNow>=next){using(var stream=new KeyboardStream(run.Output))foreach(var frame in frames){if(run.Cancel.IsCancellationRequested)return;stream.Send(frame);}lastFrames=signature;}
     next=DateTime.UtcNow.AddSeconds(2);
    }finally{operation.Release();}
   }}catch(Exception ex){if(!run.Cancel.IsCancellationRequested)Fail(run,ex.Message);}
   finally{DisablePresence(run);run.Cancel.Cancel();foreach(var pipe in run.Pipes)try{CancelIoEx(pipe.Handle,IntPtr.Zero);}catch(ObjectDisposedException){}lock(sync)if(current==run)state.Active=false;}
  }
  void DisablePresence(RunState run){var lease=Interlocked.Exchange(ref run.Presence,null);if(lease!=null)try{lease.Dispose();}catch(Exception){}}
  void Stop(){RunState run;lock(sync){run=current;if(run==null)return;current=null;state.Active=false;state.Applying=false;}
   run.Cancel.Cancel();run.Wake.Set();foreach(var p in run.Pipes)try{CancelIoEx(p.Handle,IntPtr.Zero);}catch(ObjectDisposedException){}
   bool joined=run.Worker==null||run.Worker.Join(2500);foreach(var p in run.Pipes)if(p.Thread!=null)joined&=p.Thread.Join(1500);
   DisablePresence(run);if(joined){run.Wake.Dispose();run.Cancel.Dispose();}
   // Handles are disposed by their reader threads, avoiding Dispose/ReadAsync deadlocks.
  }
  public void Dispose(){Stop();}
 }
}

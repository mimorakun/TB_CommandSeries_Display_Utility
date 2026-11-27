using System;using System.IO;using System.Linq;using System.Threading;using System.Collections.Generic;using System.Web.Script.Serialization;
namespace DeviceDesk {
 public sealed class NativeTimerStore {public int Schema{get;set;}public NativeTimerConfig[] Frames{get;set;}}
 internal sealed class NativeTimerSlot {
  internal NativeTimerConfig Config;internal bool Enabled,Running;internal int Remaining;internal DateTime Deadline,LastSent=DateTime.MinValue;internal string Error,Message="",Sent,SentText;internal IDisposable Presence;
  internal NativeTimerSlot(NativeTimerConfig config){Config=config;Remaining=config.Seconds;}
  internal int Current(DateTime now){return Running?NativeTimerCodec.Remaining(Deadline,now):Remaining;}
 }
 internal sealed partial class NativeTimerService:IDisposable {
  readonly object sync=new object();readonly SemaphoreSlim operation;readonly Timer timer;readonly string store;readonly Func<DisplayRequest,DisplayResult> read,transmit;readonly Func<NativeTimerConfig,IDisposable> online;readonly Func<DateTime> now;
  readonly Dictionary<string,NativeTimerSlot> frames=new Dictionary<string,NativeTimerSlot>();string selectedKey,message="";bool disposed,busy;TelemetryWorker worker;
  static string Key(int profile,int page,int slot){return profile+":"+page+":"+slot;}
  static string Key(NativeTimerConfig c){return Key(c.Profile,c.Page,c.Slot);}
  static string Color(NativeTimerConfig c){return NativeTimerCodec.Color(c.TextColor??(c.Mode=="clock"?"red":"auto"));}
  internal NativeTimerService(SemaphoreSlim gate,string testStore=null,bool testOnly=false,Func<DisplayRequest,DisplayResult> reader=null,Func<NativeTimerConfig,IDisposable> connector=null,Func<DisplayRequest,DisplayResult> sender=null,Func<DateTime> clock=null){
   operation=gate;store=testStore??Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","native-timer.json");now=clock??(()=>DateTime.UtcNow);read=reader??DisplayWorker.Execute;
   online=connector??(c=>{var endpoint=HidInventory.Scan().Endpoints.Single(e=>e.EndpointId==c.EndpointId&&e.Device=="KB7"&&e.UsagePage=="FF03");return KB7HostPresence.Acquire(endpoint);});
   transmit=sender??(q=>{if(worker==null)worker=new TelemetryWorker();return worker.SendTimer(q);});timer=new Timer(testOnly?(TimerCallback)(_=>{}):Tick,null,Timeout.Infinite,Timeout.Infinite);
   try{if(File.Exists(store)){if(new FileInfo(store).Length>256*1024)throw new IOException();var json=new JavaScriptSerializer();string text=File.ReadAllText(store);var fields=json.DeserializeObject(text) as Dictionary<string,object>;NativeTimerConfig[] saved;if(fields!=null&&fields.ContainsKey("Frames")){var data=json.Deserialize<NativeTimerStore>(text);if(data.Schema!=2)throw new IOException();saved=data.Frames;}else saved=new[]{json.Deserialize<NativeTimerConfig>(text)};if(saved==null||saved.Length>180)throw new IOException();foreach(var c in saved){NativeTimerCodec.Validate(c);if(frames.ContainsKey(Key(c)))throw new IOException();frames.Add(Key(c),new NativeTimerSlot(c));selectedKey=Key(c);}}}catch{frames.Clear();selectedKey=null;message="タイマー設定を読み直してください。";}
   ManagedDisplayUpdates.Add(Rebase);
  }
  void Persist(){Directory.CreateDirectory(Path.GetDirectoryName(store));JsonFiles.Write(store,new NativeTimerStore{Schema=2,Frames=frames.Values.Select(v=>v.Config).ToArray()});}
  object FrameStatus(NativeTimerSlot f){var c=f.Config;int value=f.Current(now());return new{Config=c,Enabled=f.Enabled,Running=f.Running,Busy=busy,Remaining=value,Display=c.Mode=="clock"?now().ToLocalTime().ToString("HH:mm"):string.Format("{0:00}:{1:00}",value/60,value%60),LastSent=f.LastSent==DateTime.MinValue?null:f.LastSent.ToString("o"),Error=f.Error,Message=f.Message,TextColor=Color(c),RingState=NativeTimerCodec.Ring(c,c.Mode=="clock"?0:value==0?4:f.Running?1:value==c.Seconds?0:2,value,now().ToLocalTime())};}
  object Status(NativeTimerRequest q){lock(sync){NativeTimerSlot f=null;string key=q!=null&&q.HasTarget?Key(q.Profile,q.Page,q.Slot):selectedKey;if(key!=null)frames.TryGetValue(key,out f);int value=f==null?0:f.Current(now());return new{Config=f==null?null:f.Config,Enabled=f!=null&&f.Enabled,Running=f!=null&&f.Running,Busy=busy,Remaining=value,Display=f==null?"--:--":f.Config.Mode=="clock"?now().ToLocalTime().ToString("HH:mm"):string.Format("{0:00}:{1:00}",value/60,value%60),LastSent=f==null||f.LastSent==DateTime.MinValue?null:f.LastSent.ToString("o"),Error=f==null?null:f.Error,Message=f==null?message:f.Message,Frames=frames.Values.Select(FrameStatus).ToArray()};}}
  internal object Status(){return Status(null);}
  void Rebase(DisplayResult before,DisplayResult after){lock(sync){foreach(var f in frames.Values){var c=f.Config;if(before.Device!="KB7"||c.EndpointId!=before.EndpointId||c.Profile!=before.Profile||c.Baseline!=before.Raw)continue;if(after.Pages[c.Page][c.Slot]!=c.Widget){Stop(f);f.Error="このタイマー枠は変更されました。";}else{c.Baseline=after.Raw;f.Sent=null;}}}}
  internal bool HasTouch(string device){lock(sync)return device=="KB7"&&frames.Values.Any(f=>f.Enabled&&f.Config.Mode=="countdown");}
  internal Func<string> PrepareTouch(DisplayResult current,int page,int slot){lock(sync){NativeTimerSlot f;if(current.Device!="KB7"||!frames.TryGetValue(Key(current.Profile,page,slot),out f)||!f.Enabled||f.Config.Mode!="countdown"||current.EndpointId!=f.Config.EndpointId)return null;if(current.Pages[page][slot]!=f.Config.Widget)throw new IOException("タイマー枠が変更されています。");return ()=>{lock(sync){NativeTimerSlot latest;if(!f.Enabled||!frames.TryGetValue(Key(f.Config),out latest)||latest!=f)throw new IOException("タイマー設定が変更されています。");Toggle(f);return f.Message;}};}}
  void Toggle(NativeTimerSlot f){if(f.Running){f.Remaining=f.Current(now());f.Running=false;f.Message="タイマーを一時停止しました。";}else{if(f.Remaining==0)f.Remaining=f.Config.Seconds;f.Deadline=now().AddSeconds(f.Remaining);f.Running=true;f.Message="カウントダウンを開始しました。";}f.Sent=null;Schedule(1);}
  void Schedule(int delay=1000){if(!disposed)timer.Change(frames.Values.Any(f=>f.Enabled)?delay:Timeout.Infinite,Timeout.Infinite);}
  internal object Execute(NativeTimerRequest q){if(q==null)throw new InvalidDataException("タイマー操作がありません。");if(q.Action=="status")return Status(q);lock(sync){if(disposed)throw new ObjectDisposedException("NativeTimer");
   string key=q.HasTarget||q.Action=="save"?Key(q.Profile,q.Page,q.Slot):selectedKey;
   if(q.Action=="save"){
    var result=read(new DisplayRequest{Device="KB7",Action="read",Profile=q.Profile});if(!result.Success)throw new IOException(result.Error);if(q.Page<0||q.Page>2||q.Slot<0||q.Slot>11||(result.Pages[q.Page][q.Slot]&65535)!=70)throw new InvalidDataException("本体内蔵のカウントダウン枠を選んでください。");
    var c=new NativeTimerConfig{EndpointId=result.EndpointId,Profile=q.Profile,Page=q.Page,Slot=q.Slot,Widget=result.Pages[q.Page][q.Slot],Baseline=result.Raw,Mode=q.Mode,Seconds=q.Mode=="clock"?300:q.Seconds,ClockRingMode=NativeTimerCodec.RingMode(q.Mode=="clock"?q.ClockRingMode:"fixed"),TextColor=NativeTimerCodec.Color(q.TextColor??(q.Mode=="clock"?"red":"auto"))};NativeTimerCodec.Validate(c);
    var replacement=new NativeTimerSlot(c){Message="この枠のタイマー設定を保存しました。本体で有効にしてください。"};var configs=frames.Where(v=>v.Key!=key).Select(v=>v.Value.Config).Concat(new[]{c}).ToArray();Directory.CreateDirectory(Path.GetDirectoryName(store));JsonFiles.Write(store,new NativeTimerStore{Schema=2,Frames=configs});NativeTimerSlot prior;if(frames.TryGetValue(key,out prior))Stop(prior);frames[key]=replacement;selectedKey=key;Schedule();
   }else{
    NativeTimerSlot f;if(key==null||!frames.TryGetValue(key,out f))throw new IOException("この枠のタイマー設定を先に保存してください。");selectedKey=key;NativeTimerCodec.Validate(f.Config);
    if(q.Action=="off"){Stop(f);f.Message="この枠の更新を停止しました。";}
    else if(q.Action=="enable"){
     var c=f.Config;var current=read(new DisplayRequest{Device="KB7",Action="read",Profile=c.Profile,EndpointId=c.EndpointId});if(!current.Success||current.Raw!=c.Baseline||current.ActiveProfile!=c.Profile)throw new IOException("本体で使用中のプロファイルを選び、この枠の設定を保存し直してください。");if(f.Presence==null)f.Presence=online(c);f.Enabled=true;f.Sent=null;f.Error=null;f.Message=c.Mode=="clock"?"現在時刻の表示を開始しました。":"この枠のタイマーを有効にしました。";
    }else if(q.Action=="toggle"){if(!f.Enabled||f.Config.Mode!="countdown")throw new IOException("この枠のカウントダウンを有効にしてください。");Toggle(f);}
    else if(q.Action=="reset"){if(f.Config.Mode!="countdown")throw new IOException("時計はリセットできません。");f.Running=false;f.Remaining=f.Config.Seconds;f.Sent=null;f.Message="タイマーをリセットしました。";}
    else throw new InvalidDataException("未対応のタイマー操作です。");Schedule(1);
   }return Status(new NativeTimerRequest{Action="status",HasTarget=true,Profile=q.HasTarget||q.Action=="save"?q.Profile:frames[selectedKey].Config.Profile,Page=q.HasTarget||q.Action=="save"?q.Page:frames[selectedKey].Config.Page,Slot=q.HasTarget||q.Action=="save"?q.Slot:frames[selectedKey].Config.Slot});
  }}
  void Tick(object ignored){if(!operation.Wait(0)){lock(sync)Schedule(250);return;}try{lock(sync){if(disposed)return;busy=true;DateTime time=now();foreach(var f in frames.Values.Where(v=>v.Enabled).ToArray())try{
    var c=f.Config;int value=c.Mode=="clock"?NativeTimerCodec.ClockValue(time.ToLocalTime()):f.Current(time);bool expired=f.Running&&value==0;if(expired){f.Running=false;f.Remaining=0;f.Message="カウントダウンが終了しました。";}int state=c.Mode=="clock"?0:expired||f.Remaining==0&&!f.Running?4:f.Running?1:f.Remaining==c.Seconds?0:2;int ring=NativeTimerCodec.Ring(c,state,value,time.ToLocalTime());string color=Color(c),textKey=state+":"+value+":"+color,fingerprint=textKey+":"+ring;if(f.Sent==fingerprint&&time-f.LastSent<TimeSpan.FromSeconds(60))continue;
    var result=transmit(new DisplayRequest{Device="KB7",Action="timer",Profile=c.Profile,EndpointId=c.EndpointId,Baseline=c.Baseline,Page=c.Page,Slot=c.Slot,Widget=c.Widget,NativeTimer=new NativeTimerValue{State=state,Value=value,TextColor=color,RingState=ring,RingOnly=c.Mode=="clock"&&f.Sent!=null&&f.SentText==textKey&&time-f.LastSent<TimeSpan.FromSeconds(60)}});if(!result.Success)throw new IOException(result.Error);f.Sent=fingerprint;f.SentText=textKey;f.LastSent=time;f.Error=null;
   }catch(Exception e){Stop(f);f.Error=e.Message;f.Message="この枠の配置・接続を確認して、有効にし直してください。";}
   if(!frames.Values.Any(f=>f.Enabled)&&worker!=null){worker.Dispose();worker=null;}
  }}finally{operation.Release();lock(sync){busy=false;Schedule();}}}
  void Stop(NativeTimerSlot f){f.Remaining=f.Current(now());f.Enabled=false;f.Running=false;f.Sent=null;if(f.Presence!=null){var prior=f.Presence;f.Presence=null;try{prior.Dispose();}catch(Exception e){f.Error=e.Message;}}if(!frames.Values.Any(v=>v.Enabled)&&worker!=null){worker.Dispose();worker=null;}}
  internal void TickTest(){Tick(null);}
  public void Dispose(){lock(sync){if(disposed)return;foreach(var f in frames.Values)Stop(f);disposed=true;timer.Dispose();ManagedDisplayUpdates.Remove(Rebase);}}
 }
}

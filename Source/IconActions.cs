// Custom tiles use the vendor touch interface only. No keyboard hook or input capture.
using System.Text;using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.IO;using System.Linq;using System.Runtime.InteropServices;using System.Threading;using System.Web.Script.Serialization;using Microsoft.Win32.SafeHandles;
namespace DeviceDesk {
 public sealed class IconBinding {int hostKey=-1;public int HostKey {get{return hostKey;}set{hostKey=value;}}public string Device {get;set;}public int Profile {get;set;}public int Page {get;set;}public int Slot {get;set;}public string Kind {get;set;}public string Keys {get;set;}public string Macro {get;set;}public string Program {get;set;}public string Arguments {get;set;}public string Record {get;set;}public string Trigger {get;set;}public string TargetApp {get;set;}public string TargetTitle {get;set;}public string TemplateId {get;set;}public string Text {get;set;}}
 public sealed class IconActionRequest {public string Action {get;set;}public string Device {get;set;}public IconBinding Binding {get;set;}public string Baseline {get;set;}public string KeyBaseline {get;set;}}
 internal sealed class IconActionState {public string Device {get;set;}public bool Active {get;set;}public bool Executing {get;set;}public string Error {get;set;}public string LastTouch {get;set;}public string LastAction {get;set;}public double? LastLatencyMs {get;set;}public string Limitation {get;set;}public IconBinding[] Bindings {get;set;}}
 internal sealed class IconTouch {internal long ReceivedTicks;internal CancellationToken Cancellation;internal int HostKey=-1;internal int Function=5;internal int Page,Slot;internal bool Pressed;}
 internal static class IconActionCodec {
  internal const string VendorTrigger="vendor-touch-v1";
  internal const string ImageActionLimitation="本体にキー設定を書き込むと画像が黒くなります。「アイコンを押したとき」に動作を登録し、常駐動作を開始してください。";
  internal static void RequireImageSafeKey(string keyboard){if(!string.IsNullOrEmpty(keyboard))throw new InvalidDataException(ImageActionLimitation);}
  internal static void RequireImageSafeAction(string kind){RequireImageSafeAction("MC7",kind);}
  internal static void RequireImageSafeAction(string device,string kind){if(device!="KB7"&&device!="MC7"&&kind!="none")throw new InvalidDataException(ImageActionLimitation);}
  internal static void ValidateTarget(string app){if(string.IsNullOrEmpty(app))return;if(app.Length>128||app.Any(c=>char.IsControl(c)||"\\/:*?\"<>|".Contains(c))||!app.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||app.Length<=4)throw new InvalidDataException("対象アプリはPhotoshop.exeのようなファイル名で入力してください。");}
  internal static void ValidateTitle(string title){if((title??"").Length>200||(title??"").Any(char.IsControl))throw new InvalidDataException("対象ウィンドウ名は200文字以内、改行なしで入力してください。");}
  internal static IconTouch Decode(string device,byte[] b){if(b==null||(b.Length!=8&&!(device=="KB7"&&b.Length==12)))return null;
   if(device=="MC7"){if(b[0]!=0x10||b[1]!=0x33||b[3]!=5||b[4]!=3||b[5]!=1||b[6]>1||b[7]!=0)return null;int p=(b[2]>>4)-1,s=3-(b[2]&15);return p<0||p>2||s<0||s>3?null:new IconTouch{Page=p,Slot=s,Pressed=b[6]==1};}
   if(device=="KB7"){if(b[0]!=0x33||b[1]<1||b[1]>3||b[2]>11||(b[3]!=5&&b[3]!=70)||b[6]!=1||b[7]>1)return null;return new IconTouch{Function=b[3],Page=b[1]-1,Slot=b[2],Pressed=b[7]==1};}return null;
  }
  internal static byte[] Record(DisplayResult s,int page,int slot){var b=Convert.FromBase64String(s.KeysRaw);int n=s.Device=="KB7"?16:11,o=s.Device=="KB7"?6+(page*12+slot)*16:page*54+9+(3-slot)*11;return b.Skip(o).Take(n).ToArray();}
  internal static bool IsCustom(DisplayResult s,int page,int slot){if(page<0||page>=s.Pages.Length||slot<0||slot>=s.Pages[page].Length||s.Pages[page][slot]!=DisplayTransaction.CustomWidget(s.Device))return false;byte[] b=Record(s,page,slot);return b[4]>=1&&b[4]<=20&&KnownRecord(b);}
  internal static bool KnownRecord(byte[] b){return b!=null&&b.Length>=5&&b[0]==0&&b[1]==0&&(b[3]==11&&b[2]==1||b[3]==12&&b[2]>=4&&b[2]<=0x73||b[3]==3&&new byte[]{2,3,4,6,7,8}.Contains(b[2]));}
  internal static byte[] KeyboardRecord(string text){if(string.IsNullOrEmpty(text))return new byte[]{0,0,1,11};var chord=Chord(text);if(chord.Length!=1)throw new InvalidDataException("本体に保存できるのは単一キーです。");int vk=chord[0],usage=0;if(vk>=65&&vk<=90)usage=vk-65+4;else if(vk>=49&&vk<=57)usage=vk-49+30;else if(vk==48)usage=39;else if(vk>=112&&vk<=123)usage=vk-112+58;else if(vk>=124&&vk<=135)usage=vk-124+104;else{var map=new Dictionary<int,int>{{13,40},{27,41},{8,42},{9,43},{32,44},{44,70},{145,71},{19,72},{45,73},{36,74},{33,75},{46,76},{35,77},{34,78},{39,79},{37,80},{40,81},{38,82}};map.TryGetValue(vk,out usage);}if(usage!=0)return new byte[]{0,0,(byte)usage,12};var media=new Dictionary<int,byte>{{177,2},{176,3},{179,4},{173,6},{175,7},{174,8}};byte action;if(media.TryGetValue(vk,out action))return new byte[]{0,0,action,3};throw new InvalidDataException("本体に保存できないキーです。");}
  internal static bool UsesHost(IconBinding b){return b.Kind!="none";}
  internal static ushort[] Chord(string text){if(string.IsNullOrWhiteSpace(text)||text.Length>80)throw new InvalidDataException("キーをA、F13、Ctrl+Shift+Sなどで入力してください。");var parts=text.Split('+').Select(x=>x.Trim().ToUpperInvariant()).ToArray();if(parts.Length>5||parts.Any(x=>x.Length==0))throw new InvalidDataException("キーの組み合わせが不正です。");var keys=new List<ushort>();foreach(string p in parts.Take(parts.Length-1)){ushort v=p=="CTRL"? (ushort)0x11:p=="SHIFT"?(ushort)0x10:p=="ALT"?(ushort)0x12:p=="WIN"?(ushort)0x5b:(ushort)0;if(v==0||keys.Contains(v))throw new InvalidDataException("修飾キーはCtrl・Shift・Alt・Winを重複なく指定してください。");keys.Add(v);}string last=parts.Last();ushort key=0;int f;if(last.Length==1&&char.IsLetterOrDigit(last[0])&&last[0]<128)key=last[0];else if(last.StartsWith("F")&&int.TryParse(last.Substring(1),out f)&&f>=1&&f<=24)key=(ushort)(0x6f+f);else {var special=new Dictionary<string,ushort>{{"ENTER",13},{"ESC",27},{"ESCAPE",27},{"TAB",9},{"SPACE",32},{"BACKSPACE",8},{"DELETE",46},{"INSERT",45},{"HOME",36},{"END",35},{"PAGEUP",33},{"PAGEDOWN",34},{"LEFT",37},{"UP",38},{"RIGHT",39},{"DOWN",40},{"PRINTSCREEN",44},{"SCROLLLOCK",145},{"PAUSE",19},{"VOLUMEUP",175},{"VOLUMEDOWN",174},{"MUTE",173},{"PLAYPAUSE",179},{"NEXTTRACK",176},{"PREVIOUSTRACK",177}};special.TryGetValue(last,out key);}if(key==0)throw new InvalidDataException("未対応のキーです: "+last);keys.Add(key);return keys.ToArray();}
  internal static ushort MacroKey(string name){name=(name??"").Trim().ToUpperInvariant();if(name=="CTRL")return 0x11;if(name=="SHIFT")return 0x10;if(name=="ALT")return 0x12;if(name=="WIN")return 0x5b;var keys=Chord(name);if(keys.Length!=1)throw new InvalidDataException("KEYDOWN・KEYUPには単一キーを指定してください。");return keys[0];}
  internal static string[] MacroLines(string text){var lines=(text??"").Replace("\r","").Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();if(lines.Length<1||lines.Length>32||(text??"").Length>4096)throw new InvalidDataException("マクロは1〜32行で入力してください。");int total=0;var held=new HashSet<ushort>();foreach(var line in lines){int ms;if(line.StartsWith("WAIT ",StringComparison.OrdinalIgnoreCase)){if(!int.TryParse(line.Substring(5),out ms)||ms<0||ms>5000)throw new InvalidDataException("WAITの待機時間は0〜5000ミリ秒です。");total+=ms;}else if(line.StartsWith("KEYDOWN ",StringComparison.OrdinalIgnoreCase)||line.StartsWith("KEYUP ",StringComparison.OrdinalIgnoreCase)){bool up=line.StartsWith("KEYUP ",StringComparison.OrdinalIgnoreCase);ushort key=MacroKey(line.Substring(up?6:8));if(up?!held.Remove(key):!held.Add(key))throw new InvalidDataException("キーを押す・離す順序が不正です。");}else {if(held.Count>0)throw new InvalidDataException("KEYDOWN中はKEYUPとWAITで手順を指定してください。");Chord(line);total+=50;}}if(held.Count>0)throw new InvalidDataException("最後にKEYUPでキーを離してください。");if(total>30000)throw new InvalidDataException("マクロ全体を30秒以内にしてください。");return lines;}
  internal static void Validate(IconBinding b){if(b==null||!new[]{"KB7","MC7"}.Contains(b.Device)||b.Profile<0||b.Profile>4||b.Page<0||b.Page>2||b.Slot<0||b.Slot>=(b.Device=="KB7"?12:4)||!new[]{"none","key","hotkey","macro","program","text","reaction","api"}.Contains(b.Kind))throw new InvalidDataException("アイコン動作の指定が不正です。");if(b.Kind=="key"){if(string.IsNullOrWhiteSpace(b.Keys))throw new InvalidDataException("単一キーを指定してください。");KeyboardRecord(b.Keys);}ValidateTarget(b.TargetApp);ValidateTitle(b.TargetTitle);if(b.Kind!="none"&&(b.TemplateId??"").StartsWith("game-",StringComparison.Ordinal)&&string.IsNullOrWhiteSpace(b.TargetApp))throw new InvalidDataException("操作するゲームの.exeを選んでください。");if((b.TemplateId??"").Length>80||(b.TemplateId??"").Any(char.IsControl))throw new InvalidDataException("テンプレートの指定が不正です。");if(b.Kind!="none"&&(b.TemplateId??"").StartsWith("chat-",StringComparison.Ordinal)&&(string.IsNullOrWhiteSpace(b.TargetTitle)||string.IsNullOrWhiteSpace(b.TargetApp)))throw new InvalidDataException("Google Chatのテンプレートは対象アプリとウィンドウ名を指定してください。");if(b.Kind=="api")IntegrationApis.ValidateOperation(b.Text,b.Arguments);if(b.Kind=="reaction")MeetingReactions.Validate(b);if(b.Kind=="text")EmoteText.Validate(b.Text);if(b.Kind=="hotkey")Chord(b.Keys);if(b.Kind=="macro")MacroLines(b.Macro);if(b.Kind=="program"){if(string.IsNullOrEmpty(b.Program)||b.Program.Length>4096||!Path.IsPathRooted(b.Program)||Path.GetPathRoot(b.Program).Length!=3||b.Program.StartsWith(@"\\")||!string.Equals(Path.GetExtension(b.Program),".exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(b.Program)||b.Program.Any(char.IsControl))throw new InvalidDataException("このPCの実在する.exeファイルのフルパスを指定してください。");if((b.Arguments??"").Length>4096||(b.Arguments??"").Any(char.IsControl))throw new InvalidDataException("起動引数が不正です。");}}
 }
 internal sealed class IconActions {
  internal Func<string,bool> HasManagedTouch;internal Func<DisplayResult,int,int,Func<string>> PrepareManagedTouch;
  sealed class InputPipe {internal SafeFileHandle Handle;internal Thread Thread;internal int Length;}
  sealed class Listener {internal CancellationTokenSource Cancel=new CancellationTokenSource();internal List<InputPipe> Pipes=new List<InputPipe>();internal IDisposable Presence;internal Endpoint Control;internal string EndpointId;internal HashSet<int> Down=new HashSet<int>();internal Dictionary<int,DateTime> Last=new Dictionary<int,DateTime>();}
  readonly SemaphoreSlim operation;readonly object sync=new object();readonly Dictionary<string,Listener> listeners=new Dictionary<string,Listener>();readonly Dictionary<string,IconActionState> states=new Dictionary<string,IconActionState>();List<IconBinding> bindings=new List<IconBinding>();int executing;CancellationTokenSource executionCancel=new CancellationTokenSource();
  string Store {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","icon-actions.json");}}
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint sharing,IntPtr security,uint mode,uint flags,IntPtr template);
  [DllImport("hid.dll")]static extern bool HidD_FlushQueue(SafeFileHandle handle);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool CancelIoEx(SafeFileHandle handle,IntPtr overlapped);
  internal IconActions(SemaphoreSlim gate){operation=gate;try{if(File.Exists(Store)&&new FileInfo(Store).Length<1024*1024){var saved=new JavaScriptSerializer().Deserialize<List<IconBinding>>(File.ReadAllText(Store));if(saved!=null&&saved.Count<=240)foreach(var b in saved){try{IconActionCodec.Validate(b);if(b.Kind!="none")bindings.Add(b);}catch(Exception){}}}}catch(Exception){bindings.Clear();}}
  internal void ValidateNativeRestores(DisplayRequest q){if(q.StandardRestores==null)throw new InvalidDataException("標準キーの復元指定がありません。");lock(sync)foreach(var c in q.StandardRestores){if(c==null)throw new InvalidDataException("標準キーの復元指定が不正です。");if(!c.FromBinding)continue;var b=bindings.SingleOrDefault(x=>x.Device==q.Device&&x.Profile==q.Profile&&x.Page==c.Page&&x.Slot==c.Slot);if(b==null||b.Kind!="key"||b.Keys!=c.Key||!string.IsNullOrEmpty(b.TargetApp)||!string.IsNullOrEmpty(b.TargetTitle)||b.Record!=Convert.ToBase64String(IconActionCodec.Record(new DisplayResult{Device=q.Device,KeysRaw=q.KeyBaseline},c.Page,c.Slot)))throw new IOException("標準キーの割り当てが変わっています。読み直してください。");}}
  internal void RemoveClearedBindings(DisplayRequest q,DisplayResult after){lock(sync){var next=DisplaySlotEditing.Remaining(bindings,q,after);if(next.Length==bindings.Count)return;string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","display-backups");Directory.CreateDirectory(folder);JsonFiles.Write(Path.Combine(folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-cleared-action-"+Guid.NewGuid().ToString("N")+".json"),new{Request=q,Bindings=bindings.Where(b=>!next.Contains(b)).ToArray()});Persist(next.ToList());bindings=next.ToList();}}
  internal void RemoveRestoredBindings(DisplayRequest q,DisplayResult after){if(q.Action!="standard"||!after.Success)return;lock(sync){var next=bindings.Where(b=>!NativeStandardRestore.RestoredBinding(b,q,after)).ToList();if(next.Count!=bindings.Count){Persist(next);bindings=next;}}}
  internal bool HasWeatherBinding(WeatherConfig q){lock(sync)return bindings.Any(b=>b.Device=="KB7"&&b.Profile==q.Profile&&b.Page==q.Page&&b.Slot==q.Slot&&b.Kind!="none");}
  IconActionState State(string device){IconActionState s;if(!states.TryGetValue(device,out s))states[device]=s=new IconActionState{Device=device};return s;}
  static bool SameSlot(IconBinding a,IconBinding b){return a.Device==b.Device&&a.Profile==b.Profile&&a.Page==b.Page&&a.Slot==b.Slot;}
  void Persist(List<IconBinding> next){Directory.CreateDirectory(Path.GetDirectoryName(Store));string temp=Store+".tmp";File.WriteAllText(temp,new JavaScriptSerializer().Serialize(next),new UTF8Encoding(false));if(File.Exists(Store))File.Replace(temp,Store,null);else File.Move(temp,Store);}
  internal object Execute(IconActionRequest q){if(q==null||!new[]{"KB7","MC7"}.Contains(q.Device)||!new[]{"status","save","start","stop","cancel"}.Contains(q.Action))throw new InvalidDataException("アイコン動作の操作が不正です。");
   if(q.Action=="save"){
    var b=q.Binding;IconActionCodec.Validate(b);IconActionCodec.RequireImageSafeAction(b.Device,b.Kind);if(b.Device!=q.Device)throw new InvalidDataException("対象機器が一致しません。");
    var current=DisplayWorker.Run(new DisplayRequest{Action="read",Device=b.Device,Profile=b.Profile}).GetAwaiter().GetResult();if(!current.Success)throw new IOException(current.Error);if(q.Baseline!=current.Raw||q.KeyBaseline!=current.KeysRaw)throw new IOException("画面設定が変わっています。読み直してください。");if(!IconActionCodec.IsCustom(current,b.Page,b.Slot))throw new IOException("先に、この枠へカスタム画像を転送してください。");
    bool restart;lock(sync)restart=listeners.ContainsKey(q.Device)&&State(q.Device).Active;if(restart)Stop(q.Device);
    // Keep the image function intact. Only repair a legacy native-key record if necessary.
    if(!IconActionCodec.Record(current,b.Page,b.Slot).Take(4).SequenceEqual(IconActionCodec.KeyboardRecord(""))){current=DisplayWorker.Run(new DisplayRequest{Device=b.Device,Action="keybind",Profile=b.Profile,Page=b.Page,Slot=b.Slot,EndpointId=current.EndpointId,Baseline=current.Raw,KeyBaseline=current.KeysRaw,Keyboard=""}).GetAwaiter().GetResult();if(!current.Success)throw new IOException(current.Error);}
    b.Record=Convert.ToBase64String(IconActionCodec.Record(current,b.Page,b.Slot));b.HostKey=-1;b.Trigger=IconActionCodec.VendorTrigger;
    lock(sync){var next=bindings.Where(x=>!SameSlot(x,b)).ToList();if(b.Kind!="none")next.Add(b);Persist(next);bindings=next;State(q.Device).Error=null;}if(restart)Start(q.Device);
   }
   if(q.Action=="stop")Stop(q.Device);if(q.Action=="cancel"){lock(sync){executionCancel.Cancel();executionCancel=new CancellationTokenSource();}}
   if(q.Action=="start")Start(q.Device);
   lock(sync){var s=State(q.Device);return new IconActionState{Device=q.Device,Limitation=null,Active=s.Active,Executing=Volatile.Read(ref executing)!=0,Error=s.Error,LastTouch=s.LastTouch,LastAction=s.LastAction,LastLatencyMs=s.LastLatencyMs,Bindings=bindings.Where(b=>b.Device==q.Device).ToArray()};}
  }
  internal void UpdateLabel(DisplayRequest q,DisplayResult after){if(q.Action!="label"||!after.Success)return;var before=new DisplayResult{Device=q.Device,KeysRaw=q.KeyBaseline};byte[] oldRecord=IconActionCodec.Record(before,q.Page,q.Slot),newRecord=IconActionCodec.Record(after,q.Page,q.Slot);if(!oldRecord.Take(5).SequenceEqual(newRecord.Take(5)))throw new IOException("画像の参照が変わっています。動作を保存し直してください。");lock(sync){var binding=bindings.SingleOrDefault(b=>b.Device==q.Device&&b.Profile==q.Profile&&b.Page==q.Page&&b.Slot==q.Slot);if(binding==null||binding.Record!=Convert.ToBase64String(oldRecord)||oldRecord.SequenceEqual(newRecord))return;var clone=new JavaScriptSerializer().Deserialize<IconBinding>(new JavaScriptSerializer().Serialize(binding));clone.Record=Convert.ToBase64String(newRecord);var next=bindings.Select(b=>object.ReferenceEquals(b,binding)?clone:b).ToList();Persist(next);bindings=next;}}
  static void ReleasePresence(Listener l){var lease=Interlocked.Exchange(ref l.Presence,null);if(lease!=null)try{lease.Dispose();}catch(Exception){}}
  void Start(string device){
   if(device!="KB7"&&device!="MC7")throw new InvalidDataException(IconActionCodec.ImageActionLimitation);IconInput.RequireDesktop();
   if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0)throw new IOException("Swarm IIを終了してから開始してください。");
   bool managedAvailable=HasManagedTouch!=null&&HasManagedTouch(device);bool stale;lock(sync){stale=listeners.ContainsKey(device)&&!State(device).Active;}if(stale)Stop(device);lock(sync){if(listeners.ContainsKey(device))return;if(!bindings.Any(b=>b.Device==device&&b.Trigger==IconActionCodec.VendorTrigger)&&!managedAvailable)throw new IOException("動作を保存してから開始してください。以前の登録は保存し直す必要があります。");}
   var scan=HidInventory.Scan();Endpoint control;Endpoint[] input;
   if(device=="KB7"){
    input=scan.Endpoints.Where(e=>e.Device==device&&(e.UsagePage=="FF01"&&e.InputBytes==8||e.UsagePage=="FF02"&&e.InputBytes==12)).ToArray();if(input.Length!=2)throw new IOException("KB7のタッチ通知口を確認できません。KB7を1台接続してください。");control=scan.Endpoints.Single(e=>e.Device==device&&e.UsagePage=="FF03"&&e.FeatureBytes==1044);
   }else{
    var controls=scan.Endpoints.Where(e=>e.Device=="MC7"&&e.UsagePage=="FF01"&&e.Usage=="0001"&&e.FeatureBytes==64&&new[]{"502C","502E"}.Contains(e.ProductId)).ToArray();if(controls.Any(e=>e.ProductId=="502C"))controls=controls.Where(e=>e.ProductId=="502C").ToArray();if(controls.Length!=1)throw new IOException("MC7の接続を1台に絞ってください。");control=controls[0];input=scan.Endpoints.Where(e=>e.Device=="MC7"&&e.ProductId==control.ProductId&&e.UsagePage=="FF01"&&e.InputBytes==8).ToArray();if(input.Length!=1)throw new IOException("MC7のタッチ通知口を確認できません。");
   }
   var l=new Listener{EndpointId=control.EndpointId,Control=control};
   try{foreach(var e in input){var pipe=new InputPipe{Length=e.InputBytes.Value};pipe.Handle=CreateFile(e.DevicePath,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);if(pipe.Handle.IsInvalid){pipe.Handle.Dispose();throw new Win32Exception(Marshal.GetLastWin32Error(),"タッチ通知を受信できません。");}HidD_FlushQueue(pipe.Handle);l.Pipes.Add(pipe);}if(device=="KB7")l.Presence=KB7HostPresence.Acquire(control);}catch{ReleasePresence(l);foreach(var p in l.Pipes)p.Handle.Dispose();throw;}
   lock(sync){listeners[device]=l;State(device).Active=true;State(device).Error=null;}foreach(var p in l.Pipes){var pipe=p;pipe.Thread=new Thread(()=>Listen(device,l,pipe)){IsBackground=true,Name="DeviceDesk icon touches"};pipe.Thread.Start();}
  }
  void Listen(string device,Listener l,InputPipe pipe){
   try{using(var stream=new FileStream(pipe.Handle,FileAccess.ReadWrite,pipe.Length,true)){while(!l.Cancel.IsCancellationRequested){var b=new byte[pipe.Length];var pending=stream.BeginRead(b,0,b.Length,null,null);int n;
    try{if(!pending.AsyncWaitHandle.WaitOne(500)){CancelIoEx(pipe.Handle,IntPtr.Zero);try{stream.EndRead(pending);}catch(IOException){}catch(OperationCanceledException){}continue;}n=stream.EndRead(pending);}finally{pending.AsyncWaitHandle.Close();}
    if(n==0)throw new IOException(device+"が切断されました。");if(n!=b.Length)continue;var touch=IconActionCodec.Decode(device,b);if(touch==null)continue;touch.ReceivedTicks=Stopwatch.GetTimestamp();int id=touch.Page*16+touch.Slot;
    lock(sync){State(device).LastTouch="ページ"+(touch.Page+1)+"・枠"+(touch.Slot+1)+(touch.Pressed?" 押下":" 離した");if(!touch.Pressed){l.Down.Remove(id);continue;}if(!l.Down.Add(id))continue;DateTime last;if(l.Last.TryGetValue(id,out last)&&DateTime.UtcNow-last<TimeSpan.FromMilliseconds(250))continue;l.Last[id]=DateTime.UtcNow;touch.Cancellation=executionCancel.Token;}
    if(Interlocked.CompareExchange(ref executing,1,0)==0)ThreadPool.QueueUserWorkItem(_=>Dispatch(device,l,touch));
   }}}catch(Exception ex){if(!l.Cancel.IsCancellationRequested)lock(sync)State(device).Error=ex.Message;}
   finally{l.Cancel.Cancel();foreach(var p in l.Pipes)try{CancelIoEx(p.Handle,IntPtr.Zero);}catch(ObjectDisposedException){}ReleasePresence(l);lock(sync){Listener actual;if(listeners.TryGetValue(device,out actual)&&actual==l)State(device).Active=false;}pipe.Handle.Dispose();}
  }
  void Dispatch(string device,Listener l,IconTouch touch){try{
   var token=touch.Cancellation;token.ThrowIfCancellationRequested();if(l.Cancel.IsCancellationRequested)return;if(!operation.Wait(0))throw new IOException("設定処理中のため今回の押下を見送りました。もう一度押してください。");IconBinding binding=null;Func<string> managedAction=null;
   try{
    if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0)throw new IOException("Swarm IIを終了してください。");
    IconBinding[] candidates;lock(sync)candidates=bindings.Where(b=>touch.Function==5&&b.Device==device&&b.Page==touch.Page&&b.Slot==touch.Slot&&b.Trigger==IconActionCodec.VendorTrigger).ToArray();
    bool managed=device=="KB7"&&HasManagedTouch!=null&&HasManagedTouch(device);
    if(candidates.Length>0||managed){
     DisplayResult snapshot=null;
     if(device=="KB7")using(var session=new KeyboardSession(l.Control)){int active=session.ActiveProfile();binding=candidates.SingleOrDefault(b=>b.Profile==active);if(binding!=null||managed)snapshot=IconReadProtocol.Snapshot(session,l.Control,active);}
     else using(var session=new DisplayConnection(new DisplayRequest{Device="MC7",Action="read",EndpointId=l.EndpointId})){int active=session.ActiveProfile();binding=candidates.SingleOrDefault(b=>b.Profile==active);if(binding!=null)snapshot=session.ReadTouchSnapshot(active,touch.Page);}
     if(binding==null&&managed&&PrepareManagedTouch!=null)managedAction=PrepareManagedTouch(snapshot,touch.Page,touch.Slot);
     if(binding!=null&&!IconReadProtocol.Matches(binding,snapshot))throw new IOException("アイコンの設定が変わっています。動作を保存し直してください。");
    }
   }finally{operation.Release();}
   if(managedAction!=null&&!l.Cancel.IsCancellationRequested){token.ThrowIfCancellationRequested();string result=managedAction();lock(sync){State(device).LastAction=DateTime.Now.ToString("HH:mm:ss")+" "+result;State(device).Error=null;}return;}
   if(binding==null||l.Cancel.IsCancellationRequested)return;IconActionCodec.Validate(binding);token.ThrowIfCancellationRequested();IconInput.RequireTarget(binding.TargetApp,binding.TargetTitle);
   string apiResult=null;if(binding.Kind=="api")apiResult=IntegrationApis.Invoke(binding.Text,binding.Arguments,token);
   else if(binding.Kind=="reaction")MeetingReactions.Execute(binding,token);
   else if(binding.Kind=="text")IconInput.SendText(binding.Text,token);
   else if(binding.Kind=="program"){using(var launched=Process.Start(new ProcessStartInfo(binding.Program,binding.Arguments??""){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(binding.Program)})){}}
   else if(binding.Kind=="macro")IconInput.SendMacro(binding,token,l.Cancel.Token);
   else IconInput.Send(IconActionCodec.Chord(binding.Keys),token);
   lock(sync){State(device).LastLatencyMs=binding.Kind=="macro"?(double?)null:Math.Round((Stopwatch.GetTimestamp()-touch.ReceivedTicks)*1000.0/Stopwatch.Frequency,1);State(device).LastAction=DateTime.Now.ToString("HH:mm:ss")+" "+(binding.Kind=="reaction"?"リアクションボタンを操作（送信結果未確認）":binding.Kind=="api"?apiResult:binding.Kind+" 実行完了");State(device).Error=null;}
  }catch(OperationCanceledException){}catch(Exception ex){lock(sync)State(device).Error=ex.Message;}finally{Interlocked.Exchange(ref executing,0);}}
  void Stop(string device){Listener l;lock(sync){if(!listeners.TryGetValue(device,out l))return;listeners.Remove(device);State(device).Active=false;executionCancel.Cancel();executionCancel=new CancellationTokenSource();}l.Cancel.Cancel();foreach(var p in l.Pipes)try{CancelIoEx(p.Handle,IntPtr.Zero);}catch(ObjectDisposedException){}foreach(var p in l.Pipes)if(p.Thread!=null)p.Thread.Join(1500);ReleasePresence(l);}
  internal static void CaptureMouseTouches(string output){
   var endpoints=HidInventory.Scan().Endpoints.Where(e=>e.Device=="MC7"&&new[]{"502C","502E"}.Contains(e.ProductId)&&e.UsagePage=="FF01"&&e.InputBytes==8).ToArray();if(endpoints.Length<1||endpoints.Length>2)throw new IOException("MC7の通知口を特定できません。");
   var touches=new List<object>();var vendor=new List<string>();var sync=new object();var threads=new List<Thread>();var watch=Stopwatch.StartNew();bool done=false;
   JsonFiles.Write(output,new{Ready=true,Interfaces=endpoints.Select(e=>e.ProductId).ToArray(),Touches=touches.ToArray(),VendorReports=vendor.ToArray(),KeysSent=0,ConfigurationWrites=false});
   foreach(var endpoint in endpoints){var ep=endpoint;var thread=new Thread(()=>{
    try{using(var handle=CreateFile(ep.DevicePath,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)){
     if(handle.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());using(var stream=new FileStream(handle,FileAccess.Read,8,true)){
      while(watch.ElapsedMilliseconds<180000&&!Volatile.Read(ref done)){var raw=new byte[8];var read=stream.BeginRead(raw,0,8,null,null);int count=0;try{if(!read.AsyncWaitHandle.WaitOne(500)){CancelIoEx(handle,IntPtr.Zero);try{stream.EndRead(read);}catch(IOException){}catch(OperationCanceledException){}continue;}count=stream.EndRead(read);}finally{read.AsyncWaitHandle.Close();}if(count!=8)continue;
       lock(sync){if(vendor.Count<40)vendor.Add(ep.ProductId+":"+BitConverter.ToString(raw));var touch=IconActionCodec.Decode("MC7",raw);if(touch!=null)touches.Add(new{ProductId=ep.ProductId,Page=touch.Page+1,Slot=touch.Slot+1,touch.Pressed,ElapsedMs=watch.ElapsedMilliseconds});JsonFiles.Write(output,new{Ready=true,Touches=touches.ToArray(),VendorReports=vendor.ToArray(),KeysSent=0,ConfigurationWrites=false});if(touches.Count>=6)Volatile.Write(ref done,true);}
      }
     }
    }}catch(Exception ex){lock(sync)JsonFiles.Write(output,new{Ready=false,Error=ex.Message,Touches=touches.ToArray(),VendorReports=vendor.ToArray(),KeysSent=0,ConfigurationWrites=false});}
   }){IsBackground=true};threads.Add(thread);thread.Start();}foreach(var thread in threads)thread.Join();
  }
  internal void StopAll(){Stop("KB7");Stop("MC7");executionCancel.Cancel();}
 }
 internal static class IconInput {
  [StructLayout(LayoutKind.Sequential)]internal struct KEYBDINPUT {public ushort wVk,wScan;public uint dwFlags,time;public UIntPtr dwExtraInfo;}
  [StructLayout(LayoutKind.Explicit,Size=32)]internal struct INPUTUNION {[FieldOffset(0)]public KEYBDINPUT keyboard;}
  [StructLayout(LayoutKind.Sequential)]internal struct INPUT {public uint type;public INPUTUNION data;}
  [DllImport("user32.dll",SetLastError=true)]static extern uint SendInput(uint count,INPUT[] inputs,int size);
  static void Key(ushort key,bool up){var v=new INPUT{type=1,data=new INPUTUNION{keyboard=new KEYBDINPUT{wVk=key,dwFlags=up?2u:0}}};if(SendInput(1,new[]{v},Marshal.SizeOf(typeof(INPUT)))!=1)throw new Win32Exception(Marshal.GetLastWin32Error(),"キーを送信できません。管理者権限のアプリなどには送信できない場合があります。");}
  [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
  [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint thread);
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")]static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
  [DllImport("user32.dll")]static extern bool CloseDesktop(IntPtr desktop);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder data,int length,out int needed);
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
  static string DesktopName(IntPtr h){var s=new StringBuilder(512);int n;return h!=IntPtr.Zero&&GetUserObjectInformation(h,2,s,1024,out n)?s.ToString():null;}
  internal static void RequireDesktop(){var input=OpenInputDesktop(0,false,1);try{string a=DesktopName(input),b=DesktopName(GetThreadDesktop(GetCurrentThreadId()));if(a==null||a!=b)throw new IOException("DeviceDeskを終了し、DeviceDesk-Web.exeを直接開いてください。管理者権限は不要です。");}finally{if(input!=IntPtr.Zero)CloseDesktop(input);}}
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr window,StringBuilder text,int length);
  internal static bool TitleMatches(string title,string expected){return string.IsNullOrEmpty(expected)||(title??"").IndexOf(expected,StringComparison.OrdinalIgnoreCase)>=0;}
  internal static void RequireTarget(string app,string expectedTitle){RequireDesktop();IntPtr window=GetForegroundWindow();if(!string.IsNullOrEmpty(app)){uint pid;GetWindowThreadProcessId(window,out pid);using(var p=Process.GetProcessById((int)pid)){if(!string.Equals(p.ProcessName+".exe",app,StringComparison.OrdinalIgnoreCase))throw new IOException("対象アプリ「"+app+"」を手前に表示してから押してください。");}}if(!string.IsNullOrEmpty(expectedTitle)){var text=new StringBuilder(512);GetWindowText(window,text,text.Capacity);if(!TitleMatches(text.ToString(),expectedTitle))throw new IOException("ウィンドウ名に「"+expectedTitle+"」を含む画面を手前に表示してください。");}}
  internal static INPUT[] UnicodePackets(string value){EmoteText.Validate(value);var list=new List<INPUT>();foreach(char c in value){foreach(uint flags in new uint[]{4,6})list.Add(new INPUT{type=1,data=new INPUTUNION{keyboard=new KEYBDINPUT{wScan=c,dwFlags=flags}}});}return list.ToArray();}
  internal static void SendText(string value,CancellationToken token){RequireDesktop();if(new[]{0x10,0x11,0x12,0x5b,0x5c}.Any(k=>(GetAsyncKeyState(k)&0x8000)!=0))throw new IOException("修飾キーを離してからエモートを押してください。");var packets=UnicodePackets(value);token.ThrowIfCancellationRequested();uint count=SendInput((uint)packets.Length,packets,Marshal.SizeOf(typeof(INPUT)));if(count!=packets.Length){if(count>0&&count%2==1)SendInput(1,new[]{packets[count]},Marshal.SizeOf(typeof(INPUT)));throw new Win32Exception(Marshal.GetLastWin32Error(),"絵文字を最後まで入力できませんでした。入力欄を確認してください。自動で再送はしません。");}}
  internal static void SendMacro(IconBinding binding,CancellationToken cancel,CancellationToken listener){
   var lines=IconActionCodec.MacroLines(binding.Macro);RequireTarget(binding.TargetApp,binding.TargetTitle);
   if(new[]{0x10,0x11,0x12,0x5b,0x5c}.Any(k=>(GetAsyncKeyState(k)&0x8000)!=0))throw new IOException("修飾キーを離してから実行してください。");
   using(var linked=CancellationTokenSource.CreateLinkedTokenSource(cancel,listener)){var token=linked.Token;
    PlayMacro(lines,token,(key,up)=>{if(!up&&(GetAsyncKeyState(key)&0x8000)!=0)throw new IOException("送信するキーが押されています。離してから実行してください。");Key(key,up);},()=>RequireTarget(binding.TargetApp,binding.TargetTitle),ms=>{if(token.WaitHandle.WaitOne(ms))token.ThrowIfCancellationRequested();},keys=>Send(keys,token));
   }
  }
  internal static void PlayMacro(string[] lines,CancellationToken token,Action<ushort,bool> key,Action guard,Action<int> wait,Action<ushort[]> chord){
   var held=new List<ushort>();try{foreach(string line in lines){token.ThrowIfCancellationRequested();guard();
    if(line.StartsWith("WAIT ",StringComparison.OrdinalIgnoreCase)){int remaining=int.Parse(line.Substring(5));while(remaining>0){int delay=Math.Min(remaining,25);wait(delay);token.ThrowIfCancellationRequested();guard();remaining-=delay;}}
    else if(line.StartsWith("KEYDOWN ",StringComparison.OrdinalIgnoreCase)){ushort value=IconActionCodec.MacroKey(line.Substring(8));key(value,false);held.Add(value);}
    else if(line.StartsWith("KEYUP ",StringComparison.OrdinalIgnoreCase)){ushort value=IconActionCodec.MacroKey(line.Substring(6));key(value,true);held.Remove(value);}
    else {chord(IconActionCodec.Chord(line));wait(50);}
   }}finally{foreach(ushort value in held.AsEnumerable().Reverse())try{key(value,true);}catch(Win32Exception){}}
  }
  internal static void MacroPlaybackTests(string directory){
   var lines=IconActionCodec.MacroLines("KEYDOWN Ctrl\nKEYDOWN A\nWAIT 100\nKEYUP A\nKEYUP Ctrl");
   foreach(string mode in new[]{"complete","cancel","focus","failure"}){
    var events=new List<string>();var waits=new List<int>();var source=new CancellationTokenSource();bool fault=false;
    try{PlayMacro(lines,source.Token,(k,up)=>{events.Add((up?"up ":"down ")+k);if(mode=="failure"&&k==65&&!up)throw new Win32Exception("test input failure");},()=>{if(mode=="focus"&&waits.Count>0)throw new IOException("test focus moved");},ms=>{waits.Add(ms);if(mode=="cancel")source.Cancel();},keys=>{throw new InvalidOperationException("Unexpected chord");});}catch(OperationCanceledException){fault=true;}catch(IOException){fault=true;}catch(Win32Exception){fault=true;}
    if(fault!=(mode!="complete")||!events.SequenceEqual(mode=="failure"?new[]{"down 17","down 65","up 17"}:new[]{"down 17","down 65","up 65","up 17"})||waits.Any(ms=>ms>25))throw new InvalidDataException("Recorded macro did not release held keys on "+mode);
    if(mode=="complete"&&waits.Sum()!=100)throw new InvalidDataException("Recorded timing changed");source.Dispose();
   }
   JsonFiles.Write(Path.Combine(directory,"recorded-macro-tests.json"),new{Passed=true,HardwareIo=false,KeysSent=0,Checks=new[]{"Recorded hold and release order","Wait total preserved, cancellation checked every 25ms","Held keys released on cancellation, target change and input failure","Unbalanced and overlapping chord records rejected by parser"}});
  }
  internal static void Send(ushort[] keys,CancellationToken token){RequireDesktop();if(new[]{0x10,0x11,0x12,0x5b,0x5c}.Any(k=>(GetAsyncKeyState(k)&0x8000)!=0))throw new IOException("修飾キーが押されています。キーを離してからアイコンを押してください。");var pressed=new List<ushort>();try{foreach(ushort key in keys){token.ThrowIfCancellationRequested();Key(key,false);pressed.Add(key);}}finally{foreach(ushort key in pressed.AsEnumerable().Reverse())try{Key(key,true);}catch(Win32Exception){}}}
 }
}

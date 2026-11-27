using System;using System.IO;using System.Linq;using System.Text;using System.Threading;using System.Collections.Generic;using System.Security.Cryptography;using System.Drawing;using System.Drawing.Drawing2D;using System.Web.Script.Serialization;
namespace DeviceDesk {
 public sealed class UserModuleDisplayRequest {public int AutoDelaySeconds{get;set;}public string Action{get;set;}public string Id{get;set;}public string CodeHash{get;set;}public int Profile{get;set;}public int Page{get;set;}public int Slot{get;set;}public int IntervalMinutes{get;set;}public bool Auto{get;set;}public bool GrantDisplay{get;set;}}
 internal static class UserModuleExecutionBridge {internal static Func<string,object,UserModuleCandidate> Evaluate;internal static UserModuleCandidate Run(string code,object input){var run=Evaluate;if(run==null)throw new IOException("バックグラウンド実行エンジンが準備できていません。");return run(code,input);}}
 internal sealed partial class InfoFeed {
  internal Func<InfoFeedConfig,bool> ModulePermission;
  internal bool ModuleBusy(){lock(sync)return busy;}
  internal bool ModuleAuto(){lock(sync)return config.Auto;}
  internal string ModuleStamp(){lock(sync)return config.LastSent??"";}
  internal InfoFeedConfig ModuleConfig(){lock(sync)return new JavaScriptSerializer().Deserialize<InfoFeedConfig>(new JavaScriptSerializer().Serialize(config));}
  internal void PauseModule(string reason){lock(sync){inputDeferred=false;config.Auto=false;generation++;config.Error=reason;message=reason;Persist();Schedule();}}
  internal void DetachModule(){lock(sync){if(busy)throw new IOException("更新の完了後に配置を解除してください。");inputDeferred=false;config.Auto=false;config.EndpointId=null;config.ModuleApprovalHash=null;config.OwnedTiles=new WeatherOwnedTile[0];config.RetiredTiles=new WeatherOwnedTile[0];config.PendingRemovals=new PendingDisplayRemoval[0];config.ProtectedSnapshot=null;snapshot=null;preview=null;previewTiles=null;generation++;message="配置を解除しました。本体の画像はそのまま残しています。";Persist();Schedule();}}
 }
 internal sealed partial class UserModuleDisplays:IDisposable {
  readonly object sync=new object();readonly Dictionary<string,InfoFeed> feeds=new Dictionary<string,InfoFeed>();readonly UserModules modules;readonly SemaphoreSlim operation,pipeline=new SemaphoreSlim(1,1);readonly CancellationTokenSource cancellation=new CancellationTokenSource();readonly Func<WeatherConfig,bool> blocked;readonly Func<DisplayRequest,DisplayResult> display;readonly string folder;
  internal UserModuleDisplays(UserModules store,SemaphoreSlim gate,Func<WeatherConfig,bool> bound):this(store,gate,bound,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","module-displays"),q=>DisplayWorker.Run(q).GetAwaiter().GetResult()){}
  internal UserModuleDisplays(UserModules store,SemaphoreSlim gate,Func<WeatherConfig,bool> bound,string path,Func<DisplayRequest,DisplayResult> device){modules=store;operation=gate;blocked=bound;folder=path;display=device;if(Directory.Exists(folder))foreach(string file in Directory.GetFiles(folder,"*.json").Take(32)){string id=Path.GetFileNameWithoutExtension(file);if(System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[a-f0-9]{32}\z"))Get(id);} }
  KeyValuePair<string,InfoFeed>[] All(){lock(sync)return feeds.ToArray();}
  InfoFeed Get(string id){if(!System.Text.RegularExpressions.Regex.IsMatch(id??"",@"\A[a-f0-9]{32}\z"))throw new InvalidDataException("モジュールを選んでください。");lock(sync){InfoFeed feed;if(!feeds.TryGetValue(id,out feed)){if(feeds.Count>=32)throw new IOException("モジュールの表示設定は32件までです。");feed=new InfoFeed("module",operation,q=>blocked(q)||All().Any(f=>f.Key!=id&&f.Value.Reserves(q)),Path.Combine(folder,id+".json"),Fetch,display);feed.ModulePermission=c=>c.ModuleApprovalHash==Approval(modules.ApprovedModule(id),c.Profile,c.Page,c.Slot,c.IntervalMinutes);feeds.Add(id,feed);}return feed;}}
  internal static string Approval(UserModuleSpec module,int profile,int page,int slot,int interval){using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(UserModules.Fingerprint(module)+"|"+profile+"|"+page+"|"+slot+"|"+interval)));}
  bool PermissionValid(string id){try{InfoFeed own;lock(sync)if(!feeds.TryGetValue(id,out own))return false;var c=own.ModuleConfig();return c.ModuleApprovalHash==Approval(modules.ApprovedModule(id),c.Profile,c.Page,c.Slot,c.IntervalMinutes);}catch{return false;}}
  internal bool Reserves(WeatherConfig q){return All().Any(f=>f.Value.Reserves(q));}
  internal DisplayResult ClearSlot(DisplayRequest q){var own=All().FirstOrDefault(f=>f.Value.Reserves(new WeatherConfig{EndpointId=q.EndpointId,Profile=q.Profile,Page=q.Page,Slot=q.Slot}));if(own.Value==null)throw new IOException("モジュールの配置が変わりました。");return own.Value.ClearSlot(q);}
  internal void InvalidateChanged(string id){InfoFeed own;lock(sync)if(!feeds.TryGetValue(id??"",out own))return;if(!PermissionValid(id))own.PauseModule("コードまたは権限が変更されたため、自動更新を停止しました。表示先を確認して許可し直してください。");}
  object Status(){return new{Displays=All().ToDictionary(f=>f.Key,f=>f.Value.Status()),Permissions=All().ToDictionary(f=>f.Key,f=>PermissionValid(f.Key)),Device="KB7",Intervals=new[]{5,15,30,60,180,360},ImageOnly=true};}
  internal object Execute(UserModuleDisplayRequest q){if(q==null)throw new InvalidDataException("表示設定を指定してください。");if(q.Action=="status")return Status();if(q.Action=="activity"){var all=All();return new{Busy=all.Any(f=>f.Value.ModuleBusy()),Auto=all.Any(f=>f.Value.ModuleAuto()),Revision=string.Join("|",all.Select(f=>f.Value.ModuleStamp()))};}if(q.Action=="test-engine"){var result=UserModuleExecutionBridge.Run("return {title:'BACKGROUND OK',lines:['表示の更新は行いません。']};",new{now=DateTimeOffset.UtcNow.ToString("o"),data=new{}});return new{Passed=result.title=="BACKGROUND OK",HardwareWrites=0};}var feed=Get(q.Id);
   if(q.Action=="off"){feed.PauseModule("モジュールの自動更新を停止しました。");return Status();}
   if(q.Action=="auto"){if(q.Auto&&!PermissionValid(q.Id))throw new IOException("保存済みコードと表示先を許可し直してください。");feed.Execute(new InfoFeedRequest{Action="auto",Auto=q.Auto,AutoDelaySeconds=q.AutoDelaySeconds});return Status();}
   if(q.Action=="detach"){feed.DetachModule();return Status();}
   var m=modules.ApprovedModule(q.Id);
   if(q.Action=="save"){
    if(!q.GrantDisplay||q.CodeHash!=UserModules.Fingerprint(m))throw new IOException("保存済みコードと表示先を確認し、更新を許可してください。");
    feed.Execute(new InfoFeedRequest{Action="save",Source="module",Query=q.Id,ModuleApprovalHash=Approval(m,q.Profile,q.Page,q.Slot,q.IntervalMinutes),Profile=q.Profile,Page=q.Page,Slot=q.Slot,Slots=new[]{q.Slot},Layout="list",IntervalMinutes=q.IntervalMinutes,BackgroundColor="#000000",BackgroundOpacity=0,Auto=q.Auto});
   }else if(q.Action=="update"){if(!PermissionValid(q.Id))throw new IOException("保存済みコードと表示先を許可し直してください。");feed.Execute(new InfoFeedRequest{Action="update"});}else throw new InvalidDataException("未対応の表示操作です。");return Status();
  }
  InfoSnapshot Fetch(InfoFeedConfig c){pipeline.Wait(cancellation.Token);try{
    var feed=Get(c.Query);UserModuleSpec m;
    try{m=modules.ApprovedModule(c.Query);if(c.ModuleApprovalHash!=Approval(m,c.Profile,c.Page,c.Slot,c.IntervalMinutes))throw new IOException("モジュールが変更されています。");}catch(Exception error){feed.PauseModule("コードまたは権限の変更により自動更新を停止しました。");throw new InfoReadError(error.Message);}
    var prepared=modules.PrepareDisplay(c.Query,UserModules.Fingerprint(m));UserModuleCandidate candidate;
    try{candidate=UserModules.ValidateCandidate(UserModuleExecutionBridge.Run(prepared.Module.Code,prepared.Input));if(!string.IsNullOrEmpty(candidate.macro))throw new IOException("自動表示ではマクロを返せません。画像だけを返してください。");}
    catch(Exception error){if(!cancellation.IsCancellationRequested&&!(error is OperationCanceledException))feed.PauseModule("モジュールの実行エラーで自動更新を停止しました。 "+error.Message);throw new InfoReadError(error.Message);}
    cancellation.Token.ThrowIfCancellationRequested();if(!PermissionValid(c.Query))throw new InfoReadError("実行中にコードまたは許可が変更されたため、転送しませんでした。");
    return new InfoSnapshot{CapturedAt=DateTimeOffset.UtcNow.ToString("o"),Items=new InfoItem[0],ModuleCandidate=candidate,Notice="モジュールの画像表示です。キーやマクロは実行しません。"};
   }finally{pipeline.Release();}}
  internal static byte[] Image(UserModuleCandidate candidate){var c=UserModules.ValidateCandidate(candidate);if(!string.IsNullOrEmpty(c.macro))throw new InvalidDataException("自動表示ではマクロを使えません。");using(var b=new Bitmap(142,148))using(var g=Graphics.FromImage(b)){g.Clear(Color.FromArgb((int)Math.Round(c.opacity*255/100.0),ColorTranslator.FromHtml(c.background)));g.SmoothingMode=SmoothingMode.AntiAlias;using(var brush=new SolidBrush(ColorTranslator.FromHtml(c.color)))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter}){using(var f=new Font("Yu Gothic UI",13,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString(c.title??"",f,brush,new RectangleF(5,5,132,25),format);using(var f=new Font("Yu Gothic UI",15,FontStyle.Regular,GraphicsUnit.Pixel))for(int i=0;i<c.lines.Length;i++)g.DrawString(c.lines[i],f,brush,new RectangleF(5,34+i*17,132,19),format);}return WeatherMore.Pixels(b);}}
  public void Dispose(){cancellation.Cancel();foreach(var f in All())f.Value.Dispose();}
 }
}

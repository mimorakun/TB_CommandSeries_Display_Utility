// Native device configuration only; no keyboard hooks, key synthesis or firmware modification.
using System;using System.IO;using System.Linq;using System.Diagnostics;using System.Threading.Tasks;using System.Collections.Generic;using System.Web.Script.Serialization;
namespace DeviceDesk {
 public sealed class AdvancedKeyboardRequest{
  public string Device{get;set;}public string Action{get;set;}public int Profile{get;set;}public string EndpointId{get;set;}
  public string RapidBaseline{get;set;}public string ModesBaseline{get;set;}public string SocdBaseline{get;set;}
  public int? KeyId{get;set;}public int? SecondKeyId{get;set;}public bool? Enabled{get;set;}public bool? EndAtActuation{get;set;}public bool? UpstrokeEnabled{get;set;}
  public int? ActuationTenths{get;set;}public int? DownTenths{get;set;}public int? UpTenths{get;set;}public string RestoreRaw{get;set;}public string RestoreKind{get;set;}
 }
 public sealed class AdvancedKeyboardKey{public int KeyId{get;set;}public string Label{get;set;}public int Mode{get;set;}public int? PartnerKeyId{get;set;}public string PartnerLabel{get;set;}}
 public sealed class RapidSettings{public bool EndAtActuation{get;set;}public int ActuationTenths{get;set;}public int DownTenths{get;set;}public bool UpstrokeEnabled{get;set;}public int UpTenths{get;set;}}
 public sealed class AdvancedKeyboardResult{
  public bool Success{get;set;}public string Error{get;set;}public string EndpointId{get;set;}public string Device{get;set;}public int Profile{get;set;}
  public string Raw{get;set;}public string RapidRaw{get;set;}public string ModesRaw{get;set;}public string SocdRaw{get;set;}public RapidSettings Rapid{get;set;}public bool SocdEnabled{get;set;}public AdvancedKeyboardKey[] Keys{get;set;}
  public bool Written{get;set;}public string ChangedKind{get;set;}public string Warning{get;set;}
 }
 internal static class AdvancedKeyboardCodec{
  internal static byte[] Canonical(string kind,byte[] raw,string device){if(kind=="rapid"&&device=="KB7"&&raw!=null&&raw.Length==17&&raw[0]==0x2a&&raw[1]==16)return raw.Take(16).ToArray();return raw;}
  internal static int Length(string kind,string device){if(kind=="rapid")return device=="KB7"?16:17;if(kind=="modes")return device=="KB7"?92:34;if(kind=="socd")return device=="KB7"?180:65;throw new InvalidDataException("対応していない設定です。");}
  internal static int KeyIndex(string device,int id){int value;if(!PerKeyActuation.Map(device).TryGetValue(id,out value))throw new InvalidDataException("このキーの対応位置は未確認です。別のキーを選んでください。");return value/2;}
  internal static int ModeOffset(string device,int id){return (device=="KB7"?5:4)+KeyIndex(device,id);}
  internal static int PairOffset(string device,int index){return (device=="KB7"?8:7)+index*2;}
  internal static int RapidOffset(string device){return device=="KB7"?4:3;}
  internal static int KeyCount(string device){return device=="KB7"?85:28;}
  internal static void Sum(byte[] raw){int sum=KeyboardProtocol.Checksum(raw);raw[raw.Length-2]=(byte)sum;raw[raw.Length-1]=(byte)(sum>>8);}
  internal static bool IsWritableRecord(string device,byte[] raw){if(raw==null||raw.Length<3)return false;return raw[0]==0x2b&&raw.Length==Length("modes",device)||raw[0]==0x30&&raw.Length==Length("socd",device)||raw[0]==(device=="KB7"?0x2a:0x27)&&raw.Length==Length("rapid",device);}
  internal static void Validate(string kind,byte[] raw,string device,int profile){if(!new[]{"KB7","KP7"}.Contains(device)||profile<0||profile>4)throw new InvalidDataException("対象機器・プロファイルが不正です。");int n=Length(kind,device),report=kind=="rapid"?(device=="KB7"?0x2a:0x27):kind=="modes"?0x2b:0x30;
   if(raw==null||raw.Length!=n||raw[0]!=report||raw[1]!=n||raw[2]!=profile||KeyboardProtocol.Checksum(raw)!=(raw[n-2]|raw[n-1]<<8))throw new InvalidDataException("設定の形式・プロファイル・チェックサムが一致しません。変更は送信していません。");
   if(kind=="rapid"){int o=RapidOffset(device);if(raw[o]>1||raw[o+1]>32||raw[o+2]>10||raw[o+3]>10)throw new InvalidDataException("このラピッドトリガー設定の形式は未対応です。");}
   if(kind=="socd"){if(raw[3]>1)throw new InvalidDataException("このSOCD設定の形式は未対応です。");for(int i=0;i<KeyCount(device);i++){int partner=raw[PairOffset(device,i)];if(partner>=KeyCount(device)||raw[PairOffset(device,partner)]!=i)throw new InvalidDataException("SOCDの組み合わせが相互に一致しません。純正アプリで確認してください。");}}
  }
  internal static RapidSettings Rapid(byte[] raw,string device){int o=RapidOffset(device);return new RapidSettings{EndAtActuation=raw[o]==0,ActuationTenths=raw[o+1],DownTenths=raw[o+2],UpstrokeEnabled=raw[o+3]!=0,UpTenths=raw[o+3]};}
  internal static AdvancedKeyboardKey[] Keys(byte[] modes,byte[] socd,string device){return PerKeyActuation.Map(device).Keys.OrderBy(k=>k).Select(id=>{int index=KeyIndex(device,id),p=socd[PairOffset(device,index)];int[] matching=PerKeyActuation.Map(device).Keys.Where(x=>KeyIndex(device,x)==p).ToArray();int? partner=p==index?(int?)null:matching.Length==1?matching[0]:(int?)null;return new AdvancedKeyboardKey{KeyId=id,Label=PerKeyActuation.Label(device,id),Mode=modes[ModeOffset(device,id)],PartnerKeyId=partner,PartnerLabel=p==index?null:partner.HasValue?PerKeyActuation.Label(device,partner.Value):"内部キー "+p};}).ToArray();}
  internal static string Kind(AdvancedKeyboardRequest q){if(q.Action=="save-rapid")return "rapid";if(q.Action=="set-key")return "modes";if(new[]{"socd-enable","socd-pair","socd-unpair"}.Contains(q.Action))return "socd";if(q.Action=="restore"&&new[]{"rapid","modes","socd"}.Contains(q.RestoreKind))return q.RestoreKind;throw new InvalidDataException("設定操作が不正です。");}
  internal static byte[] Build(AdvancedKeyboardRequest q,byte[] raw){string kind=Kind(q);Validate(kind,raw,q.Device,q.Profile);byte[] next=(byte[])raw.Clone();
   if(q.Action=="restore"){next=Convert.FromBase64String(q.RestoreRaw??"");Validate(kind,next,q.Device,q.Profile);return next;}
   if(q.Action=="save-rapid"){
    if(!q.EndAtActuation.HasValue||!q.UpstrokeEnabled.HasValue||!q.ActuationTenths.HasValue||q.ActuationTenths<1||q.ActuationTenths>32||!q.DownTenths.HasValue||q.DownTenths<1||q.DownTenths>10||q.UpstrokeEnabled.Value&&(!q.UpTenths.HasValue||q.UpTenths<1||q.UpTenths>10))throw new InvalidDataException("開始位置は0.1〜3.2mm、上下の感度は0.1〜1.0mmです。");
    int o=RapidOffset(q.Device);next[o]=(byte)(q.EndAtActuation.Value?0:1);next[o+1]=(byte)q.ActuationTenths.Value;next[o+2]=(byte)q.DownTenths.Value;next[o+3]=(byte)(q.UpstrokeEnabled.Value?q.UpTenths.Value:0);
   }else if(q.Action=="set-key"){
    if(!q.KeyId.HasValue||!q.Enabled.HasValue)throw new InvalidDataException("キーとオン・オフを選んでください。");int offset=ModeOffset(q.Device,q.KeyId.Value);if(next[offset]>1)throw new InvalidDataException("このキーは他のアナログ機能を使用中です。純正側で解除してから設定してください。");next[offset]=(byte)(q.Enabled.Value?1:0);
   }else if(q.Action=="socd-enable"){
    if(!q.Enabled.HasValue)throw new InvalidDataException("SOCDのオン・オフを選んでください。");next[3]=(byte)(q.Enabled.Value?1:0);
   }else{
    if(!q.KeyId.HasValue)throw new InvalidDataException("キーを選んでください。");int a=KeyIndex(q.Device,q.KeyId.Value),ao=PairOffset(q.Device,a),b;
    if(q.Action=="socd-unpair"){b=next[ao];next[ao]=(byte)a;next[PairOffset(q.Device,b)]=(byte)b;}
    else{
     if(!q.SecondKeyId.HasValue)throw new InvalidDataException("組み合わせる2つのキーを選んでください。");b=KeyIndex(q.Device,q.SecondKeyId.Value);int bo=PairOffset(q.Device,b);if(a==b)throw new InvalidDataException("異なるキーを選んでください。");
     if(next[ao]!=a&&next[ao]!=b||next[bo]!=b&&next[bo]!=a)throw new InvalidDataException("別のキーと組み合わされています。先にその組み合わせを解除してください。");next[ao]=(byte)b;next[bo]=(byte)a;
    }
    // KB7 native quick-A/D indicator; the pairing itself is symmetric and retains per-key flags.
    if(q.Device=="KB7")next[4]=(byte)(next[PairOffset(q.Device,6)]==22&&next[PairOffset(q.Device,22)]==6?1:0);
   }
   Sum(next);Validate(kind,next,q.Device,q.Profile);return next;
  }
  internal static void Tests(string directory){int cases=0;foreach(string d in new[]{"KB7","KP7"})foreach(int profile in new[]{0,4}){
   var originals=new Dictionary<string,byte[]>();foreach(string kind in new[]{"rapid","modes","socd"}){byte[] raw=new byte[Length(kind,d)];raw[0]=(byte)(kind=="rapid"?(d=="KB7"?0x2a:0x27):kind=="modes"?0x2b:0x30);raw[1]=(byte)raw.Length;raw[2]=(byte)profile;if(kind=="rapid"){int o=RapidOffset(d);raw[o+1]=12;raw[o+2]=4;raw[o+3]=4;}if(kind=="socd")for(int i=0;i<KeyCount(d);i++)raw[PairOffset(d,i)]=(byte)i;Sum(raw);Validate(kind,raw,d,profile);originals[kind]=raw;}
   foreach(int id in PerKeyActuation.Map(d).Keys){var q=new AdvancedKeyboardRequest{Device=d,Profile=profile,Action="set-key",KeyId=id,Enabled=true};byte[] before=originals["modes"],after=Build(q,before);int offset=ModeOffset(d,id);if(Enumerable.Range(0,before.Length-2).Any(i=>after[i]!=(i==offset?1:before[i])))throw new InvalidDataException("Unselected mode changed");q.Enabled=false;if(!Build(q,after).SequenceEqual(before))throw new InvalidDataException("RT disable failed");cases++;}
   int[] ids=PerKeyActuation.Map(d).Keys.Take(3).ToArray();var pair=new AdvancedKeyboardRequest{Device=d,Profile=profile,Action="socd-pair",KeyId=ids[0],SecondKeyId=ids[1]};byte[] paired=Build(pair,originals["socd"]);pair.SecondKeyId=ids[2];bool refused=false;try{Build(pair,paired);}catch(InvalidDataException){refused=true;}if(!refused)throw new InvalidDataException("Existing pair overwritten");pair.Action="socd-unpair";if(!Build(pair,paired).SequenceEqual(originals["socd"]))throw new InvalidDataException("SOCD unpair failed");
   var settings=new AdvancedKeyboardRequest{Device=d,Profile=profile,Action="save-rapid",EndAtActuation=true,UpstrokeEnabled=true,ActuationTenths=12,DownTenths=3,UpTenths=5};byte[] changed=Build(settings,originals["rapid"]);int start=RapidOffset(d);if(Enumerable.Range(0,changed.Length-2).Any(i=>(i<start||i>start+3)&&changed[i]!=originals["rapid"][i]))throw new InvalidDataException("Unselected RT layer changed");settings.DownTenths=0;refused=false;try{Build(settings,originals["rapid"]);}catch(InvalidDataException){refused=true;}if(!refused)throw new InvalidDataException("Invalid sensitivity accepted");
  }JsonFiles.Write(Path.Combine(directory,"rapid-socd-tests.json"),new{Passed=true,HardwareIo=false,KeyAndProfileCases=cases,UnselectedKeysPreserved=true,OtherRapidLayerPreserved=true,PairConflictRejected=true,PairRemovalRestoresRecord=true});}
 }
 internal static class AdvancedKeyboardWorker{
  internal static AdvancedKeyboardResult Execute(AdvancedKeyboardRequest q){bool written=false;string kind=null;try{
   if(q==null||!new[]{"KB7","KP7"}.Contains(q.Device)||q.Profile<0||q.Profile>4||!new[]{"read","save-rapid","set-key","socd-enable","socd-pair","socd-unpair","restore"}.Contains(q.Action))throw new InvalidDataException("操作の指定が不正です。");if(q.Action!="read")kind=AdvancedKeyboardCodec.Kind(q);
   if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0)throw new IOException("Swarm IIを終了してください。");var targets=HidInventory.Scan().Endpoints.Where(e=>e.Device==q.Device&&e.FeatureBytes==1044&&e.UsagePage==(q.Device=="KB7"?"FF03":"FF10")).ToArray();if(targets.Length!=1)throw new IOException("設定接続を1台に絞れません。");var target=targets[0];if(!string.IsNullOrEmpty(q.EndpointId)&&q.EndpointId!=target.EndpointId)throw new IOException("機器の接続が変わりました。設定を読み直してください。");
   using(var session=new KeyboardSession(target)){
    var records=new Dictionary<string,byte[]>();foreach(string k in new[]{"rapid","modes","socd"}){records[k]=session.ReadAdvanced(k,q.Profile);AdvancedKeyboardCodec.Validate(k,records[k],q.Device,q.Profile);}
    if(q.Action!="read"){
     string baseline=kind=="rapid"?q.RapidBaseline:kind=="modes"?q.ModesBaseline:q.SocdBaseline;if(Convert.ToBase64String(records[kind])!=baseline)throw new IOException("設定が他で変わっています。読み直してください。");byte[] next=AdvancedKeyboardCodec.Build(q,records[kind]);
     if(!next.SequenceEqual(records[kind])){
      string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","backups");Directory.CreateDirectory(dir);JsonFiles.Write(Path.Combine(dir,"advanced-"+q.Device+"-"+kind+"-"+Guid.NewGuid().ToString("N")+".json"),new{Device=q.Device,Profile=q.Profile,Kind=kind,Raw=Convert.ToBase64String(records[kind]),CapturedAt=DateTime.UtcNow});written=true;session.WriteAdvanced(kind,next,q.Profile);records[kind]=session.ReadAdvanced(kind,q.Profile);AdvancedKeyboardCodec.Validate(kind,records[kind],q.Device,q.Profile);if(!records[kind].SequenceEqual(next))throw new IOException("読み戻しが一致しません。現在値を確認してください。");
     }
    }
    return new AdvancedKeyboardResult{Success=true,Device=q.Device,Profile=q.Profile,EndpointId=target.EndpointId,RapidRaw=Convert.ToBase64String(records["rapid"]),ModesRaw=Convert.ToBase64String(records["modes"]),SocdRaw=Convert.ToBase64String(records["socd"]),Rapid=AdvancedKeyboardCodec.Rapid(records["rapid"],q.Device),SocdEnabled=records["socd"][3]!=0,Keys=AdvancedKeyboardCodec.Keys(records["modes"],records["socd"],q.Device),Written=written,ChangedKind=written?kind:null,Warning="本体をGame Modeレイヤーに切り替えて使用してください。設定しただけではレイヤーを切り替えません。"};
   }
  }catch(Exception ex){return new AdvancedKeyboardResult{Success=false,Error=ex.Message+(written?" 変更済みの可能性があります。再取得してください。":""),Written=written,ChangedKind=kind};}}
  internal static Task<AdvancedKeyboardResult> Run(AdvancedKeyboardRequest q){return Task.Run(()=>{string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","commands",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string input=Path.Combine(dir,"request.json"),output=Path.Combine(dir,"result.json");try{JsonFiles.Write(input,q);using(var p=Process.Start(new ProcessStartInfo(HostProcess.ExecutablePath,"--advanced-keyboard-operation \""+input+"\" \""+output+"\""){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){if(!p.WaitForExit(20000)){p.Kill();p.WaitForExit(2000);throw new TimeoutException("設定処理が時間内に完了しませんでした。現在値を読み直してください。");}return new JavaScriptSerializer().Deserialize<AdvancedKeyboardResult>(File.ReadAllText(output));}}finally{try{if(File.Exists(input))File.Delete(input);if(File.Exists(output))File.Delete(output);Directory.Delete(dir);}catch(IOException){}}});}
 }
}

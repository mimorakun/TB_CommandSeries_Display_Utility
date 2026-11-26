using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Diagnostics;
namespace DeviceDesk {
 internal static class AdvancedKeyboardVerification {
  static readonly string[] kinds={"rapid","modes","socd"};
  static Dictionary<string,byte[]> Read(KeyboardSession session,string device,int profile){var result=new Dictionary<string,byte[]>();foreach(string kind in kinds){result[kind]=session.ReadAdvanced(kind,profile);AdvancedKeyboardCodec.Validate(kind,result[kind],device,profile);}return result;}
  internal static int Run(string device,int profile,string output){var results=new List<object>();bool restored=true;string backup=null;try{
   if(!new[]{"KB7","KP7"}.Contains(device)||profile<0||profile>4)throw new InvalidDataException("検証対象が不正です。");
   if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0)throw new IOException("Swarm IIを終了してください。");
   var targets=HidInventory.Scan().Endpoints.Where(e=>e.Device==device&&e.FeatureBytes==1044&&e.UsagePage==(device=="KB7"?"FF03":"FF10")).ToArray();if(targets.Length!=1)throw new IOException("検証対象を1台に絞れません。");
   using(var session=new KeyboardSession(targets[0])){
    if(device=="KB7"&&session.ActiveProfile()==profile)throw new IOException("検証用プロファイルが使用中です。別のプロファイルを指定してください。");
    var original=Read(session,device,profile);var keys=AdvancedKeyboardCodec.Keys(original["modes"],original["socd"],device);
    if(Enumerable.Range(0,AdvancedKeyboardCodec.KeyCount(device)).Any(i=>original["modes"][(device=="KB7"?5:4)+i]!=0)||original["socd"][3]!=0||Enumerable.Range(0,AdvancedKeyboardCodec.KeyCount(device)).Any(i=>original["socd"][AdvancedKeyboardCodec.PairOffset(device,i)]!=i))throw new IOException("既存のRT・ReacTap設定を保護するため、このプロファイルの変更検証を省略しました。");
    string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","backups");Directory.CreateDirectory(dir);backup=Path.Combine(dir,"advanced-verification-"+device+"-"+Guid.NewGuid().ToString("N")+".json");JsonFiles.Write(backup,new{Device=device,Profile=profile,EndpointId=targets[0].EndpointId,Records=original.ToDictionary(x=>x.Key,x=>Convert.ToBase64String(x.Value)),CapturedAt=DateTime.UtcNow});
    var rapid=AdvancedKeyboardCodec.Rapid(original["rapid"],device);var trial=new[]{
     new AdvancedKeyboardRequest{Device=device,Profile=profile,Action="save-rapid",EndAtActuation=rapid.EndAtActuation,ActuationTenths=Math.Max(1,rapid.ActuationTenths),DownTenths=rapid.DownTenths==3?4:3,UpstrokeEnabled=rapid.UpstrokeEnabled,UpTenths=rapid.UpTenths},
     new AdvancedKeyboardRequest{Device=device,Profile=profile,Action="set-key",KeyId=keys.Single(k=>k.Label==(device=="KB7"?"F12":"F14")).KeyId,Enabled=true},
     new AdvancedKeyboardRequest{Device=device,Profile=profile,Action="socd-pair",KeyId=keys.Single(k=>k.Label==(device=="KB7"?"A":"4")).KeyId,SecondKeyId=keys.Single(k=>k.Label==(device=="KB7"?"D":"6")).KeyId},
     new AdvancedKeyboardRequest{Device=device,Profile=profile,Action="socd-enable",Enabled=true}};
    foreach(var request in trial){string kind=AdvancedKeyboardCodec.Kind(request);byte[] next=AdvancedKeyboardCodec.Build(request,original[kind]);if(next.SequenceEqual(original[kind]))throw new InvalidDataException("検証が値の変更になっていません。");bool matched=false;restored=false;
     try{session.WriteAdvanced(kind,next,profile);byte[] actual=session.ReadAdvanced(kind,profile);AdvancedKeyboardCodec.Validate(kind,actual,device,profile);if(!actual.SequenceEqual(next))throw new IOException("検証の読み戻しが一致しません: "+request.Action);matched=true;}
     finally{session.WriteAdvanced(kind,original[kind],profile);var after=Read(session,device,profile);restored=kinds.All(k=>after[k].SequenceEqual(original[k]));if(!restored)throw new IOException("元のレコードへの復元が一致しません。");}
     results.Add(new{Action=request.Action,Kind=kind,ChangedRecordMatched=matched,AllRecordsRestored=restored});
    }
   }
   JsonFiles.Write(output,new{Passed=true,Device=device,Profile=profile,Backup=backup,Restored=restored,Checks=results,ConfigurationWrites=true,KeysInjected=false,FirmwareChanged=false});return 0;
  }catch(Exception ex){JsonFiles.Write(output,new{Passed=false,Device=device,Profile=profile,Backup=backup,Restored=restored,Checks=results,Error=ex.Message,KeysInjected=false,FirmwareChanged=false});return 2;}}
 }
}

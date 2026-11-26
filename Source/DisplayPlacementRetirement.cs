using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace DeviceDesk {
 public sealed class PendingDisplayRemoval {public string EndpointId{get;set;}public int Profile{get;set;}public int Page{get;set;}public int Slot{get;set;}public string Record{get;set;}public string Fingerprint{get;set;}}
 internal static class DisplayPlacementRetirement {
  internal static PendingDisplayRemoval[] Normalize(PendingDisplayRemoval[] items){items=items??new PendingDisplayRemoval[0];if(items.Length>180||items.Any(t=>t==null||string.IsNullOrEmpty(t.EndpointId)||t.EndpointId.Length>128||t.Profile<0||t.Profile>4||t.Page<0||t.Page>2||t.Slot<0||t.Slot>11||Convert.FromBase64String(t.Record??"").Length!=16))throw new InvalidDataException("移動元の表示枠の記録が不正です。");return items;}
  static bool Scope(PendingDisplayRemoval t,string endpoint,int profile,int page){return t.EndpointId==endpoint&&t.Profile==profile&&t.Page==page;}
  internal static WeatherOwnedTile[] Returning(PendingDisplayRemoval[] pending,DisplayResult current,int page,int[] slots){return Normalize(pending).Where(t=>Scope(t,current.EndpointId,current.Profile,page)&&slots.Contains(t.Slot)).Select(t=>new WeatherOwnedTile{Slot=t.Slot,Record=t.Record,Fingerprint=t.Fingerprint}).Where(t=>WeatherTiles.Matches(t,current,page)).ToArray();}
  internal static PendingDisplayRemoval[] Carry(PendingDisplayRemoval[] pending,WeatherOwnedTile[] old,string endpoint,int profile,int page,DisplayResult current,int targetPage,int[] targetSlots){
   var all=Normalize(pending).AsEnumerable();if(endpoint!=null&&(endpoint!=current.EndpointId||profile!=current.Profile||page!=targetPage))all=all.Concat(old.Select(t=>new PendingDisplayRemoval{EndpointId=endpoint,Profile=profile,Page=page,Slot=t.Slot,Record=t.Record,Fingerprint=t.Fingerprint}));
   return Normalize(all.Where(t=>!Scope(t,current.EndpointId,current.Profile,targetPage)||!targetSlots.Contains(t.Slot)).GroupBy(t=>t.EndpointId+"|"+t.Profile+"|"+t.Page+"|"+t.Slot).Select(g=>g.First()).ToArray());
  }
  internal static void Drain(PendingDisplayRemoval[] pending,Func<DisplayRequest,DisplayResult> display,Func<WeatherConfig,bool> blocked,Action<PendingDisplayRemoval[]> save){var remaining=Normalize(pending).ToList();foreach(var item in pending??new PendingDisplayRemoval[0]){
   var before=display(new DisplayRequest{Device="KB7",Action="read",EndpointId=item.EndpointId,Profile=item.Profile});if(!before.Success||before.EndpointId!=item.EndpointId)throw new IOException("移動元の機器を確認できません。接続してから更新してください。");int widget=before.Pages[item.Page][item.Slot];if(widget!=0&&widget!=254){var owned=new WeatherOwnedTile{Slot=item.Slot,Record=item.Record};if(!WeatherTiles.Matches(owned,before,item.Page)||blocked(new WeatherConfig{EndpointId=item.EndpointId,Profile=item.Profile,Page=item.Page,Slot=item.Slot}))throw new IOException("移動元の枠が別の内容に変わったため、消去を停止しました。元の枠を確認してください。");var after=display(new DisplayRequest{Device="KB7",Action="write",Widget=0,EndpointId=item.EndpointId,Profile=item.Profile,Page=item.Page,Slot=item.Slot,Baseline=before.Raw,KeyBaseline=before.KeysRaw});if(!after.Success)throw new IOException(after.Error);if(after.Pages[item.Page][item.Slot]!=0&&after.Pages[item.Page][item.Slot]!=254)throw new IOException("移動元の枠の消去を確認できません。");ManagedDisplayUpdates.Publish(before,after);}
   remaining.Remove(item);save(remaining.ToArray());
  }}
 }
}

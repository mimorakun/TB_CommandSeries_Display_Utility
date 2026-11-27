using System;using System.IO;using System.Linq;using System.Threading;using System.Collections.Generic;
namespace DeviceDesk {
 internal sealed class InfoFeeds:IDisposable {
  readonly Dictionary<string,InfoFeed> feeds=new Dictionary<string,InfoFeed>();
  internal InfoFeeds(SemaphoreSlim gate,Func<WeatherConfig,bool> blocked){foreach(string kind in new[]{"fx","stocks","news"}){string own=kind;feeds[own]=new InfoFeed(own,gate,q=>blocked(q)||feeds.Any(f=>f.Key!=own&&f.Value.Reserves(q)));}}
  internal bool HasFxTouch(string device){return device=="KB7"&&feeds["fx"].HasFxTouch();}
  internal Func<string> PrepareFxTouch(DisplayResult snapshot,int page,int slot){return feeds["fx"].PrepareFxTouch(snapshot,page,slot);}
  internal bool Reserves(WeatherConfig q){return feeds.Values.Any(f=>f.Reserves(q));}
  internal DisplayResult ClearSlot(DisplayRequest q){var feed=feeds.Values.FirstOrDefault(f=>f.Reserves(new WeatherConfig{EndpointId=q.EndpointId,Profile=q.Profile,Page=q.Page,Slot=q.Slot}));if(feed==null)throw new IOException("情報枠の配置先が変わりました。");return feed.ClearSlot(q);}
  internal object Execute(InfoFeedRequest q){if(q==null)throw new InvalidDataException("情報の操作を指定してください。");if(q.Action!="status"){InfoFeed feed;if(q.Source==null||!feeds.TryGetValue(q.Source,out feed))throw new InvalidDataException("情報の種類を選んでください。");if(q.Action=="preview")return feed.Execute(q);feed.Execute(q);}return new{Feeds=feeds.ToDictionary(f=>f.Key,f=>f.Value.Status()),StockSymbols=InfoData.Symbols};}
  public void Dispose(){foreach(var feed in feeds.Values)feed.Dispose();}
 }
}

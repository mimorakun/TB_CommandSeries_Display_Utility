using System;using System.IO;using System.Linq;using System.Globalization;using System.Text.RegularExpressions;
namespace DeviceDesk {
 public sealed class FxDisplayedRate {
  public int Slot{get;set;}public string Pair{get;set;}public string Rate{get;set;}public string Date{get;set;}public string Provider{get;set;}public string Fingerprint{get;set;}
 }
 internal static class FxConversion {
  internal static string Mode(string value){value=value??"off";if(!new[]{"off","copy","convert"}.Contains(value))throw new InvalidDataException("為替タッチの操作を選んでください。");return value;}
  internal static decimal Rate(FxDisplayedRate quote){decimal rate;DateTime date;if(quote==null||!Regex.IsMatch(quote.Pair??"",@"\A[A-Z]{3}/[A-Z]{3}\z")||quote.Pair.Substring(0,3)==quote.Pair.Substring(4)||!decimal.TryParse(quote.Rate,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out rate)||rate<=0||rate>1000000000000m||!DateTime.TryParseExact(quote.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))throw new InvalidDataException("表示済みの有効な為替レートがありません。為替枠を更新してください。");return rate;}
  internal static decimal Amount(string text){decimal amount;text=(text??"").Trim();if(text.Length==0||text.Length>40||!Regex.IsMatch(text,@"\A[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)\z")||!decimal.TryParse(text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out amount)||(amount < -1000000000000m||amount > 1000000000000m))throw new InvalidDataException("金額は小数点に「.」を使う数値で入力してください（上限1兆）。");return amount;}
  internal static decimal ConvertAmount(FxDisplayedRate quote,string amount,bool reverse){decimal value=Amount(amount),rate=Rate(quote);try{return reverse?value/rate:value*rate;}catch(OverflowException){throw new InvalidDataException("換算結果が大きすぎます。");}}
  internal static string Text(decimal value){return value.ToString("0.############################",CultureInfo.InvariantCulture);}
  internal static FxDisplayedRate Copy(FxDisplayedRate q){return new FxDisplayedRate{Slot=q.Slot,Pair=q.Pair,Rate=q.Rate,Date=q.Date,Provider=q.Provider,Fingerprint=q.Fingerprint};}
  internal static FxDisplayedRate From(InfoItem item,int slot,string hash){var q=new FxDisplayedRate{Slot=slot,Pair=item.Label,Rate=item.Value,Date=item.Time,Provider=item.Provider,Fingerprint=hash};Rate(q);return q;}
 }
 internal static class FxDesktopBridge {
  // Set only by the regular desktop process. No shell, SendInput or clipboard reads.
  internal static Func<FxDisplayedRate,bool,string> Execute;
  internal static string Run(FxDisplayedRate rate,bool calculator){FxConversion.Rate(rate);var action=Execute;if(action==null)throw new IOException("換算機能を使うには、エディターを通常起動してください。");return action(FxConversion.Copy(rate),calculator);}
 }
 internal sealed partial class InfoFeed {
  internal bool HasFxTouch(){lock(sync)return !disposed&&kind=="fx"&&FxConversion.Mode(config.FxTouchMode)!="off"&&config.EndpointId!=null;}
  internal Func<string> PrepareFxTouch(DisplayResult current,int page,int slot){
   lock(sync){if(disposed||busy||kind!="fx"||FxConversion.Mode(config.FxTouchMode)=="off"||current==null||current.Device!="KB7"||current.EndpointId!=config.EndpointId||current.Profile!=config.Profile||page!=config.Page||!InfoTiles.Slots(config).Contains(slot))return null;
    var owned=config.OwnedTiles.SingleOrDefault(t=>t.Slot==slot);var quote=(config.DisplayedFx??new FxDisplayedRate[0]).SingleOrDefault(q=>q.Slot==slot);
    if(owned==null||quote==null||quote.Fingerprint!=owned.Fingerprint||!WeatherTiles.Matches(owned,current,page))throw new IOException("この枠の表示済みレートを確認できません。為替表示を更新してください。");
    FxConversion.Rate(quote);var copy=FxConversion.Copy(quote);bool calculator=config.FxTouchMode=="convert";return ()=>FxDesktopBridge.Run(copy,calculator);
   }
  }
  void RememberFx(InfoFeedConfig c,InfoSnapshot data,int index,int slot,string hash){if(kind!="fx")return;var item=data.Items.ElementAtOrDefault(index);var next=(c.DisplayedFx??new FxDisplayedRate[0]).Where(q=>q.Slot!=slot).ToList();if(item!=null)next.Add(FxConversion.From(item,slot,hash));c.DisplayedFx=next.ToArray();}
  internal object OpenFx(int slot,bool calculator){FxDisplayedRate quote;lock(sync){if(disposed||busy||kind!="fx")throw new IOException("為替更新の完了後に操作してください。");var owned=config.OwnedTiles.SingleOrDefault(t=>t.Slot==slot);quote=(config.DisplayedFx??new FxDisplayedRate[0]).SingleOrDefault(q=>q.Slot==slot);if(owned==null||quote==null||quote.Fingerprint!=owned.Fingerprint)throw new IOException("先に為替枠を本体へ反映してください。");quote=FxConversion.Copy(quote);}string result=FxDesktopBridge.Run(quote,calculator);lock(sync)message=result;return Status();}
 }
}

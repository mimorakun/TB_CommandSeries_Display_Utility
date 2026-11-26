using System;using System.IO;using System.Linq;using System.Drawing;using System.Drawing.Drawing2D;using System.Globalization;using System.Security.Cryptography;
namespace DeviceDesk {
 public sealed class WeatherOwnedTile {public int Slot{get;set;}public string Record{get;set;}public string Fingerprint{get;set;}}
 internal static class WeatherTiles {
  internal static int Count(int count){if(count==0||count==1)return 1;if(count==2)return 2;throw new InvalidDataException("天気の表示サイズは1枠または2枠を選んでください。");}
  internal static int DefaultSecond(int slot){return slot%3<2?slot+1:slot-1;}
  internal static int[] Slots(WeatherConfig c){if(c.Profile<0||c.Profile>4||c.Page<0||c.Page>2||c.Slot<0||c.Slot>11)throw new InvalidDataException("表示先の枠を選んでください。");if(c.Tiles!=null)return WeatherCustomLayout.Slots(c.Tiles);if(Count(c.SlotCount)==1)return new[]{c.Slot};int second=c.SecondSlot??DefaultSecond(c.Slot);if(second<0||second>11||second==c.Slot)throw new InvalidDataException("2枠目は1枠目と異なる表示枠を選んでください。");return new[]{c.Slot,second};}
  internal static string Hash(byte[] rgba){using(var hash=SHA256.Create())return "v2:"+Convert.ToBase64String(hash.ComputeHash(rgba));}
  internal static bool Matches(WeatherOwnedTile tile,DisplayResult state,int page){return tile!=null&&IconActionCodec.IsCustom(state,page,tile.Slot)&&Convert.ToBase64String(IconActionCodec.Record(state,page,tile.Slot))==tile.Record;}
  internal static void Migrate(WeatherConfig c){c.PendingRemovals=DisplayPlacementRetirement.Normalize(c.PendingRemovals);Slots(c);if(c.OwnedTiles==null){c.OwnedTiles=new WeatherOwnedTile[0];if(c.Fingerprint!=null&&c.KeysRaw!=null){var state=new DisplayResult{Device="KB7",KeysRaw=c.KeysRaw};c.OwnedTiles=new[]{new WeatherOwnedTile{Slot=c.Slot,Record=Convert.ToBase64String(IconActionCodec.Record(state,c.Page,c.Slot)),Fingerprint=c.Fingerprint}};}}if(c.RetiredTiles==null)c.RetiredTiles=new WeatherOwnedTile[0];if(c.OwnedTiles.Any(t=>t==null||!Slots(c).Contains(t.Slot))||c.RetiredTiles.Any(t=>t==null||Slots(c).Contains(t.Slot))||c.OwnedTiles.Concat(c.RetiredTiles).Where(t=>t!=null).GroupBy(t=>t.Slot).Any(g=>g.Count()>1)||c.OwnedTiles.Length>12||c.RetiredTiles.Length>12||c.OwnedTiles.Concat(c.RetiredTiles).Any(t=>t==null||t.Slot<0||t.Slot>11||Convert.FromBase64String(t.Record??"").Length!=16))throw new InvalidDataException("天気枠の保存情報が不正です。");}
  internal static byte[][] Images(WeatherConfig c,WeatherReading r,bool foreground=false){if(c.Tiles!=null){WeatherCustomLayout.Slots(c.Tiles);return c.Tiles.Select(t=>WeatherCustomLayout.Image(c,r,t,foreground)).ToArray();}if(Count(c.SlotCount)==1)return new[]{WeatherMore.Image(c,r,foreground)};return new[]{Image(c,r,0,foreground),Image(c,r,1,foreground)};}
  static byte[] Image(WeatherConfig c,WeatherReading r,int part,bool foreground){string view=WeatherMore.View(c.View),unit=WeatherMore.Unit(c.WindUnit);
   if(part==0&&!view.StartsWith("forecast")){if(view!="current")return WeatherMore.Image(c,r,foreground);return WeatherData.Image(c.Location,r,c.BackgroundColor,foreground?0:c.BackgroundOpacity);}
   if(part==1&&view!="current"&&!view.StartsWith("forecast"))return WeatherData.Image(c.Location,r,c.BackgroundColor,foreground?0:c.BackgroundOpacity);
   using(var b=new Bitmap(142,148))using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(foreground?Color.Transparent:Color.FromArgb((int)Math.Round(c.BackgroundOpacity*255.0/100),ColorTranslator.FromHtml(WeatherData.ColorValue(c.BackgroundColor,c.BackgroundOpacity))));
    WeatherData.Text(g,c.Location.Label??c.Location.Name.Split('/')[0].Trim(),12,0,0,142,18);
    if(view.StartsWith("forecast")){var hours=WeatherMore.Forecast(r,view=="forecast3"?3:6).Skip(part*2).Take(2).ToArray();if(hours.Length==0)WeatherData.Text(g,"NO FORECAST",15,0,55,142,36);for(int i=0;i<hours.Length;i++){var h=hours[i];int y=22+60*i;WeatherData.Text(g,h.Time.Substring(8,2)+" "+h.Time.Substring(11,5),16,0,y,70,23);WeatherMore.Glyph(g,c.Location,new WeatherReading{Code=h.Code},76,y,54,40);WeatherData.Text(g,h.Temperature+"°C",25,0,y+23,77,33);WeatherData.Text(g,(h.Rain.HasValue?h.Rain+"%":"—"),15,79,y+34,61,22);}}
    else{WeatherData.Text(g,"HUMIDITY",11,0,21,142,17);WeatherData.Text(g,r.Humidity.HasValue?r.Humidity+"%":"—",27,0,36,142,31);WeatherData.Text(g,"UV",12,1,76,33,30);WeatherData.Text(g,r.Uv.HasValue?r.Uv.Value.ToString("0.0",CultureInfo.InvariantCulture):"—",27,35,72,106,36);WeatherData.Text(g,WeatherMore.Wind(r.WindMps,unit),23,0,112,142,31);}
    return WeatherMore.Pixels(b);
   }
  }
 }
}

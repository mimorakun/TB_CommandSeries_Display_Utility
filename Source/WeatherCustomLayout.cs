using System;using System.IO;using System.Linq;using System.Drawing;using System.Drawing.Drawing2D;using System.Globalization;
namespace DeviceDesk {
 public sealed class WeatherTileSpec {public int Slot{get;set;}public string View{get;set;}public int ForecastOffset{get;set;}}
 internal static class WeatherCustomLayout {
  internal static readonly string[] Views={"conditions","temperature","rain","humidity","uv","wind","details","current","forecast3","forecast6","forecast3-pair","forecast6-pair"};
  internal static int[] Slots(WeatherTileSpec[] tiles){if(tiles==null||tiles.Length<1||tiles.Length>12||tiles.Any(t=>t==null||t.Slot<0||t.Slot>11||!Views.Contains(t.View)||t.ForecastOffset<0||t.ForecastOffset>(t.View.EndsWith("-pair",StringComparison.Ordinal)?2:3))||tiles.Select(t=>t.Slot).Distinct().Count()!=tiles.Length)throw new InvalidDataException("天気は異なる1〜12枠を選び、各枠の表示内容を指定してください。");return tiles.Select(t=>t.Slot).ToArray();}
  internal static byte[] Image(WeatherConfig c,WeatherReading r,WeatherTileSpec tile,bool foreground){
   var simple=new WeatherConfig{Location=c.Location,View=tile.View,WindUnit=c.WindUnit,BackgroundColor=c.BackgroundColor,BackgroundOpacity=c.BackgroundOpacity};
   if(new[]{"humidity","uv","wind","current"}.Contains(tile.View))return WeatherMore.Image(simple,r,foreground);
   if(tile.View=="conditions")return WeatherData.Image(c.Location,r,c.BackgroundColor,foreground?0:c.BackgroundOpacity);
   if(tile.View=="details"){simple.SlotCount=2;simple.SecondSlot=1;simple.View="current";return WeatherTiles.Images(simple,r,foreground)[1];}
   if(tile.View.EndsWith("-pair",StringComparison.Ordinal))return PairImage(c,r,tile,foreground);
   if(tile.View.StartsWith("forecast")){var h=WeatherMore.Forecast(r,tile.View=="forecast3"?3:6).Skip(tile.ForecastOffset).FirstOrDefault();if(h!=null){var place=new WeatherLocation{Name=h.Time.Substring(5).Replace('T',' ')};return WeatherData.Image(place,new WeatherReading{Code=h.Code,Temperature=h.Temperature,Rain=h.Rain},c.BackgroundColor,foreground?0:c.BackgroundOpacity);}}
   using(var b=new Bitmap(142,148))using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(foreground?Color.Transparent:Color.FromArgb((int)Math.Round(c.BackgroundOpacity*255/100.0),ColorTranslator.FromHtml(WeatherData.ColorValue(c.BackgroundColor,c.BackgroundOpacity))));WeatherData.Text(g,c.Location.Label??c.Location.Name.Split('/')[0].Trim(),12,0,0,142,19);
    string label=tile.View=="temperature"?"TEMPERATURE":tile.View=="rain"?"RAIN":"FORECAST";string value=tile.View=="temperature"?r.Temperature+"°C":tile.View=="rain"?(r.Rain.HasValue?r.Rain+"%":"—"):"—";WeatherData.Text(g,label,13,0,28,142,23);WeatherData.Text(g,value,35,0,60,142,49);if(tile.View=="rain")WeatherData.Text(g,"TODAY MAX",12,0,119,142,22);return WeatherMore.Pixels(b);
   }
  }
  internal static WeatherHour[] PairHours(WeatherReading r,WeatherTileSpec tile){return WeatherMore.Forecast(r,tile.View=="forecast3-pair"?3:6).Skip(tile.ForecastOffset).Take(2).ToArray();}
  static byte[] PairImage(WeatherConfig c,WeatherReading r,WeatherTileSpec tile,bool foreground){using(var b=new Bitmap(142,148))using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(foreground?Color.Transparent:Color.FromArgb((int)Math.Round(c.BackgroundOpacity*255/100.0),ColorTranslator.FromHtml(WeatherData.ColorValue(c.BackgroundColor,c.BackgroundOpacity))));WeatherData.Text(g,c.Location.Label??c.Location.Name.Split('/')[0].Trim(),12,0,0,142,18);var hours=PairHours(r,tile);if(hours.Length==0)WeatherData.Text(g,"NO FORECAST",15,0,55,142,36);for(int i=0;i<hours.Length;i++){var h=hours[i];int y=22+60*i;WeatherData.Text(g,h.Time.Substring(8,2)+" "+h.Time.Substring(11,5),16,0,y,70,23);WeatherMore.Glyph(g,c.Location,new WeatherReading{Code=h.Code},76,y,54,40);WeatherData.Text(g,h.Temperature+"°C",25,0,y+23,77,33);WeatherData.Text(g,h.Rain.HasValue?h.Rain+"%":"—",15,79,y+34,61,22);}return WeatherMore.Pixels(b);}}
 }
}

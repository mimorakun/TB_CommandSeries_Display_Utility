using System;using System.IO;using System.Linq;using System.Threading;using System.Collections.Generic;using System.Web.Script.Serialization;
namespace DeviceDesk {
 internal static class BulkAutoTests {
  static void Check(bool value,string name){if(!value)throw new IOException("Bulk auto: "+name);}
  static string Settings(string path){var json=new JavaScriptSerializer();var d=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(path));d.Remove("Auto");d.Remove("NextDue");return json.Serialize(d);}
  internal static void Run(string directory){string folder=Path.Combine(directory,"bulk-auto-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);int io=0,network=0;
   var current=new DisplayResult{Success=true,Device="KB7",EndpointId="fixture",Profile=0,ActiveProfile=0,Raw="baseline",KeysRaw=Convert.ToBase64String(new byte[584]),Pages=Enumerable.Range(0,3).Select(_=>Enumerable.Repeat(254,12).ToArray()).ToArray()};
   Func<DisplayRequest,DisplayResult> device=q=>{io++;Check(q.Action=="read","no device writes");return current;};
   try{using(var gate=new SemaphoreSlim(1,1)){
    string file=Path.Combine(folder,"weather.json");using(var weather=new WeatherDisplay(gate,q=>false,file,device,q=>{network++;throw new IOException("network not allowed");},()=>DateTime.UtcNow)){
     bool denied=false;try{weather.Execute(new WeatherRequest{Action="auto",Auto=true});}catch(IOException){denied=true;}Check(denied&&io==0,"unconfigured weather rejected without device access");
     weather.Execute(new WeatherRequest{Action="save",Location=WeatherData.Presets[2],Page=1,Slot=4,BackgroundColor="#7538ff",BackgroundOpacity=42});int before=io;string baseline=Settings(file);
     weather.Execute(new WeatherRequest{Action="auto",Auto=true,Page=0,Slot=0,BackgroundOpacity=0});Check(((WeatherStatus)weather.Execute(new WeatherRequest{Action="status"})).Config.Auto,"weather enabled");
     Check(Settings(file)==baseline,"weather appearance and placement preserved");weather.Execute(new WeatherRequest{Action="auto",Auto=false});Check(!((WeatherStatus)weather.Execute(new WeatherRequest{Action="status"})).Config.Auto&&io==before,"weather off without device access");
    }
    file=Path.Combine(folder,"calendar.json");using(var calendar=new CalendarDisplay(gate,q=>false,file,q=>{network++;throw new IOException("network not allowed");},device)){
     bool denied=false;try{calendar.Execute(new CalendarDisplayRequest{Action="auto",Auto=true});}catch(IOException){denied=true;}Check(denied,"unconfigured calendar rejected");
     calendar.Execute(new CalendarDisplayRequest{Action="save",Source="google",Page=2,Slot=3,Slots=new[]{3,4},Layout="list",BackgroundColor="#7538ff",BackgroundOpacity=42,ShowTitles=true});int before=io;string baseline=Settings(file);
     calendar.Execute(new CalendarDisplayRequest{Action="auto",Auto=true,Slots=new[]{0},ShowTitles=false});Check(Settings(file)==baseline,"calendar titles, slots and connection preserved");
     calendar.Execute(new CalendarDisplayRequest{Action="auto",Auto=false});Check(io==before&&!new JavaScriptSerializer().Deserialize<CalendarDisplayConfig>(File.ReadAllText(file)).Auto,"calendar off without device access");
    }
    foreach(string kind in new[]{"fx","stocks","news"}){file=Path.Combine(folder,kind+".json");using(var info=new InfoFeed(kind,gate,q=>false,file,q=>{network++;throw new IOException("network not allowed");},device)){
     bool denied=false;try{info.Execute(new InfoFeedRequest{Action="auto",Auto=true});}catch(IOException){denied=true;}Check(denied,"unconfigured feed rejected");
     info.Execute(new InfoFeedRequest{Action="save",Source=kind,Query=InfoData.DefaultQuery(kind),IntervalMinutes=60,Page=1,Slots=new[]{2,3},Layout="list",BackgroundColor="#7538ff",BackgroundOpacity=42});int before=io;string baseline=Settings(file);
     info.Execute(new InfoFeedRequest{Action="auto",Auto=true,Query="ignored",Slots=new[]{0},BackgroundOpacity=0});Check(info.ModuleConfig().Auto&&Settings(file)==baseline,"feed data, appearance and slots preserved");
     info.Execute(new InfoFeedRequest{Action="auto",Auto=false});Check(!info.ModuleConfig().Auto&&io==before,"feed off without device access");
    }}
   }Check(network==0,"no network request while toggling");
   JsonFiles.Write(Path.Combine(directory,"bulk-auto-tests.json"),new{Passed=true,UnconfiguredRejected=true,AutoOnlyMutation=true,AppearancePlacementAndQueriesPreserved=true,ExternalRequests=network,DeviceWrites=0});
   }finally{foreach(string file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);}
  }
 }
}

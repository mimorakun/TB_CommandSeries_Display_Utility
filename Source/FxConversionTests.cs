using System;using System.IO;using System.Linq;using System.Threading;
namespace DeviceDesk {
 internal static class FxConversionTests {
  internal static void Check(bool value,string name){if(!value)throw new InvalidDataException("FX: "+name);}
  static void Reject(Action value,string name){bool rejected=false;try{value();}catch(InvalidDataException){rejected=true;}Check(rejected,name);}
  internal static void Run(string directory){
   var q=new FxDisplayedRate{Pair="USD/JPY",Rate="150.25",Date="2026-11-27",Provider="Fixture"};
   Check(FxConversion.ConvertAmount(q,"100",false)==15025m,"forward conversion");Check(FxConversion.ConvertAmount(q,"15025",true)==100m,"reverse conversion");Check(FxConversion.ConvertAmount(q,"0",false)==0m&&FxConversion.ConvertAmount(q,"-10",false)==-1502.5m,"zero and signed input");Check(FxConversion.Text(FxConversion.ConvertAmount(q,"0.1",false))=="15.025","decimal arithmetic");
   foreach(string value in new[]{"1+2","NaN","-79228162514264337593543950335","1e3","1,000","150;calc.exe","9999999999999999999999999999999999999999999"})Reject(()=>FxConversion.Amount(value),"invalid expression rejected");
   q.Rate="0";Reject(()=>FxConversion.Rate(q),"zero rate rejected");q.Rate="-2";Reject(()=>FxConversion.Rate(q),"negative rate rejected");q.Rate="150.25";q.Pair="USD/JPY;cmd";Reject(()=>FxConversion.Rate(q),"pair injection rejected");q.Pair="USD/JPY";q.Date="invalid";Reject(()=>FxConversion.Rate(q),"missing reference date rejected");Reject(()=>FxConversion.Mode("script"),"mode allowlist");Check(FxConversion.Mode(null)=="off","old settings disabled");
   InfoFeed.FxTouchTests(directory);
   JsonFiles.Write(Path.Combine(directory,"fx-conversion-tests.json"),new{Passed=true,HardwareIo=false,ExternalRequests=0,ClipboardWrites=0,Checks=new[]{"Exact decimal multiplication","Reverse division","Input bounds","No expression evaluation","Rate/date validation","Displayed not pending rate","Endpoint/profile/slot guard","Changed record rejection","Disabled has no side effects","Clipboard bridge opt-in","Persistence and displayed quote retention"}});
  }
 }
 internal sealed partial class InfoFeed {
  internal static void FxTouchTests(string directory){
   string folder=Path.Combine(directory,"fx-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);var prior=FxDesktopBridge.Execute;int calls=0;string copied=null;bool opened=false;
   try{using(var gate=new SemaphoreSlim(1,1))using(var service=new InfoFeed("fx",gate,c=>false,Path.Combine(folder,"fx.json"),c=>{throw new Exception("Unexpected external request");},c=>{throw new Exception("Unexpected HID request");})){
    var keys=new byte[584];keys[8]=1;keys[9]=11;keys[10]=1;
    var current=new DisplayResult{Success=true,Device="KB7",Profile=0,EndpointId="fixture",KeysRaw=Convert.ToBase64String(keys),Pages=Enumerable.Range(0,3).Select(_=>new int[12]).ToArray()};current.Pages[0][0]=DisplayTransaction.CustomWidget("KB7");
    service.config=new InfoFeedConfig{Source="fx",Query="USD/JPY",IntervalMinutes=60,FxTouchMode="convert",EndpointId="fixture",Profile=0,Page=0,Slot=0,Slots=new[]{0},Layout="list",PendingRemovals=new PendingDisplayRemoval[0],RetiredTiles=new WeatherOwnedTile[0],OwnedTiles=new[]{new WeatherOwnedTile{Slot=0,Record=Convert.ToBase64String(IconActionCodec.Record(current,0,0)),Fingerprint="displayed"}}};
    service.RememberFx(service.config,new InfoSnapshot{Items=new[]{new InfoItem{Label="USD/JPY",Value="150.25",Time="2026-11-27",Provider="Fixture"}}},0,0,"displayed");
    // Network data may already be newer while its image waits for idle input.
    service.snapshot=new InfoSnapshot{Items=new[]{new InfoItem{Label="USD/JPY",Value="999",Time="2026-11-28"}}};
    FxDesktopBridge.Execute=(quote,calculator)=>{calls++;copied=quote.Rate;opened=calculator;return "Fixture copied";};
    var action=service.PrepareFxTouch(current,0,0);FxConversionTests.Check(action!=null&&calls==0,"prepare is side effect free");action();FxConversionTests.Check(calls==1&&copied=="150.25"&&opened,"copy displayed rate and open calculator");
    service.config.FxTouchMode="copy";service.PrepareFxTouch(current,0,0)();FxConversionTests.Check(!opened&&calls==2,"copy-only option");
    service.config.FxTouchMode="off";FxConversionTests.Check(service.PrepareFxTouch(current,0,0)==null&&!service.HasFxTouch()&&calls==2,"off suppresses touch");service.config.FxTouchMode="convert";
    FxConversionTests.Check(service.PrepareFxTouch(current,1,0)==null&&service.PrepareFxTouch(current,0,1)==null,"other page and slot ignored");current.Profile=1;FxConversionTests.Check(service.PrepareFxTouch(current,0,0)==null,"other profile ignored");current.Profile=0;current.EndpointId="other";FxConversionTests.Check(service.PrepareFxTouch(current,0,0)==null,"other device ignored");current.EndpointId="fixture";
    keys[10]=2;current.KeysRaw=Convert.ToBase64String(keys);bool rejected=false;try{service.PrepareFxTouch(current,0,0);}catch(IOException){rejected=true;}FxConversionTests.Check(rejected&&calls==2,"changed physical record cannot copy");
    service.Persist();var restored=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<InfoFeedConfig>(File.ReadAllText(Path.Combine(folder,"fx.json")));FxConversionTests.Check(restored.DisplayedFx[0].Rate=="150.25"&&restored.FxTouchMode=="convert","confirmed quote persisted");
   }}finally{FxDesktopBridge.Execute=prior;foreach(var file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);}
  }
 }
}

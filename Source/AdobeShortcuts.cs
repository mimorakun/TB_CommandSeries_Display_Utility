using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Web.Script.Serialization;
namespace DeviceDesk {
 internal static class AdobeShortcuts {
  internal static void Add(List<IntegrationTemplate> list){
   using(var stream=typeof(AdobeShortcuts).Assembly.GetManifestResourceStream("Templates.adobe-shortcuts.json")){
    if(stream==null)throw new FileNotFoundException("Adobe shortcut catalog missing");
    using(var reader=new StreamReader(stream)){
     var rows=new JavaScriptSerializer{MaxJsonLength=1048576}.Deserialize<IntegrationTemplate[]>(reader.ReadToEnd());
     foreach(var row in rows){if(!row.Id.StartsWith("adobe-more-",StringComparison.Ordinal)||string.IsNullOrEmpty(row.Category)||string.IsNullOrEmpty(row.EnglishName)||row.Kind!="hotkey"||string.IsNullOrEmpty(row.TargetApp)||!row.SourceUrl.StartsWith("https://helpx.adobe.com/",StringComparison.Ordinal))throw new InvalidDataException("Invalid Adobe shortcut");list.Add(row);}
    }
   }
  }
  internal static void Tests(IntegrationTemplate[] items,string directory){
   var more=items.Where(t=>t.Id.StartsWith("adobe-more-",StringComparison.Ordinal)).ToArray();
   if(more.Length!=180||more.GroupBy(t=>t.App).Count()!=6||more.GroupBy(t=>t.App).Any(g=>g.Count()!=30))throw new InvalidDataException("Expanded Adobe catalog incomplete");
   foreach(var row in more){IconActionCodec.Validate(new IconBinding{Device="KB7",Kind=row.Kind,Keys=row.Keys,TargetApp=row.TargetApp,TemplateId=row.Id});if(row.Group!="Adobe"||string.IsNullOrEmpty(row.Note)||!string.IsNullOrEmpty(row.Macro)||row.SetupRequired)throw new InvalidDataException("Adobe shortcut fields invalid");}
   var adobe=items.Where(t=>t.Id.StartsWith("adobe-",StringComparison.Ordinal)).ToArray();
   if(adobe.GroupBy(t=>t.App+"|"+t.Keys).Any(g=>g.Count()>1))throw new InvalidDataException("Duplicate Adobe shortcut");
   if(more.Single(t=>t.Id=="adobe-more-pr-addedit").Keys!="Ctrl+K"||more.Single(t=>t.Id=="adobe-more-ae-precompose").Keys!="Ctrl+Shift+C"||more.Single(t=>t.Id=="adobe-more-lr-rating5").Keys!="5")throw new InvalidDataException("Adobe shortcut mapping changed");
   JsonFiles.Write(Path.Combine(directory,"adobe-shortcut-tests.json"),new{Passed=true,Added=more.Length,AdobeTotal=adobe.Length,Apps=adobe.Select(t=>t.App).Distinct().Count(),Categories=more.Select(t=>t.Category).Distinct().Count(),HardwareWrites=0,KeysSent=0,ExternalRequests=0});
  }
 }
}

using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Web.Script.Serialization;
namespace DeviceDesk {
 internal static class OfficeShortcuts {
  internal static void Add(List<IntegrationTemplate> list){
   using(var stream=typeof(OfficeShortcuts).Assembly.GetManifestResourceStream("Templates.office-shortcuts.json")){
    if(stream==null)throw new FileNotFoundException("Office shortcut catalog missing");
    using(var reader=new StreamReader(stream)){
     var rows=new JavaScriptSerializer{MaxJsonLength=1048576}.Deserialize<IntegrationTemplate[]>(reader.ReadToEnd());
     foreach(var row in rows){if(!row.Id.StartsWith("office-more-",StringComparison.Ordinal)||string.IsNullOrEmpty(row.Category)||string.IsNullOrEmpty(row.EnglishName)||row.Kind!="hotkey"||string.IsNullOrEmpty(row.TargetApp)||!row.SourceUrl.StartsWith("https://support.microsoft.com/",StringComparison.Ordinal))throw new InvalidDataException("Invalid Office shortcut");list.Add(row);}
    }
   }
  }
  internal static void Tests(IntegrationTemplate[] items,string directory){
   var more=items.Where(t=>t.Id.StartsWith("office-more-",StringComparison.Ordinal)).ToArray();
   if(more.Length!=180||more.GroupBy(t=>t.App).Count()!=5||more.Count(t=>t.App=="Excel")!=60||more.Count(t=>t.App=="Word")!=40||more.Count(t=>t.App=="PowerPoint")!=30||more.Count(t=>t.App=="Outlook（クラシック）")!=25||more.Count(t=>t.App=="OneNote")!=25)throw new InvalidDataException("Expanded Office catalog incomplete");
   foreach(var row in more){IconActionCodec.Validate(new IconBinding{Device="KB7",Kind=row.Kind,Keys=row.Keys,TargetApp=row.TargetApp,TemplateId=row.Id});if(row.Group!="Office"||string.IsNullOrEmpty(row.Note)||!string.IsNullOrEmpty(row.Macro)||row.SetupRequired)throw new InvalidDataException("Office shortcut fields invalid");}
   var office=items.Where(t=>t.Id.StartsWith("office-",StringComparison.Ordinal)).ToArray();
   if(office.GroupBy(t=>t.App+"|"+t.Keys).Any(g=>g.Count()>1))throw new InvalidDataException("Duplicate Office shortcut");
   if(more.Single(t=>t.Id=="office-more-excel-pastename").Keys!="F3"||more.Single(t=>t.Id=="office-more-word-heading2").Keys!="Ctrl+Alt+2"||more.Single(t=>t.Id=="office-more-outlook-forward").Keys!="Ctrl+F")throw new InvalidDataException("Office shortcut mapping changed");
   JsonFiles.Write(Path.Combine(directory,"office-shortcut-tests.json"),new{Passed=true,Added=more.Length,OfficeTotal=office.Length,Apps=office.Select(t=>t.App).Distinct().Count(),Categories=more.Select(t=>t.Category).Distinct().Count(),HardwareWrites=0,KeysSent=0,ExternalRequests=0});
  }
 }
}

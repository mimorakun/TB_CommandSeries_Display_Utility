using System;using System.IO;using System.Text;using System.Collections.Generic;using System.Web.Script.Serialization;
namespace DeviceDesk {
 internal static class ThemeFiles {
  static readonly object sync=new object();
  static string Store{get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","appearance.json");}}
  internal static string Validate(string value){if(value!="light"&&value!="dark")throw new InvalidDataException("Invalid display mode");return value;}
  static string Read(string path){try{if(!File.Exists(path)||new FileInfo(path).Length>1024)return "light";var data=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(path));string value;return data!=null&&data.Count==1&&data.TryGetValue("Theme",out value)?Validate(value):"light";}catch(IOException){return "light";}catch(UnauthorizedAccessException){return "light";}catch(ArgumentException){return "light";}catch(InvalidOperationException){return "light";}}
  internal static string Current(){lock(sync)return Read(Store);}
  static void Write(string path,string value){Validate(value);Directory.CreateDirectory(Path.GetDirectoryName(path));JsonFiles.Write(path,new{Theme=value});}
  internal static void Save(string value){lock(sync)Write(Store,value);}
  internal static byte[] Html(byte[] bytes){return Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("<html ","<html data-ui-theme=\""+Current()+"\" "));}
  internal static void Tests(string directory){string path=Path.Combine(directory,"theme-preference-test.json");try{
   if(File.Exists(path))File.Delete(path);if(Read(path)!="light")throw new IOException("Theme default changed");Write(path,"dark");if(Read(path)!="dark")throw new IOException("Dark preference not persisted");Write(path,"light");if(Read(path)!="light")throw new IOException("Light preference not persisted");
   foreach(string value in new[]{"auto","../dark","DARK","",null}){bool rejected=false;try{Write(path,value);}catch(InvalidDataException){rejected=true;}if(!rejected||Read(path)!="light")throw new IOException("Invalid theme modified the preference");}
   File.WriteAllText(path,"{invalid");if(Read(path)!="light")throw new IOException("Corrupt preference did not fall back");
   JsonFiles.Write(Path.Combine(directory,"theme-preference-tests.json"),new{Passed=true,DefaultLight=true,LightAndDarkSurviveReload=true,InvalidModesRejected=true,CorruptPreferenceSafe=true,HardwareIo=false,ExternalRequests=0});
  }finally{if(File.Exists(path))File.Delete(path);if(File.Exists(path+".tmp"))File.Delete(path+".tmp");}}
 }
}

using System;using System.IO;using System.Text;using System.Web.Script.Serialization;using System.Reflection;
namespace DeviceDesk {
 internal static class JsonFiles {internal static void Write(string path,object value){File.WriteAllText(path,new JavaScriptSerializer().Serialize(value),new UTF8Encoding(false));}}
 internal static class HostProcess {internal static string ExecutablePath{get{var entry=Assembly.GetEntryAssembly();if(entry==null||string.IsNullOrEmpty(entry.Location))throw new InvalidOperationException("起動アプリの場所を取得できません。");return Path.GetFullPath(entry.Location);}}}
}

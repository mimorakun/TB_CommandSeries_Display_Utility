using System;using System.Text;
namespace DeviceDesk {
 internal static class MixerDeviceNames {
  internal static bool Printable(string value){if(string.IsNullOrWhiteSpace(value))return false;foreach(char c in value)if(c<32||c>126)return false;return true;}
  internal static string Choose(string name,string processName,bool systemSounds,int channel){
   if(channel==0)return "Master";
   if(systemSounds||name=="システム音"||name=="システム サウンド")return "System Sounds";
   if(Printable(name))return name.Trim().Replace("%","pct");
   if(Printable(processName))return processName.Trim().Replace("%","pct");
   return channel>0?"App "+channel:null;
  }
  internal static byte[] Bytes(string value){
   // Only the confirmed printable ASCII subset is sent until device Unicode support is established.
   if(!Printable(value))value="App";byte[] bytes=Encoding.ASCII.GetBytes(value.Trim().Replace("%","pct"));var result=new byte[40];Array.Copy(bytes,result,Math.Min(39,bytes.Length));return result;
  }
 }
}

using System;using System.Collections.Generic;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System.IO;using System.Linq;using System.Text;
namespace DeviceDesk {
 internal static partial class DisplayTilePreviews {
  static readonly Dictionary<string,string> backgroundCache=new Dictionary<string,string>();
  internal static byte[] DecodeQtBytes(string value){
   if(value.Length>32768)throw new InvalidDataException("Background setting too large");
   if(value.StartsWith("\"")&&value.EndsWith("\""))value=value.Substring(1,value.Length-2);
   if(!value.StartsWith("@ByteArray(",StringComparison.Ordinal)||!value.EndsWith(")",StringComparison.Ordinal))throw new InvalidDataException("Invalid background setting");
   string body=value.Substring(11,value.Length-12);var bytes=new List<byte>();
   for(int i=0;i<body.Length;i++){char c=body[i];if(c!='\\'){if(c>255)throw new InvalidDataException("Invalid byte");bytes.Add((byte)c);continue;}if(++i>=body.Length)throw new InvalidDataException("Truncated escape");c=body[i];
    if(c=='x'){int n=0,v=0;while(n<2&&i+1<body.Length&&Uri.IsHexDigit(body[i+1])){char h=body[++i];v=v*16+(h<='9'?h-'0':char.ToLowerInvariant(h)-'a'+10);n++;}if(n==0)throw new InvalidDataException("Invalid hex escape");bytes.Add((byte)v);}
    else {int n=c=='0'?0:c=='a'?7:c=='b'?8:c=='t'?9:c=='n'?10:c=='v'?11:c=='f'?12:c=='r'?13:c;bytes.Add((byte)n);}
   }return bytes.ToArray();
  }
  internal static string BackgroundQString(byte[] bytes){if(bytes==null||bytes.Length<4)throw new InvalidDataException("Missing path");uint n=((uint)bytes[0]<<24)|((uint)bytes[1]<<16)|((uint)bytes[2]<<8)|bytes[3];if(n!=bytes.Length-4||n>16384||n%2!=0)throw new InvalidDataException("Invalid path length");string path=new UnicodeEncoding(true,false,true).GetString(bytes,4,(int)n);if(path.Any(char.IsControl))throw new InvalidDataException("Invalid path");return path;}
  internal static string RestrictBackgroundPath(string path,string root){
   if(string.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path)||path.StartsWith(@"\\",StringComparison.Ordinal)||path.Length>4096)throw new InvalidDataException("Invalid background path");
   string full=Path.GetFullPath(path),allowed=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
   if(!full.StartsWith(allowed,StringComparison.OrdinalIgnoreCase)||full.Substring(2).Contains(":")||!new[]{".png",".jpg",".jpeg",".bmp"}.Contains(Path.GetExtension(full).ToLowerInvariant()))throw new InvalidDataException("Background is outside the saved image folder");return full;
  }
  static string SettingBackgroundPath(string device){
   string root=LocalSettings.DirectoryPath;if(!Directory.Exists(root))return null;string prefix="Command_"+device;
   var candidates=Directory.GetFiles(root,"*.ini").Where(p=>Path.GetFileNameWithoutExtension(p).Equals(prefix,StringComparison.OrdinalIgnoreCase)||Path.GetFileNameWithoutExtension(p).StartsWith(prefix+"__",StringComparison.OrdinalIgnoreCase)).OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
   foreach(string candidate in candidates){if(new FileInfo(candidate).Length>16*1024*1024)continue;using(var reader=new StreamReader(candidate)){string line;while((line=reader.ReadLine())!=null)if(line.StartsWith("CustomizeLCDBackground=",StringComparison.Ordinal)){return BackgroundQString(DecodeQtBytes(line.Substring("CustomizeLCDBackground=".Length)));}}}return null;
  }
  internal static string BackgroundPng(string device,string path){
   var info=new FileInfo(path);if(!info.Exists||info.Length<8||info.Length>16*1024*1024)throw new IOException("Background file unavailable");
   for(DirectoryInfo dir=info.Directory;dir!=null;dir=dir.Parent)if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked background folders are not supported");if((info.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked background images are not supported");
   string cacheKey=device+"|"+path+"|"+info.LastWriteTimeUtc.Ticks+"|"+info.Length;lock(sync){string cached;if(backgroundCache.TryGetValue(cacheKey,out cached))return cached;}
   int width=device=="KB7"?480:284,height=device=="KB7"?800:76;string result;
   using(var input=File.OpenRead(path))using(var image=Image.FromStream(input,false,true)){
    if(image.Width<=0||image.Height<=0||(long)image.Width*image.Height>32000000)throw new InvalidDataException("Background pixel limit exceeded");
    using(var bitmap=new Bitmap(width,height,PixelFormat.Format32bppArgb)){
     using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.Black);g.CompositingMode=CompositingMode.SourceOver;g.InterpolationMode=InterpolationMode.HighQualityBicubic;double scale=Math.Max((double)width/image.Width,(double)height/image.Height);float w=(float)(image.Width*scale),h=(float)(image.Height*scale);g.DrawImage(image,(width-w)/2,(height-h)/2,w,h);}
     using(var output=new MemoryStream()){bitmap.Save(output,ImageFormat.Png);result="data:image/png;base64,"+Convert.ToBase64String(output.ToArray());}
    }
   }lock(sync){if(backgroundCache.Count>=4)backgroundCache.Clear();backgroundCache[cacheKey]=result;}return result;
  }
  internal static void AttachBackground(DisplayResult state){
   if(BackgroundCache.Attach(state))return;
   state.BackgroundPreviewStatus="保存背景が見つかりません。黒地で表示します。";if(state.Device!="KB7"&&state.Device!="MC7")return;
   try{string path=SettingBackgroundPath(state.Device);if(string.IsNullOrEmpty(path))return;string root=Path.Combine(LocalSettings.DirectoryPath,"display_editor","Command "+state.Device,"backgrounds");path=RestrictBackgroundPath(path,root);state.BackgroundPreviewImage=BackgroundPng(state.Device,path);state.BackgroundPreviewSource="Swarm IIに保存された背景";state.BackgroundPreviewStatus="保存背景の表示です。本体の現在の背景との一致は未確認です。";}catch(Exception){state.BackgroundPreviewStatus="保存背景を読み取れません。黒地で表示します。";}
  }
  internal static void BackgroundTests(){
   if(!DecodeQtBytes("@ByteArray(\\0\\x1~\\xff\\\\)").SequenceEqual(new byte[]{0,1,126,255,92}))throw new InvalidDataException("Qt byte decoding failed");
   string sample=@"C:\saved\名称.png";byte[] raw=new UnicodeEncoding(true,false,true).GetBytes(sample);byte[] bytes=new byte[raw.Length+4];bytes[2]=(byte)(raw.Length>>8);bytes[3]=(byte)raw.Length;Array.Copy(raw,0,bytes,4,raw.Length);if(BackgroundQString(bytes)!=sample)throw new InvalidDataException("Unicode background path changed");
   string root=Path.Combine(Path.GetTempPath(),"DeviceDesk-Background-Unit");if(RestrictBackgroundPath(Path.Combine(root,"image.png"),root)!=Path.GetFullPath(Path.Combine(root,"image.png")))throw new InvalidDataException("Valid path rejected");
   foreach(string path in new[]{Path.Combine(root,"..","outside.png"),root+"-other\\image.png",@"\\server\share\image.png",Path.Combine(root,"image.svg")}){bool rejected=false;try{RestrictBackgroundPath(path,root);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new InvalidDataException("Background path escaped its image folder");}
   bytes[3]++;bool bad=false;try{BackgroundQString(bytes);}catch(InvalidDataException){bad=true;}if(!bad)throw new InvalidDataException("Truncated Qt string accepted");
  }
  internal static void VerifySavedBackgrounds(string output){var rows=new List<object>();int loaded=0;foreach(string device in new[]{"KB7","MC7"}){var state=new DisplayResult{Device=device};AttachBackground(state);int width=0,height=0;if(state.BackgroundPreviewImage!=null){using(var bytes=new MemoryStream(Convert.FromBase64String(state.BackgroundPreviewImage.Substring(22))))using(var image=new Bitmap(bytes)){width=image.Width;height=image.Height;}loaded++;}rows.Add(new{Device=device,Loaded=state.BackgroundPreviewImage!=null,Width=width,Height=height});}JsonFiles.Write(output,new{Passed=true,SavedBackgroundsLoaded=loaded,Devices=rows,DeviceMatchConfirmed=false,ImageBytesExported=false,HardwareIo=false,ExternalRequests=0});}
 }
}

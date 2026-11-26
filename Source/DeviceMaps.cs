// Reads allowlisted vector resources from the locally installed Swarm II.
// No vendor binary is loaded and no vendor artwork is bundled in DeviceDesk.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace DeviceDesk {
 internal sealed class MapRequest {public string Device {get;set;}public string Layout {get;set;}}
 internal sealed class MapAsset {internal string Module,Hash;internal int Offset,Length;internal bool Compressed;internal MapAsset(string module,string hash,int offset,int length,bool compressed){Module=module;Hash=hash;Offset=offset;Length=length;Compressed=compressed;}}
 internal static partial class DeviceMaps {
  static readonly Dictionary<string,string> cache=new Dictionary<string,string>();
  static string Resource(string name) {
   MapAsset a;if(!Assets.TryGetValue(name,out a))throw new InvalidDataException("未対応の製品画像です。");
   string result;lock(cache){if(cache.TryGetValue(name,out result))return result;
    string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Turtle Beach Swarm II","Data","Devices",a.Module,a.Module+".dll");
    if(!File.Exists(path))throw new IOException("Swarm IIの製品画像が見つかりません。画像を使うにはSwarm II本体を残してください。");
    using(var file=File.OpenRead(path))using(var sha=SHA256.Create()) {
     string hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();if(hash!=a.Hash)throw new IOException("Swarm IIの画像モジュールの版が変わっています。位置情報の更新が必要です。");
     file.Position=a.Offset;byte[] bytes=new byte[a.Length];int offset=0;while(offset<bytes.Length){int n=file.Read(bytes,offset,bytes.Length-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
     if(a.Compressed){if(bytes.Length<10)throw new InvalidDataException("画像データが短すぎます。");using(var input=new MemoryStream(bytes,6,bytes.Length-10))using(var zip=new DeflateStream(input,CompressionMode.Decompress))using(var output=new MemoryStream()){zip.CopyTo(output);if(output.Length>2*1024*1024)throw new InvalidDataException("画像のサイズが大きすぎます。");bytes=output.ToArray();}}
     result=Encoding.UTF8.GetString(bytes);cache[name]=result;return result;
    }
   }
  }
  internal static object Read(MapRequest request) {
   if(request==null || !new[]{"KB7","KP7","MC7"}.Contains(request.Device) || !new[]{null,"US","JP","side"}.Contains(request.Layout))throw new InvalidDataException("製品画像の指定が不正です。");
   string name=request.Device+"-"+(request.Device=="KB7"?(request.Layout=="JP"?"JP":"US"):request.Device=="MC7"&&request.Layout=="side"?"side":"main");
   var doc=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(new StringReader(Resource(name)),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))doc.Load(reader);
   if(request.Device!="MC7"&&Assets.ContainsKey(request.Device+"-base")){var backdrop=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(new StringReader(Resource(request.Device+"-base")),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))backdrop.Load(reader);var group=doc.CreateElement("g",doc.DocumentElement.NamespaceURI);group.SetAttribute("class","map-underlay");foreach(XmlNode node in backdrop.DocumentElement.ChildNodes)group.AppendChild(doc.ImportNode(node,true));doc.DocumentElement.PrependChild(group);}
   string printName=request.Device+"-print-"+(request.Device=="KB7"?(request.Layout=="JP"?"JP":"US"):"main");if(Assets.ContainsKey(printName)){var labels=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(new StringReader(Resource(printName)),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))labels.Load(reader);var group=doc.CreateElement("g",doc.DocumentElement.NamespaceURI);group.SetAttribute("class","map-underlay");foreach(XmlNode node in labels.DocumentElement.ChildNodes)group.AppendChild(doc.ImportNode(node,true));doc.DocumentElement.AppendChild(group);}
   var elements=doc.GetElementsByTagName("*").Cast<XmlElement>().ToArray();int regions=0;
   foreach(var element in elements){
    if(new[]{"script","foreignObject","iframe","animate","set"}.Contains(element.LocalName)){if(element.ParentNode!=null)element.ParentNode.RemoveChild(element);continue;}
    foreach(XmlAttribute attribute in element.Attributes.Cast<XmlAttribute>().ToArray())if(attribute.Name.StartsWith("on",StringComparison.OrdinalIgnoreCase) || attribute.LocalName=="href" && !attribute.Value.StartsWith("#",StringComparison.Ordinal))element.RemoveAttributeNode(attribute);
    if(element.ParentNode is XmlElement && ((XmlElement)element.ParentNode).GetAttribute("class")=="map-underlay")continue;bool underlay=false;for(XmlNode a=element.ParentNode;a is XmlElement;a=a.ParentNode)if(((XmlElement)a).GetAttribute("class")=="map-underlay")underlay=true;if(underlay)continue;
    Match match=Regex.Match(element.GetAttribute("id"),@"^(?:KEY|LED)_(\d+)$");if(!match.Success)continue;
    bool nested=false;for(XmlNode parent=element.ParentNode;parent is XmlElement;parent=parent.ParentNode)if(Regex.IsMatch(((XmlElement)parent).GetAttribute("id"),@"^(?:KEY|LED)_\d+$")){nested=true;break;}if(nested)continue;
    string id=match.Groups[1].Value;element.SetAttribute("data-map-key",id);element.SetAttribute("tabindex","0");element.SetAttribute("role","button");element.SetAttribute("aria-label","キー "+id);element.SetAttribute("class","device-map-region");regions++;
   }
   doc.DocumentElement.SetAttribute("class","product-map");doc.DocumentElement.SetAttribute("aria-label",request.Device+"の製品画像");
   return new{Svg=doc.DocumentElement.OuterXml,Regions=regions,Source="このPCにインストールされたSwarm II",Device=request.Device};
  }
 }
}

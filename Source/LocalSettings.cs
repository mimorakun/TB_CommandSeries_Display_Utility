using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DeviceDesk {
    internal static class LocalSettings {
        internal static string DirectoryPath {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Turtle Beach","Swarm II","Setting"); }
        }
        internal static List<string> Files(string device) {
            string prefix=device=="Stealth Pro II" ? "STEALTH_PRO_II" : "COMMAND_"+device;
            if(!Directory.Exists(DirectoryPath))return new List<string>();
            return Directory.GetFiles(DirectoryPath).Where(p=>{
                string n=Path.GetFileName(p);string stem=Path.GetFileNameWithoutExtension(n);
                return (n.EndsWith(".ini",StringComparison.OrdinalIgnoreCase) || n.EndsWith(".dat",StringComparison.OrdinalIgnoreCase)) &&
                    (stem.Equals(prefix,StringComparison.OrdinalIgnoreCase) || stem.StartsWith(prefix+"_",StringComparison.OrdinalIgnoreCase));
            }).OrderBy(p=>p).ToList();
        }
        internal static List<string[]> Schema(string path) {
            var result=new List<string[]>();string section="";var prefix=new StringBuilder(512);long length=0;int equals=-1;
            Action finish=()=>{
                string text=prefix.ToString();
                if(text.StartsWith("[") && text.EndsWith("]") && length==text.Length)section=text.Substring(1,text.Length-2);
                else if(equals>=0 && equals<text.Length && !text.StartsWith(";") && !text.StartsWith("#"))
                    result.Add(new[]{section,text.Substring(0,equals),text.IndexOf("@ByteArray(",StringComparison.Ordinal)>=0 ? "保存データ":"テキスト",(length-equals-1).ToString("N0")+" 文字"});
                prefix.Clear();length=0;equals=-1;
            };
            // Count long encoded values without retaining megabytes of settings or macro data.
            using(var reader=new StreamReader(path)) {
                var buffer=new char[8192];int count;
                while((count=reader.Read(buffer,0,buffer.Length))>0)
                    for(int i=0;i<count;i++) {
                        char c=buffer[i];if(c=='\r')continue;if(c=='\n'){finish();continue;}
                        if(c=='=' && equals<0 && length<int.MaxValue)equals=(int)length;
                        if(prefix.Length<512)prefix.Append(c);length++;
                    }
                if(length>0)finish();
            }
            return result;
        }
        internal static void Backup(string device,string destination) {
            var files=Files(device);if(files.Count==0)throw new InvalidOperationException("保存済み設定が見つかりません。");
            var contents=new List<Tuple<string,byte[]>>();
            // Read all source files before creating the archive. Never modify source settings.
            foreach(string file in files)contents.Add(Tuple.Create(Path.GetFileName(file),File.ReadAllBytes(file)));
            using(var stream=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)) {
                foreach(var item in contents) {
                    var entry=zip.CreateEntry(item.Item1,CompressionLevel.Optimal);
                    using(var output=entry.Open())output.Write(item.Item2,0,item.Item2.Length);
                }
                var info=zip.CreateEntry("DeviceDesk-backup.txt");
                using(var writer=new StreamWriter(info.Open(),new UTF8Encoding(false))) {
                    writer.WriteLine("DeviceDesk local settings backup");writer.WriteLine("Device: "+device);
                    writer.WriteLine("Created: "+DateTimeOffset.Now.ToString("o"));
                    writer.WriteLine("Source files were read without changing them. Device onboard memory was not read.");
                    writer.WriteLine("The source application may have been running; cross-file consistency is not guaranteed.");
                }
            }
        }
    }
}

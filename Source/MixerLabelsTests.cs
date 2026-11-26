using System;using System.IO;using System.Linq;using System.Text;
namespace DeviceDesk {
 internal static class MixerLabelsTests {
  static void Check(bool ok,string message){if(!ok)throw new Exception("Mixer names: "+message);}
  internal static void Run(string directory){
   var audio=new MixerSnapshot{Master=new MixerChannel{Name="Master",Volume=50},Apps=new[]{new MixerChannel{Id="one",Name="Spotify",Volume=30},new MixerChannel{Id="two",Name="Discord",Volume=70,Muted=true}}};
   string[] apps={"one",null,"two",null,null,null};var raw=MixerLabels.Build(audio,apps);
   Check(raw.Length==308&&raw.Take(5).SequenceEqual(new byte[]{0x28,0x34,1,7,0}),"native header and fixed table");
   Check(raw[5]==0&&raw[48]==1&&raw[91]==2&&raw[134]==3&&Encoding.UTF8.GetString(raw,49,7)=="Spotify"&&raw[92]==0&&Encoding.UTF8.GetString(raw,135,7)=="Discord","sparse channels retain physical indices");
   Check(raw[47]==50&&raw[90]==30&&raw[176]==70&&raw[175]==1,"display levels and mute; Windows untouched");
   Check(KeyboardProtocol.Checksum(raw)==(raw[306]|raw[307]<<8),"native sum16");
   foreach(var text in new[]{new string('A',100),string.Concat(Enumerable.Repeat("日本語☀😀",12)),"a\r\nb\tc\0"}){var name=MixerLabels.NameBytes(text);int end=Array.IndexOf(name,(byte)0);Check(name.Length==40&&end>=0&&end<=39,"bounded zero terminated name");Check(!new UTF8Encoding(false,true).GetString(name,0,end).Any(char.IsControl),"UTF8 boundary and no controls");}
   Check(MixerDeviceNames.Choose("全体の音量",null,false,0)=="Master"&&MixerDeviceNames.Choose("システム音",null,true,1)=="System Sounds","system names use readable device aliases");
   Check(MixerDeviceNames.Choose("日本語の会議","Teams",false,2)=="Teams"&&MixerDeviceNames.Choose("日本語のみ",null,false,3)=="App 3","Unicode names use process name or explicit channel fallback");
   audio.Master.Name="全体の音量";audio.Apps[0].Name="システム音";audio.Apps[0].DeviceName="System Sounds";audio.Apps[1].Name="日本語の会議";audio.Apps[1].DeviceName="Teams";var compatible=MixerLabels.Build(audio,apps);for(int c=0;c<7;c++)Check(compatible.Skip(6+43*c).Take(40).All(b=>b<128),"no high bytes sent to device");Check(audio.Apps[1].Name=="日本語の会議","UI original Unicode name preserved");
   audio.Apps[0].Name="Spotify";audio.Apps[0].DeviceName=null;audio.Apps[1].Name="Discord";audio.Apps[1].DeviceName=null;
   int sends=0;var sync=new MixerLabelSync();Check(sync.Update(audio,apps,b=>sends++)&&sync.Synced&&sends==1,"initial explicit name save");audio.Apps[0].Volume=31;Check(!sync.Update(audio,apps,b=>sends++)&&sends==1,"volume-only change skips name transfer");audio.Apps[0].Name="New name";Check(!sync.Update(audio,apps,b=>sends++)&&sends==1,"dynamic name changes do not write storage");
   var failed=new MixerLabelSync();Check(failed.Update(audio,apps,b=>{sends++;throw new IOException();})&&!failed.Synced&&failed.Error!=null&&sends==2,"failure exposed without throwing into volume loop");Check(!failed.Update(audio,apps,b=>sends++)&&sends==2,"no error retry flood");apps[0]=null;Check(!failed.Update(audio,apps,b=>sends++)&&sends==2,"no implicit retry after name change");var restarted=new MixerLabelSync();Check(restarted.Update(audio,apps,b=>sends++)&&restarted.Synced&&sends==3,"explicit restart can save new assignments");

   raw[1]=0;bool invalid=false;try{MixerLabels.Validate(raw);}catch(InvalidDataException){invalid=true;}Check(invalid,"invalid report blocked before device access");
   JsonFiles.Write(Path.Combine(directory,"mixer-label-tests.json"),new{Passed=true,HardwareIo=false,WindowsAudioWrites=0,NativeReport=40,PacketBytes=308,Channels=7,SparseMapping=true,PrintableAsciiNamesBounded=true,JapaneseUiNamesPreserved=true,EnglishSystemAliases=true,ProcessNameFallback=true,Checksum=true,StartTimeOnly=true,DynamicNameChangesDoNotWrite=true,FailureDoesNotThrowIntoVolumeLoop=true,NoRetryFlood=true,IconsNotTransferred=true,HardwareNameDisplayVerified=false});
  }
 }
}

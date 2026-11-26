using System;using System.IO;using System.Linq;using System.Text;
namespace DeviceDesk {
 internal static class MixerLabels {
  // Native COMMAND_KB7.dll 1802DC700..1802DC862 (offline trace):
  // report 28 / LE length 0134 / count / reserved, seven 43-byte entries,
  // each channel index, 40-byte zero-terminated name, mute flag, volume; sum16 at 306.
  internal static byte[] NameBytes(string value){
   return MixerDeviceNames.Bytes(value);
  }
  internal static byte[] Build(MixerSnapshot audio,string[] apps){
   if(audio==null||audio.Master==null||audio.Apps==null||apps==null||apps.Length!=6)throw new InvalidDataException("ミキサーの表示名を確認できません。");
   var raw=new byte[308];raw[0]=0x28;raw[1]=0x34;raw[2]=1;raw[3]=7;
   for(int channel=0;channel<7;channel++){
    var app=channel==0?audio.Master:string.IsNullOrEmpty(apps[channel-1])?null:audio.Apps.FirstOrDefault(a=>a.Id==apps[channel-1]);
    if(channel>0&&!string.IsNullOrEmpty(apps[channel-1])&&app==null)throw new IOException("割り当てたアプリが終了しました。一覧を読み直してください。");
    if(app!=null&&(app.Volume<0||app.Volume>100))throw new InvalidDataException("音量の範囲が不正です。");
    int offset=5+43*channel;raw[offset]=(byte)channel;Array.Copy((app==null?new byte[40]:NameBytes(MixerDeviceNames.Choose(app.DeviceName??app.Name,null,false,channel))),0,raw,offset+1,40);
    raw[offset+41]=(byte)(app!=null&&app.Muted?1:0);raw[offset+42]=(byte)(app==null?0:app.Volume);
   }
   int checksum=KeyboardProtocol.Checksum(raw);raw[306]=(byte)checksum;raw[307]=(byte)(checksum>>8);Validate(raw);return raw;
  }
  internal static void Validate(byte[] raw){
   if(raw==null||raw.Length!=308||raw[0]!=0x28||raw[1]!=0x34||raw[2]!=1||raw[3]!=7||raw[4]!=0||KeyboardProtocol.Checksum(raw)!=(raw[306]|raw[307]<<8))throw new InvalidDataException("ミキサー表示名の形式が不正です。");
   var ascii=Encoding.ASCII;
   for(int channel=0;channel<7;channel++){int offset=5+43*channel;if(raw[offset]!=channel||raw[offset+40]!=0||raw[offset+41]>1||raw[offset+42]>100)throw new InvalidDataException("ミキサー表示名の枠が不正です。");int end=Array.IndexOf(raw,(byte)0,offset+1,40);string name=ascii.GetString(raw,offset+1,end-offset-1);if(raw.Skip(offset+1).Take(end-offset-1).Any(b=>b<32||b>126||b==37)||name.Any(char.IsControl)||raw.Skip(end).Take(offset+41-end).Any(b=>b!=0))throw new InvalidDataException("ミキサー表示名が不正です。");}
  }
  internal static string Signature(byte[] raw){Validate(raw);var names=(byte[])raw.Clone();for(int i=0;i<7;i++){names[5+43*i+41]=0;names[5+43*i+42]=0;}names[306]=names[307]=0;return Convert.ToBase64String(names);}
 }
 internal sealed class MixerLabelSync {
  string last;internal bool Synced{get;private set;}internal string Error{get;private set;}
  // Explicit start-time save only: never follow dynamic session-name changes.
  internal bool Update(MixerSnapshot audio,string[] apps,Action<byte[]> send){if(last!=null)return false;var raw=MixerLabels.Build(audio,apps);string signature=MixerLabels.Signature(raw);if(signature==last)return false;last=signature;Synced=false;Error=null;try{send(raw);Synced=true;}catch(Exception){Error="本体のアプリ名を更新できません。ミキサーを停止して開始し直してください。";}return true;}
 }
}

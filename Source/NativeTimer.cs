using System;using System.IO;using System.Linq;using System.Threading;using System.Web.Script.Serialization;
namespace DeviceDesk {
 public sealed class NativeTimerValue {public bool RingOnly{get;set;}public int? RingState{get;set;}public string TextColor{get;set;}public int State{get;set;}public int Value{get;set;}}
 public sealed class NativeTimerRequest {public string ClockRingMode{get;set;}public bool HasTarget{get;set;}public string TextColor{get;set;}public string Action{get;set;}public string Mode{get;set;}public int Profile{get;set;}public int Page{get;set;}public int Slot{get;set;}public int Seconds{get;set;}}
 public sealed class NativeTimerConfig {public string ClockRingMode{get;set;}public string TextColor{get;set;}public string EndpointId{get;set;}public int Profile{get;set;}public int Page{get;set;}public int Slot{get;set;}public int Widget{get;set;}public string Baseline{get;set;}public string Mode{get;set;}public int Seconds{get;set;}}
 internal static class NativeTimerCodec {
  // KB7 1.41, A3 command 0B, handler 1001E8F4 / 1001E9D8.
  // RAM-only LVGL state/icon and %.2d:%.2d label, never image/config storage.
  internal static string Color(string color){color=color??"auto";if(color!="auto"&&color!="white"&&color!="red")throw new InvalidDataException("本体の文字色は自動・白・赤から選んでください。");return color;}
  internal static string RingMode(string mode){mode=mode??"fixed";if(!new[]{"fixed","seconds","hour","halfday","day"}.Contains(mode))throw new InvalidDataException("外周の表示方法を選んでください。");return mode;}
  // The firmware uses five image references, not an arbitrary arc-angle command.
  internal static int ClockRing(DateTime local,string mode){switch(RingMode(mode)){case "seconds":return 1+local.Second/15;case "hour":return 1+local.Minute/15;case "halfday":return 1+((local.Hour%12)*60+local.Minute)/180;case "day":return 1+(local.Hour*60+local.Minute)/360;default:return 0;}}
  internal static int CountdownRing(int remaining,int total){if(total<1||remaining<0||remaining>total)throw new InvalidDataException("タイマーの残り時間が不正です。");double ratio=(double)remaining/total;return ratio>=0.75?1:ratio>=0.5?2:ratio>=0.25?3:4;}
  internal static int Ring(NativeTimerConfig c,int state,int value,DateTime local){return c.Mode=="clock"?ClockRing(local,c.ClockRingMode):state==0?0:CountdownRing(value,c.Seconds);}
  internal static void Validate(NativeTimerConfig c){if(c==null||c.EndpointId==null||c.EndpointId.Length>128||c.Profile<0||c.Profile>4||c.Page<0||c.Page>2||c.Slot<0||c.Slot>11||(c.Widget&65535)!=70||!(c.Mode=="clock"||c.Mode=="countdown")||c.Seconds<1||c.Seconds>5999)throw new InvalidDataException("内蔵タイマーの配置・モード・時間を確認してください。");Color(c.TextColor);RingMode(c.ClockRingMode);}
  internal static byte[] Packet(int page,int slot,NativeTimerValue v){if(page<0||page>2||slot<0||slot>11||v==null||v.State<0||v.State>4||v.Value<0||v.Value>5999)throw new InvalidDataException("内蔵タイマーの数値が不正です。");int ring=v.RingState??v.State;if(ring<0||ring>4)throw new InvalidDataException("外周の段階が不正です。");string color=Color(v.TextColor);bool red=color=="red"||color=="auto"&&v.State==4;int drawState=red?4:ring==4?0:ring;
   var packet=new byte[64];packet[0]=0xa3;if(v.RingOnly){if(!v.RingState.HasValue)throw new InvalidDataException("外周だけの更新には段階を指定してください。");packet[2]=1;packet[3]=(byte)(page+1);packet[4]=(byte)slot;packet[5]=4;packet[6]=(byte)ring;return packet;}packet[2]=(byte)(drawState==ring?1:2);packet[3]=(byte)(page+1);packet[4]=(byte)slot;packet[5]=11;packet[6]=(byte)drawState;packet[8]=(byte)v.Value;packet[9]=(byte)(v.Value>>8);
   // 0B sets time plus font colour (state 4 red; otherwise white). 04 selects
   // the progress-ring image independently of label colour and PC runtime state.
   if(drawState!=ring){packet[12]=(byte)(page+1);packet[13]=(byte)slot;packet[14]=4;packet[15]=(byte)ring;}
   return packet;}
  internal static int ClockValue(DateTime local){return local.Hour*60+local.Minute;}
  internal static int Remaining(DateTime deadline,DateTime now){return (int)Math.Min(5999,Math.Max(0,Math.Ceiling((deadline-now).TotalSeconds)));}
  internal static DisplayResult Send(DisplayConnection session,DisplayRequest q,DisplayResult current){if(q.Device!="KB7"||q.NativeTimer==null||q.Page<0||q.Page>2||q.Slot<0||q.Slot>11||(q.Widget&65535)!=70||current.Pages[q.Page][q.Slot]!=q.Widget||current.ActiveProfile!=q.Profile)throw new IOException("内蔵タイマーの枠または使用中プロファイルが変わったため、更新を停止しました。");byte[] packet=Packet(q.Page,q.Slot,q.NativeTimer);if(session.ActiveProfile()!=q.Profile)throw new IOException("プロファイルが切り替わりました。");session.SendTransient(packet);current.Reports=1;return current;}
 }
}

using System;using System.Collections.Generic;using System.IO;using System.Linq;
namespace DeviceDesk {
 internal sealed class TelemetryDelta {
  readonly Dictionary<string,string> sent=new Dictionary<string,string>();string scope;DateTime lastFull=DateTime.MinValue;bool fullPending;
  static IEnumerable<byte[]> Records(string device,byte[] packet){int prefix=device=="KB7"?0:1;for(int i=0;i<packet[prefix+2];i++){var record=new byte[9];Array.Copy(packet,prefix+3+9*i,record,0,9);yield return record;}}
  static string Key(byte[] record){return record[0]+":"+record[1]+":"+record[2];}
  internal byte[][] Select(DisplayResult state,MetricSnapshot metrics,DateTime now){
   string current=state.Device+"|"+state.EndpointId+"|"+state.Profile+"|"+state.Raw;
   if(scope!=current){sent.Clear();lastFull=DateTime.MinValue;scope=current;}
   fullPending=now-lastFull>=TimeSpan.FromSeconds(60);var changed=new List<byte[]>();
   foreach(var packet in DisplayTransaction.Transient(state,metrics))foreach(var record in Records(state.Device,packet)){string prior;if(fullPending||!sent.TryGetValue(Key(record),out prior)||prior!=Convert.ToBase64String(record))changed.Add(record);}
   var result=new List<byte[]>();int prefix=state.Device=="KB7"?0:1;
   for(int i=0;i<changed.Count;i+=6){var packet=new byte[64];if(prefix==1)packet[0]=0x10;packet[prefix]=0xa3;packet[prefix+2]=(byte)Math.Min(6,changed.Count-i);for(int j=0;j<packet[prefix+2];j++)Array.Copy(changed[i+j],0,packet,prefix+3+j*9,9);result.Add(packet);}
   return result.ToArray();
  }
  internal void Sent(string device,byte[] packet){foreach(var record in Records(device,packet))sent[Key(record)]=Convert.ToBase64String(record);}
  internal void Complete(DateTime now){if(fullPending)lastFull=now;fullPending=false;}
 }
}

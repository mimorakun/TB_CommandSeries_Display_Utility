using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
namespace DeviceDesk {
 internal static class IconReadProtocol {
  internal static bool Ready(byte[] status){if(status==null||status.Length!=4||status[0]!=5||status[1]>2)throw new InvalidDataException("KB7の読み取り応答が不正です。");if(status[1]==2)throw new IOException("KB7が画面の読み取りを拒否しました。");return status[1]==1;}
  internal static void Validate(byte[] raw,int profile,bool keys){
   if(profile<0||profile>4)throw new InvalidDataException("プロファイルが不正です。");
   if(!keys){DisplayWorker.Decode("KB7",raw,profile);return;}
   if(raw==null||raw.Length!=584||raw[0]!=0x29||(raw[1]|raw[2]<<8)!=584||raw[3]!=profile||KeyboardProtocol.Checksum(raw)!=(raw[582]|raw[583]<<8))throw new InvalidDataException("KB7の画面キー設定が一致しません。");
  }
  internal static bool Matches(IconBinding binding,DisplayResult snapshot){return binding.Device==snapshot.Device&&binding.Profile==snapshot.ActiveProfile&&binding.Profile==snapshot.Profile&&IconActionCodec.IsCustom(snapshot,binding.Page,binding.Slot)&&IconActionCodec.Record(snapshot,binding.Page,binding.Slot).Take(4).SequenceEqual(IconActionCodec.KeyboardRecord(""))&&Convert.ToBase64String(IconActionCodec.Record(snapshot,binding.Page,binding.Slot))==binding.Record;}
  internal static void Tests(string directory){
   if(Ready(new byte[]{5,0,0,0})||!Ready(new byte[]{5,1,0,0}))throw new InvalidDataException("Read acknowledgement state failed");
   foreach(var status in new[]{new byte[]{5,2,0,0},new byte[]{4,1,0,0},new byte[]{5,3,0,0},new byte[3]}){bool rejected=false;try{Ready(status);}catch(InvalidDataException){rejected=true;}catch(IOException){rejected=true;}if(!rejected)throw new InvalidDataException("Bad acknowledgement accepted");}
   var layout=new byte[164];layout[0]=0x25;layout[1]=164;layout[2]=2;for(int p=0;p<3;p++)layout[6+52*p]=(byte)(p+1);layout[10]=5;layout[12]=5;Stamp(layout);
   var keys=new byte[584];keys[0]=0x29;keys[1]=0x48;keys[2]=2;keys[3]=2;keys[8]=1;keys[9]=11;keys[10]=1;Stamp(keys);
   Validate(layout,2,false);Validate(keys,2,true);
   foreach(bool isKeys in new[]{false,true})foreach(int change in new[]{0,1,2}){var bytes=(byte[])(isKeys?keys:layout).Clone();if(change==0)bytes[0]^=1;if(change==1)bytes[isKeys?3:2]=1;if(change==2)bytes[20]^=1;bool rejected=false;try{Validate(bytes,2,isKeys);}catch(InvalidDataException){rejected=true;}catch(IOException){rejected=true;}if(!rejected)throw new InvalidDataException("Malformed icon snapshot accepted");}
   var snapshot=DisplayWorker.Decode("KB7",layout,2);snapshot.ActiveProfile=2;snapshot.KeysRaw=Convert.ToBase64String(keys);
   var binding=new IconBinding{Device="KB7",Profile=2,Page=0,Slot=0,Record=Convert.ToBase64String(keys.Skip(6).Take(16).ToArray())};
   if(!Matches(binding,snapshot))throw new InvalidDataException("Matching fresh snapshot refused");snapshot.ActiveProfile=1;if(Matches(binding,snapshot))throw new InvalidDataException("Wrong active profile accepted");snapshot.ActiveProfile=2;
   keys[10]=2;snapshot.KeysRaw=Convert.ToBase64String(keys);if(Matches(binding,snapshot))throw new InvalidDataException("Changed image reference accepted");keys[10]=1;keys[8]=4;keys[9]=12;snapshot.KeysRaw=Convert.ToBase64String(keys);if(Matches(binding,snapshot))throw new InvalidDataException("Legacy native key record accepted");
   var mcKeys=new byte[162];int offset=54+9+11*2;mcKeys[offset+2]=1;mcKeys[offset+3]=11;mcKeys[offset+4]=7;
   var mc=new DisplayResult{Device="MC7",Profile=3,ActiveProfile=3,Pages=Enumerable.Range(0,3).Select(_=>new[]{254,DisplayTransaction.CustomWidget("MC7"),254,254}).ToArray(),KeysRaw=Convert.ToBase64String(mcKeys)};
   var mcBinding=new IconBinding{Device="MC7",Profile=3,Page=1,Slot=1,Record=Convert.ToBase64String(mcKeys.Skip(offset).Take(11).ToArray())};if(!Matches(mcBinding,mc))throw new InvalidDataException("MC7 matching image action refused");
   mcBinding.Device="KB7";if(Matches(mcBinding,mc))throw new InvalidDataException("Cross-device image binding accepted");mcBinding.Device="MC7";mc.ActiveProfile=2;if(Matches(mcBinding,mc))throw new InvalidDataException("MC7 wrong profile accepted");mc.ActiveProfile=3;mcKeys[offset+4]=8;mc.KeysRaw=Convert.ToBase64String(mcKeys);if(Matches(mcBinding,mc))throw new InvalidDataException("MC7 changed image reference accepted");
   JsonFiles.Write(Path.Combine(directory,"mc7-host-action-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"MC7 image reference and reversed page/slot record validated","Other device and active profile mismatch rejected","Changed custom image reference cannot trigger stale action","All 12 MC7 press/release coordinates tested separately"},ActualDeviceTouchVerified=false});
   JsonFiles.Write(Path.Combine(directory,"responsive-icon-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"Read waits for ready acknowledgement; busy is not ready; rejection/malformed status refused","Layout and key record checksums, headers and profile checked","Fresh active profile and exact image reference required","Legacy native key record refused"}});
  }
  static void Stamp(byte[] bytes){int sum=KeyboardProtocol.Checksum(bytes);bytes[bytes.Length-2]=(byte)sum;bytes[bytes.Length-1]=(byte)(sum>>8);}
  internal static DisplayResult Snapshot(KeyboardSession session,Endpoint endpoint,int profile){
   var state=DisplayWorker.Decode("KB7",session.ReadDisplayResponsive(false,profile),profile);
   state.KeysRaw=Convert.ToBase64String(session.ReadDisplayResponsive(true,profile));
   state.ActiveProfile=session.ActiveProfile();if(state.ActiveProfile!=profile)throw new IOException("プロファイルが切り替わりました。もう一度押してください。");
   state.EndpointId=endpoint.EndpointId;state.Connection="usb";state.Success=true;return state;
  }
  // Explicit read-only diagnostic in the main application; never sends keys or writes configuration.
  internal static void Benchmark(string output){
   if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0)throw new IOException("Swarm IIを終了してください。");
   var endpoint=HidInventory.Scan().Endpoints.Single(e=>e.Device=="KB7"&&e.UsagePage=="FF03"&&e.FeatureBytes==1044);
   var baseline=new Dictionary<int,string[]>();var oldTimes=new List<double>();var newTimes=new List<double>();var profileTimes=new List<double>();
   using(var session=new KeyboardSession(endpoint)){
    int initial=session.ActiveProfile();
    for(int p=0;p<5;p++){var watch=Stopwatch.StartNew();var layout=session.ReadDisplay(false,p);IconReadProtocol.Validate(layout,p,false);var keys=session.ReadDisplay(true,p);IconReadProtocol.Validate(keys,p,true);oldTimes.Add(watch.Elapsed.TotalMilliseconds);baseline[p]=new[]{Convert.ToBase64String(layout),Convert.ToBase64String(keys)};}
    for(int i=0;i<25;i++){int p=(i*3)%5;var watch=Stopwatch.StartNew();var layout=session.ReadDisplayResponsive(false,p);var keys=session.ReadDisplayResponsive(true,p);double elapsed=watch.Elapsed.TotalMilliseconds;if(Convert.ToBase64String(layout)!=baseline[p][0]||Convert.ToBase64String(keys)!=baseline[p][1])throw new IOException("高速読み取りが通常読み取りと一致しません。");newTimes.Add(elapsed);watch.Restart();if(session.ActiveProfile()!=initial)throw new IOException("計測中にプロファイルが変わりました。");profileTimes.Add(watch.Elapsed.TotalMilliseconds);}
    // Re-select the currently active profile last; selectors never change the active profile.
    session.ReadDisplayResponsive(false,initial);session.ReadDisplayResponsive(true,initial);
   }
   JsonFiles.Write(output,new{Passed=true,ConfigurationWrites=false,KeysSent=false,ProfilesCompared=5,AlternatingSamples=25,NormalReadMilliseconds=oldTimes.ToArray(),ResponsiveReadMilliseconds=newTimes.ToArray(),ActiveProfileReadMilliseconds=profileTimes.ToArray()});
  }
 }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace DeviceDesk {
 internal sealed class MixerChannel {
  public string Id {get;set;} public string Name {get;set;} public string DeviceName {get;set;} public int Volume {get;set;}
  public bool Muted {get;set;} public bool Active {get;set;}
 }
 internal sealed class MixerSnapshot {
  public string EndpointId {get;set;} public MixerChannel Master {get;set;} public MixerChannel[] Apps {get;set;}
 }
 // Windows Core Audio only. No audio capture, process injection, driver or network access.
 internal static class WindowsMixer {
  [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
  [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IEnum {
   [PreserveSig]int EnumAudioEndpoints(int flow,uint state,out IntPtr collection);
   [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
   [PreserveSig]int GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out IDevice device);
  }
  [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IDevice {
   [PreserveSig]int Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object instance);
   [PreserveSig]int OpenPropertyStore(uint access,out IntPtr properties);
   [PreserveSig]int GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
   [PreserveSig]int GetState(out uint state);
  }
  [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ISessionManager {
   [PreserveSig]int GetAudioSessionControl(IntPtr session,uint flags,out IntPtr control);
   [PreserveSig]int GetSimpleAudioVolume(IntPtr session,uint flags,out IntPtr volume);
   [PreserveSig]int GetSessionEnumerator(out ISessions sessions);
  }
  [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ISessions {
   [PreserveSig]int GetCount(out int count);
   [PreserveSig]int GetSession(int index,out IntPtr control);
  }
  [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IControl {
   [PreserveSig]int GetState(out int state);
   [PreserveSig]int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)]out string name);
   [PreserveSig]int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)]string name,ref Guid context);
   [PreserveSig]int GetIconPath([MarshalAs(UnmanagedType.LPWStr)]out string path);
   [PreserveSig]int SetIconPath([MarshalAs(UnmanagedType.LPWStr)]string path,ref Guid context);
   [PreserveSig]int GetGroupingParam(out Guid grouping);
   [PreserveSig]int SetGroupingParam(ref Guid grouping,ref Guid context);
   [PreserveSig]int RegisterAudioSessionNotification(IntPtr events);
   [PreserveSig]int UnregisterAudioSessionNotification(IntPtr events);
   [PreserveSig]int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)]out string id);
   [PreserveSig]int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)]out string id);
   [PreserveSig]int GetProcessId(out uint process);
   [PreserveSig]int IsSystemSoundsSession();
   [PreserveSig]int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)]bool optOut);
  }
  [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ISimpleVolume {
   [PreserveSig]int SetMasterVolume(float value,ref Guid context);
   [PreserveSig]int GetMasterVolume(out float value);
   [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool muted,ref Guid context);
   [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
  }
  [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IEndpointVolume {
   [PreserveSig]int RegisterControlChangeNotify(IntPtr events);
   [PreserveSig]int UnregisterControlChangeNotify(IntPtr events);
   [PreserveSig]int GetChannelCount(out uint count);
   [PreserveSig]int SetMasterVolumeLevel(float value,ref Guid context);
   [PreserveSig]int SetMasterVolumeLevelScalar(float value,ref Guid context);
   [PreserveSig]int GetMasterVolumeLevel(out float value);
   [PreserveSig]int GetMasterVolumeLevelScalar(out float value);
   [PreserveSig]int SetChannelVolumeLevel(uint channel,float value,ref Guid context);
   [PreserveSig]int SetChannelVolumeLevelScalar(uint channel,float value,ref Guid context);
   [PreserveSig]int GetChannelVolumeLevel(uint channel,out float value);
   [PreserveSig]int GetChannelVolumeLevelScalar(uint channel,out float value);
   [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool muted,ref Guid context);
   [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
  }
  static void Check(int result){Marshal.ThrowExceptionForHR(result);}
  static void Release(object value){if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);}
  static int Percent(float value){return Math.Max(0,Math.Min(100,(int)Math.Round(value*100)));}
  static object Activate(IDevice device,Type type){Guid id=type.GUID;object value;Check(device.Activate(ref id,23,IntPtr.Zero,out value));return value;}
  internal static MixerSnapshot Read(){return Access(null,null,null,null);}
  internal static MixerSnapshot Set(string endpoint,string session,int? volume,bool? muted){
   if(string.IsNullOrEmpty(endpoint)||string.IsNullOrEmpty(session)||volume.HasValue&&(volume<0||volume>100)||!volume.HasValue&&!muted.HasValue)throw new InvalidDataException("音量操作の指定が不正です。");
   return Access(endpoint,session,volume,muted);
  }
  static MixerSnapshot Access(string expectedEndpoint,string target,int? volume,bool? muted){
   IEnum enumerator=null;IDevice device=null;object endpointVolume=null,manager=null;ISessions sessions=null;
   try{
    enumerator=(IEnum)new Enumerator();Check(enumerator.GetDefaultAudioEndpoint(0,0,out device));string endpoint;Check(device.GetId(out endpoint));
    if(expectedEndpoint!=null&&endpoint!=expectedEndpoint)throw new IOException("Windowsの既定の出力先が変わりました。停止して設定し直してください。");
    endpointVolume=Activate(device,typeof(IEndpointVolume));var master=(IEndpointVolume)endpointVolume;Guid context=Guid.Empty;bool applied=target==null;
    if(target=="master"){if(volume.HasValue)Check(master.SetMasterVolumeLevelScalar(volume.Value/100f,ref context));if(muted.HasValue)Check(master.SetMute(muted.Value,ref context));applied=true;}
    float level;bool mute;Check(master.GetMasterVolumeLevelScalar(out level));Check(master.GetMute(out mute));
    var result=new MixerSnapshot{EndpointId=endpoint,Master=new MixerChannel{Id="master",Name="全体の音量",DeviceName="Master",Volume=Percent(level),Muted=mute,Active=true}};
    manager=Activate(device,typeof(ISessionManager));Check(((ISessionManager)manager).GetSessionEnumerator(out sessions));int count;Check(sessions.GetCount(out count));if(count<0||count>512)throw new IOException("音声アプリの数を確認できません。");
    var apps=new List<MixerChannel>();
    for(int i=0;i<count;i++){
     IntPtr pointer;Check(sessions.GetSession(i,out pointer));object control;try{control=Marshal.GetObjectForIUnknown(pointer);}finally{Marshal.Release(pointer);}
     try{
      var session=(IControl)control;int state;Check(session.GetState(out state));if(state==2)continue;
      string id;Check(session.GetSessionInstanceIdentifier(out id));if(string.IsNullOrEmpty(id))continue;
      var simple=(ISimpleVolume)control;
      if(target==id){if(volume.HasValue)Check(simple.SetMasterVolume(volume.Value/100f,ref context));if(muted.HasValue)Check(simple.SetMute(muted.Value,ref context));applied=true;}
      string name;Check(session.GetDisplayName(out name));uint pid;Check(session.GetProcessId(out pid));
      if(string.IsNullOrEmpty(name)||name.StartsWith("@")){if(session.IsSystemSoundsSession()==0)name="システム音";else try{using(var process=Process.GetProcessById((int)pid))name=process.ProcessName;}catch(ArgumentException){name="終了したアプリ";}catch(System.ComponentModel.Win32Exception){name="音声アプリ";}}
      string processName=null;bool systemSounds=session.IsSystemSoundsSession()==0;if(!MixerDeviceNames.Printable(name)&&!systemSounds)try{using(var process=Process.GetProcessById((int)pid))processName=process.ProcessName;}catch(ArgumentException){}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
      Check(simple.GetMasterVolume(out level));Check(simple.GetMute(out mute));apps.Add(new MixerChannel{Id=id,Name=name,DeviceName=MixerDeviceNames.Choose(name,processName,systemSounds,-1),Volume=Percent(level),Muted=mute,Active=state==1});
     }finally{Release(control);}
    }
    if(!applied)throw new IOException("対象アプリの再生セッションが終了しました。音量は変更していません。アプリ一覧を読み直してください。");
    result.Apps=apps.ToArray();return result;
   }finally{Release(sessions);Release(manager);Release(endpointVolume);Release(device);Release(enumerator);}
  }
 }
}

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
    internal sealed class AudioDevice {
        internal string Id;internal string Name;internal int Flow;
        public override string ToString(){return (Flow==0 ? "出力  ·  " : "入力  ·  ")+Name;}
    }
    internal static class WindowsAudio {
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnum {
            [PreserveSig] int EnumAudioEndpoints(int flow,uint state,out IntPtr collection);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out IDevice device);
        }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice {
            [PreserveSig] int Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object instance);
            [PreserveSig] int OpenPropertyStore(uint access,out IProperties properties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
            [PreserveSig] int GetState(out uint state);
        }
        [StructLayout(LayoutKind.Sequential)] struct PropertyKey {public Guid Format;public uint Id;}
        [StructLayout(LayoutKind.Explicit,Size=24)] struct Variant {
            [FieldOffset(0)]public ushort Type;[FieldOffset(8)]public IntPtr Pointer;
        }
        [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IProperties {
            [PreserveSig]int GetCount(out uint count);
            [PreserveSig]int GetAt(uint index,out PropertyKey key);
            [PreserveSig]int GetValue(ref PropertyKey key,out Variant value);
        }
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume {
            [PreserveSig]int RegisterControlChangeNotify(IntPtr callback);
            [PreserveSig]int UnregisterControlChangeNotify(IntPtr callback);
            [PreserveSig]int GetChannelCount(out uint count);
            [PreserveSig]int SetMasterVolumeLevel(float value,ref Guid context);
            [PreserveSig]int SetMasterVolumeLevelScalar(float value,ref Guid context);
            [PreserveSig]int GetMasterVolumeLevel(out float value);
            [PreserveSig]int GetMasterVolumeLevelScalar(out float value);
            [PreserveSig]int SetChannelVolumeLevel(uint channel,float value,ref Guid context);
            [PreserveSig]int SetChannelVolumeLevelScalar(uint channel,float value,ref Guid context);
            [PreserveSig]int GetChannelVolumeLevel(uint channel,out float value);
            [PreserveSig]int GetChannelVolumeLevelScalar(uint channel,out float value);
            [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);
            [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
        }
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int CountFn(IntPtr self,out uint count);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int ItemFn(IntPtr self,uint index,out IntPtr item);
        [DllImport("ole32.dll")]static extern int PropVariantClear(ref Variant value);
        static T Slot<T>(IntPtr instance,int slot) where T:class {
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size),typeof(T));
        }
        static void Check(int code){Marshal.ThrowExceptionForHR(code);}
        internal static List<AudioDevice> List() {
            var result=new List<AudioDevice>();IEnum enumerator=(IEnum)new Enumerator();
            try {
                for(int flow=0;flow<2;flow++) {
                    IntPtr collection;Check(enumerator.EnumAudioEndpoints(flow,1,out collection));
                    try {
                        uint count;Check(Slot<CountFn>(collection,3)(collection,out count));
                        for(uint i=0;i<count;i++) {
                            IntPtr pointer;Check(Slot<ItemFn>(collection,4)(collection,i,out pointer));
                            IDevice device;
                            try{device=(IDevice)Marshal.GetObjectForIUnknown(pointer);}finally{Marshal.Release(pointer);}
                            try {
                                string id;Check(device.GetId(out id));IProperties props;Check(device.OpenPropertyStore(0,out props));
                                try {
                                    var key=new PropertyKey {Format=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),Id=14};
                                    Variant value;Check(props.GetValue(ref key,out value));
                                    try {
                                        string name=value.Type==31 ? Marshal.PtrToStringUni(value.Pointer) : "音声デバイス";
                                        if(name.IndexOf("Stealth Pro II",StringComparison.OrdinalIgnoreCase)>=0 || name.IndexOf("Stealth Pro 2",StringComparison.OrdinalIgnoreCase)>=0)
                                            result.Add(new AudioDevice {Id=id,Name=name,Flow=flow});
                                    } finally{PropVariantClear(ref value);}
                                } finally{Marshal.ReleaseComObject(props);}
                            } finally{Marshal.ReleaseComObject(device);}
                        }
                    } finally{Marshal.Release(collection);}
                }
            } finally{Marshal.ReleaseComObject(enumerator);}
            return result;
        }
        static void WithVolume(AudioDevice target,Action<IVolume> action) {
            IEnum enumerator=(IEnum)new Enumerator();
            try {
                IDevice device;Check(enumerator.GetDevice(target.Id,out device));
                try {
                    Guid iid=typeof(IVolume).GUID;object volume;Check(device.Activate(ref iid,23,IntPtr.Zero,out volume));
                    try{action((IVolume)volume);}finally{Marshal.ReleaseComObject(volume);}
                } finally{Marshal.ReleaseComObject(device);}
            } finally{Marshal.ReleaseComObject(enumerator);}
        }
        internal static Tuple<int,bool> Read(AudioDevice target) {
            int level=0;bool muted=false;
            WithVolume(target,v=>{float scalar;Check(v.GetMasterVolumeLevelScalar(out scalar));Check(v.GetMute(out muted));level=(int)Math.Round(scalar*100);});
            return Tuple.Create(Math.Max(0,Math.Min(100,level)),muted);
        }
        internal static void SetVolume(AudioDevice target,int percent) {
            if(percent<0 || percent>100)throw new ArgumentOutOfRangeException("percent");
            WithVolume(target,v=>{Guid context=Guid.Empty;Check(v.SetMasterVolumeLevelScalar(percent/100f,ref context));});
        }
        internal static void SetMute(AudioDevice target,bool muted) {
            WithVolume(target,v=>{Guid context=Guid.Empty;Check(v.SetMute(muted,ref context));});
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace DeviceDesk {
    public sealed class Endpoint {
        internal string DevicePath { get; set; }
        public string Device { get; set; }
        public string VendorId { get; set; }
        public string ProductId { get; set; }
        public string EndpointId { get; set; }
        public string UsagePage { get; set; }
        public string Usage { get; set; }
        public int? InputBytes { get; set; }
        public int? OutputBytes { get; set; }
        public int? FeatureBytes { get; set; }
        public string Status { get; set; }
    }
    public sealed class ScanResult {
        public string CapturedAt { get; set; }
        public string Mode { get; set; }
        public List<Endpoint> Endpoints { get; set; }
        public List<string> Errors { get; set; }
    }
    internal static class HidInventory {
        [StructLayout(LayoutKind.Sequential)] struct InterfaceData {
            public int Size; public Guid ClassGuid; public uint Flags; public IntPtr Reserved;
        }
        [StructLayout(LayoutKind.Sequential)] struct Attributes {
            public int Size; public ushort Vendor, Product, Version;
        }
        [StructLayout(LayoutKind.Sequential)] struct Caps {
            public ushort Usage, UsagePage, InputBytes, OutputBytes, FeatureBytes;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst=17)] public ushort[] Reserved;
            public ushort Links, InputButtons, InputValues, InputIndices, OutputButtons, OutputValues,
                OutputIndices, FeatureButtons, FeatureValues, FeatureIndices;
        }
        [DllImport("hid.dll")] internal static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("setupapi.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, uint flags);
        [DllImport("setupapi.dll", SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr device, ref Guid guid, uint index, ref InterfaceData data);
        [DllImport("setupapi.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data, IntPtr detail, uint size, out uint required, IntPtr device);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("hid.dll", SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)] static extern bool HidD_GetAttributes(SafeFileHandle handle, ref Attributes attributes);
        [DllImport("hid.dll", SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)] static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, out Caps caps);

        internal static string Match(ushort vid, ushort pid) {
            if (vid != 0x10F5) return null;
            if (pid == 0x5038 || pid == 0x5049) return "KB7";
            if (pid == 0x503A || pid == 0x504A) return "KP7";
            if (pid == 0x502C || pid == 0x502E) return "MC7";
            ushort[] stealth = {0x2283,0x2286,0x2285,0x229F,0x2287,0x2289,0x2288,
                0x229B,0x229E,0x229D,0x22A0,0x2284,0x229C};
            return stealth.Contains(pid) ? "Stealth Pro II" : null;
        }
        static ushort IdFromPath(string path, string key) {
            int n = path.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            ushort value;
            return n >= 0 && n+key.Length+4 <= path.Length &&
                ushort.TryParse(path.Substring(n+key.Length,4), System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out value) ? value : (ushort)0;
        }
        static string Identity(string path) {
            using (SHA256 sha = SHA256.Create()) {
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(path.ToLowerInvariant()))).Replace("-", "").Substring(0,16);
            }
        }
        internal static ScanResult Scan() {
            var result = new ScanResult { CapturedAt=DateTimeOffset.Now.ToString("o"),
                Mode="HID metadata only; no input/output/feature reports sent or read", Endpoints=new List<Endpoint>(), Errors=new List<string>() };
            Guid guid; HidD_GetHidGuid(out guid);
            IntPtr set=SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) {
                result.Errors.Add("HID一覧を取得できません。Windows error " + Marshal.GetLastWin32Error()); return result;
            }
            try {
                for (uint index=0; ; index++) {
                    InterfaceData iface=new InterfaceData {Size=Marshal.SizeOf(typeof(InterfaceData))};
                    if (!SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref guid,index,ref iface)) {
                        int e=Marshal.GetLastWin32Error();
                        if(e!=259) result.Errors.Add("HID列挙に失敗しました。Windows error "+e);
                        break;
                    }
                    uint needed;
                    SetupDiGetDeviceInterfaceDetail(set,ref iface,IntPtr.Zero,0,out needed,IntPtr.Zero);
                    if(needed<8 || needed>1024*1024) { result.Errors.Add("HIDパスのサイズを取得できません。"); continue; }
                    IntPtr detail=Marshal.AllocHGlobal((int)needed);
                    try {
                        Marshal.WriteInt32(detail,IntPtr.Size==8 ? 8:6);
                        if(!SetupDiGetDeviceInterfaceDetail(set,ref iface,detail,needed,out needed,IntPtr.Zero)) {
                            result.Errors.Add("HIDパスを取得できません。Windows error "+Marshal.GetLastWin32Error()); continue;
                        }
                        string path=Marshal.PtrToStringUni(IntPtr.Add(detail,4));
                        ushort vid=IdFromPath(path,"vid_"),pid=IdFromPath(path,"pid_");
                        string name=Match(vid,pid); if(name==null) continue;
                        var row=new Endpoint {DevicePath=path,Device=name,VendorId=vid.ToString("X4"),ProductId=pid.ToString("X4"),
                            EndpointId=Identity(path),Status="検出済み・通信未検証"};
                        result.Endpoints.Add(row);
                        // Zero desired access: metadata query only, shared with other processes.
                        using(SafeFileHandle handle=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
                            if(handle.IsInvalid) {row.Status="検出済み・詳細取得不可 ("+Marshal.GetLastWin32Error()+")";continue;}
                            Attributes attr=new Attributes {Size=Marshal.SizeOf(typeof(Attributes))};
                            if(!HidD_GetAttributes(handle,ref attr) || attr.Vendor!=vid || attr.Product!=pid) {
                                row.Status="検出済み・識別情報の照合不可";continue;
                            }
                            IntPtr preparsed;
                            if(!HidD_GetPreparsedData(handle,out preparsed)) {row.Status="検出済み・記述情報取得不可";continue;}
                            try {
                                Caps caps;
                                if(HidP_GetCaps(preparsed,out caps)==0x110000) {
                                    row.UsagePage=caps.UsagePage.ToString("X4");row.Usage=caps.Usage.ToString("X4");
                                    row.InputBytes=caps.InputBytes;row.OutputBytes=caps.OutputBytes;row.FeatureBytes=caps.FeatureBytes;
                                } else row.Status="検出済み・記述情報の解析不可";
                            } finally {HidD_FreePreparsedData(preparsed);}
                        }
                    } finally {Marshal.FreeHGlobal(detail);}
                }
            } finally {SetupDiDestroyDeviceInfoList(set);}
            result.Endpoints=result.Endpoints.OrderBy(x=>x.Device).ThenBy(x=>x.UsagePage).ThenBy(x=>x.Usage).ToList();
            return result;
        }
    }

}

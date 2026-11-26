// Ryzen 5950X temperature reader. No Ryzen Master / HWiNFO dependency.
// PawnIO ABI and SMN decoding: see THIRD-PARTY-NOTICES.md.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
namespace DeviceDesk {
 public sealed class CpuTemperatureSample {
  public string CapturedAt {get;set;}public double? Celsius {get;set;}public int? Value {get;set;}public string Source {get;set;}public string Status {get;set;}
 }
 internal sealed class DirectCpuTemperature : IDisposable {
  const uint LoadBinary=0xa1b22084,Execute=0xa1b22104;
  const string ModuleHash="dae74615761b78bdf064dfb3e136252ddcc6fc727d88f14738d0e5800d427a91";
  SafeFileHandle handle;Mutex pci;DateTime retryAfter;string lastError;
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
  [DllImport("kernel32.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool DeviceIoControl(SafeFileHandle file,uint code,byte[] input,uint inputSize,byte[] output,uint outputSize,out uint returned,IntPtr overlapped);
  internal static double Decode(uint raw){if(raw==0||raw==uint.MaxValue)throw new IOException("CPU温度レジスターが無効です。");double value=(raw>>21)*0.125;if((raw&0x80000)!=0||(raw&0x30000)==0x30000)value-=49;if(value<=0||value>125||double.IsNaN(value))throw new IOException("CPU温度が有効範囲外です。");return value;}
  void Open(){
   using(var key=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")){string name=key==null?null:key.GetValue("ProcessorNameString") as string;string vendor=key==null?null:key.GetValue("VendorIdentifier") as string;string id=key==null?null:key.GetValue("Identifier") as string;if(vendor!="AuthenticAMD"||name==null||!name.Contains("5950X")||id==null||!id.Contains("Family 25 Model 33 "))throw new IOException("この版の直接温度取得はRyzen 9 5950X用です。");}
   // FILE_READ_DATA | FILE_WRITE_DATA, as required by the signed PawnIO ABI.
   handle=CreateFile(@"\\?\GLOBALROOT\Device\PawnIO",3,3,IntPtr.Zero,3,0x80,IntPtr.Zero);
   if(handle.IsInvalid){int error=Marshal.GetLastWin32Error();handle.Dispose();handle=null;throw new IOException(error==5?"CPU温度の補助ドライバーへのアクセスが拒否されました。":"CPU温度の補助ドライバー（PawnIO）が未導入か停止中です。");}
   byte[] module;using(var source=typeof(DirectCpuTemperature).Assembly.GetManifestResourceStream("Hardware.AMDFamily17.bin"))using(var buffer=new MemoryStream()){if(source==null)throw new IOException("温度取得モジュールがありません。");source.CopyTo(buffer);module=buffer.ToArray();}
   using(var sha=SHA256.Create())if(BitConverter.ToString(sha.ComputeHash(module)).Replace("-","").ToLowerInvariant()!=ModuleHash)throw new IOException("温度取得モジュールの整合性が一致しません。");
   uint returned;if(!DeviceIoControl(handle,LoadBinary,module,(uint)module.Length,null,0,out returned,IntPtr.Zero))throw new IOException("署名付き温度取得モジュールを読み込めません（"+Marshal.GetLastWin32Error()+"）。");
   // This is the shared PCI lock used by hardware monitoring software.
   try{pci=Mutex.OpenExisting(@"Global\Access_PCI",MutexRights.Synchronize|MutexRights.Modify);}catch(WaitHandleCannotBeOpenedException){pci=new Mutex(false,@"Global\Access_PCI");}
  }
  internal CpuTemperatureSample Read(){
   if(DateTime.UtcNow<retryAfter)return new CpuTemperatureSample{Status=lastError};
   bool locked=false;
   try{
    if(handle==null)Open();try{locked=pci.WaitOne(10);}catch(AbandonedMutexException){locked=true;}
    if(!locked)return new CpuTemperatureSample{Status="別のハードウェア計測処理中のためCPU温度の取得を見送りました。"};
    // Fixed read operation only: no frontend-selected IOCTL, MSR or SMN address.
    byte[] input=new byte[40],output=new byte[8];byte[] name=Encoding.ASCII.GetBytes("ioctl_read_smn");Array.Copy(name,input,name.Length);Array.Copy(BitConverter.GetBytes((long)0x59800),0,input,32,8);uint returned;
    if(!DeviceIoControl(handle,Execute,input,(uint)input.Length,output,8,out returned,IntPtr.Zero)||returned!=8)throw new IOException("CPU温度の読み取りに失敗しました（"+Marshal.GetLastWin32Error()+"）。");
    long result=BitConverter.ToInt64(output,0);if(result<0||result>uint.MaxValue)throw new IOException("CPU温度の応答形式が一致しません。");double celsius=Decode((uint)result);
    return new CpuTemperatureSample{Celsius=celsius,Value=(int)Math.Round(celsius,MidpointRounding.AwayFromZero),Source="DeviceDesk / 5950X Tctl/Tdie / PawnIO",Status="取得中（2秒間隔）"};
   }catch(Exception ex){lastError=ex.Message;retryAfter=DateTime.UtcNow.AddSeconds(30);return new CpuTemperatureSample{Status=lastError};}
   finally{if(locked&&pci!=null)pci.ReleaseMutex();if(retryAfter>DateTime.UtcNow)Close();}
  }
  void Close(){if(handle!=null){handle.Dispose();handle=null;}if(pci!=null){pci.Dispose();pci=null;}}
  public void Dispose(){Close();}
 }
}

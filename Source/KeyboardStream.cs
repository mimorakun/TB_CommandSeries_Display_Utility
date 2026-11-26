using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
namespace DeviceDesk {
 internal sealed class KeyboardStream : IDisposable {
  readonly SafeFileHandle handle;readonly FileStream stream;readonly Mutex gate;
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint sharing,IntPtr security,uint mode,uint flags,IntPtr template);
  [DllImport("hid.dll")][return:MarshalAs(UnmanagedType.Bool)]static extern bool HidD_FlushQueue(SafeFileHandle handle);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool CancelIoEx(SafeFileHandle handle,IntPtr operation);
  internal KeyboardStream(Endpoint endpoint){gate=new Mutex(false,"Local\\DeviceDesk.Keyboard.Stream."+endpoint.EndpointId);bool own=false;try{own=gate.WaitOne(0);}catch(AbandonedMutexException){own=true;}if(!own){gate.Dispose();throw new IOException("KB7の画面転送は別の処理で使用中です。");}try{handle=CreateFile(endpoint.DevicePath,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);if(handle.IsInvalid)throw new IOException("KB7の画面転送口を開けません。");stream=new FileStream(handle,FileAccess.ReadWrite,65,true);}catch{if(handle!=null)handle.Dispose();gate.ReleaseMutex();gate.Dispose();throw;}}
  internal void Send(byte[] packet){if(packet==null||packet.Length!=64||packet[0]!=0xa3&&packet[0]!=0xa5)throw new InvalidDataException("未確認のKB7画面コマンドです。");byte[] output=new byte[65];Array.Copy(packet,0,output,1,64);IAsyncResult pending=stream.BeginWrite(output,0,65,null,null);try{if(!pending.AsyncWaitHandle.WaitOne(1000)){CancelIoEx(handle,IntPtr.Zero);try{stream.EndWrite(pending);}catch(IOException){}catch(OperationCanceledException){}throw new TimeoutException("KB7画面転送がタイムアウトしました。");}stream.EndWrite(pending);stream.Flush();}finally{pending.AsyncWaitHandle.Close();}}
  internal byte[] Exchange(byte[] packet,int timeout,bool control){HidD_FlushQueue(handle);Send(packet);string observed="";var watch=System.Diagnostics.Stopwatch.StartNew();while(watch.ElapsedMilliseconds<timeout){byte[] input=new byte[65];IAsyncResult pending=stream.BeginRead(input,0,65,null,null);try{if(!pending.AsyncWaitHandle.WaitOne(Math.Max(1,timeout-(int)watch.ElapsedMilliseconds))){CancelIoEx(handle,IntPtr.Zero);try{stream.EndRead(pending);}catch(IOException){}catch(OperationCanceledException){}throw new TimeoutException("KB7画像転送の応答がありません。"+observed);}int count=stream.EndRead(pending);observed=" 受信="+BitConverter.ToString(input,0,Math.Min(count,8));int shift=input[0]==0?1:0;if(count-shift>=2 && (input[shift]==0xa5||!control&&input[shift]==0xff))return new ArraySegment<byte>(input,shift,count-shift).ToArray();}finally{pending.AsyncWaitHandle.Close();}}throw new TimeoutException("KB7画像転送の応答が一致しません。");}
  public void Dispose(){stream.Dispose();handle.Dispose();gate.ReleaseMutex();gate.Dispose();}
 }
}

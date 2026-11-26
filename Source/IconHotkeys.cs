// Explicit Windows hotkey registrations for device-owned, reserved shortcuts. No hooks.
using System;using System.Collections.Generic;using System.ComponentModel;using System.Linq;using System.Runtime.InteropServices;using System.Threading;using System.Windows.Forms;using System.Text;
namespace DeviceDesk {
 internal sealed class IconHotkey {internal string Chord;internal int Page,Slot,Index;}
 internal sealed class IconHotkeys : IDisposable {
  const int WM_HOTKEY=0x312,WM_STOP=0x8001;readonly Thread thread;readonly ManualResetEvent ready=new ManualResetEvent(false);Exception error;IntPtr handle;volatile bool closed;
  [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
  [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
  [DllImport("user32.dll")]static extern bool PostMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint thread);
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")]static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
  [DllImport("user32.dll")]static extern bool CloseDesktop(IntPtr desktop);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder data,int length,out int needed);
  static string DesktopName(IntPtr h){var s=new StringBuilder(512);int n;return h!=IntPtr.Zero&&GetUserObjectInformation(h,2,s,1024,out n)?s.ToString():null;}
  static bool Interactive(){var input=OpenInputDesktop(0,false,1);try{string a=DesktopName(input),b=DesktopName(GetThreadDesktop(GetCurrentThreadId()));return a!=null&&a==b;}finally{if(input!=IntPtr.Zero)CloseDesktop(input);}}
  sealed class Window:NativeWindow {internal Action<int> Press;protected override void WndProc(ref Message m){if(m.Msg==WM_HOTKEY){Press(m.WParam.ToInt32());return;}if(m.Msg==WM_STOP){Application.ExitThread();return;}base.WndProc(ref m);}internal void Open(){CreateHandle(new CreateParams{Caption="DeviceDesk icon hotkeys",Parent=new IntPtr(-3)});}internal void Close(){DestroyHandle();}}
  internal IconHotkeys(IconHotkey[] keys,Action<IconHotkey> press){thread=new Thread(()=>Run(keys,press)){IsBackground=true,Name="DeviceDesk reserved shortcuts"};thread.SetApartmentState(ApartmentState.STA);thread.Start();if(!ready.WaitOne(3000)){Dispose();throw new TimeoutException("アイコン用ショートカットの登録が完了しませんでした。");}if(error!=null){Dispose();throw new InvalidOperationException(error.Message,error);}}
  void Run(IconHotkey[] keys,Action<IconHotkey> press){Window window=null;var registered=new List<int>();try{if(!Interactive())throw new InvalidOperationException("通常の画面で起動し直す必要があります。DeviceDeskを終了し、DeviceDesk-Web.exeを直接開いてください。管理者権限は不要です。");window=new Window();window.Open();handle=window.Handle;window.Press=id=>{if(!closed&&id>=1&&id<=keys.Length)press(keys[id-1]);};for(int i=0;i<keys.Length;i++){var chord=IconActionCodec.Chord(keys[i].Chord);uint mods=0x4000;foreach(var k in chord.Take(chord.Length-1))mods|=k==17?2u:k==16?4u:k==18?1u:8u;if(!RegisterHotKey(handle,i+1,mods,chord.Last()))throw new Win32Exception(Marshal.GetLastWin32Error(),"アイコン用ショートカットが別のアプリで使用されています: "+keys[i].Chord);registered.Add(i+1);}ready.Set();if(!closed)Application.Run();}catch(Exception ex){error=ex;ready.Set();}finally{closed=true;foreach(int id in registered)UnregisterHotKey(handle,id);if(window!=null)window.Close();handle=IntPtr.Zero;}}
  public void Dispose(){closed=true;var h=handle;if(h!=IntPtr.Zero)PostMessage(h,WM_STOP,IntPtr.Zero,IntPtr.Zero);if(thread!=null&&thread!=Thread.CurrentThread)thread.Join(2000);}
 }
}

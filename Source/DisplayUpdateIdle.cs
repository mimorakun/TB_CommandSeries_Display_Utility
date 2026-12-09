using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace DeviceDesk {
 internal sealed class DisplayUpdateDeferred:Exception {internal DisplayUpdateDeferred(string message):base(message){}}
 // Retains category timestamps only, never key values, coordinates or input history.
 internal sealed class DisplayInputTimes {
  uint keyboard,mouse;bool keyboardReady,mouseReady,suspended;
  internal void Start(bool keys,bool pointer,uint now){keyboardReady=keys;mouseReady=pointer;keyboard=mouse=now;suspended=false;}
  internal void Input(uint type,uint now){if(type==1)keyboard=now;else if(type==0)mouse=now;}
  internal void Suspend(){suspended=true;}
  internal void Resume(uint now){keyboard=mouse=now;suspended=false;}
  internal bool Quiet(string device,uint now){bool pointer=Mouse(device);return !suspended&&(pointer?mouseReady:keyboardReady)&&DisplayUpdateIdle.Elapsed(now,pointer?mouse:keyboard);}
  internal static bool Mouse(string device){if(device=="MC7")return true;if(device=="KB7"||device=="KP7")return false;throw new InvalidDataException("Unknown display input category");}
 }
 internal static class DisplayUpdateIdle {
  static readonly object sync=new object();static readonly DisplayInputTimes times=new DisplayInputTimes();static Func<bool> probe;
  internal static bool Elapsed(uint now,uint last){uint delta=unchecked(now-last);return delta<=int.MaxValue&&delta>=5000;}
  static uint Clock{get{return unchecked((uint)Environment.TickCount);}}
  internal static bool Quiet(string device){DisplayInputTimes.Mouse(device);var test=probe;if(test!=null)return test();lock(sync)return times.Quiet(device,Clock);}
  internal static void RequireQuiet(){RequireQuiet("KB7");}
  internal static void RequireQuiet(string device){if(!Quiet(device))throw new DisplayUpdateDeferred(PendingMessage(device));}
  internal static string PendingMessage(string device){return device=="MC7"?"マウスの操作が5秒以上止まるのを待っています。キー入力は待機条件に含めません。":"キー入力が5秒以上止まるのを待っています。マウス操作は待機条件に含めません。";}
  internal static void Suspend(){lock(sync)times.Suspend();}
  internal static void Resume(){lock(sync)times.Resume(Clock);}
  internal static IDisposable Listen(IntPtr handle){return new InputWindow(handle);}
  internal static void NativeCheck(string path){using(var control=new Control())using(var listener=new InputWindow(control.Handle)){Application.DoEvents();Check(listener.Ready,"Windows raw-input registration");JsonFiles.Write(path,new{Passed=true,KeyboardRegistered=true,MouseRegistered=true,HeaderOnly=true,KeyboardPayloadRead=false,MousePayloadRead=false,HardwareWrites=0,HookInstalled=false});}}
  [StructLayout(LayoutKind.Sequential)]struct RawDevice {public ushort Page,Usage;public uint Flags;public IntPtr Window;}
  [StructLayout(LayoutKind.Sequential)]struct RawHeader {public uint Type,Size;public IntPtr Device,Param;}
  static readonly uint HeaderBytes=(uint)Marshal.SizeOf(typeof(RawHeader));
  [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterRawInputDevices([In]RawDevice[] devices,uint count,uint size);
  [DllImport("user32.dll",SetLastError=true)]static extern uint GetRawInputData(IntPtr input,uint command,out RawHeader header,ref uint size,uint headerSize);
  sealed class InputWindow:NativeWindow,IDisposable {
   bool keyboard,mouse,disposed;
   internal bool Ready{get{return keyboard&&mouse;}}
   static bool Register(ushort usage,IntPtr target,bool remove){return RegisterRawInputDevices(new[]{new RawDevice{Page=1,Usage=usage,Flags=remove?1u:0x100u,Window=remove?IntPtr.Zero:target}},1,(uint)Marshal.SizeOf(typeof(RawDevice)));}
   internal InputWindow(IntPtr handle){AssignHandle(handle);try{keyboard=Register(6,handle,false);mouse=Register(2,handle,false);}catch(EntryPointNotFoundException){}lock(sync)times.Start(keyboard,mouse,Clock);}
   protected override void WndProc(ref Message message){
    if(message.Msg==0xff){try{RawHeader header;uint size=HeaderBytes;uint expected=size;
     // RID_HEADER deliberately avoids reading keyboard/mouse payload contents.
     if(GetRawInputData(message.LParam,0x10000005,out header,ref size,expected)==expected)lock(sync)times.Input(header.Type,Clock);
    }catch(ExternalException){lock(sync)times.Start(false,false,Clock);}}
    base.WndProc(ref message);
   }
   public void Dispose(){if(disposed)return;disposed=true;try{if(keyboard)Register(6,IntPtr.Zero,true);if(mouse)Register(2,IntPtr.Zero,true);}finally{ReleaseHandle();lock(sync)times.Start(false,false,Clock);}}
  }
  internal static IDisposable ForTests(Func<bool> value){return new Scope(value);}
  sealed class Scope:IDisposable {readonly Func<bool> prior;internal Scope(Func<bool> value){prior=probe;probe=value;}public void Dispose(){probe=prior;}}
  static void Check(bool value,string name){if(!value)throw new InvalidDataException("Device-specific idle: "+name);}
  internal static void Tests(string directory){
   Check(!Elapsed(4999,0)&&Elapsed(5000,0)&&Elapsed(4000,uint.MaxValue-1000)&&!Elapsed(1000,1001),"boundary, wrap and future tick");
   var t=new DisplayInputTimes();t.Start(true,true,0);t.Input(0,4999);Check(t.Quiet("KB7",5000)&&t.Quiet("KP7",5000)&&!t.Quiet("MC7",5000),"mouse input does not defer keyboard");
   t.Start(true,true,0);t.Input(1,4999);Check(!t.Quiet("KB7",5000)&&t.Quiet("MC7",5000),"keyboard input does not defer mouse");
   t.Input(0,4999);Check(!t.Quiet("KB7",9998)&&!t.Quiet("MC7",9998)&&t.Quiet("KB7",9999)&&t.Quiet("MC7",9999),"independent five-second boundaries");
   t.Start(true,false,0);Check(t.Quiet("KB7",5000)&&!t.Quiet("MC7",5000),"registration failure stays local and fails closed");
   t.Start(true,true,0);t.Input(2,4999);Check(t.Quiet("KB7",5000)&&t.Quiet("MC7",5000),"other HID categories ignored");
   t.Suspend();Check(!t.Quiet("KB7",10000)&&!t.Quiet("MC7",10000),"suspend blocks both");t.Resume(10000);t.Input(0,14999);Check(!t.Quiet("KB7",14999)&&t.Quiet("KB7",15000)&&!t.Quiet("MC7",15000),"resume grace remains category-specific");
   bool rejected=false;try{t.Quiet("unknown",20000);}catch(InvalidDataException){rejected=true;}Check(rejected,"unknown target rejected");
   using(ForTests(()=>false)){foreach(string device in new[]{"KB7","MC7"}){bool deferred=false;try{RequireQuiet(device);}catch(DisplayUpdateDeferred){deferred=true;}Check(deferred,"active target deferred");}}
   using(ForTests(()=>true)){RequireQuiet("KB7");RequireQuiet("MC7");}
   JsonFiles.Write(Path.Combine(directory,"display-idle-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"Keyboard idle ignores mouse input","Mouse idle ignores keyboard input","Independent five-second boundaries","Unsigned tick wrap","Unknown target rejected","Failure fails closed per category","Suspend/resume grace","Only raw-input header category retained; no payload or log"}});
  }
 }
}

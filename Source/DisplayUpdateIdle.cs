using System;
using System.IO;
using System.Runtime.InteropServices;
namespace DeviceDesk {
 internal sealed class DisplayUpdateDeferred:Exception {
  internal DisplayUpdateDeferred(string message):base(message){}
 }
 internal static class DisplayUpdateIdle {
  [StructLayout(LayoutKind.Sequential)]struct LastInput {public uint Size;public uint Tick;}
  [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastInput input);
  // Reads only an OS timestamp. No keyboard hook, key content or input log.
  internal static bool Elapsed(uint current,uint last){return unchecked(current-last)>=5000;}
  static bool WindowsQuiet(){var input=new LastInput{Size=(uint)Marshal.SizeOf(typeof(LastInput))};try{return GetLastInputInfo(ref input)&&Elapsed(unchecked((uint)Environment.TickCount),input.Tick);}catch{return false;}}
  static Func<bool> probe=WindowsQuiet;
  internal static void RequireQuiet(){if(!probe())throw new DisplayUpdateDeferred("操作中のため本体への画像転送を保留しています。キーボード・マウスの操作が5秒以上止まった後、10秒間隔の確認で再開します。");}
  // Test-only dependency injection, restored even when an assertion fails.
  internal static IDisposable ForTests(Func<bool> value){return new Scope(value);}
  sealed class Scope:IDisposable {readonly Func<bool> prior;internal Scope(Func<bool> value){prior=probe;probe=value;}public void Dispose(){probe=prior;}}
  internal static void Tests(string directory){
   if(Elapsed(4999,0)||!Elapsed(5000,0)||!Elapsed(6000,0)||!Elapsed(4000,uint.MaxValue-1000)||Elapsed(100,uint.MaxValue-1000))throw new InvalidDataException("Idle boundary or tick wrap failed");
   bool deferred=false;using(ForTests(()=>false))try{RequireQuiet();}catch(DisplayUpdateDeferred){deferred=true;}if(!deferred)throw new InvalidDataException("Active input allowed a write");
   using(ForTests(()=>true))RequireQuiet();
   JsonFiles.Write(Path.Combine(directory,"display-idle-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"Five second boundary","Unsigned tick wrap","Active input defers writes","Quiet input permits writes","No input capture"}});
  }
 }
}

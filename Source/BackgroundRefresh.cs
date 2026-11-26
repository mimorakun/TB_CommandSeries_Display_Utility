using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace DeviceDesk {
 internal static class BackgroundRefresh {
  // Firmware 1.41: 0D/8 selects the background; 0E marks the live display dirty.
  // Rewriting the same 0D selection does not invalidate the existing display surface.
  internal static void Execute(byte[] original,Action<byte[]> write,Func<byte[]> read,Action redraw,Action<int> wait){
   int index=BackgroundCodec.Selection("KB7",original);if(index>1)throw new InvalidDataException("背景の選択番号が未対応です。");
   var target=BackgroundCodec.Select("KB7",original,1);
   if(index!=1)write(target);
   redraw();wait(150);
   if(!read().SequenceEqual(target))throw new IOException("保存済み背景の選択を確認できません。現在の設定を読み直してください。");
  }
  internal static void Tests(string directory){
   var raw=new byte[20];raw[0]=13;raw[1]=20;for(int i=2;i<20;i++)raw[i]=(byte)(i+5);raw[8]=1;
   var baseline=(byte[])raw.Clone();var current=(byte[])raw.Clone();var writes=new List<byte[]>();int redraws=0;
   Execute(raw,bytes=>{writes.Add((byte[])bytes.Clone());current=(byte[])bytes.Clone();},()=>current,()=>redraws++,ms=>{if(ms!=150)throw new InvalidDataException("Unbounded redraw wait");});
   if(writes.Count!=0||redraws!=1||!raw.SequenceEqual(baseline)||!current.SequenceEqual(baseline))throw new InvalidDataException("Unchanged custom selection caused a persistent rewrite");
   raw[8]=0;current=(byte[])raw.Clone();redraws=0;
   Execute(raw,bytes=>{writes.Add((byte[])bytes.Clone());current=(byte[])bytes.Clone();},()=>current,()=>redraws++,ms=>{});
   if(writes.Count!=1||writes[0][8]!=1||redraws!=1)throw new InvalidDataException("Builtin selection did not activate saved background");
   for(int i=0;i<20;i++)if(i!=8&&writes[0][i]!=raw[i])throw new InvalidDataException("Refresh changed an unrelated display field");
   bool rejected=false;try{Execute(raw,bytes=>{},()=>raw,()=>{},ms=>{});}catch(IOException){rejected=true;}if(!rejected)throw new InvalidDataException("Redraw selection mismatch accepted");
   JsonFiles.Write(Path.Combine(directory,"background-refresh-tests.json"),new{Passed=true,HardwareIo=false,ImagePackets=0,ProfileChanges=0,Checks=new[]{"Live redraw even when custom selection is unchanged","No persistent rewrite for unchanged selection","Builtin switches to saved custom background once","Other global display fields preserved","Readback mismatch rejected"}});
  }
 }
}

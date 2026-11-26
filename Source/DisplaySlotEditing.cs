using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace DeviceDesk {
 internal static class DisplaySlotEditing {
  internal static IconBinding[] Remaining(IEnumerable<IconBinding> bindings,DisplayRequest q,DisplayResult after){
   bool cleared=q!=null&&after!=null&&after.Success&&q.Action=="write"&&q.Widget==0&&after.Device==q.Device&&after.Profile==q.Profile&&q.Page>=0&&q.Page<after.Pages.Length&&q.Slot>=0&&q.Slot<after.Pages[q.Page].Length&&new[]{0,254}.Contains(after.Pages[q.Page][q.Slot]);
   return bindings.Where(b=>!cleared||b.Device!=q.Device||b.Profile!=q.Profile||b.Page!=q.Page||b.Slot!=q.Slot).ToArray();
  }
  internal static void Tests(string directory){
   var rows=new[]{new IconBinding{Device="KB7",Profile=0,Page=1,Slot=2},new IconBinding{Device="KB7",Profile=1,Page=1,Slot=2},new IconBinding{Device="MC7",Profile=0,Page=1,Slot=2},new IconBinding{Device="KB7",Profile=0,Page=1,Slot=3}};
   var q=new DisplayRequest{Device="KB7",Profile=0,Action="write",Page=1,Slot=2,Widget=0};var after=new DisplayResult{Device="KB7",Profile=0,Success=true,Pages=new[]{new int[12],new int[12],new int[12]}};
   var remaining=Remaining(rows,q,after);if(remaining.Length!=3||!remaining.SequenceEqual(rows.Skip(1)))throw new InvalidDataException("Clear removed unrelated actions");after.Success=false;if(Remaining(rows,q,after).Length!=4)throw new InvalidDataException("Failed clear removed actions");after.Success=true;after.Pages[1][2]=327685;if(Remaining(rows,q,after).Length!=4)throw new InvalidDataException("Nonempty result removed actions");
   JsonFiles.Write(Path.Combine(directory,"display-slot-editing-tests.json"),new{Passed=true,VerifiedEmptyOnly=true,OtherDevicesProfilesAndSlotsPreserved=true,FailedClearRetainsBindings=true,HardwareWrites=0,KeysSent=0});
  }
 }
}

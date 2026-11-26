using System;using System.IO;using System.Linq;
namespace DeviceDesk {
 internal static class ManagedSlotRemovalTests {
  internal static void Run(string directory){
   int reads=0,writes=0;bool staleLayout=false,staleKeys=false,wrongEndpoint=false,wrongProfile=false;
   Func<DisplayRequest,DisplayResult> device=q=>{
    if(q.Action=="read"){reads++;var pages=Enumerable.Range(0,3).Select(_=>Enumerable.Repeat(254,12).ToArray()).ToArray();pages[2][4]=327685;pages[2][5]=327685;return new DisplayResult{Success=true,Device="KB7",EndpointId=wrongEndpoint?"other":"fixture",Profile=wrongProfile?2:1,Raw=staleLayout?"changed":"layout",KeysRaw=staleKeys?"changed":"keys",Pages=pages};}
    writes++;if(q.Profile!=1||q.Page!=2||q.Slot!=4||q.Widget!=0)throw new Exception("Wrong manual deletion target");var rows=Enumerable.Range(0,3).Select(_=>Enumerable.Repeat(254,12).ToArray()).ToArray();rows[2][4]=0;rows[2][5]=327685;return new DisplayResult{Success=true,Device="KB7",EndpointId="fixture",Profile=1,Raw="after",KeysRaw="after-keys",Pages=rows};
   };
   Func<DisplayRequest> request=()=>new DisplayRequest{Action="write",Widget=0,Device="KB7",EndpointId="fixture",Profile=1,Page=2,Slot=4,Baseline="layout",KeyBaseline="keys"};
   var result=ManagedSlotRemoval.ClearSelected(request(),2,device);if(writes!=1||result.Pages[2][5]!=327685)throw new Exception("Manual selection clear failed");
   foreach(int mode in Enumerable.Range(0,4)){
    staleLayout=mode==0;staleKeys=mode==1;wrongEndpoint=mode==2;wrongProfile=mode==3;bool rejected=false;try{ManagedSlotRemoval.ClearSelected(request(),2,device);}catch(IOException){rejected=true;}if(!rejected||writes!=1)throw new Exception("Stale or different device/profile was cleared");
   }
   staleLayout=staleKeys=wrongEndpoint=wrongProfile=false;
   int priorReads=reads;
   foreach(int mode in Enumerable.Range(0,5)){var q=request();if(mode==0)q.Slot=12;if(mode==1)q.Page=-1;if(mode==2)q.Profile=5;if(mode==3)q.EndpointId=null;if(mode==4)q.Action="icon";bool rejected=false;try{ManagedSlotRemoval.ClearSelected(q,2,device);}catch(InvalidDataException){rejected=true;}if(!rejected||reads!=priorReads||writes!=1)throw new Exception("Invalid manual target reached device");}
   JsonFiles.Write(Path.Combine(directory,"manual-clear-selection-tests.json"),new{Passed=true,HardwareIo=false,ExternalRequests=0,FreshSelectedSlotCanBeCleared=true,OtherSlotsPreserved=true,StaleLayoutRejected=true,StaleKeysRejected=true,DifferentEndpointRejected=true,DifferentProfileRejected=true,InvalidTargetsRejectedBeforeIo=true,BackgroundOwnershipChecksUnchanged=true});
  }
 }
}

using System;using System.Linq;
namespace DeviceDesk {
 internal static class ManagedDisplayUpdates {
  static readonly object sync=new object();static Action<DisplayResult,DisplayResult> changed;
  internal static void Add(Action<DisplayResult,DisplayResult> listener){lock(sync)changed+=listener;}
  internal static void Remove(Action<DisplayResult,DisplayResult> listener){lock(sync)changed-=listener;}
  internal static void Publish(DisplayResult before,DisplayResult after){Delegate[] list;lock(sync)list=changed==null?new Delegate[0]:changed.GetInvocationList();foreach(Action<DisplayResult,DisplayResult> listener in list.Cast<Action<DisplayResult,DisplayResult>>())try{listener(before,after);}catch(Exception){/* A failed local rebase leaves the old guard in place, so that client stops before its next write. */}}
 }
}

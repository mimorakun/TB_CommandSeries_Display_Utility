using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
namespace DeviceDesk {
 // The mixer and custom tiles share one transient firmware host-online flag.
 internal sealed class PresenceCounter {
  readonly object sync=new object();readonly Action<bool> send;int count;
  internal PresenceCounter(Action<bool> output){send=output;}
  internal bool Active{get{lock(sync)return count>0;}}
  internal IDisposable Acquire(){lock(sync){if(count==0)send(true);count++;return new Lease(this);}}
  void Release(){lock(sync){if(--count==0)send(false);}}
  sealed class Lease:IDisposable {PresenceCounter owner;internal Lease(PresenceCounter value){owner=value;}public void Dispose(){var value=Interlocked.Exchange(ref owner,null);if(value!=null)value.Release();}}
 }
 internal static class KB7HostPresence {
  static readonly object sync=new object();static readonly Dictionary<string,PresenceCounter> counters=new Dictionary<string,PresenceCounter>();
  internal static bool IsOnline(string endpoint){lock(sync){PresenceCounter counter;return endpoint!=null&&counters.TryGetValue(endpoint,out counter)&&counter.Active;}}
  internal static IDisposable Acquire(Endpoint endpoint){lock(sync){PresenceCounter counter;if(!counters.TryGetValue(endpoint.EndpointId,out counter)){counter=new PresenceCounter(online=>{if(!online&&Process.GetProcessesByName("Turtle Beach Swarm II").Length>0)return;using(var session=new KeyboardSession(endpoint))session.SoftwarePresence(online);});counters.Add(endpoint.EndpointId,counter);}return counter.Acquire();}}
 }
}

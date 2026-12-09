using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
namespace DeviceDesk {
 public sealed class TelemetryRequest {public string Action {get;set;}public string Device {get;set;}public int Profile {get;set;}public string EndpointId {get;set;}public string Baseline {get;set;}}
 public sealed class TelemetryState {public string Device {get;set;}public bool PendingDisplayUpdate{get;set;}public bool Active {get;set;}public string Error {get;set;}public string LastSent {get;set;}public int Reports {get;set;}}
 internal sealed class DeviceTelemetry {
  readonly SemaphoreSlim operation;readonly object sync=new object();readonly Dictionary<string,TelemetryState> states=new Dictionary<string,TelemetryState>();readonly Dictionary<string,DisplayRequest> requests=new Dictionary<string,DisplayRequest>();readonly AutoResetEvent wake=new AutoResetEvent(false);Thread thread;bool stopping;
  internal DeviceTelemetry(SemaphoreSlim gate){operation=gate;}
  internal object Execute(TelemetryRequest q){if(q==null||!new[]{"KB7","MC7"}.Contains(q.Device)||!new[]{"start","stop","status"}.Contains(q.Action))throw new InvalidDataException("表示送信の指定が不正です。");lock(sync){
   if(q.Action=="stop"){requests.Remove(q.Device);states[q.Device]=new TelemetryState{Device=q.Device};HostMetrics.DeviceActive(requests.Count>0);wake.Set();}
   if(q.Action=="start"){
    var request=new DisplayRequest{Device=q.Device,Profile=q.Profile,EndpointId=q.EndpointId,Action="read"};var current=DisplayWorker.Run(request).GetAwaiter().GetResult();if(!current.Success)throw new IOException(current.Error);if(q.Baseline!=current.Raw||current.ActiveProfile!=q.Profile)throw new IOException("機器で使用中のプロファイルを選び、画面構成を読み直してください。");if(!current.Pages.SelectMany(p=>p).Any(v=>DisplayTransaction.MonitoringWidgets.Contains(v)))throw new IOException("先にCPU・RAM・GPUの表示枠を追加してください。");
    request.Action="transient";request.Baseline=current.Raw;request.EndpointId=current.EndpointId;requests[q.Device]=request;states[q.Device]=new TelemetryState{Device=q.Device,Active=true};HostMetrics.DeviceActive(true);if(thread==null||!thread.IsAlive){stopping=false;thread=new Thread(Loop){IsBackground=true,Name="DeviceDesk display updates"};thread.Start();}wake.Set();
   }
   TelemetryState state;if(!states.TryGetValue(q.Device,out state))state=new TelemetryState{Device=q.Device};return state;
  }}
  void Loop(){var workers=new Dictionary<string,TelemetryWorker>();try{while(true){wake.WaitOne(5000);lock(sync)if(stopping)return;DisplayRequest[] pending;lock(sync)pending=requests.Values.ToArray();foreach(var device in workers.Keys.Where(d=>!pending.Any(q=>q.Device==d)).ToArray()){workers[device].Dispose();workers.Remove(device);}foreach(var q in pending){bool quiet=DisplayUpdateIdle.Quiet(q.Device);lock(sync){TelemetryState waiting;if(states.TryGetValue(q.Device,out waiting))waiting.PendingDisplayUpdate=!quiet;}if(!quiet)continue;var metrics=HostMetrics.Current;DateTimeOffset captured;if(!metrics.Running||!DateTimeOffset.TryParse(metrics.CapturedAt,out captured)||DateTimeOffset.Now-captured>TimeSpan.FromSeconds(8)||captured-DateTimeOffset.Now>TimeSpan.FromSeconds(5))continue;if(!operation.Wait(0))continue;try{
    lock(sync){if(stopping)return;DisplayRequest current;if(!requests.TryGetValue(q.Device,out current)||!object.ReferenceEquals(current,q))continue;}
    if(!DisplayUpdateIdle.Quiet(q.Device))continue;q.Metrics=metrics;TelemetryWorker worker;if(!workers.TryGetValue(q.Device,out worker)){worker=new TelemetryWorker();workers[q.Device]=worker;}DisplayResult result=worker.Send(q);lock(sync){DisplayRequest current;if(!requests.TryGetValue(q.Device,out current)||!object.ReferenceEquals(current,q))continue;var state=states[q.Device];if(!result.Success){state.Active=false;state.Error=result.Error;requests.Remove(q.Device);HostMetrics.DeviceActive(requests.Count>0);}else{if(result.Reports>0)state.LastSent=DateTimeOffset.Now.ToString("o");state.Reports+=result.Reports;}}
   }catch(Exception ex){lock(sync){requests.Remove(q.Device);states[q.Device]=new TelemetryState{Device=q.Device,Error=ex.Message};HostMetrics.DeviceActive(requests.Count>0);}}finally{operation.Release();}}}}finally{foreach(var worker in workers.Values)worker.Dispose();}}
  internal void StopAll(){Thread worker;lock(sync){stopping=true;requests.Clear();HostMetrics.DeviceActive(false);worker=thread;}wake.Set();if(worker!=null)worker.Join(8000);}
 }
}

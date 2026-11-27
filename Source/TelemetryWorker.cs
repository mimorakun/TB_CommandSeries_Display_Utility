using System;using System.Diagnostics;using System.IO;using System.Text;using System.Threading.Tasks;using System.Web.Script.Serialization;
namespace DeviceDesk {
 internal sealed class TelemetryWireRequest {public string Id{get;set;}public string Operation{get;set;}public DisplayRequest Request{get;set;}}
 internal sealed class TelemetryWireResponse {public string Id{get;set;}public int Pid{get;set;}public DisplayResult Result{get;set;}public string Error{get;set;}}
 internal sealed class TelemetryWorker:IDisposable {
  readonly object sync=new object();Process process;StreamWriter input;bool disposed;readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=24};
  internal static string Line(TextReader reader){var value=new StringBuilder();while(true){int c=reader.Read();if(c<0){if(value.Length==0)return null;throw new EndOfStreamException("数値更新の通信が切断されました。");}if(c==10)return value.ToString().TrimEnd('\r');if(value.Length>=65536)throw new InvalidDataException("数値更新の通信サイズが不正です。");value.Append((char)c);}}
  internal static void Validate(TelemetryWireRequest message){
   if(message==null||message.Id==null||message.Id.Length!=32)throw new InvalidDataException("数値更新の要求が不正です。");
   Guid id;if(!Guid.TryParseExact(message.Id,"N",out id))throw new InvalidDataException("数値更新の識別子が不正です。");
   if(message.Operation=="ping"&&message.Request==null)return;
   var q=message.Request;
   if(message.Operation=="timer"){
    if(q==null||q.Device!="KB7"||q.Action!="timer"||q.Profile<0||q.Profile>4||string.IsNullOrEmpty(q.EndpointId)||q.EndpointId.Length>128||string.IsNullOrEmpty(q.Baseline)||q.Baseline.Length>1024||(q.Widget&65535)!=70||q.NativeTimer==null||q.Metrics!=null||q.Rgba!=null||q.RestoreRaw!=null||q.RestoreKeysRaw!=null||q.StandardRestores!=null)throw new InvalidDataException("内蔵タイマーの要求が不正です。");
    NativeTimerCodec.Packet(q.Page,q.Slot,q.NativeTimer);return;
   }
   if(message.Operation!="update"||q==null||q.Action!="transient"||(q.Device!="KB7"&&q.Device!="MC7")||q.Profile<0||q.Profile>4||string.IsNullOrEmpty(q.EndpointId)||q.EndpointId.Length>128||string.IsNullOrEmpty(q.Baseline)||q.Baseline.Length>1024||q.NativeTimer!=null||q.Metrics==null||q.Rgba!=null||q.RestoreRaw!=null||q.RestoreKeysRaw!=null||q.StandardRestores!=null)throw new InvalidDataException("この補助処理は数値表示の更新専用です。");
  }
  internal static int Run(){
   Console.SetIn(new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false)));Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true});
   var codec=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=24};DisplayTransaction.TransientFilter=new TelemetryDelta();
   while(true){string line;try{line=Line(Console.In);}catch{return 2;}if(line==null)return 0;var response=new TelemetryWireResponse{Pid=Process.GetCurrentProcess().Id};
    try{var message=codec.Deserialize<TelemetryWireRequest>(line);response.Id=message==null?null:message.Id;Validate(message);if(message.Operation=="update"||message.Operation=="timer")response.Result=DisplayWorker.Execute(message.Request);}
    catch(Exception error){response.Error=error.Message;}
    Console.Out.WriteLine(codec.Serialize(response));Console.Out.Flush();
   }
  }
  void Open(){if(process!=null&&!process.HasExited)return;Close();var start=new ProcessStartInfo(HostProcess.ExecutablePath,"--telemetry-worker"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=new UTF8Encoding(false),StandardErrorEncoding=new UTF8Encoding(false)};process=Process.Start(start);process.ErrorDataReceived+=(s,e)=>{};process.BeginErrorReadLine();input=new StreamWriter(process.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};}
  internal TelemetryWireResponse Exchange(TelemetryWireRequest message,int timeout=6000){Validate(message);lock(sync){if(disposed)throw new ObjectDisposedException("TelemetryWorker");try{Open();
    var child=process;var writer=input;string request=json.Serialize(message);var pending=Task.Run(()=>{writer.WriteLine(request);writer.Flush();return Line(child.StandardOutput);});
    if(!pending.Wait(timeout)){Close(true);pending.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);throw new TimeoutException("数値表示の更新が時間内に完了しないため停止しました。");}
    if(pending.Result==null)throw new EndOfStreamException("数値更新の補助処理が終了しました。");var response=json.Deserialize<TelemetryWireResponse>(pending.Result);if(response==null||response.Id!=message.Id||response.Pid!=child.Id)throw new InvalidDataException("数値更新の応答が一致しません。");if(response.Error!=null)throw new IOException(response.Error);return response;
   }catch{Close(true);throw;}}}
  internal DisplayResult Send(DisplayRequest q){var response=Exchange(new TelemetryWireRequest{Id=Guid.NewGuid().ToString("N"),Operation="update",Request=q});if(response.Result==null)throw new InvalidDataException("数値更新の結果がありません。");return response.Result;}
  internal DisplayResult SendTimer(DisplayRequest q){var response=Exchange(new TelemetryWireRequest{Id=Guid.NewGuid().ToString("N"),Operation="timer",Request=q});if(response.Result==null)throw new InvalidDataException("タイマーの応答がありません。");return response.Result;}
  void Close(bool force=false){var child=process;process=null;var writer=input;input=null;if(child==null)return;try{
   // Kill a timed-out child before disposing a possibly blocked input pipe.
   if(force){try{if(!child.HasExited)child.Kill();}catch{}try{child.WaitForExit(1000);}catch{}}
   try{if(writer!=null)writer.Dispose();}catch{}
   if(!force&&!child.WaitForExit(500)){child.Kill();child.WaitForExit(1000);}
  }catch{}finally{child.Dispose();}}

  public void Dispose(){lock(sync){if(disposed)return;disposed=true;Close();}}
 }
}

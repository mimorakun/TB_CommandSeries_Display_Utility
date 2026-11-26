using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
namespace DeviceDesk {
 internal sealed partial class BrowserServer {
  // KB7 RGBA is 1,536,000 bytes / 2,048,000 base64 characters, plus JSON and conflict baselines.
  // Keep other operations at their existing limit. No unrestricted upload endpoint is introduced.
  internal static int RequestBodyLimit(string path){return path=="/api/display-background"?2200000:131072;}
  static Tuple<int,string> UploadTestRequest(BrowserServer server,string path,byte[] body,int? declared=null,bool authenticated=true,bool sameOrigin=true){
   var uri=new Uri(server.origin);using(var client=new TcpClient()){client.ReceiveTimeout=15000;client.SendTimeout=15000;client.Connect(uri.Host,uri.Port);using(var stream=client.GetStream()){
    string header="POST "+path+" HTTP/1.1\r\nHost: "+uri.Authority+"\r\nOrigin: "+(sameOrigin?server.origin:"http://example.invalid")+"\r\nContent-Type: application/json\r\nContent-Length: "+(declared??body.Length)+"\r\n"+(authenticated?"X-DeviceDesk-Key: "+server.key+"\r\n":"")+"Connection: close\r\n\r\n";
    var prefix=Encoding.ASCII.GetBytes(header);stream.Write(prefix,0,prefix.Length);if(body.Length>0)stream.Write(body,0,body.Length);stream.Flush();using(var output=new MemoryStream()){var buffer=new byte[8192];int count;while((count=stream.Read(buffer,0,buffer.Length))>0)output.Write(buffer,0,count);string response=Encoding.UTF8.GetString(output.ToArray());int split=response.IndexOf("\r\n\r\n",StringComparison.Ordinal);if(split<0)throw new InvalidDataException("Missing HTTP response body");string first=response.Substring(0,response.IndexOf("\r\n",StringComparison.Ordinal));return Tuple.Create(int.Parse(first.Split(' ')[1]),response.Substring(split+4));}
   }}
  }
  static Tuple<string,string> ReadStudioResponse(BrowserServer server,string route){var uri=new Uri(server.origin);using(var client=new TcpClient()){client.ReceiveTimeout=10000;client.Connect(uri.Host,uri.Port);using(var stream=client.GetStream()){var request=Encoding.ASCII.GetBytes("GET "+route+" HTTP/1.1\r\nHost: "+uri.Authority+"\r\nConnection: close\r\n\r\n");stream.Write(request,0,request.Length);using(var output=new MemoryStream()){byte[] buffer=new byte[8192];int count;while((count=stream.Read(buffer,0,buffer.Length))>0)output.Write(buffer,0,count);string all=Encoding.UTF8.GetString(output.ToArray());int split=all.IndexOf("\r\n\r\n",StringComparison.Ordinal);if(split<0||!all.StartsWith("HTTP/1.1 200 "))throw new IOException("Studio GET failed");return Tuple.Create(all.Substring(0,split),all.Substring(split+4));}}}}
  internal static void UploadTests(string output){
   if(RequestBodyLimit("/api/display-background")!=2200000||RequestBodyLimit("/api/display")!=131072||RequestBodyLimit("/api/capabilities")!=131072)throw new InvalidDataException("Upload limit escaped its route");
   var server=new BrowserServer();Exception listenError=null;var thread=new Thread(()=>{try{server.Listen();}catch(Exception ex){listenError=ex;}}){IsBackground=true};thread.Start();
   try{
    var cases=new List<object>();
    // Invalid device is checked before HID inventory/session access in BackgroundWorker.Execute.
    var payload=Encoding.UTF8.GetBytes(server.serializer.Serialize(new{Device="HTTP_TEST_NO_DEVICE",Action="apply",Rgba=new string('A',480*800*4/3*4)}));
    if(payload.Length<=131072||payload.Length>=RequestBodyLimit("/api/display-background"))throw new InvalidDataException("Not a full-size KB7 upload");
    foreach(string route in new[]{"/api/display-background","/api/display-background?transport-test=1"}){var response=UploadTestRequest(server,route,payload);if(response.Item1!=200)throw new InvalidDataException("Full-size background rejected: "+response.Item1);var result=server.serializer.Deserialize<Dictionary<string,object>>(response.Item2);if(!result.ContainsKey("ok")||!object.Equals(result["ok"],false)||!result.ContainsKey("data"))throw new InvalidDataException("Background validation response missing");var data=(Dictionary<string,object>)result["data"];if(!object.Equals(data["Success"],false)||!object.Equals(data["Written"],false)||!object.Equals(data["IncompleteTransfer"],false))throw new InvalidDataException("Invalid device reached hardware write");cases.Add(new{Route=route,Bytes=payload.Length,Status=response.Item1,ReachedBackgroundValidation=true});}
    foreach(var check in new[]{Tuple.Create("/api/display-background",2200001,413,true,true),Tuple.Create("/api/display",131073,413,true,true),Tuple.Create("/api/display-background",payload.Length,403,false,true),Tuple.Create("/api/display-background",payload.Length,403,true,false)}){
     var response=UploadTestRequest(server,check.Item1,new byte[0],check.Item2,check.Item4,check.Item5);if(response.Item1!=check.Item3)throw new InvalidDataException("Unexpected guarded upload response: "+response.Item1);cases.Add(new{Route=check.Item1,DeclaredBytes=check.Item2,Status=response.Item1});
    }
    string appearance=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","appearance.json"),oldTheme=File.Exists(appearance)?File.ReadAllText(appearance):null;
    try{
     foreach(string mode in new[]{"dark","light"}){var response=UploadTestRequest(server,"/api/theme",Encoding.UTF8.GetBytes("{\"Theme\":\""+mode+"\"}"));if(response.Item1!=200||ThemeFiles.Current()!=mode)throw new IOException("HTTP theme save failed");var html=Encoding.UTF8.GetString(ThemeFiles.Html(Encoding.UTF8.GetBytes("<html lang=\"ja\"><head></head></html>")));if(!html.Contains("data-ui-theme=\""+mode+"\""))throw new IOException("Initial document appearance does not match saved preference");}
     foreach(string invalid in new[]{"{\"Theme\":\"auto\"}","{\"Theme\":\"dark\",\"Extra\":\"x\"}"})if(UploadTestRequest(server,"/api/theme",Encoding.UTF8.GetBytes(invalid)).Item1!=400||ThemeFiles.Current()!="light")throw new IOException("Invalid theme request changed settings");
     if(UploadTestRequest(server,"/api/theme",new byte[0],0,false,true).Item1!=403||ThemeFiles.Current()!="light")throw new IOException("Unauthenticated theme request accepted");
    }finally{if(oldTheme==null){if(File.Exists(appearance))File.Delete(appearance);}else File.WriteAllText(appearance,oldTheme);}
    foreach(string route in new[]{"/kb7-background.html","/mouse-display-studio.html"}){
     var response=ReadStudioResponse(server,route);string browserHtml=response.Item2.Replace("\r\n","\n").Replace("\r","\n");var script=System.Text.RegularExpressions.Regex.Match(browserHtml,@"<script>([\s\S]*?)</script>");if(!script.Success)throw new IOException("Served studio script missing");string expected;using(var sha=System.Security.Cryptography.SHA256.Create())expected="'sha256-"+Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(script.Groups[1].Value)))+"'";
     if(!response.Item1.Contains("Content-Security-Policy: ")||!response.Item1.Contains(expected)||!response.Item1.Contains("script-src 'self' ")||response.Item1.Contains("script-src 'unsafe-inline'")||response.Item1.Contains("unsafe-eval"))throw new IOException("Served studio CSP does not authorize browser-normalized script");
     cases.Add(new{Route=route,RealHttpStudioCspMatchesBrowser=true,NoBroadScriptPermission=true});
    }
    var infoBody=Encoding.UTF8.GetBytes("{\"Action\":\"status\"}");
    server.operation.Wait();try{var response=UploadTestRequest(server,"/api/info-feeds",infoBody);if(response.Item1!=200||!response.Item2.Contains("StockSymbols")||!response.Item2.Contains("fx")||!response.Item2.Contains("stocks")||!response.Item2.Contains("news"))throw new IOException("Info status must remain available while device is busy");}finally{server.operation.Release();}
    if(UploadTestRequest(server,"/api/info-feeds",new byte[0],infoBody.Length,false,true).Item1!=403||UploadTestRequest(server,"/api/info-feeds",new byte[0],infoBody.Length,true,false).Item1!=403)throw new IOException("Info endpoint authentication or origin guard bypassed");
    cases.Add(new{Route="/api/info-feeds",IndependentKinds=true,StatusDoesNotBlockDevice=true,AuthenticationAndOriginRequired=true});
    var moduleBody=Encoding.UTF8.GetBytes("{\"Action\":\"list\"}");server.operation.Wait();try{var response=UploadTestRequest(server,"/api/user-modules",moduleBody);if(response.Item1!=200||!response.Item2.Contains("AllowedHosts"))throw new IOException("Module status blocked device gate");}finally{server.operation.Release();}
    if(UploadTestRequest(server,"/api/user-modules",new byte[0],moduleBody.Length,false,true).Item1!=403||UploadTestRequest(server,"/api/user-modules",new byte[0],moduleBody.Length,true,false).Item1!=403)throw new IOException("Module authentication/origin guard bypassed");
    var worker=ReadStudioResponse(server,"/module-worker.js");if(!worker.Item1.Contains("connect-src 'none'")||!worker.Item1.Contains("worker-src 'none'")||!worker.Item1.Contains("'wasm-unsafe-eval'")||worker.Item1.Contains("'unsafe-eval'"))throw new IOException("Worker policy not isolated");
    var main=ReadStudioResponse(server,"/");if(main.Item1.Contains("unsafe-eval")||!main.Item1.Contains("worker-src 'self'"))throw new IOException("Main document script policy weakened");
    cases.Add(new{Route="/api/user-modules",AuthenticationAndOriginRequired=true,NoDeviceGate=true,WorkerNetworkBlocked=true,MainHostEvalDisabled=true});
    var moduleStatus=Encoding.UTF8.GetBytes("{\"Action\":\"status\"}");server.operation.Wait();try{var response=UploadTestRequest(server,"/api/module-display",moduleStatus);if(response.Item1!=200||!response.Item2.Contains("Displays"))throw new IOException("Module display status blocked device gate");}finally{server.operation.Release();}
    if(UploadTestRequest(server,"/api/module-display",new byte[0],moduleStatus.Length,false,true).Item1!=403||UploadTestRequest(server,"/api/module-display",new byte[0],moduleStatus.Length,true,false).Item1!=403)throw new IOException("Module display authentication bypassed");
    var runner=ReadStudioResponse(server,"/module-auto.html");if(!runner.Item1.Contains("connect-src 'none'")||!runner.Item1.Contains("frame-ancestors 'none'")||runner.Item2.Contains("deviceDesk.key"))throw new IOException("Background page must not receive network or session privileges");
    cases.Add(new{Route="/api/module-display",AuthenticationAndOriginRequired=true,BackgroundRunnerNoNetwork=true,NoInjectedToken=true,StatusDoesNotBlockDevice=true});
    if(listenError!=null)throw listenError;
    JsonFiles.Write(output,new{Passed=true,ActualLoopbackHttp=true,StudioScriptPolicyVerifiedOnServedBytes=true,ThemePreferenceRoundtrip=true,SavedThemeInjectedBeforeRender=true,ThemeAuthenticationChecked=true,FullKeyboardPayloadBytes=payload.Length,Cases=cases.ToArray(),OtherRouteLimitsPreserved=true,AuthenticationAndOriginCheckedBeforeBody=true,HardwareIo=false,DeviceWrites=0,ImageTransfers=0,ExternalRequests=0});
   }finally{server.stopping=true;server.listener.Stop();thread.Join(2000);server.moduleDisplays.Dispose();server.infoFeeds.Dispose();server.calendar.Dispose();server.weather.Dispose();server.mixer.Dispose();server.iconActions.StopAll();server.telemetry.StopAll();}
  }
 }
}

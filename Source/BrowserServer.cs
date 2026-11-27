// Local-only browser bridge. No remote hosting, accounts, telemetry or update checks.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace DeviceDesk {
    internal sealed class BrowserAudioRequest {public string Id {get;set;}public string Action {get;set;}public int Volume {get;set;}public bool Muted {get;set;}}
    internal sealed class BrowserDeviceRequest {public string Device {get;set;}}
    internal sealed class BrowserSession {public int ProcessId {get;set;}public string Url {get;set;}}
    internal sealed partial class BrowserServer {
        internal static void ManagedSlotTests(string directory){
            Func<WeatherConfig,bool> protectedSlot=q=>q.Profile==1&&q.Page==2&&(q.Slot==3||q.Slot==4);
            foreach(string action in new[]{"icon","label","keybind","write"}){
                var q=new DisplayRequest{Device="KB7",Action=action,Profile=1,Page=2,Slot=3,Widget=58};bool blocked=false;
                try{ValidateManagedDisplayEdit(q,protectedSlot);}catch(IOException){blocked=true;}if(!blocked)throw new IOException("Protected dashboard accepted "+action);
                q.Slot=5;ValidateManagedDisplayEdit(q,protectedSlot);q.Slot=3;q.Profile=0;ValidateManagedDisplayEdit(q,protectedSlot);
            }
            ValidateManagedDisplayEdit(new DisplayRequest{Device="KB7",Action="write",Widget=0,Profile=1,Page=2,Slot=3},protectedSlot);
            ValidateManagedDisplayEdit(new DisplayRequest{Device="KB7",Action="read",Profile=1,Page=2,Slot=3},protectedSlot);
            var bulk=new DisplayRequest{Device="KB7",Action="standard",Profile=1,StandardRestores=new[]{new NativeStandardChange{Page=0,Slot=0},new NativeStandardChange{Page=2,Slot=4}}};bool rejected=false;try{ValidateManagedDisplayEdit(bulk,protectedSlot);}catch(IOException){rejected=true;}if(!rejected)throw new IOException("Bulk restore overwrote managed slot");
            byte[] raw=new byte[164],keys=new byte[584];raw[0]=0x25;raw[1]=164;raw[2]=1;for(int p=0;p<3;p++)raw[6+52*p]=(byte)(p+1);int checksum=KeyboardProtocol.Checksum(raw);raw[162]=(byte)checksum;raw[163]=(byte)(checksum>>8);
            var undo=new DisplayRequest{Device="KB7",Action="restore",Profile=1,Baseline=Convert.ToBase64String(raw),RestoreRaw=Convert.ToBase64String(raw),KeyBaseline=Convert.ToBase64String(keys)};ValidateManagedDisplayEdit(undo,protectedSlot);
            raw[10+52*2+3*4]=58;checksum=KeyboardProtocol.Checksum(raw);raw[162]=(byte)checksum;raw[163]=(byte)(checksum>>8);undo.RestoreRaw=Convert.ToBase64String(raw);rejected=false;try{ValidateManagedDisplayEdit(undo,protectedSlot);}catch(IOException){rejected=true;}if(!rejected)throw new IOException("Undo changed protected layout");
            undo.RestoreRaw=undo.Baseline;keys[6+(2*12+3)*16]=1;undo.RestoreKeysRaw=Convert.ToBase64String(keys);rejected=false;try{ValidateManagedDisplayEdit(undo,protectedSlot);}catch(IOException){rejected=true;}if(!rejected)throw new IOException("Undo changed protected image reference");
            JsonFiles.Write(Path.Combine(directory,"managed-slot-protection-tests.json"),new{Passed=true,HardwareIo=false,ManualImageLabelKeyAndBuiltinBlocked=true,BulkRestoreBlocked=true,UndoPreservesManagedLayoutAndKeys=true,ClearAndReadAllowed=true,OtherSlotsAndProfilesAllowed=true});
        }
        internal const string ManagedSlotMessage="この枠は自動更新の情報表示が使用しています。変更は対応する情報表示の設定から行ってください。別の画像や操作を置く場合は、先に「この枠を空にする」で削除してください。";
        internal static void ValidateManagedDisplayEdit(DisplayRequest request,Func<WeatherConfig,bool> reserves){
            if(request==null||request.Device!="KB7"||request.Action=="read"||request.Action=="transient")return;
            Func<int,int,bool> protectedSlot=(page,slot)=>reserves(new WeatherConfig{EndpointId=request.EndpointId,Profile=request.Profile,Page=page,Slot=slot});
            if(request.Action=="write"&&request.Widget==0)return;
            if(request.Action=="restore"){
                var before=DisplayWorker.Decode("KB7",Convert.FromBase64String(request.Baseline??""),request.Profile);
                var after=DisplayWorker.Decode("KB7",Convert.FromBase64String(request.RestoreRaw??""),request.Profile);
                byte[] keys=Convert.FromBase64String(request.KeyBaseline??""),restored=Convert.FromBase64String(request.RestoreKeysRaw??request.KeyBaseline??"");
                for(int page=0;page<3;page++)for(int slot=0;slot<12;slot++)if(protectedSlot(page,slot)){
                    int offset=6+(page*12+slot)*16;
                    if(before.Pages[page][slot]!=after.Pages[page][slot]||keys.Length<offset+16||restored.Length<offset+16||!keys.Skip(offset).Take(16).SequenceEqual(restored.Skip(offset).Take(16)))throw new IOException(ManagedSlotMessage);
                }return;
            }
            if(request.Action=="standard"&&request.StandardRestores!=null){if(request.StandardRestores.Any(c=>protectedSlot(c.Page,c.Slot)))throw new IOException(ManagedSlotMessage);return;}
            if(protectedSlot(request.Page,request.Slot))throw new IOException(ManagedSlotMessage);
        }
        internal static readonly string[] IntegratedRoutes={"/api/native-timer","/api/module-display","/api/user-modules","/api/info-feeds","/api/theme","/api/calendar-connections","/api/calendar-display","/api/weather","/api/language","/api/display-background","/api/display","/api/icon-actions","/api/integration-templates","/api/inventory","/api/input-check","/api/reaction-check","/api/integration-api","/api/discord-oauth","/api/ai-studio","/api/metrics","/api/telemetry","/api/cpu-temperature","/api/stop","/api/mixer","/api/analog","/api/map","/api/schema","/api/headset","/api/mouse","/api/keypad-live","/api/keyboard","/api/audio","/api/settings","/api/backup","/api/capabilities","/api/advanced-keyboard","/api/physical-keys"};
        static readonly string[] StudioFiles={"kb7-background.html","mouse-display-studio.html"};
        // HTML parsing converts CRLF and bare CR to LF before CSP hashes are checked.
        // Hash the same script text the browser sees, without widening the policy.
        internal static string StudioContentPolicy(byte[] html){
            string normalized=Encoding.UTF8.GetString(html).Replace("\r\n","\n").Replace("\r","\n");
            var script=System.Text.RegularExpressions.Regex.Match(normalized,@"<script>([\s\S]*?)</script>");
            if(!script.Success)throw new InvalidDataException("画像エディターの構成が不正です。");
            using(var sha=SHA256.Create())return StudioPolicy.Replace("{studio-script}","'sha256-"+Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(script.Groups[1].Value)))+"'");
        }
        internal static void StudioCspTests(string directory){
            string expected;using(var sha=SHA256.Create())expected="'sha256-"+Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes("\nwindow.studioTest=true;\n")))+"'";
            foreach(string eol in new[]{"\r\n","\r","\n"}){var html=Encoding.UTF8.GetBytes("<html><script>"+eol+"window.studioTest=true;"+eol+"</script></html>");string policy=StudioContentPolicy(html);if(!policy.Contains(expected)||policy.Contains("script-src 'unsafe-inline'")||policy.Contains("unsafe-eval"))throw new IOException("Browser-normalized CSP hash mismatch");}
            bool missing=false;try{StudioContentPolicy(Encoding.UTF8.GetBytes("<html></html>"));}catch(InvalidDataException){missing=true;}if(!missing)throw new IOException("Missing studio script accepted");
            JsonFiles.Write(Path.Combine(directory,"studio-csp-tests.json"),new{Passed=true,CRLFAndCRNormalizedLikeHtmlParser=true,HashOnlyScriptPolicyPreserved=true,MissingScriptRejected=true,HardwareIo=false});
        }
        const string StudioPolicy="default-src 'none'; script-src 'self' {studio-script}; style-src 'self' 'unsafe-inline'; img-src data: blob:; connect-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
        readonly TcpListener listener;readonly string key,origin;readonly SemaphoreSlim clients=new SemaphoreSlim(12,12),operation=new SemaphoreSlim(1,1);
        volatile bool stopping;
        NativeTimerService nativeTimer;UserModuleDisplays moduleDisplays;readonly UserModules userModules=new UserModules();InfoFeeds infoFeeds;CalendarDisplay calendar;WeatherDisplay weather;DeviceTelemetry telemetry;IconActions iconActions;KeyboardMixer mixer;
        readonly JavaScriptSerializer serializer=new JavaScriptSerializer {MaxJsonLength=8*1024*1024};
        static readonly string[] devices={"KB7","KP7","MC7","Stealth Pro II"};
        BrowserServer() {
            byte[] random=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(random);key=BitConverter.ToString(random).Replace("-","").ToLowerInvariant();
            telemetry=new DeviceTelemetry(operation);iconActions=new IconActions(operation);mixer=new KeyboardMixer(operation);weather=new WeatherDisplay(operation,q=>iconActions.HasWeatherBinding(q)||(calendar!=null&&calendar.Reserves(q))||(infoFeeds!=null&&infoFeeds.Reserves(q))||(moduleDisplays!=null&&moduleDisplays.Reserves(q)));calendar=new CalendarDisplay(operation,q=>iconActions.HasWeatherBinding(q)||weather.Reserves(q)||(infoFeeds!=null&&infoFeeds.Reserves(q))||(moduleDisplays!=null&&moduleDisplays.Reserves(q)));
            infoFeeds=new InfoFeeds(operation,q=>iconActions.HasWeatherBinding(q)||weather.Reserves(q)||calendar.Reserves(q)||(moduleDisplays!=null&&moduleDisplays.Reserves(q)));
            nativeTimer=new NativeTimerService(operation);iconActions.HasManagedTouch=device=>infoFeeds.HasFxTouch(device)||nativeTimer.HasTouch(device);iconActions.PrepareManagedTouch=(snapshot,page,slot)=>nativeTimer.PrepareTouch(snapshot,page,slot)??infoFeeds.PrepareFxTouch(snapshot,page,slot);
            moduleDisplays=new UserModuleDisplays(userModules,operation,q=>iconActions.HasWeatherBinding(q)||weather.Reserves(q)||calendar.Reserves(q)||infoFeeds.Reserves(q));
            listener=new TcpListener(IPAddress.Loopback,0);listener.Start(16);int port=((IPEndPoint)listener.LocalEndpoint).Port;origin="http://127.0.0.1:"+port;
        }
        string Url {get{return origin+"/#key="+key;}}
        internal static int Run(bool openBrowser,string sessionFile) {
            bool own;using(var mutex=new Mutex(true,"Local\\DeviceDesk.Browser",out own)) {
                if(!own) {
                    if(openBrowser){
                        if(DesktopWindow.OpenExisting())return 0;
                        if(OpenExisting(sessionFile,0))return 0;
                        foreach(var peer in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(HostProcess.ExecutablePath))){using(peer){if(peer.Id==Process.GetCurrentProcess().Id)continue;try{string path=Path.Combine(Path.GetDirectoryName(peer.MainModule.FileName),"LocalState","web-session.json");if(OpenExisting(path,peer.Id))return 0;}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}catch(IOException){}}}
                    }
                    if(!openBrowser)return 0;
                    throw new IOException("DeviceDeskまたはDisplayDeskが起動中です。タスクトレイから既存のアプリを終了して、DisplayDeskを開いてください。");
                }
                var server=new BrowserServer();
                try {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(sessionFile)));
                    JsonFiles.Write(sessionFile,new BrowserSession {ProcessId=Process.GetCurrentProcess().Id,Url=server.Url});
                    TrayResident.Run(server.Url,openBrowser,()=>server.Listen(),()=>server.StopWhenIdle());
                } finally {
                    server.nativeTimer.Dispose();server.moduleDisplays.Dispose();server.infoFeeds.Dispose();server.calendar.Dispose();server.weather.Dispose();CalendarConnections.Shutdown();server.mixer.Dispose();server.iconActions.StopAll();server.telemetry.StopAll();
                    HostMetrics.Shutdown();CpuTemperatureBridge.Shutdown();DiscordOAuth.Shutdown();AiStudio.Shutdown();
                    try{KeypadLive.Stop();}catch(Exception){}
                    server.listener.Stop();
                    try{if(File.Exists(sessionFile))File.Delete(sessionFile);}catch(IOException){}
                    mutex.ReleaseMutex();
                }
            }
            return 0;
        }
        static bool OpenExisting(string path,int expectedPid){return false;}
        void Listen() {
            while(!stopping){TcpClient client;try{client=listener.AcceptTcpClient();}catch(SocketException){if(stopping)break;throw;}if(!clients.Wait(0)){client.Close();continue;}ThreadPool.QueueUserWorkItem(s=>{try{Handle(client);}finally{client.Close();clients.Release();}});}
        }
        internal void StopWhenIdle(){ThreadPool.QueueUserWorkItem(s=>{operation.Wait();try{stopping=true;listener.Stop();}finally{operation.Release();}});}
        static string Hash(string value){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").Substring(0,24);}
        bool Authorized(string supplied){if(supplied==null || supplied.Length!=key.Length)return false;int diff=0;for(int i=0;i<key.Length;i++)diff|=key[i]^supplied[i];return diff==0;}
        void Handle(TcpClient client) {
            client.NoDelay=true;client.ReceiveTimeout=5000;client.SendTimeout=5000;
            using(var stream=client.GetStream()) {
                try {
                    var header=new List<byte>();int current;
                    while((current=stream.ReadByte())>=0) {
                        header.Add((byte)current);int n=header.Count;
                        if(n>16384){Reply(stream,431,"text/plain",Encoding.UTF8.GetBytes("Request too large"));return;}
                        if(n>=4 && header[n-4]==13 && header[n-3]==10 && header[n-2]==13 && header[n-1]==10)break;
                    }
                    if(header.Count==0)return;
                    string[] lines=Encoding.ASCII.GetString(header.ToArray()).Split(new[]{"\r\n"},StringSplitOptions.None),first=lines[0].Split(' ');
                    if(first.Length!=3 || !first[1].StartsWith("/") || first[2]!="HTTP/1.1"){Reply(stream,400,"text/plain",Encoding.UTF8.GetBytes("Invalid request"));return;}
                    var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                    foreach(string line in lines.Skip(1)) {
                        if(line.Length==0)break;int split=line.IndexOf(':');if(split<1)throw new InvalidDataException("Invalid header");string name=line.Substring(0,split);
                        if(headers.ContainsKey(name))throw new InvalidDataException("Duplicate header");headers[name]=line.Substring(split+1).Trim();
                    }
                    string path=first[1].Split('?')[0];
                    string host,requestOrigin;
                    if(!headers.TryGetValue("Host",out host) || host!=new Uri(origin).Authority || headers.TryGetValue("Origin",out requestOrigin) && requestOrigin!=origin){Json(stream,403,new{ok=false,error="この接続元からは操作できません。"});return;}
                    if(first[0]=="POST"){string uploadKey;if(!headers.TryGetValue("X-DeviceDesk-Key",out uploadKey)||!Authorized(uploadKey)){Json(stream,403,new{ok=false,error="接続が認証されていません。起動ファイルから開き直してください。"});return;}}
                    byte[] body=new byte[0];
                    if(first[0]=="POST") {
                        string size;int length;
                        if(headers.ContainsKey("Transfer-Encoding") || !headers.TryGetValue("Content-Length",out size) || !int.TryParse(size,out length) || length<0 || length>RequestBodyLimit(path)){Json(stream,413,new{ok=false,error="要求のサイズが不正です。"});return;}
                        body=new byte[length];int received=0;
                        while(received<length){int n=stream.Read(body,received,length-received);if(n==0)throw new EndOfStreamException();received+=n;}
                    }
                    if(first[0]=="GET"&&new[]{"/module-engine.js","/module-worker.js","/module-studio.js","/module-studio.css","/module-auto.js","/module-auto.html"}.Contains(path)){using(var input=typeof(WebAssetsMarker).Assembly.GetManifestResourceStream("Web."+path.Substring(1))){using(var output=new MemoryStream()){input.CopyTo(output);Reply(stream,200,path.EndsWith(".html")?"text/html; charset=utf-8":path.EndsWith(".css")?"text/css; charset=utf-8":"text/javascript; charset=utf-8",output.ToArray(),null,path=="/module-auto.html"?"default-src 'none'; script-src 'self'; connect-src 'none'; worker-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'none'":path=="/module-worker.js"?"default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'none'; worker-src 'none'; object-src 'none'; base-uri 'none'":null);}}return;}
                    if(first[0]=="GET" && path=="/languages/manifest.json"){Json(stream,200,new{version=1,locale=LanguageFiles.Current(),locales=LanguageFiles.Codes});return;}
                    if(first[0]=="GET" && path.StartsWith("/languages/",StringComparison.Ordinal)&&path.EndsWith(".json",StringComparison.Ordinal)){string code=path.Substring(11,path.Length-16);if(!LanguageFiles.Codes.Contains(code)){Json(stream,404,new{ok=false,error="Unknown language"});return;}Reply(stream,200,"application/json; charset=utf-8",Encoding.UTF8.GetBytes(LanguageFiles.Load(code)));return;}
                    if(first[0]=="GET" && StudioFiles.Contains(path.TrimStart('/')) && path=="/"+Path.GetFileName(path)){
                        string file=path.Substring(1);using(var input=typeof(WebAssetsMarker).Assembly.GetManifestResourceStream("Web."+file)){
                            if(input==null)throw new FileNotFoundException("画像エディターが見つかりません。");using(var data=new MemoryStream()){input.CopyTo(data);byte[] html=ThemeFiles.Html(data.ToArray());Reply(stream,200,"text/html; charset=utf-8",html,null,StudioContentPolicy(html));}
                        }return;
                    }
                    if(first[0]=="GET" && new[]{"/","/theme.js","/theme.css","/i18n.js","/i18n.css","/app.js","/app.css","/key-editor.js","/macro-recorder.js","/image-background.js","/display-preview.js","/background-editor.js","/template-icons.js","/reaction-check.html","/reaction-check.js","/input-check.html","/input-check.js"}.Contains(path)) {
                        string resource=path=="/"?"Web.index.html":path=="/theme.js"?"Web.theme.js":path=="/theme.css"?"Web.theme.css":path=="/i18n.js"?"Web.i18n.js":path=="/i18n.css"?"Web.i18n.css":path=="/app.js"?"Web.app.js":path=="/key-editor.js"?"Web.key-editor.js":path=="/macro-recorder.js"?"Web.macro-recorder.js":path=="/background-editor.js"?"Web.background-editor.js":path=="/display-preview.js"?"Web.display-preview.js":path=="/image-background.js"?"Web.image-background.js":path=="/template-icons.js"?"Web.template-icons.js":path=="/reaction-check.html"?"Web.reaction-check.html":path=="/reaction-check.js"?"Web.reaction-check.js":path=="/input-check.html"?"Web.input-check.html":path=="/input-check.js"?"Web.input-check.js":"Web.app.css";
                        using(var input=typeof(WebAssetsMarker).Assembly.GetManifestResourceStream(resource)) {
                            if(input==null)throw new FileNotFoundException("画面データが見つかりません。");using(var data=new MemoryStream()){input.CopyTo(data);Reply(stream,200,path=="/"||path.EndsWith(".html")?"text/html; charset=utf-8":path.EndsWith(".js")?"text/javascript; charset=utf-8":"text/css; charset=utf-8",(path=="/"||path.EndsWith(".html")?ThemeFiles.Html(data.ToArray()):data.ToArray()));}
                        }
                        return;
                    }
                    string supplied;
                    if(!headers.TryGetValue("X-DeviceDesk-Key",out supplied) || !Authorized(supplied)){Json(stream,403,new{ok=false,error="接続が認証されていません。起動ファイルから開き直してください。"});return;}
                    if(first[0]!="POST"){Json(stream,405,new{ok=false,error="この操作方法には対応していません。"});return;}
                    string contentType;
                    if(!headers.TryGetValue("Content-Type",out contentType) || contentType.Split(';')[0].Trim()!="application/json"){Json(stream,415,new{ok=false,error="JSON形式で指定してください。"});return;}
                    string text=Encoding.UTF8.GetString(body);
                    if(path=="/api/user-modules"){try{Dispatch(stream,path,text);}catch(Exception ex){Json(stream,400,new{ok=false,error=ex.Message});}return;}
                    if(path=="/api/module-display"){var q=serializer.Deserialize<UserModuleDisplayRequest>(text);if(q!=null&&(q.Action=="status"||q.Action=="activity"||q.Action=="test-engine")){try{Dispatch(stream,path,text);}catch(Exception e){Json(stream,400,new{ok=false,error=e.Message});}return;}}
            if(path=="/api/info-feeds"){var q=new JavaScriptSerializer().Deserialize<InfoFeedRequest>(text);if(q!=null&&(q.Action=="status"||q.Action=="preview")){try{Dispatch(stream,path,text);}catch(Exception ex){Json(stream,400,new{ok=false,error=ex.Message});}return;}}
                    if(!operation.Wait(0)){Json(stream,409,new{ok=false,error="別の機器処理が進行中です。完了してから操作してください。"});return;}
                    try{try{if(path=="/api/theme"){var q=serializer.Deserialize<Dictionary<string,string>>(text);string mode;if(q==null||q.Count!=1||!q.TryGetValue("Theme",out mode))throw new InvalidDataException("Invalid display mode request");ThemeFiles.Save(mode);Json(stream,200,new{ok=true,data=new{Theme=mode}});}else if(path=="/api/language"){var q=serializer.Deserialize<Dictionary<string,string>>(text);string code;if(q==null||q.Count!=1||!q.TryGetValue("Locale",out code))throw new InvalidDataException("Invalid language request");LanguageFiles.Save(code);Json(stream,200,new{ok=true,data=new{Locale=code}});}else Dispatch(stream,path,text);}catch(Exception ex){Json(stream,400,new{ok=false,error=ex.Message});}}finally{operation.Release();}
                } catch(IOException){}catch(SocketException){}
                catch(Exception ex){try{Json(stream,400,new{ok=false,error=ex.Message});}catch(IOException){}}
            }
        }
        void Dispatch(NetworkStream stream,string path,string json) {
            if(!IntegratedRoutes.Contains(path)){Json(stream,404,new{ok=false,error="操作が見つかりません。"});return;}
            if(path=="/api/native-timer"){var q=serializer.Deserialize<NativeTimerRequest>(json);var result=nativeTimer.Execute(q);if(q.Action=="enable"&&q!=null){try{if(nativeTimer.HasTouch("KB7"))iconActions.Execute(new IconActionRequest{Action="start",Device="KB7"});}catch{q.Action="off";nativeTimer.Execute(q);throw;}}Json(stream,200,new{ok=true,data=result});return;}
            if(path=="/api/module-display"){Json(stream,200,new{ok=true,data=moduleDisplays.Execute(serializer.Deserialize<UserModuleDisplayRequest>(json))});return;}
            if(path=="/api/user-modules"){var q=serializer.Deserialize<UserModuleRequest>(json);var result=userModules.Execute(q);if(q.Action=="save")moduleDisplays.InvalidateChanged(q.Module.Id);Json(stream,200,new{ok=true,data=result});return;}
            if(path=="/api/calendar-connections"){Json(stream,200,new{ok=true,data=CalendarConnections.Execute(serializer.Deserialize<CalendarConnectionRequest>(json))});return;}
            if(path=="/api/calendar-display"){Json(stream,200,new{ok=true,data=calendar.Execute(serializer.Deserialize<CalendarDisplayRequest>(json))});return;}
            if(path=="/api/weather"){Json(stream,200,new{ok=true,data=weather.Execute(serializer.Deserialize<WeatherRequest>(json))});return;}
            if(path=="/api/capabilities"){Json(stream,200,new{ok=true,data=new{Version="0.21.2",HourlyWeather=true,WeatherMaxTiles=12,CalendarMaxTiles=12,WeatherSlotCounts=new[]{1,2},WeatherViews=new[]{"current","humidity","uv","wind","forecast3","forecast6"},WindUnits=new[]{"ms","kmh","mph","kn"},CalendarProviders=new[]{"google","outlook","icloud"},CalendarAccountsVerified=false,Integrated=true,Devices=devices,Routes=IntegratedRoutes,PhysicalKeyRemapping=true,UnifiedKeyEditor=true,KeyByKeyActuation=true,RapidTrigger=true,SOCD=true,MC7ImageActions=true,MC7ImageActionsVerified=false,MacroRecording=true,BackgroundTransfer=true,BackgroundTransferVerified=false,FirmwareUpdates=false}});return;}
            if(path=="/api/info-feeds"){Json(stream,200,new{ok=true,data=infoFeeds.Execute(serializer.Deserialize<InfoFeedRequest>(json))});return;}
            if(path=="/api/display-background"){var request=serializer.Deserialize<BackgroundRequest>(json);request.HostOnline=KB7HostPresence.IsOnline(request.EndpointId);var result=BackgroundWorker.Run(request);if(result.Success&&result.Display!=null)DisplayTilePreviews.Attach(result.Display);Json(stream,200,new{ok=result.Success,error=result.Error,data=result});return;}
            if(path=="/api/display"){var request=serializer.Deserialize<DisplayRequest>(json);ValidateManagedDisplayEdit(request,q=>weather.Reserves(q)||calendar.Reserves(q)||(infoFeeds!=null&&infoFeeds.Reserves(q))||(moduleDisplays!=null&&moduleDisplays.Reserves(q)));if(!string.IsNullOrEmpty(request.StandardKey)){if(request.Action!="icon")throw new InvalidDataException("標準キー画像の指定が不正です。");var baseline=DisplayWorker.Decode(request.Device,Convert.FromBase64String(request.Baseline??""),request.Profile);if(request.Page<0||request.Page>=baseline.Pages.Length||request.Slot<0||request.Slot>=baseline.Pages[request.Page].Length)throw new InvalidDataException("対象枠が不正です。");StandardKeyImages.ValidateConversion(request,baseline.Pages[request.Page][request.Slot]);}if(request.Action=="write"&&request.Device=="KB7"&&StandardKeyImages.NativeKey("KB7",request.Widget)!=null){request.Action="standard";request.StandardRestores=new[]{new NativeStandardChange{Page=request.Page,Slot=request.Slot,Key=StandardKeyImages.NativeKey("KB7",request.Widget)}};}if(request.Action=="standard"){iconActions.ValidateNativeRestores(request);foreach(var c in request.StandardRestores)if(infoFeeds.Reserves(new WeatherConfig{EndpointId=request.EndpointId,Profile=request.Profile,Page=c.Page,Slot=c.Slot}))throw new IOException(ManagedSlotMessage);if(request.StandardRestores.Any(c=>weather.Reserves(new WeatherConfig{EndpointId=request.EndpointId,Profile=request.Profile,Page=c.Page,Slot=c.Slot})||calendar.Reserves(new WeatherConfig{EndpointId=request.EndpointId,Profile=request.Profile,Page=c.Page,Slot=c.Slot})))throw new IOException("この枠は自動更新の情報表示が使用しています。標準キーの枠を選んでください。");}var targetSlot=new WeatherConfig{EndpointId=request.EndpointId,Profile=request.Profile,Page=request.Page,Slot=request.Slot};if(request.Action=="icon"&&request.ReuseExistingImage&&request.Device=="KB7"&&(weather.Reserves(targetSlot)||calendar.Reserves(targetSlot)||infoFeeds.Reserves(targetSlot)))throw new IOException("天気・カレンダー枠の透明度は、同じ画面の天気・カレンダー設定で変更して更新してください。");var r=request.Action=="write"&&request.Widget==0&&request.Device=="KB7"&&moduleDisplays.Reserves(targetSlot)?moduleDisplays.ClearSlot(request):request.Action=="write"&&request.Widget==0&&request.Device=="KB7"&&infoFeeds.Reserves(targetSlot)?infoFeeds.ClearSlot(request):request.Action=="write"&&request.Widget==0&&request.Device=="KB7"&&weather.Reserves(targetSlot)?weather.ClearSlotUnderGate(request):request.Action=="write"&&request.Widget==0&&request.Device=="KB7"&&calendar.Reserves(targetSlot)?calendar.ClearSlotUnderGate(request):DisplayWorker.Run(request).GetAwaiter().GetResult();if(r.Success){if(request.Action=="write"&&request.Widget==0)try{iconActions.RemoveClearedBindings(request,r);}catch(Exception){r.Warning=(r.Warning??"")+" 枠は空になりましたが、古い操作の削除に失敗しました。設定を読み直してください。";}if(request.Action=="standard")try{iconActions.RemoveRestoredBindings(request,r);}catch(Exception){r.Warning=(r.Warning??"")+" 常駐側の古い割り当てを削除できませんでした。設定を読み直してください。";}if(!string.IsNullOrEmpty(request.StandardKey)){try{iconActions.Execute(new IconActionRequest{Device=request.Device,Action="save",Baseline=r.Raw,KeyBaseline=r.KeysRaw,Binding=new IconBinding{Device=request.Device,Profile=request.Profile,Page=request.Page,Slot=request.Slot,Kind="key",Keys=request.StandardKey,TargetApp="",TargetTitle=""}});iconActions.Execute(new IconActionRequest{Device=request.Device,Action="start"});r.Warning="画像と元のキー動作を登録しました。このキー動作にはDeviceDeskの常駐が必要です。";}catch(Exception ex){r.Warning="画像は保存しましたが、キー動作を登録・開始できませんでした。下の動作設定で「"+request.StandardKey+"」を保存し、常駐を開始してください。詳細："+ex.Message;}}if(request.Action=="label")try{iconActions.UpdateLabel(request,r);}catch(Exception){r.Warning=(r.Warning??"")+" 押下時の動作は保存し直してください。";}if(request.Action=="standard"||request.Action=="write")ManagedDisplayUpdates.Publish(new DisplayResult{Device=request.Device,EndpointId=r.EndpointId,Profile=request.Profile,Raw=request.Baseline,KeysRaw=request.KeyBaseline},r);DisplayTilePreviews.Attach(r);}Json(stream,200,new{ok=r.Success,error=r.Error,data=r});return;}
            if(path=="/api/telemetry"){Json(stream,200,new{ok=true,data=telemetry.Execute(serializer.Deserialize<TelemetryRequest>(json))});return;}
            if(path=="/api/mixer"){Json(stream,200,new{ok=true,data=mixer.Execute(serializer.Deserialize<MixerRequest>(json))});return;}
            if(path=="/api/reaction-check"){var q=serializer.Deserialize<MetricRequest>(json);if(q==null||q.Action!="like")throw new InvalidDataException("リアクション確認の指定が不正です。");MeetingReactions.Demo();Json(stream,200,new{ok=true,data=new{LocalDemo=true,ExternalReactionsSent=0}});return;}
            if(path=="/api/input-check"){var q=serializer.Deserialize<MetricRequest>(json);if(q==null||q.Action!="insert-demo")throw new InvalidDataException("入力確認の指定が不正です。");IconInput.RequireTarget(null,"DeviceDesk 入力確認");IconInput.SendText("👍 HeyGuys",CancellationToken.None);Json(stream,200,new{ok=true,data=new{Inserted=true,AutoSend=false}});return;}
            if(path=="/api/ai-studio"){Json(stream,200,new{ok=true,data=AiStudio.Execute(serializer.Deserialize<AiStudioRequest>(json))});return;}
            if(path=="/api/discord-oauth"){Json(stream,200,new{ok=true,data=DiscordOAuth.Execute(serializer.Deserialize<DiscordOAuthRequest>(json))});return;}
            if(path=="/api/integration-api"){Json(stream,200,new{ok=true,data=IntegrationApis.Execute(serializer.Deserialize<IntegrationApiRequest>(json))});return;}
            if(path=="/api/integration-templates"){Json(stream,200,new{ok=true,data=IntegrationTemplates.Read()});return;}
            if(path=="/api/icon-actions"){var request=serializer.Deserialize<IconActionRequest>(json);if(request.Action=="save"&&request.Binding!=null){var b=request.Binding;ValidateManagedDisplayEdit(new DisplayRequest{Device=b.Device,Action="keybind",Profile=b.Profile,Page=b.Page,Slot=b.Slot},q=>weather.Reserves(q)||calendar.Reserves(q)||(infoFeeds!=null&&infoFeeds.Reserves(q))||(moduleDisplays!=null&&moduleDisplays.Reserves(q)));}Json(stream,200,new{ok=true,data=iconActions.Execute(request)});return;}
            if(path=="/api/cpu-temperature"){Json(stream,200,new{ok=true,data=CpuTemperatureBridge.Execute(serializer.Deserialize<MetricRequest>(json))});return;}
            if(path=="/api/physical-keys"){var result=PhysicalKeyWorker.Run(serializer.Deserialize<PhysicalKeyRequest>(json)).GetAwaiter().GetResult();Json(stream,200,new{ok=result.Success,error=result.Error,data=result});return;}
            if(path=="/api/advanced-keyboard"){var result=AdvancedKeyboardWorker.Run(serializer.Deserialize<AdvancedKeyboardRequest>(json)).GetAwaiter().GetResult();Json(stream,200,new{ok=result.Success,error=result.Error,data=result});return;}
            if(path=="/api/analog"){var r=AnalogWorker.Run(serializer.Deserialize<AnalogRequest>(json)).GetAwaiter().GetResult();Json(stream,200,new{ok=r.Success,error=r.Error,data=r});return;}
            if(path=="/api/metrics"){Json(stream,200,new{ok=true,data=HostMetrics.Execute(serializer.Deserialize<MetricRequest>(json))});return;}
            if(path=="/api/map"){Json(stream,200,new{ok=true,data=DeviceMaps.Read(serializer.Deserialize<MapRequest>(json))});return;}
            if(path=="/api/inventory") {Json(stream,200,new{ok=true,data=HidInventory.Scan()});return;}
            if(path=="/api/schema") {
                Json(stream,200,new{ok=true,data=HeadsetProtocol.Settings.Select(s=>new{key=s.Key.ToString("x"),label=s.Label,category=s.Category,min=s.Min,max=s.Max,step=s.Step,choices=s.Choices}).ToArray()});return;
            }
            if(path=="/api/headset") {var r=HeadsetWorker.Run(serializer.Deserialize<HeadsetRequest>(json)).GetAwaiter().GetResult();Json(stream,200,new{ok=r.Success,error=r.Error,data=r});return;}
            if(path=="/api/mouse") {var r=MouseWorker.Run(serializer.Deserialize<MouseRequest>(json)).GetAwaiter().GetResult();Json(stream,200,new{ok=r.Success,error=r.Error,data=r});return;}
            if(path=="/api/keypad-live") {Json(stream,200,new{ok=true,data=KeypadLive.Execute(serializer.Deserialize<KeypadLiveRequest>(json))});return;}
            if(path=="/api/keyboard") {var r=KeyboardWorker.Run(serializer.Deserialize<KeyboardRequest>(json)).GetAwaiter().GetResult();Json(stream,200,new{ok=r.Success,error=r.Error,data=r});return;}
            if(path=="/api/audio") {
                var r=serializer.Deserialize<BrowserAudioRequest>(json);var audio=WindowsAudio.List();
                if(r.Action!="read") {
                    var target=audio.SingleOrDefault(d=>Hash(d.Id)==r.Id);if(target==null)throw new IOException("音声デバイスが変わりました。再取得してください。");
                    if(r.Action=="volume")WindowsAudio.SetVolume(target,r.Volume);else if(r.Action=="mute")WindowsAudio.SetMute(target,r.Muted);else throw new InvalidDataException("音声操作が不正です。");
                }
                Json(stream,200,new{ok=true,data=audio.Select(d=>{var state=WindowsAudio.Read(d);return new{id=Hash(d.Id),name=d.Name,flow=d.Flow,volume=state.Item1,muted=state.Item2};}).ToArray()});return;
            }
            if(path=="/api/settings" || path=="/api/backup") {
                string device=serializer.Deserialize<BrowserDeviceRequest>(json).Device;if(!devices.Contains(device))throw new InvalidDataException("対象の機器を選んでください。");
                if(path=="/api/settings") {Json(stream,200,new{ok=true,data=LocalSettings.Files(device).Select(p=>new{name=Path.GetFileName(p),bytes=new FileInfo(p).Length,items=p.EndsWith(".ini",StringComparison.OrdinalIgnoreCase)?LocalSettings.Schema(p):null}).ToArray()});return;}
                string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","backups");Directory.CreateDirectory(directory);string file=Path.Combine(directory,Guid.NewGuid().ToString("N")+".zip");
                try{LocalSettings.Backup(device,file);Reply(stream,200,"application/zip",File.ReadAllBytes(file),"DeviceDesk-"+device.Replace(" ","-")+".zip");}finally{if(File.Exists(file))File.Delete(file);}return;
            }
            if(path=="/api/stop") {Json(stream,200,new{ok=true});stopping=true;listener.Stop();return;}
            Json(stream,404,new{ok=false,error="操作が見つかりません。"});
        }
        void Json(NetworkStream stream,int status,object data){Reply(stream,status,"application/json; charset=utf-8",Encoding.UTF8.GetBytes(new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.Serialize(data)));}
        static void Reply(NetworkStream stream,int status,string type,byte[] body,string attachment=null,string contentPolicy=null) {
            string headers="HTTP/1.1 "+status+" "+(status==200?"OK":"Error")+"\r\nContent-Type: "+type+"\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: "+(contentPolicy??"default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; worker-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'")+"\r\n";
            if(attachment!=null)headers+="Content-Disposition: attachment; filename=\""+attachment+"\"\r\n";
            byte[] prefix=Encoding.ASCII.GetBytes(headers+"\r\n");stream.Write(prefix,0,prefix.Length);stream.Write(body,0,body.Length);stream.Flush();
        }
    }
}

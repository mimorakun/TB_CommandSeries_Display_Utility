using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace DeviceDesk {
    public static class ApplicationRuntime {
        internal static void WriteJson(string path,object value) {
            File.WriteAllText(path,new JavaScriptSerializer().Serialize(value),new UTF8Encoding(false));
        }
        public static int Run(string[] args) {
            try {
                if(args.Length==2&&args[0]=="--display-input-monitor-check"){DisplayUpdateIdle.NativeCheck(args[1]);return 0;}
                if(args.Length==2&&args[0]=="--fx-calculator-tests"){FxCalculatorWindow.Tests(args[1]);return 0;}
                if(args.Length==1&&args[0]=="--telemetry-worker"){try{return TelemetryWorker.Run();}catch{return 2;}}
                if(args.Length==2&&args[0]=="--language-tests"){WriteJson(args[1],LanguageFiles.Tests());return 0;}
                if(args.Length==2&&args[0]=="--desktop-check"){DesktopWindow.Check(args[1]);return 0;}
                if(args.Length==0&&Path.GetFileNameWithoutExtension(HostProcess.ExecutablePath)=="DisplayDesk")return BrowserServer.Run(true,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","web-session.json"));
                if(args.Length==5 && args[0]=="--cpu-temperature-host"){try{return CpuTemperatureHost.Run(args[1],int.Parse(args[2]),long.Parse(args[3]),args[4]);}catch{return 2;}}
                if(args.Length==2 && args[0]=="--cpu-temperature-probe"){using(var cpu=new DirectCpuTemperature())WriteJson(args[1],cpu.Read());return 0;}
                if(args.Length==1 && args[0]=="--gpu-metrics-worker")return AmdGpuMetrics.Worker();
                if(args.Length==1 && args[0]=="--background")return BrowserServer.Run(false,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","web-session.json"));
                if(args.Length==2 && args[0]=="--web-no-open")return BrowserServer.Run(false,args[1]);
                if(args.Length==1 && args[0]=="--web" || args.Length==0 && Path.GetFileNameWithoutExtension(HostProcess.ExecutablePath).StartsWith("DeviceDesk-Web",StringComparison.OrdinalIgnoreCase))
                    return BrowserServer.Run(true,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","web-session.json"));
                if(args.Length==3 && args[0]=="--background-operation"){try{var q=new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.Deserialize<BackgroundRequest>(File.ReadAllText(args[1]));var result=BackgroundWorker.Execute(q);File.WriteAllText(args[2],new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.Serialize(result));return result.Success?0:2;}catch(Exception){return 2;}}
                if(args.Length==3 && args[0]=="--import-display-preview"){try{var q=new JavaScriptSerializer().Deserialize<DisplayRequest>(File.ReadAllText(args[1]));var result=new JavaScriptSerializer().Deserialize<DisplayResult>(File.ReadAllText(args[2]));DisplayTilePreviews.Remember(q,result,"過去のDeviceDesk転送時の保存画像");return 0;}catch{return 2;}}
                if(args.Length==2 && args[0]=="--verify-preview-assets"){try{DisplayTilePreviews.VerifyAssets(args[1]);return 0;}catch(Exception ex){WriteJson(args[1],new{Passed=false,Error=ex.Message});return 2;}}
                if(args.Length==2 && args[0]=="--verify-saved-display-backgrounds"){try{DisplayTilePreviews.VerifySavedBackgrounds(args[1]);return 0;}catch(Exception ex){WriteJson(args[1],new{Passed=false,Error=ex.Message});return 2;}}
                if(args.Length==2 && args[0]=="--mc7-touch-check"){try{IconActions.CaptureMouseTouches(args[1]);return 0;}catch(Exception ex){WriteJson(args[1],new{Passed=false,Error=ex.Message});return 2;}}
                if(args.Length==2 && args[0]=="--icon-read-benchmark"){try{IconReadProtocol.Benchmark(args[1]);return 0;}catch(Exception ex){WriteJson(args[1],new{Passed=false,Error=ex.Message});return 2;}}
                if(args.Length==2 && args[0]=="--ai-studio-tests"){try{AiStudio.Tests(args[1]);return 0;}catch(Exception ex){Directory.CreateDirectory(args[1]);WriteJson(Path.Combine(args[1],"ai-studio-errors.json"),new{Passed=false,Error=ex.Message,Location=ex.StackTrace});return 2;}}
                if(args.Length==2 && args[0]=="--discord-oauth-tests"){try{DiscordOAuth.Tests(args[1]);return 0;}catch(Exception ex){Directory.CreateDirectory(args[1]);WriteJson(Path.Combine(args[1],"discord-oauth-errors.json"),new{Passed=false,Error=ex.Message,Location=ex.StackTrace});return 2;}}
                if(args.Length==2 && args[0]=="--api-protocol-tests"){IntegrationApis.Tests(args[1]);return 0;}
                if(args.Length==3 && args[0]=="--api-transport-test"){try{IntegrationApis.TransportTest(args[1],args[2]);return 0;}catch(Exception ex){WriteJson(args[2],new{Passed=false,Error=ex.Message});return 2;}}
                if(args.Length==3 && args[0]=="--physical-key-operation"){var q=new JavaScriptSerializer().Deserialize<PhysicalKeyRequest>(File.ReadAllText(args[1]));var result=PhysicalKeyWorker.Execute(q);WriteJson(args[2],result);return result.Success?0:2;}
                if(args.Length==2 && args[0]=="--http-upload-tests"){try{BrowserServer.UploadTests(args[1]);return 0;}catch(Exception ex){WriteJson(args[1],new{Passed=false,Error=ex.ToString()});return 2;}}
                if(args.Length==2 && args[0]=="--weather-source-test"){try{WeatherTests.Network(args[1]);return 0;}catch(Exception ex){WriteJson(args[1],new{Passed=false,Error=ex.ToString()});return 2;}}
                if(args.Length==3 && args[0]=="--weather-more-fixture"){try{WeatherMore.VerifyFixture(args[1],args[2]);return 0;}catch(Exception ex){WriteJson(args[2],new{Passed=false,Error=ex.Message});return 2;}}
                if(args.Length==2 && args[0]=="--info-feeds-network-test"){try{InfoFeedTests.Network(args[1]);return 0;}catch(Exception ex){WriteJson(args[1],new{Passed=false,Error=ex.Message});return 2;}}
                if(args.Length==2 && args[0]=="--module-worker-tests"){try{BrowserServer.ModuleWorkerTests(args[1]);return 0;}catch(Exception e){WriteJson(args[1],new{Passed=false,Error=e.ToString()});return 2;}}
                if(args.Length==2 && args[0]=="--all-protocol-tests") {try{ProtocolTests.Run(args[1]);return 0;}catch(Exception ex){Directory.CreateDirectory(args[1]);WriteJson(Path.Combine(args[1],"protocol-errors.json"),new{Passed=false,Error=ex.ToString()});return 2;}}
                if(args.Length==3 && args[0]=="--display-operation"){var q=new JavaScriptSerializer().Deserialize<DisplayRequest>(File.ReadAllText(args[1]));var result=DisplayWorker.Execute(q);WriteJson(args[2],result);return result.Success?0:2;}
                if(args.Length==4 && args[0]=="--verify-advanced-worker-read"){var v=AdvancedKeyboardWorker.Run(new AdvancedKeyboardRequest{Device=args[1],Profile=int.Parse(args[2]),Action="read"}).GetAwaiter().GetResult();WriteJson(args[3],v);return v.Success?0:2;}
                if(args.Length==4 && args[0]=="--verify-advanced-roundtrip")return AdvancedKeyboardVerification.Run(args[1],int.Parse(args[2]),args[3]);
                if(args.Length==3 && args[0]=="--advanced-keyboard-operation"){var q=new JavaScriptSerializer().Deserialize<AdvancedKeyboardRequest>(File.ReadAllText(args[1]));var v=AdvancedKeyboardWorker.Execute(q);WriteJson(args[2],v);return v.Success?0:2;}
                if(args.Length==3 && args[0]=="--analog-operation"){var q=new JavaScriptSerializer().Deserialize<AnalogRequest>(File.ReadAllText(args[1]));var result=AnalogWorker.Execute(q);WriteJson(args[2],result);return result.Success?0:2;}
                if(args.Length==3 && args[0]=="--keyboard-operation") {
                    KeyboardResult result;try{result=KeyboardWorker.Execute(new JavaScriptSerializer().Deserialize<KeyboardRequest>(File.ReadAllText(args[1])));}catch(Exception ex){result=new KeyboardResult {Success=false,Error=ex.Message};}
                    WriteJson(args[2],result);return result.Success?0:2;
                }
                if(args.Length==3 && args[0]=="--mouse-operation") {
                    MouseResult result;try{result=MouseWorker.Execute(new JavaScriptSerializer().Deserialize<MouseRequest>(File.ReadAllText(args[1])));}catch(Exception ex){result=new MouseResult {Success=false,Error=ex.Message};}
                    WriteJson(args[2],result);return result.Success?0:2;
                }
                if(args.Length==2 && args[0]=="--mouse-read") {var result=MouseWorker.Execute(new MouseRequest {Action="read",Profile=0});WriteJson(args[1],result);return result.Success?0:2;}
                if(args.Length==3 && args[0]=="--headset-operation") {
                    HeadsetResult result;
                    try{result=HeadsetWorker.Execute(new JavaScriptSerializer().Deserialize<HeadsetRequest>(File.ReadAllText(args[1])));}
                    catch(Exception ex){result=new HeadsetResult {Success=false,Error=ex.Message};}
                    WriteJson(args[2],result);return result.Success?0:2;
                }
                if(args.Length==2 && args[0]=="--headset-read") {
                    var result=HeadsetWorker.Execute(new HeadsetRequest {Action="read"});WriteJson(args[1],result);return result.Success?0:2;
                }
                if(args.Length==2 && args[0]=="--protocol-test") {HeadsetWorker.Test(args[1]);return 0;}
                if(args.Length==2 && args[0]=="--scan") {
                    ScanResult result=HidInventory.Scan();WriteJson(args[1],result);return result.Errors.Count>0 ? 2:0;
                }
                if(args.Length==1 && args[0]=="--self-test") {
                    if(HidInventory.Match(0x10F5,0x5038)!="KB7" || HidInventory.Match(0x10F5,0x5049)!="KB7" ||
                        HidInventory.Match(0x10F5,0x504A)!="KP7" || HidInventory.Match(0x10F5,0x502E)!="MC7" ||
                        HidInventory.Match(0x10F5,0x229C)!="Stealth Pro II" || HidInventory.Match(0x1E7D,0x5038)!=null ||
                        HidInventory.Match(0x10F5,0x5037)!=null) return 1;
                    return 0;
                }
                if(args.Length==2 && args[0]=="--audio-scan") {
                    var audioDevices=WindowsAudio.List();var values=new List<object>();
                    foreach(var target in audioDevices) {
                        var state=WindowsAudio.Read(target);
                        values.Add(new {Name=target.Name,Direction=target.Flow==0 ? "Output":"Input",VolumePercent=state.Item1,Muted=state.Item2});
                    }
                    WriteJson(args[1],new {Mode="Local Windows audio metadata and current volume only; no settings changed",Devices=values});return 0;
                }
                if(args.Length==2 && args[0]=="--verify-local") {
                    Directory.CreateDirectory(args[1]);var results=new List<object>();
                    foreach(string device in new[]{"KB7","KP7","MC7","Stealth Pro II"}) {
                        var files=LocalSettings.Files(device);string target=Path.Combine(args[1],device.Replace(" ","-")+".zip");
                        LocalSettings.Backup(device,target);
                        bool valid=true;
                        using(var stream=File.OpenRead(target))
                        using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Read)) {
                            foreach(string file in files) {
                                var entry=zip.GetEntry(Path.GetFileName(file));if(entry==null){valid=false;continue;}
                                using(var data=new MemoryStream()) {using(var input=entry.Open())input.CopyTo(data);valid &= data.ToArray().SequenceEqual(File.ReadAllBytes(file));}
                            }
                        }
                        results.Add(new {Device=device,Files=files.Count,ArchiveMatchesSource=valid});
                        if(!valid)throw new InvalidDataException("Backup validation failed");
                    }
                    WriteJson(Path.Combine(args[1],"verification.json"),results);return 0;
                }
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                using(var form=new MainForm(args.Length==2 && (args[0]=="--render-preview" || args[0]=="--verify-ui" || args[0]=="--verify-close"))) {
                    if(args.Length==2 && args[0]=="--render-preview") {form.RenderPreview(args[1]);return 0;}
                    if(args.Length==2 && args[0]=="--verify-ui") {form.VerifyUi(args[1]);return 0;}
                    if(args.Length==2 && args[0]=="--verify-close") {form.VerifyClosing(args[1]);return 0;}
                    Application.Run(form);
                }
                return 0;
            } catch(Exception ex) {
                if(args.Length==2 && args[0]=="--scan") {
                    WriteJson(args[1],new {Error=ex.Message});return 3;
                }
                MessageBox.Show("起動できませんでした。\n"+ex.Message,"DeviceDesk",MessageBoxButtons.OK,MessageBoxIcon.Error);return 3;
            }
        }
    }
}

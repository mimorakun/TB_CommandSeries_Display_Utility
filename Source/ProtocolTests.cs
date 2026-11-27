using System;
using System.IO;
using System.Linq;

namespace DeviceDesk {
    internal static class ProtocolTests {
        internal static void Run(string directory) {
            Directory.CreateDirectory(directory);DisplayUpdateIdle.Tests(directory);FxConversionTests.Run(directory);NativeTimerTests.Run(directory);NativeClockRingTests.Run(directory);
            using(DisplayUpdateIdle.ForTests(()=>true))RunCore(directory);
        }
        static void RunCore(string directory) {
            Directory.CreateDirectory(directory);
            string[] requiredRoutes={"/api/native-timer","/api/schema","/api/headset","/api/mouse","/api/keyboard","/api/keypad-live","/api/analog","/api/map","/api/mixer","/api/audio","/api/settings","/api/backup","/api/capabilities","/api/display","/api/integration-api","/api/discord-oauth","/api/ai-studio","/api/advanced-keyboard","/api/physical-keys"};
            if(requiredRoutes.Any(r=>!BrowserServer.IntegratedRoutes.Contains(r))||BrowserServer.IntegratedRoutes.Distinct().Count()!=BrowserServer.IntegratedRoutes.Length)throw new InvalidDataException("Integrated feature route is missing or duplicated");
            JsonFiles.Write(Path.Combine(directory,"integrated-route-tests.json"),new{Passed=true,HardwareIo=false,RequiredRoutes=requiredRoutes.Length,Routes=BrowserServer.IntegratedRoutes.Length});
            BulkAutoTests.Run(directory);TelemetryUpdateTests.Run(directory);MixerLabelsTests.Run(directory);ManagedSlotRemovalTests.Run(directory);BrowserServer.StudioCspTests(directory);InfoFeedTests.Run(directory);UserModules.Tests(directory);UserModuleDisplayTests.Run(directory);ThemeFiles.Tests(directory);BrowserServer.ManagedSlotTests(directory);AmdGpuMetrics.Tests(directory);
            CalendarConnections.Tests(directory);ICloudCalendar.Tests(directory);WeatherMore.Tests(directory);WeatherTests.Run(directory);CalendarDisplay.Tests(directory);
            LightingReload.Tests(directory);
            PhysicalKeyCodec.Tests(directory);
            AdvancedKeyboardCodec.Tests(directory);
            PerKeyActuation.Tests(directory);
            IconReadProtocol.Tests(directory);
            DisplayTilePreviews.Tests(directory);
            IntegrationTemplates.Tests(directory);
            MeetingReactions.Tests(directory);
            StandardKeyImages.Tests(directory);
            EmoteText.Tests(directory);
            DisplayLabels.Tests(directory);
            if(MixerCodec.Target(0,new string[6],false)!=null||MixerCodec.Target(0,new string[6],true)!="master"||MixerCodec.Target(6,new[]{null,null,null,null,null,"test"},false)!="test"||MixerCodec.Target(1,new string[6],false)!=null)throw new InvalidDataException("Unselected mixer channel could change Windows audio");
            var volumeTouch=MixerCodec.Decode(new byte[]{0x33,0,0,0,0,2,3,37,0,0,0,0});if(volumeTouch==null||volumeTouch.Channel!=2||volumeTouch.Volume!=37||volumeTouch.Muted.HasValue)throw new InvalidDataException("KB7 mixer volume event failed");
            var muteTouch=MixerCodec.Decode(new byte[]{0x33,0,0,0,0,0,4,0});if(muteTouch==null||muteTouch.Muted!=true||muteTouch.Channel!=0)throw new InvalidDataException("KB7 mixer mute polarity failed");
            foreach(var bytes in new[]{new byte[]{0x33,1,0,0,0,0,3,37},new byte[]{0x33,0,0,0,0,7,3,37},new byte[]{0x33,0,0,0,0,2,3,101},new byte[]{3,0,0,0,0,0,3,37},new byte[]{0x33,0,0,0,0,0,4,2}})if(MixerCodec.Decode(bytes)!=null)throw new InvalidDataException("Unrelated mixer event accepted");
            var mixerFrames=MixerCodec.Frames(new MixerSnapshot{Master=new MixerChannel{Volume=50},Apps=new[]{new MixerChannel{Id="one",Volume=20},new MixerChannel{Id="two",Volume=80}}},new[]{"one","two",null,null,null,null});
            if(mixerFrames.Length!=2||!mixerFrames[0].Take(12).SequenceEqual(new byte[]{0xa3,0,1,0,0,13,50,0,1,0,50,0})||!mixerFrames[1].Take(12).SequenceEqual(new byte[]{0xa3,0,1,0,3,14,0,20,20,0,80,80})||mixerFrames.Any(x=>x.Length!=64||x.Skip(12).Any(v=>v!=0)))throw new InvalidDataException("KB7 mixer transient frames failed");
            JsonFiles.Write(Path.Combine(directory,"mixer-codec-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"Mixer page zero volume/mute separate from custom icon input","Channel 0-6 and values bounded","Mute active-low matches vendor callback","A3 master/app transient frames match native layout","Unrelated HID reports ignored","Master volume blocked unless explicitly selected; unbound apps ignored"}});


            foreach(string nativeKey in new[]{"A","F13","Ctrl+S"}){bool blocked=false;try{IconActionCodec.RequireImageSafeKey(nativeKey);}catch(InvalidDataException){blocked=true;}if(!blocked)throw new InvalidDataException("Black-image key write was accepted");}
            foreach(string device in new[]{"KB7","MC7"})foreach(string kind in new[]{"key","hotkey","macro","program"})IconActionCodec.RequireImageSafeAction(device,kind);
            IconActionCodec.RequireImageSafeKey("");IconActionCodec.RequireImageSafeKey(null);IconActionCodec.RequireImageSafeAction("none");
            JsonFiles.Write(Path.Combine(directory,"image-action-safety-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"Native key writes rejected before device access","Image restoration remains allowed","KB7 and MC7 host actions allowed; native image key writes remain blocked"},SimultaneousImageAndActionVerified=false});

            if(!IconActionCodec.KeyboardRecord("F13").SequenceEqual(new byte[]{0,0,0x68,12})||!IconActionCodec.KeyboardRecord("A").SequenceEqual(new byte[]{0,0,4,12})||!IconActionCodec.KeyboardRecord("").SequenceEqual(new byte[]{0,0,1,11}))throw new InvalidDataException("Native custom key record failed");
            foreach(string kind in new[]{"hotkey","macro"})IconActionCodec.Validate(new IconBinding{Device="KB7",Kind=kind,Keys="F13",Macro="F24"});
            foreach(string kind in new[]{"key","hotkey","macro","program"})IconActionCodec.RequireImageSafeAction("KB7",kind);
            foreach(string app in new[]{"Photoshop.exe","msedge.exe",""})IconActionCodec.ValidateTarget(app);
            foreach(string app in new[]{"../bad.exe",@"C:\bad.exe","bad.exe\n","*.exe",".exe"}){bool rejected=false;try{IconActionCodec.ValidateTarget(app);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new InvalidDataException("Invalid application scope accepted");}
            var flags=new System.Collections.Generic.List<bool>();var presence=new PresenceCounter(v=>flags.Add(v));var leaseA=presence.Acquire();var leaseB=presence.Acquire();leaseA.Dispose();leaseA.Dispose();if(!flags.SequenceEqual(new[]{true}))throw new InvalidDataException("Stopping one feature disabled the other");leaseB.Dispose();if(!flags.SequenceEqual(new[]{true,false}))throw new InvalidDataException("Shared host presence was not released");
            JsonFiles.Write(Path.Combine(directory,"vendor-icon-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"KB7 actions accepted without reserved F keys","Legacy native writes stay blocked","Foreground application name validated","Two host-presence owners; first-on last-off; duplicate dispose idempotent"}});
            if(!IconActionCodec.Chord("Ctrl+Shift+S").SequenceEqual(new ushort[]{17,16,83})||IconActionCodec.Chord("F24")[0]!=135)throw new InvalidDataException("Icon hotkey encoding failed");
            foreach(string bad in new[]{"Ctrl+Ctrl+A","Win+","Ctrl+Unknown","A+B","F25"}){bool rejected=false;try{IconActionCodec.Chord(bad);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new InvalidDataException("Invalid icon hotkey accepted");}
            foreach(string bad in new[]{"WAIT -1","WAIT 5001",string.Join("\n",Enumerable.Repeat("A",33)),"WAIT 5000\nWAIT 5000\nWAIT 5000\nWAIT 5000\nWAIT 5000\nWAIT 5000\nA"}){bool rejected=false;try{IconActionCodec.MacroLines(bad);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new InvalidDataException("Unbounded icon macro accepted");}
            IconActionCodec.MacroLines("KEYDOWN Ctrl\nWAIT 100\nKEYDOWN C\nWAIT 75\nKEYUP C\nKEYUP Ctrl");
            foreach(string bad in new[]{"KEYUP A","KEYDOWN A","KEYDOWN A\nKEYDOWN A\nKEYUP A","KEYDOWN Ctrl+C\nKEYUP Ctrl+C","KEYDOWN A\nB\nKEYUP A"}){bool rejected=false;try{IconActionCodec.MacroLines(bad);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new InvalidDataException("Unbalanced recording accepted");}
            for(int page=0;page<3;page++)for(int slot=0;slot<4;slot++)foreach(byte edge in new byte[]{0,1}){var touch=IconActionCodec.Decode("MC7",new byte[]{0x10,0x33,(byte)(((page+1)<<4)|(3-slot)),5,3,1,edge,0});if(touch==null||touch.Page!=page||touch.Slot!=slot||touch.Pressed!=(edge==1))throw new InvalidDataException("MC7 touch matrix mismatch");}
            IconInput.MacroPlaybackTests(directory);
            var iconTouch=IconActionCodec.Decode("MC7",new byte[]{0x10,0x33,0x23,5,3,1,1,0});if(iconTouch==null||iconTouch.Page!=1||iconTouch.Slot!=0||!iconTouch.Pressed)throw new InvalidDataException("MC7 icon touch coordinates failed");
            if(IconActionCodec.Decode("MC7",new byte[]{0x10,0x33,0x13,5,3,1,2,0})!=null||IconActionCodec.Decode("MC7",new byte[]{0x10,0x33,0x03,5,3,1,1,0})!=null)throw new InvalidDataException("Malformed icon touch accepted");
            var kbTouch=IconActionCodec.Decode("KB7",new byte[]{0x33,3,11,5,0,0,1,1,0,0,0,0});if(kbTouch==null||kbTouch.Page!=2||kbTouch.Slot!=11||!kbTouch.Pressed)throw new InvalidDataException("KB7 icon touch coordinates failed");
            JsonFiles.Write(Path.Combine(directory,"icon-action-codec-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"Known hotkey and F24 keys","Unknown and duplicate modifiers refused","Macro count/delay/total duration bounded","MC7 touch signature, bounds and right-to-left coordinates","KB7 12-byte vendor report and page/slot bounds"}});
            var actualPress=IconActionCodec.Decode("KB7",new byte[]{0x33,1,0,5,0,0,1,1,0,0,0,0});var actualRelease=IconActionCodec.Decode("KB7",new byte[]{0x33,1,0,5,0,0,1,0,0,0,0,0});if(actualPress==null||!actualPress.Pressed||actualRelease==null||actualRelease.Pressed)throw new InvalidDataException("Captured image-preserving touches failed");
            foreach(var bad in new[]{new byte[]{0x33,0,0,5,0,0,1,1},new byte[]{0x33,1,0,0,0,0,1,1},new byte[]{0x33,1,0,5,0,0,3,1},new byte[]{0x33,1,12,5,0,0,1,1},new byte[]{0x33,4,0,5,0,0,1,1}})if(IconActionCodec.Decode("KB7",bad)!=null)throw new InvalidDataException("Unrelated tile report accepted");
            HeadsetWorker.Test(Path.Combine(directory,"headset-codec-tests.json"));
            byte[] sensor=new byte[64];byte[] saved=Convert.FromBase64String("EBAAAAAAAAAAAwEHAP8AAAEBDwAA/wABARkAAGRkAQEdAAAA/wEBQwDjIMoBhQFM");Array.Copy(saved,sensor,saved.Length);
            var state=MouseProtocol.Decode(sensor,0);
            if(!state.Dpi.SequenceEqual(new[]{400,800,1300,1500,3400}) || state.CurrentStage!=3)throw new InvalidDataException("MC7 sensor fixture failed");
            var request=new MouseRequest {Profile=0,Dpi=new[]{400,800,1300,1500,3400},Enabled=new[]{true,true,true,true,true},CurrentStage=3};
            byte[] dpi=MouseProtocol.DpiReport(request,state);
            byte[] expected={0x10,0x14,3,0x9f,7,0,15,0,25,0,29,0,67,0,255,0,0,0,255,0,0,100,100,0,0,255,227,32,202};
            if(!dpi.Take(expected.Length).SequenceEqual(expected) || dpi.Skip(29).Any(x=>x!=0))throw new InvalidDataException("MC7 DPI packet fixture failed");
            request.Dpi[0]=401;bool refused=false;try{MouseProtocol.DpiReport(request,state);}catch(InvalidDataException){refused=true;}if(!refused)throw new InvalidDataException("Off-step DPI accepted");
            byte[] lighting=new byte[64];byte[] lightFixture=Convert.FromBase64String("ECoAAAEAAAUF////+A==");Array.Copy(lightFixture,lighting,lightFixture.Length);MouseProtocol.Lighting(state,lighting);
            var lightRequest=new MouseRequest {Profile=0,Effect=1,Brightness=50,Speed=5,Color=0x123456};var light=MouseProtocol.LightingReport(lightRequest,state);
            if(!light.Take(12).SequenceEqual(new byte[]{0x10,0x2a,0,1,1,0,128,1,5,0x12,0x34,0x56}) || light.Skip(12).Any(x=>x!=0))throw new InvalidDataException("MC7 lighting packet failed");
            lighting[12]^=1;refused=false;try{MouseProtocol.Lighting(state,lighting);}catch(InvalidDataException){refused=true;}if(!refused)throw new InvalidDataException("Invalid lighting checksum accepted");
            byte[] raw=Enumerable.Repeat((byte)0x44,348).ToArray();raw[0]=0x11;raw[1]=0x5c;raw[2]=1;raw[3]=0;raw[4]=10;raw[5]=6;raw[6]=20;raw[7]=9;int sum=KeyboardProtocol.Checksum(raw);raw[346]=(byte)sum;raw[347]=(byte)(sum>>8);
            byte[] modified=KeyboardProtocol.Build(new KeyboardRequest {Device="KB7",Profile=0,Mode=1,Brightness=50,Color=0x102030},raw);
            KeyboardProtocol.Validate(modified,"KB7",0);
            if(modified[4]!=1 || modified[6]!=50 || modified[7]!=11 || modified[10]!=0x10 || modified[26]!=0x20 || modified[42]!=0x30 || modified[261]!=0x44 || modified[8]!=0x44 || modified[9]!=0x44)throw new InvalidDataException("KB7 reserved data was not preserved");
            refused=false;try{KeyboardProtocol.Validate(modified,"KP7",0);}catch(InvalidDataException){refused=true;}if(!refused)throw new InvalidDataException("Keyboard layouts confused");
            if(KeyboardLeds.Positions.Length!=101 || KeyboardLeds.Ids("KB7")[0]!=1 || KeyboardLeds.Positions[0]!=0)throw new InvalidDataException("KB7 LED mapping failed");
            var palette=KeyboardLeds.Colors("KB7",raw);palette[0]=0x123456;
            var individual=KeyboardProtocol.Build(new KeyboardRequest {Device="KB7",Profile=0,Mode=1,Brightness=20,Color=0xffffff,Colors=palette,Speed=5},raw);
            if(individual[10]!=0x12 || individual[26]!=0x34 || individual[42]!=0x56 || individual[5]!=5 || individual[261]!=raw[261])throw new InvalidDataException("Individual KB7 color encoding failed");
            byte[] angle=MouseExtended.Build(new MouseRequest {Action="angle",Profile=2,Values=new System.Collections.Generic.Dictionary<string,int>{{"Angle",-5},{"AngleEnabled",0},{"Snapping",1}}},null);
            if(!angle.Take(6).SequenceEqual(new byte[]{0x10,0x11,0xa2,0xfb,1,0}))throw new InvalidDataException("Angle packet fixture failed");
            var extras=new MouseResult {Profile=0,ExtraRaw=new System.Collections.Generic.Dictionary<string,string>(),Extra=new System.Collections.Generic.Dictionary<string,int>()};
            byte[] record=new byte[64];record[0]=0x10;record[1]=0x15;record[6]=1;record[7]=1;record[10]=2;record[11]=1;record[40]=77;record[63]=99;MouseExtended.DecodeExtra(extras,"primary",record);
            byte[] remap=MouseExtended.Build(new MouseRequest {Action="primary",Profile=0,Values=new System.Collections.Generic.Dictionary<string,int>{{"Button5",0x0304}}},extras);
            if(remap[25]!=4 || remap[26]!=3 || remap[39]!=77 || remap[3]!=0 || remap[5]!=1 || remap.Skip(51).Any(b=>b!=0))throw new InvalidDataException("Button encoding or preservation failed");
            refused=false;try{MouseExtended.Build(new MouseRequest {Action="primary",Profile=0,Values=new System.Collections.Generic.Dictionary<string,int>{{"Button0",0}}},extras);}catch(InvalidDataException){refused=true;}if(!refused)throw new InvalidDataException("Primary clicks could be removed");
            int[] pixels=Enumerable.Range(0,33).Select(i=>i*0x010203).ToArray();var frames=KeypadLive.Frames(pixels,100);
            if(frames.Length!=2 || frames[0].Length!=64 || frames[1][0]!=0xef || frames[1][1]!=1 || frames[1][2]!=(byte)(pixels[20]&255) || frames[1][38]!=(byte)pixels[32] || frames[1].Skip(39).Any(b=>b!=0))throw new InvalidDataException("KP7 split frame boundary failed");
            byte[] display=new byte[164];display[0]=0x25;display[1]=164;display[2]=4;for(int p=0;p<3;p++)display[6+52*p]=(byte)(p+1);display[5]=77;display[10]=0x3a;display[14]=0x37;sum=KeyboardProtocol.Checksum(display);display[162]=(byte)sum;display[163]=(byte)(sum>>8);
            var lcd=DisplayWorker.Decode("KB7",display,4);byte[] edited=DisplayTransaction.Edit(lcd,2,11,0x41);if(edited[5]!=77||edited[10]!=0x3a||edited[158]!=0x41||DisplayWorker.Decode("KB7",edited,4).Pages[2][11]!=0x41)throw new InvalidDataException("KB7 LCD edit corrupted reserved bytes");
            refused=false;try{DisplayWorker.Decode("KB7",display,0);}catch(InvalidDataException){refused=true;}if(!refused)throw new InvalidDataException("KB7 wrong LCD profile accepted");
            var transient=DisplayTransaction.Transient(lcd,new MetricSnapshot{CpuPercent=37.9,GpuTemperature=46});if(transient.Count!=1||transient[0][0]!=0xa3||transient[0][2]!=4||transient[0][3]!=1||transient[0][4]!=0||transient[0][14]!=5||transient[0][15]!=37)throw new InvalidDataException("KB7 transient framing failed");
            byte[] analog=new byte[16];analog[0]=0x24;analog[1]=16;for(int i=2;i<7;i++)analog[i]=12;sum=KeyboardProtocol.Checksum(analog);analog[14]=(byte)sum;analog[15]=(byte)(sum>>8);AnalogWorker.Validate(analog,"KB7",4);analog[3]=0;refused=false;try{AnalogWorker.Validate(analog,"KB7",4);}catch(InvalidDataException){refused=true;}if(!refused)throw new InvalidDataException("Corrupt actuation accepted");
            if(DirectCpuTemperature.Decode((uint)(50*8)<<21)!=50||DirectCpuTemperature.Decode(((uint)(99*8)<<21)|0x80000)!=50)throw new InvalidDataException("5950X thermal decoding failed");refused=false;try{DirectCpuTemperature.Decode(0xffffffff);}catch(IOException){refused=true;}if(!refused)throw new InvalidDataException("Absent thermal register accepted");
            if(DisplayTransaction.CustomWidget("KB7")!=0x50005||DisplayTransaction.CustomWidget("MC7")!=0x30005)throw new InvalidDataException("Custom icon widget subtype confused");
            byte[] imagePixels=new byte[62*64*4];imagePixels[0]=255;imagePixels[3]=255;byte[] imageData=DisplayTransaction.EncodeImage("MC7",imagePixels);if(imageData.Length!=12+62*64*3||BitConverter.ToUInt32(imageData,0)!=(0x14u|(62u<<10)|(64u<<21))||imageData[12]!=0||imageData[13]!=0xf8||imageData[12+62*64*2]!=255)throw new InvalidDataException("RGB565 icon container or alpha plane failed");
            JsonFiles.Write(Path.Combine(directory,"icon-temperature-codec-tests.json"),new{Passed=true,HardwareIo=false,Checks=new[]{"5950X 0.125C register decoding and offset flag","Invalid thermal register refused","KB7 and MC7 custom widget subtypes distinct","MC7 LVGL RGB565/alpha image header and planes"}});
            JsonFiles.Write(Path.Combine(directory,"display-analog-codec-tests.json"),new{Passed=true,DeviceIo=false,Checks=new[]{"KB7 LCD one-byte length and profile validated","LCD reserved bytes and unrelated slots preserved","Last KB7 tile offset and CRC validated","Transient telemetry coordinates and integer encoding","Actuation invalid checksum refused"}});
            JsonFiles.Write(Path.Combine(directory,"extended-codec-tests.json"),new{Passed=true,DeviceIo=false,Checks=new[]{"KB7 101 mapped positions including ESC zero offset","Individual colors and speed preserve unmapped bytes","MC7 negative angle packet and disable flag","Button opaque records preserved","Left and right click remain reachable","KP7 page split crosses RGB channels correctly"}});
            JsonFiles.Write(Path.Combine(directory,"mouse-keyboard-codec-tests.json"),new {Passed=true,Checks=new[]{"MC7 captured sensor response decoded in 50-DPI units","MC7 DPI packet matches independent expected bytes","DPI step validation enforced","MC7 lighting packet matches expected bytes","Invalid lighting checksum refused","KB7 checksum and unmapped slots preserved","Keyboard model length mismatch refused"},DeviceIo=false});
        }
    }
}

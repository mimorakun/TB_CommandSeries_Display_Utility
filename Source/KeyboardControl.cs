// KB7 lighting transport informed by nixfred/lightshow (MIT, see notices).
// KP7 layout and selection commands traced independently in COMMAND_KP7.dll.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace DeviceDesk {
    public sealed class KeyboardRequest {
        public string Device {get;set;}public string Action {get;set;}public string EndpointId {get;set;}public int Profile {get;set;}
        public bool ReloadActiveLighting {get;set;}public int? Speed {get;set;}public int[] Colors {get;set;}
        public string Baseline {get;set;}public string RestoreRaw {get;set;}public int Brightness {get;set;}public int Mode {get;set;}public int Color {get;set;}
    }
    public sealed class KeyboardResult {
        public bool Success {get;set;}public string Error {get;set;}public string Device {get;set;}public string EndpointId {get;set;}
        public int Profile {get;set;}public string Raw {get;set;}public int Brightness {get;set;}public int Mode {get;set;}
        public int Speed {get;set;}public int[] Colors {get;set;}public int[] LedIds {get;set;}public string[] LedLabels {get;set;}
        public long OperationMilliseconds {get;set;}public long ReloadMilliseconds {get;set;}public long InitialReadMilliseconds {get;set;}public bool LightingReloaded {get;set;}public string LightingWarning {get;set;}public int? ActiveProfile {get;set;}public bool Written {get;set;}
    }
    internal static class KeyboardProtocol {
        internal static int Length(string device){if(device=="KB7")return 348;if(device=="KP7")return 110;throw new InvalidDataException("対象のキーボードではありません。");}
        internal static int Checksum(byte[] raw){int sum=0;for(int i=0;i<raw.Length-2;i++)sum=(sum+raw[i])&65535;return sum;}
        internal static void Validate(byte[] raw,string device,int profile) {
            int length=Length(device);
            if(raw.Length!=length || raw[0]!=0x11 || (raw[1]|raw[2]<<8)!=length || raw[3]!=profile || raw[6]>100 || Checksum(raw)!=(raw[length-2]|raw[length-1]<<8))
                throw new InvalidDataException("照明データの形式・プロファイル・チェックサムが一致しません。");
        }
        internal static byte[] Build(KeyboardRequest request,byte[] current) {
            Validate(current,request.Device,request.Profile);
            if(request.Brightness<0 || request.Brightness>100 || request.Mode!=0 && request.Mode!=1 && request.Mode!=7 && request.Mode!=10 || request.Color<0 || request.Color>0xffffff)
                throw new InvalidDataException("照明の設定値が範囲外です。");
            if(request.Device=="KP7" && request.Mode!=0 && request.Mode!=1)throw new InvalidDataException("KP7では現在、固定色と明るさの変更に対応しています。");
            if(request.Mode==0 && (current[4]==9 || current[4]==11) && request.Brightness!=current[6])throw new InvalidDataException("この効果の明るさだけを変更できません。固定色を選んでください。");
            byte[] raw=(byte[])current.Clone();raw[6]=(byte)request.Brightness;
            if(request.Mode!=0) {
                raw[4]=(byte)request.Mode;
                if(request.Mode==1)raw[7]=0x0b;
                if(request.Mode==10){raw[7]=9;raw[5]=6;}
                if(request.Device=="KB7") {
                    int[] positions={0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,96,97,98,99,100,101,102,103,104,105,106,107,108,109,110,111,144,145,146,147,148,149,150,151,152,153,154,155,156,157,158,159,192,193,194,195,196,197,198,199,200,201,202,203,204,205,206,207,240,241,242,243,244,245,246,247,248,249,250,288,289,290,291,292,293,294,295,296,297};
                    foreach(int pos in positions){raw[10+pos]=(byte)(request.Color>>16);raw[26+pos]=(byte)(request.Color>>8);raw[42+pos]=(byte)request.Color;}
                } else for(int pos=0;pos<=96;pos+=3){raw[9+pos]=(byte)(request.Color>>16);raw[10+pos]=(byte)(request.Color>>8);raw[11+pos]=(byte)request.Color;}
            }
            if(request.Speed.HasValue){if(request.Speed<1 || request.Speed>10)throw new InvalidDataException("照明速度は1〜10です。");raw[5]=(byte)request.Speed.Value;}
            if(request.Colors!=null){if(request.Device!="KB7" || request.Colors.Length!=KeyboardLeds.Positions.Length || request.Colors.Any(c=>c<0 || c>0xffffff) || request.Mode!=1 && request.Mode!=7)throw new InvalidDataException("個別色は固定色か呼吸を選んで指定してください。");for(int i=0;i<request.Colors.Length;i++){int pos=KeyboardLeds.Positions[i],c=request.Colors[i];raw[10+pos]=(byte)(c>>16);raw[26+pos]=(byte)(c>>8);raw[42+pos]=(byte)c;}}
            int sum=Checksum(raw);raw[raw.Length-2]=(byte)sum;raw[raw.Length-1]=(byte)(sum>>8);return raw;
        }
    }
    internal sealed class KeyboardSession : IDisposable {
        readonly SafeFileHandle handle;readonly Mutex gate;readonly string device;readonly byte select;
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint sharing,IntPtr security,uint mode,uint flags,IntPtr template);
        [DllImport("hid.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool HidD_SetFeature(SafeFileHandle handle,byte[] data,uint length);
        [DllImport("hid.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool HidD_GetFeature(SafeFileHandle handle,byte[] data,uint length);
        internal KeyboardSession(Endpoint endpoint) {
            device=endpoint.Device;select=device=="KB7"?(byte)5:(byte)4;
            gate=new Mutex(false,"Local\\DeviceDesk.Keyboard."+endpoint.EndpointId);bool acquired=false;try{acquired=gate.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
            if(!acquired){gate.Dispose();throw new IOException("別のDeviceDeskがキーボードを操作中です。");}
            handle=CreateFile(endpoint.DevicePath,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
            if(handle.IsInvalid){int e=Marshal.GetLastWin32Error();handle.Dispose();gate.ReleaseMutex();gate.Dispose();throw new Win32Exception(e,"キーボードの設定口を開けません。");}
        }
        byte[] Get(byte report,int length) {
            byte[] raw=new byte[length];raw[0]=report;if(!HidD_GetFeature(handle,raw,(uint)raw.Length))throw new Win32Exception(Marshal.GetLastWin32Error(),"キーボードの設定を取得できません。");return raw;
        }
        void Set(byte[] raw) {
            if(!(device=="KB7"&&raw.Length==4&&raw[0]==6&&raw[1]==4&&raw[3]>=1&&raw[3]<=5&&raw[2]<raw[3])&&!BackgroundCodec.KeyboardSelectionRecord(raw)&&!PhysicalWritable(raw)&&!AdvancedKeyboardCodec.IsWritableRecord(device,raw)&&raw[0]!=select && raw[0]!=0x11 && raw[0]!=0x24 && raw[0]!=0x25 && raw[0]!=0x29 && !(device=="KB7"&&raw[0]==0x26))throw new InvalidDataException("未確認のキーボードコマンドです。");
            if(!HidD_SetFeature(handle,raw,(uint)raw.Length))throw new Win32Exception(Marshal.GetLastWin32Error(),"キーボードの設定を送信できません。");
            Thread.Sleep(320);
            for(int i=0;i<16;i++) {byte[] status=Get(select,4);if(status[1]==1)return;if(status[1]==2)throw new IOException("キーボードが設定を拒否しました。");Thread.Sleep(150);}
            throw new TimeoutException("キーボードの設定応答がありません。少し待ってから再取得してください。");
        }
        // Native COMMAND_KB7 2d7740: report 0E, length 5, host-present flag, plugin flags, reserved.
        // Firmware handler 1000FA20 updates RAM/UI state; no configuration or image-store write.
        internal void SoftwarePresence(bool online) {
            if(device!="KB7")throw new InvalidDataException("KB7専用の常駐通知です。");
            byte[] raw={0x0e,5,(byte)(online?1:0),0,0};
            if(!HidD_SetFeature(handle,raw,(uint)raw.Length))throw new Win32Exception(Marshal.GetLastWin32Error(),"KB7のミキサーを使用可能にできません。");
            Thread.Sleep(50);
        }
        // Mixer names use their dedicated feature report; generic configuration writes stay unchanged.
        internal void WriteMixerLabels(byte[] raw) {
            if(device!="KB7")throw new InvalidDataException("KB7専用のミキサー表示です。");
            MixerLabels.Validate(raw);
            if(!HidD_SetFeature(handle,raw,(uint)raw.Length))throw new Win32Exception(Marshal.GetLastWin32Error(),"ミキサーの表示名を送信できません。");
            Thread.Sleep(150);
            for(int i=0;i<30;i++){byte[] status=Get(select,4);if(status[1]==1)return;if(status[1]==2)throw new IOException("KB7がミキサー表示名を拒否しました。");Thread.Sleep(150);}
            throw new TimeoutException("ミキサー表示名の応答を確認できません。");
        }
        void SelectLightingRead(int profile){byte[] packet={select,(byte)profile,0xb0,0};if(!HidD_SetFeature(handle,packet,4))throw new Win32Exception(Marshal.GetLastWin32Error(),"照明の読み取り先を選べません。");WaitReadyFast();}
        void WaitReadyFast(){var timer=Stopwatch.StartNew();while(timer.ElapsedMilliseconds<2500){byte[] status=Get(select,4);if(status[1]==1)return;if(status[1]==2)throw new IOException("キーボードが設定を拒否しました。");Thread.Sleep(10);}throw new TimeoutException("キーボードの応答がありません。現在値を再取得してください。");}
        internal byte[] Read(int profile){if(profile<0||profile>4)throw new InvalidDataException("プロファイルが不正です。");SelectLightingRead(profile);byte[] raw=Get(0x11,KeyboardProtocol.Length(device));KeyboardProtocol.Validate(raw,device,profile);return raw;}
        internal byte[] ReadLightingAfterSwitch(int profile){Set(new byte[]{select,(byte)profile,0xb0,0});byte[] raw=Get(0x11,KeyboardProtocol.Length(device));KeyboardProtocol.Validate(raw,device,profile);return raw;}
        internal byte[] ReadAnalog(int selector,int profile) {
            if(selector!=0x24 && selector!=0x25)throw new InvalidDataException("未確認の作動点レコードです。");
            if(device=="KP7" || selector==0x25)Set(new byte[]{select,(byte)profile,(byte)(selector==0x24?0xa4:0xa5),0});
            return Get((byte)(device=="KB7"&&selector==0x25?0x26:selector),selector==0x24?(device=="KB7"?16:15):(device=="KB7"?176:64));
        }
        internal void WriteAdvanced(string kind,byte[] raw,int profile){AdvancedKeyboardCodec.Validate(kind,raw,device,profile);Set(raw);}
        internal byte[] ReadAdvanced(string kind,int profile){if(profile<0||profile>4)throw new InvalidDataException("プロファイルが不正です。");byte selector,report;int length;if(kind=="rapid"){selector=0xa7;report=device=="KB7"?(byte)0x2a:(byte)0x27;length=17;}else if(kind=="modes"){selector=0xab;report=0x2b;length=device=="KB7"?92:34;}else if(kind=="socd"){selector=0xb3;report=0x30;length=device=="KB7"?180:65;}else throw new InvalidDataException("対応していない設定です。");Set(new byte[]{select,(byte)profile,selector,0});return AdvancedKeyboardCodec.Canonical(kind,Get(report,length),device);}
        bool PhysicalWritable(byte[] raw){if(raw==null)return false;foreach(string layer in new[]{"primary","fn","game","easy"}){if(raw.Length!=PhysicalKeyCodec.Length(device,layer)||raw[0]!=PhysicalKeyCodec.Report(device,layer))continue;int profile=raw[PhysicalKeyCodec.ProfileOffset(device,layer)];PhysicalKeyCodec.Validate(raw,device,layer,profile);return profile<=4;}return false;}
        internal byte[] ReadPhysicalKeys(string layer,int profile){if(profile<0||profile>4)throw new InvalidDataException("プロファイルが不正です。");byte report=PhysicalKeyCodec.Report(device,layer);Set(new byte[]{select,(byte)profile,(byte)(report+0x80),0});return Get(report,PhysicalKeyCodec.Length(device,layer));}
        internal void WritePhysicalKeys(byte[] raw,string layer,int profile){PhysicalKeyCodec.Validate(raw,device,layer,profile);Set(raw);}
        internal bool ReloadLighting(int profile){if(device!="KB7")return false;return LightingReload.Run(profile,ProfileRaw,p=>{try{Set(p);}catch(Exception ex){throw new IOException("プロファイル "+(p[2]+1)+" への切り替え："+ex.Message,ex);}var watch=Stopwatch.StartNew();while(watch.ElapsedMilliseconds<2000){if(ProfileRaw().SequenceEqual(p)){Thread.Sleep(500);return;}Thread.Sleep(25);}throw new TimeoutException("プロファイルの切り替え応答がありません。");});}
        internal byte[] ProfileRaw(){return Get(6,4);}
        internal int ActiveProfile(){byte[] raw=ProfileRaw();if(raw[0]!=6||raw[2]>4)throw new InvalidDataException("KB7の使用中プロファイルが不正です。");return raw[2];}
        internal byte[] ReadBackgroundSelection(){if(device!="KB7")throw new InvalidDataException("KB7 only");return Get(0x0d,20);}
        internal void WriteDisplay(byte[] raw){if(raw[0]!=0x25&&raw[0]!=0x29)throw new InvalidDataException("未確認の画面レコードです。");Set(raw);}
        internal byte[] ReadDisplay(bool keys,int profile){if(device!="KB7")throw new InvalidDataException("この機器に画面はありません。");Set(new byte[]{select,(byte)profile,keys?(byte)0xb9:(byte)0xb8,0});return Get(keys?(byte)0x29:(byte)0x25,keys?584:164);}
        // Read-only selectors: wait for the firmware's acknowledgement, not the write settling delay.
        // Configuration/image writes keep the original conservative Set() path.
        internal byte[] ReadDisplayResponsive(bool keys,int profile){
            if(device!="KB7"||profile<0||profile>4)throw new InvalidDataException("KB7の画面読み取り指定が不正です。");
            byte[] selector={5,(byte)profile,keys?(byte)0xb9:(byte)0xb8,0};
            if(!HidD_SetFeature(handle,selector,4))throw new Win32Exception(Marshal.GetLastWin32Error(),"画面設定を選択できません。");
            var watch=Stopwatch.StartNew();
            while(!IconReadProtocol.Ready(Get(5,4))){if(watch.ElapsedMilliseconds>=2500)throw new TimeoutException("KB7の画面読み取り応答がありません。");Thread.Sleep(5);}
            byte[] raw=Get(keys?(byte)0x29:(byte)0x25,keys?584:164);
            IconReadProtocol.Validate(raw,profile,keys);return raw;
        }
        internal void WritePerKeyAnalog(byte[] raw){if(raw==null||raw[0]!=(device=="KB7"?0x26:0x25)||raw.Length!=(device=="KB7"?176:64))throw new InvalidDataException("キー別作動点のレコードではありません。");Set(raw);}
        internal void WriteAnalog(byte[] raw){if(raw[0]!=0x24)throw new InvalidDataException("未確認の作動点レコードです。");Set(raw);}
        internal void Write(byte[] raw){Set(raw);}
        public void Dispose(){handle.Dispose();gate.ReleaseMutex();gate.Dispose();}
    }
    internal static class KeyboardWorker {
        internal static KeyboardResult Execute(KeyboardRequest request) {
            bool written=false;var operationTimer=Stopwatch.StartNew();long initialRead=0,reloadTime=0;
            try {
                if(request==null || request.Device!="KB7" && request.Device!="KP7" || request.Action!="read" && request.Action!="write" && request.Action!="restore" && request.Action!="refresh-lighting" || request.Profile<0 || request.Profile>4)throw new InvalidDataException("キーボードの操作指定が不正です。");
                if(request.Device=="KP7" && request.Action!="read")throw new InvalidDataException("KP7の照明変更は実機で一致を確認できていないため、現在は読み取り専用です。");
                if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0)throw new IOException("Swarm IIを終了してから設定してください。");
                var scan=HidInventory.Scan();if(scan.Errors.Count>0)throw new IOException(scan.Errors[0]);
                string pid=request.Device=="KB7"?"5038":"503A",page=request.Device=="KB7"?"FF03":"FF10";
                var endpoints=scan.Endpoints.Where(e=>e.Device==request.Device && e.ProductId==pid && e.UsagePage==page && e.Usage=="0001" && e.FeatureBytes==1044).ToList();
                if(endpoints.Count!=1)throw new IOException("対応するキーボードの設定口を1つに絞れません。接続を確認してください。");
                var target=endpoints[0];if(!string.IsNullOrEmpty(request.EndpointId) && request.EndpointId!=target.EndpointId)throw new IOException("接続が変わりました。現在値を読み直してください。");
                using(var session=new KeyboardSession(target)) {
                    byte[] current=request.Action=="refresh-lighting"?Convert.FromBase64String(request.Baseline??""):session.Read(request.Profile);KeyboardProtocol.Validate(current,request.Device,request.Profile);initialRead=operationTimer.ElapsedMilliseconds;
                    if(request.Action=="refresh-lighting"&&!request.ReloadActiveLighting)throw new InvalidDataException("照明の再読み込みが選ばれていません。");
                    if(request.Action!="read") {
                        if(request.Baseline!=Convert.ToBase64String(current))throw new IOException("機器設定が変わりました。現在値を読み直してから変更してください。");
                        byte[] intended;
                        if(request.Action=="refresh-lighting")intended=current;
                        else if(request.Action=="restore"){intended=Convert.FromBase64String(request.RestoreRaw??"");KeyboardProtocol.Validate(intended,request.Device,request.Profile);}
                        else intended=KeyboardProtocol.Build(request,current);
                        if(!intended.SequenceEqual(current)) {
                            session.Write(intended);written=true;byte[] verify=session.Read(request.Profile);
                            if(!verify.SequenceEqual(intended))throw new IOException("照明設定を送信しましたが読み戻しが一致しません。現在値を確認してください。");current=verify;
                        }
                    }
                    bool reloaded=false;string lightingWarning=null;
                    if(request.Device=="KB7"&&request.Action!="read"){
                        if(request.ReloadActiveLighting){var reloadTimer=Stopwatch.StartNew();reloaded=session.ReloadLighting(request.Profile);reloadTime=reloadTimer.ElapsedMilliseconds;if(!reloaded)lightingWarning="設定は保存しました。使用中のプロファイルと異なるか、プロファイルが1つのため、自動再読み込みは行っていません。";byte[] after;try{after=session.ReadLightingAfterSwitch(request.Profile);}catch(Exception ex){throw new IOException("再読み込み後の照明取得："+ex.Message,ex);}if(!after.SequenceEqual(current))throw new IOException("再読み込み後の照明設定が変わっています。現在値を確認してください。");}
                    }
                    return new KeyboardResult {Success=true,Device=request.Device,EndpointId=target.EndpointId,Profile=request.Profile,Raw=Convert.ToBase64String(current),OperationMilliseconds=operationTimer.ElapsedMilliseconds,ReloadMilliseconds=reloadTime,InitialReadMilliseconds=initialRead,LightingReloaded=reloaded,LightingWarning=lightingWarning,ActiveProfile=request.Device=="KB7"?(int?)session.ActiveProfile():null,Mode=current[4],Speed=current[5],Colors=KeyboardLeds.Colors(request.Device,current),LedIds=KeyboardLeds.Ids(request.Device),LedLabels=KeyboardLeds.Labels(request.Device),Brightness=current[6],Written=written};
                }
            } catch(Exception ex){return new KeyboardResult {Success=false,Error=ex.Message+(written?" 設定が変更済みの可能性があります。":""),Written=written};}
        }
        internal static Task<KeyboardResult> Run(KeyboardRequest request) {
            return Task.Run(()=>{
                string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","commands",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);string input=Path.Combine(directory,"request.json"),output=Path.Combine(directory,"result.json");
                try {
                    JsonFiles.Write(input,request);var info=new ProcessStartInfo(HostProcess.ExecutablePath,"--keyboard-operation \""+input+"\" \""+output+"\""){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
                    using(var p=Process.Start(info)){if(!p.WaitForExit(18000)){p.Kill();p.WaitForExit(3000);throw new TimeoutException(request.ReloadActiveLighting?"照明処理を時間内に完了できませんでした。本体でプロファイル "+(request.Profile+1)+" を選び直し、現在値を確認してください。":"キーボードの処理を中止しました。10秒以上待ってから現在値を確認してください。");}if(!File.Exists(output))throw new IOException("キーボードの処理結果を取得できません。");return new JavaScriptSerializer().Deserialize<KeyboardResult>(File.ReadAllText(output));}
                } finally {try{if(File.Exists(input))File.Delete(input);if(File.Exists(output))File.Delete(output);Directory.Delete(directory);}catch(IOException){}catch(UnauthorizedAccessException){}}
            });
        }
    }
    internal sealed class KeyboardPanel : UserControl {
        internal bool IsBusy {get{return busy;}}
        readonly ComboBox profile=new ComboBox(),mode=new ComboBox();readonly NumericUpDown brightness=new NumericUpDown();readonly Button color=new Button(),read=new Button(),apply=new Button(),undo=new Button();readonly Label status=new Label();
        string device,undoRecord;int rgb=0xffffff,generation;KeyboardResult snapshot;bool busy;
        internal KeyboardPanel() {
            Dock=DockStyle.Fill;BackColor=Color.White;var grid=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=7,Padding=new Padding(22)};grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<6;i++)grid.RowStyles.Add(new RowStyle(SizeType.Absolute,i==0?60:50));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(grid);
            profile.DropDownStyle=ComboBoxStyle.DropDownList;for(int i=1;i<=5;i++)profile.Items.Add("プロファイル "+i);profile.SelectedIndex=0;profile.SelectedIndexChanged+=(s,e)=>{snapshot=null;undoRecord=null;EnableEditors();};grid.Controls.Add(profile,0,0);read.Text="機器から現在値を読む";read.AutoSize=true;read.Click+=async(s,e)=>await Operate("read");grid.Controls.Add(read,1,0);
            mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.SelectedIndexChanged+=(s,e)=>EnableEditors();brightness.Minimum=0;brightness.Maximum=100;color.Text="色を選ぶ";color.Click+=(s,e)=>{using(var dialog=new ColorDialog {Color=Color.FromArgb(255,rgb>>16,(rgb>>8)&255,rgb&255)})if(dialog.ShowDialog(this)==DialogResult.OK){rgb=dialog.Color.ToArgb()&0xffffff;color.BackColor=dialog.Color;}};
            Control[] editors={mode,brightness,color};string[] labels={"効果","明るさ（%）","色"};for(int i=0;i<3;i++){grid.Controls.Add(new Label {Text=labels[i],AutoSize=true},0,i+1);editors[i].Dock=DockStyle.Top;grid.Controls.Add(editors[i],1,i+1);}
            apply.Text="照明を機器に反映";apply.AutoSize=true;apply.Click+=async(s,e)=>await Operate("write");grid.Controls.Add(apply,1,4);
            undo.Text="直前の変更を戻す";undo.AutoSize=true;undo.Click+=async(s,e)=>await Operate("restore");grid.Controls.Add(undo,0,4);
            var note=new Label {Text="同じプロファイルを機器側で選択すると照明に反映されます。\n効果を維持する場合、色は変更しません。",Dock=DockStyle.Fill};grid.Controls.Add(note,0,5);grid.SetColumnSpan(note,2);status.Dock=DockStyle.Fill;status.Text="Swarm IIを終了し、操作中はキーを押さずにお待ちください。";grid.Controls.Add(status,0,6);grid.SetColumnSpan(status,2);EnableEditors();
        }
        internal void SelectDevice(string value) {
            if(device==value)return;device=value;generation++;snapshot=null;undoRecord=null;mode.Items.Clear();mode.Items.AddRange(value=="KB7"?new[]{"現在の効果・色を維持","固定色","呼吸","ウェーブ"}:new[]{"現在の効果・色を維持","固定色"});mode.SelectedIndex=0;EnableEditors();
        }
        void EnableEditors(){bool ready=!busy && snapshot!=null && snapshot.Success && device=="KB7";mode.Enabled=brightness.Enabled=apply.Enabled=ready;undo.Enabled=ready && undoRecord!=null;color.Enabled=ready && mode.SelectedIndex>0;read.Enabled=profile.Enabled=!busy;}
        internal Task ReadForVerification(){return Operate("read");}
        internal bool VerificationReady {get{return snapshot!=null && snapshot.Success;}}
        async Task Operate(string action) {
            if(busy || device==null || action!="read" && snapshot==null)return;
            int version=generation;string before=snapshot==null?null:snapshot.Raw;
            var request=new KeyboardRequest {Device=device,Action=action,RestoreRaw=undoRecord,Profile=profile.SelectedIndex,EndpointId=snapshot==null?null:snapshot.EndpointId,Baseline=before,Brightness=(int)brightness.Value,Mode=mode.SelectedIndex==0?0:mode.SelectedIndex==1?1:mode.SelectedIndex==2?7:10,Color=rgb};
            busy=true;EnableEditors();status.Text=action=="read"?"照明の現在値を取得しています…":"照明設定を確認して反映しています。キーを押さずにお待ちください…";
            try {
                var result=await KeyboardWorker.Run(request);if(IsDisposed)return;if(generation!=version){status.Text="機器が切り替わりました。現在値を読み直してください。";return;}snapshot=result;
                if(!result.Success){if(action=="write" && result.Written)undoRecord=before;status.Text=result.Error;return;}brightness.Value=result.Brightness;mode.SelectedIndex=0;
                if(result.Written)undoRecord=action=="restore"?null:before;
                status.Text=action=="read"?"現在値を取得しました。効果・色を変更する場合は上で選んでください。":result.Written?"照明設定を反映し、機器からの読み戻しで一致を確認しました。":"設定に変更はありません。送信を省略しました。";
                if(device=="KP7")status.Text="現在値を取得しました。KP7の照明変更は実機で一致を確認できていないため、読み取り専用です。";
            } catch(Exception ex){if(!IsDisposed){if(action=="write")undoRecord=before;snapshot=null;status.Text=ex.Message;}}
            finally{busy=false;if(!IsDisposed)EnableEditors();}
        }
    }
}

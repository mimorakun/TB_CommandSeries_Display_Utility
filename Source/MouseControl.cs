// MC7 protocol codecs and transaction design adapted from dev-zetta/mc7_studio
// commit 4c6e33c3ef12809ab5324f053dd0c8f17ae09275, GPL-3.0.
using System;
using System.Collections.Generic;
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
    public sealed class MouseRequest {
        public string Action {get;set;}public string EndpointId {get;set;}public int Profile {get;set;}
        public string Connection {get;set;}public string ExtraBaseline {get;set;}public System.Collections.Generic.Dictionary<string,int> Values {get;set;}public int[] StageColors {get;set;}public bool? Indicator {get;set;}public int? LedTimeout {get;set;}
        public string SensorBaseline {get;set;}public string LightingBaseline {get;set;}
        public int[] Dpi {get;set;}public bool[] Enabled {get;set;}public int CurrentStage {get;set;}
        public int Polling {get;set;}public bool MotionSync {get;set;}
        public int Effect {get;set;}public int Brightness {get;set;}public int Speed {get;set;}public int Color {get;set;}
    }
    public sealed class MouseResult {
        public bool Success {get;set;}public string Error {get;set;}public string Warning {get;set;}public string EndpointId {get;set;}
        public string Connection {get;set;}public System.Collections.Generic.Dictionary<string,string> ExtraRaw {get;set;}public System.Collections.Generic.Dictionary<string,int> Extra {get;set;}public int[] StageColors {get;set;}public bool Indicator {get;set;}public int LedTimeout {get;set;}public bool ReceiverLighting {get;set;}
        public int Profile {get;set;}public string SensorRaw {get;set;}public string LightingRaw {get;set;}
        public int[] Dpi {get;set;}public bool[] Enabled {get;set;}public int CurrentStage {get;set;}
        public int Polling {get;set;}public bool MotionSync {get;set;}
        public int Effect {get;set;}public int Brightness {get;set;}public int Speed {get;set;}public int Color {get;set;}
        public bool Written {get;set;}
    }
    internal static class MouseProtocol {
        internal static readonly int[] Rates={1000,2000,4000,8000,125,250,500};
        internal static byte[] Report(params byte[] payload){var b=new byte[64];Array.Copy(payload,b,payload.Length);return b;}
        internal static byte[] Select(int selector,int profile) {
            if(selector==0x2c){if(profile!=0)throw new InvalidDataException("背景は全プロファイル共通です。");return Report(0x10,0x1c,0,0x2c);}
            if(profile<0 || profile>4 || !MouseExtended.Selectors.Contains(selector))throw new InvalidDataException("未対応のMC7設定です。");
            return Report(0x10,0x1c,0,(byte)selector,(byte)profile,0,0);
        }
        internal static MouseResult Decode(byte[] data,int profile) {
            if(data.Length!=64 || data[0]!=0x10 || data[1]!=0x10 || data[2]!=0 || data[3]!=profile || data[9]>4)throw new InvalidDataException("MC7のセンサー応答が一致しません。");
            if(data[4]>=Rates.Length || data[5]>=Rates.Length || data[46]>1)throw new InvalidDataException("未対応のMC7センサー形式です。");
            var state=new MouseResult {Profile=profile,SensorRaw=Convert.ToBase64String(data.Take(48).ToArray()),Dpi=new int[5],Enabled=new bool[5],CurrentStage=data[9],Polling=Rates[data[4]],MotionSync=data[46]==1};
            for(int i=0;i<5;i++) {
                state.Dpi[i]=((data[11+i*7] | data[12+i*7]<<8)+1)*50;
                if(state.Dpi[i]>30000 || data[10+i*7]>1 || data[16+i*7]>1 || data[16+i*7]!=data[16])throw new InvalidDataException("DPIの設定形式を確認できません。");
                state.Enabled[i]=data[10+i*7]==1;
            }
            return state;
        }
        internal static void Lighting(MouseResult result,byte[] data) {
            if(data.Length!=64 || data[0]!=0x10 || data[1]!=0x2a || data[2]!=0 || data[3]!=result.Profile || data.Skip(13).Any(x=>x!=0))throw new InvalidDataException("MC7の照明応答が一致しません。");
            int length=data[12]!=0?13:data[4]>1?12:0;
            if(length==0 || (data.Skip(2).Take(length-2).Sum(x=>(int)x)&255)!=0)throw new InvalidDataException("MC7の照明形式またはチェックサムを確認できません。");
            int shift=length==13?1:0;
            if(shift==1 && data[4]>1)throw new InvalidDataException("照明の有効状態が不明です。");
            result.LightingRaw=Convert.ToBase64String(data.Take(length).ToArray());
            result.Effect=shift==1 && data[4]==0?0:data[6+shift];result.Brightness=(data[5+shift]*100+127)/255;
            result.Speed=data[7+shift];result.Color=(data[8+shift]<<16)|(data[9+shift]<<8)|data[10+shift];
        }
        internal static byte[] DpiReport(MouseRequest request,MouseResult current) {
            if(request.Dpi==null || request.Dpi.Length!=5 || request.Enabled==null || request.Enabled.Length!=5 || request.CurrentStage<0 || request.CurrentStage>4 || !request.Enabled[request.CurrentStage])throw new InvalidDataException("有効なDPIステージを選んでください。");
            var raw=Convert.FromBase64String(current.SensorRaw);var b=Report(0x10,0x14,(byte)((request.Profile<<4)|request.CurrentStage),0);
            for(int i=0;i<5;i++) {
                int dpi=request.Dpi[i];if(dpi<50 || dpi>30000 || dpi%50!=0)throw new InvalidDataException("DPIは50〜30,000、50刻みで指定してください。");
                int value=dpi/50-1;b[4+2*i]=(byte)value;b[5+2*i]=(byte)(value>>8);if(request.Enabled[i])b[3]|=(byte)(1<<i);
                Array.Copy(raw,13+7*i,b,14+3*i,3);
                if(request.StageColors!=null){if(request.StageColors.Length!=5 || request.StageColors[i]<0 || request.StageColors[i]>0xffffff)throw new InvalidDataException("DPI表示色が不正です。");int color=request.StageColors[i];b[14+3*i]=(byte)(color>>16);b[15+3*i]=(byte)(color>>8);b[16+3*i]=(byte)color;}
            }
            if(request.Indicator??(raw[16]==1))b[3]|=0x80;return b;
        }
        internal static byte[] LightingReport(MouseRequest request,MouseResult current) {
            byte[] raw=Convert.FromBase64String(current.LightingRaw);int shift=raw.Length==13 || current.ReceiverLighting?1:0;
            if(request.Effect<0 || request.Effect>6 || request.Brightness<0 || request.Brightness>100 || request.Speed<1 || request.Speed>10 || request.Color<0 || request.Color>0xffffff)throw new InvalidDataException("照明の指定値が範囲外です。");
            byte[] b=Report();Array.Copy(raw,b,raw.Length-(current.ReceiverLighting?0:1));b[2]=(byte)request.Profile;b[3]=1;
            if(shift==1)b[4]=request.Effect==0?(byte)0:(byte)1;
            if(request.LedTimeout.HasValue){if(request.LedTimeout<0 || request.LedTimeout>30)throw new InvalidDataException("LED消灯値は0〜30です。");b[4+shift]=(byte)request.LedTimeout.Value;}
            b[6+shift]=(byte)request.Effect;b[7+shift]=(byte)request.Speed;
            b[5+shift]=request.Brightness==current.Brightness?raw[5+shift]:(byte)((request.Brightness*255+50)/100);
            b[8+shift]=(byte)(request.Color>>16);b[9+shift]=(byte)(request.Color>>8);b[10+shift]=(byte)request.Color;
            return b;
        }
    }
    internal sealed class MouseSession : IDisposable {
        internal readonly bool Wireless;bool reportingAttempted;readonly SafeFileHandle control,eventHandle;readonly FileStream events;readonly Mutex gate;
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint sharing,IntPtr security,uint mode,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]static extern bool CancelIoEx(SafeFileHandle handle,IntPtr operation);
        [DllImport("hid.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool HidD_SetFeature(SafeFileHandle handle,byte[] data,uint length);
        [DllImport("hid.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool HidD_GetFeature(SafeFileHandle handle,byte[] data,uint length);
        internal MouseSession(Endpoint settings,Endpoint notification) {
            Wireless=settings.ProductId=="502E";
            gate=new Mutex(false,"Local\\DeviceDesk.MC7."+settings.EndpointId);bool acquired=false;try{acquired=gate.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
            if(!acquired){gate.Dispose();throw new IOException("別のDeviceDeskがMC7を操作中です。");}
            try {
                control=CreateFile(settings.DevicePath,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
                if(control.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error(),"MC7の設定通信口を開けません。");
                eventHandle=CreateFile(notification.DevicePath,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
                if(eventHandle.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error(),"MC7の設定応答口を開けません。");
                events=new FileStream(eventHandle,FileAccess.Read,8,true);
            } catch {if(control!=null)control.Dispose();if(eventHandle!=null)eventHandle.Dispose();gate.ReleaseMutex();gate.Dispose();throw;}
        }
        byte[] Event(int timeout) {
            var data=new byte[8];IAsyncResult pending=events.BeginRead(data,0,data.Length,null,null);
            try {
                if(!pending.AsyncWaitHandle.WaitOne(timeout)) {
                    CancelIoEx(eventHandle,IntPtr.Zero);try{events.EndRead(pending);}catch(IOException){}catch(OperationCanceledException){}return null;
                }
                int n=events.EndRead(pending);return n==8?data:null;
            } finally {pending.AsyncWaitHandle.Close();}
        }
        internal void Send(byte[] data) {
            if(data.Length!=64 || data[0]!=0x10 || !new byte[]{0x1c,0x14,0x10,0x2a,0x11,0x1a,0x24,0x05,0x26,0x2b,0x15,0x16,0x25,0x29,0xa3,0x2c}.Contains(data[1]))throw new InvalidDataException("未確認のMC7コマンドは送信しません。");
            for(int i=0;i<12 && Event(1)!=null;i++){}
            if(!HidD_SetFeature(control,data,64))throw new Win32Exception(Marshal.GetLastWin32Error(),"MC7設定を送信できません。");
            var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<2200) {
                byte[] ack=Event(100);if(ack==null || ack[0]!=0x10 || ack[2]!=0xf2 || ack[3]!=data[1])continue;
                if(ack[4]==0)return;if(ack[4]==1 || ack[4]==2)continue;throw new IOException("MC7が設定コマンドを拒否しました（"+ack[4]+"）。");
            }
            throw new TimeoutException("MC7の設定応答がありません。現在値を読み直してください。");
        }
        internal byte[] ExchangeImage(byte[] packet,int delay){int command=packet[2];if(packet.Length!=64||packet[0]!=0x10||packet[1]!=0xa5||!(command<=61||command>=105&&command<=124||command==0xf1||command==0xf2||command==0xff))throw new InvalidDataException("未確認の画像転送パケットです。");if(!HidD_SetFeature(control,packet,64))throw new IOException("MC7画像パケットを送信できません。");Thread.Sleep(delay);var watch=Stopwatch.StartNew();do{byte[] result=MouseProtocol.Report(0x10,0xa2);if(!HidD_GetFeature(control,result,64))throw new IOException("MC7画像転送の応答を取得できません。");bool known=result[0]==0x10&&new[]{0xa2,0xa5,0xff}.Contains((int)result[1]);bool phase=command==0||command>=105||command==0xf1||command==0xf2||command==0xff;if(known&&(!phase||result[2]==command))return result;Thread.Sleep(15);}while(watch.ElapsedMilliseconds<1500);throw new IOException("MC7画像転送の段階が一致しません。");}
        internal byte[] GetScreenKeys(int profile,int page){var watch=Stopwatch.StartNew();do{byte[] b=MouseProtocol.Report(0x10,0x29,0,0x29,0x32,0);if(!HidD_GetFeature(control,b,64))throw new IOException("MC7画面キーを取得できません。");if(b[0]==0x10&&b[1]==0x29&&b[2]==0&&b[3]==0x29&&b[4]==0x32&&b[5]==0&&b[6]==profile&&b[7]==page+1&&!b.Skip(54).Any(x=>x!=0)&&b.Skip(2).Take(52).Sum(x=>(int)x)%256==0)return b.Take(54).ToArray();Thread.Sleep(15);}while(watch.ElapsedMilliseconds<2200);throw new IOException("MC7画面キーの形式が一致しません。");}
        internal void Configure(){if(Wireless){reportingAttempted=true;Receiver(false,false);}}
        internal void PrepareReadback(){if(Wireless)Receiver(false,true);}
        bool Receiver(bool enabled,bool waitRate) {
            for(int i=0;i<128 && Event(1)!=null;i++){}
            var packet=MouseProtocol.Report(0x10,0x0f,enabled?(byte)7:(byte)0);
            if(!HidD_SetFeature(control,packet,64))throw new Win32Exception(Marshal.GetLastWin32Error(),"無線受信機の設定準備に失敗しました。");
            bool accepted=false,rate=false;var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<2200){byte[] ack=Event(100);if(ack==null || ack[0]!=0x10)continue;
                if(ack[2]==5 && ack[3]==5)rate=true;
                if(ack[2]==6 && ack[3]==0x0f){if(ack[4]==0)accepted=true;else if(ack[4]!=2)throw new IOException("無線受信機が準備要求を拒否しました。");}
                if(accepted && (!waitRate||rate)){Thread.Sleep(300);return rate;}
            }
            throw new TimeoutException("無線受信機の"+(enabled?"通常動作への復帰":"設定準備")+"を確認できません（受付="+accepted+", 切替="+rate+"）。2.4GHzモードでマウスを動かしてから再取得してください。");
        }
        internal byte[] Read(int selector,int profile) {
            Send(MouseProtocol.Select(selector,profile));Thread.Sleep(10);var watch=Stopwatch.StartNew();
            do {
                byte[] b=MouseProtocol.Report(0x10,(byte)selector);
                if(!HidD_GetFeature(control,b,64))throw new Win32Exception(Marshal.GetLastWin32Error(),"MC7の設定を取得できません。");
                bool perProfile=new[]{0x10,0x2a,0x15,0x16,0x25}.Contains(selector);
                if(!Wireless || b[0]==0x10 && b[1]==selector && b[2]==0 && (!perProfile || b[3]==profile))return b;
                Thread.Sleep(15);
            }while(watch.ElapsedMilliseconds<2200);
            throw new TimeoutException("無線マウスから一致する設定を受信できません。マウスを動かして再取得してください。");
        }
        public void Dispose(){try{if(reportingAttempted)Receiver(true,false);}finally{events.Dispose();control.Dispose();gate.ReleaseMutex();gate.Dispose();}}
    }

    internal static class MouseWorker {
        internal static MouseResult Execute(MouseRequest request) {return MouseExtended.Execute(request);}
        internal static Task<MouseResult> Run(MouseRequest request) {
            return Task.Run(()=>{
                string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","commands",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
                string input=Path.Combine(directory,"request.json"),output=Path.Combine(directory,"result.json");
                try {
                    JsonFiles.Write(input,request);
                    var info=new ProcessStartInfo(HostProcess.ExecutablePath,"--mouse-operation \""+input+"\" \""+output+"\"") {UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
                    using(var p=Process.Start(info)) {if(!p.WaitForExit(45000)){p.Kill();p.WaitForExit(3000);throw new TimeoutException("MC7の処理を中止しました。接続と現在値を確認してください。");}if(!File.Exists(output))throw new IOException("MC7の処理結果を取得できません。");return new JavaScriptSerializer().Deserialize<MouseResult>(File.ReadAllText(output));}
                } finally {try{if(File.Exists(input))File.Delete(input);if(File.Exists(output))File.Delete(output);Directory.Delete(directory);}catch(IOException){}catch(UnauthorizedAccessException){}}
            });
        }
    }
    internal sealed class MousePanel : UserControl {
        internal bool IsBusy {get{return busy;}}
        internal Task ReadForVerification(){return Operate("read");}
        internal bool VerificationReady {get{return snapshot!=null && snapshot.Success;}}
        internal void SelectPageForVerification(int index){pages.SelectedIndex=index;}
        readonly ComboBox profile=new ComboBox(),stage=new ComboBox(),rate=new ComboBox(),effect=new ComboBox();
        readonly NumericUpDown[] dpi=new NumericUpDown[5];readonly CheckBox[] enabled=new CheckBox[5];readonly CheckBox motion=new CheckBox();
        readonly NumericUpDown brightness=new NumericUpDown(),speed=new NumericUpDown();readonly Button color=new Button(),read=new Button();
        readonly List<Button> apply=new List<Button>();readonly Label status=new Label();readonly TabControl pages=new TabControl();MouseResult snapshot;bool busy;int rgb;
        internal MousePanel() {
            Dock=DockStyle.Fill;BackColor=Color.White;var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(12)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,50));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,78));Controls.Add(root);
            var header=new FlowLayoutPanel {Dock=DockStyle.Fill};profile.DropDownStyle=ComboBoxStyle.DropDownList;profile.Width=135;for(int i=1;i<=5;i++)profile.Items.Add("プロファイル "+i);profile.SelectedIndex=0;profile.SelectedIndexChanged+=(s,e)=>{snapshot=null;EnableEditors();};header.Controls.Add(profile);
            read.Text="機器から現在値を読む";read.AutoSize=true;read.Click+=async(s,e)=>await Operate("read");header.Controls.Add(read);root.Controls.Add(header,0,0);pages.Dock=DockStyle.Fill;root.Controls.Add(pages,0,1);
            var sensor=new TabPage("DPI") {AutoScroll=true};var grid=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=3,Padding=new Padding(12)};sensor.Controls.Add(grid);
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            for(int i=0;i<5;i++){grid.RowStyles.Add(new RowStyle(SizeType.Absolute,38));grid.Controls.Add(new Label {Text="DPIステージ "+(i+1),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,i);dpi[i]=new NumericUpDown {Minimum=50,Maximum=30000,Increment=50,Dock=DockStyle.Fill};grid.Controls.Add(dpi[i],1,i);enabled[i]=new CheckBox {Text="有効",Dock=DockStyle.Fill};grid.Controls.Add(enabled[i],2,i);}
            stage.DropDownStyle=ComboBoxStyle.DropDownList;for(int i=1;i<=5;i++)stage.Items.Add("ステージ "+i);grid.Controls.Add(new Label {Text="使用するステージ",AutoSize=true},0,5);grid.Controls.Add(stage,1,5);AddButton(grid,"DPIを反映","dpi",6);
            pages.TabPages.Add(sensor);
            var response=new TabPage("応答速度");var responseGrid=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,Padding=new Padding(16)};responseGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));responseGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));response.Controls.Add(responseGrid);
            rate.DropDownStyle=ComboBoxStyle.DropDownList;foreach(int r in MouseProtocol.Rates)rate.Items.Add(r+" Hz");responseGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,52));responseGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,52));responseGrid.Controls.Add(new Label {Text="ポーリングレート",AutoSize=true},0,0);responseGrid.Controls.Add(rate,1,0);motion.Text="Motion Sync";motion.AutoSize=true;responseGrid.Controls.Add(motion,1,1);AddButton(responseGrid,"応答速度を反映","polling",2);pages.TabPages.Add(response);
            var lights=new TabPage("照明");var lightGrid=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,Padding=new Padding(12)};lightGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));lightGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));lights.Controls.Add(lightGrid);
            effect.DropDownStyle=ComboBoxStyle.DropDownList;effect.Items.AddRange(new[]{"オフ","固定色","点滅","呼吸","ハートビート","AIMO","ウェーブ"});brightness.Minimum=0;brightness.Maximum=100;speed.Minimum=1;speed.Maximum=10;color.Text="色を選ぶ";color.AutoSize=true;color.Click+=(s,e)=>{using(var dialog=new ColorDialog {Color=Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255)})if(dialog.ShowDialog(this)==DialogResult.OK){rgb=dialog.Color.ToArgb()&0xffffff;color.BackColor=dialog.Color;}};
            Control[] editors={effect,brightness,speed,color};string[] labels={"効果","明るさ（%）","速度（1〜10）","色"};for(int i=0;i<4;i++){lightGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,48));lightGrid.Controls.Add(new Label {Text=labels[i],AutoSize=true},0,i);editors[i].Dock=DockStyle.Fill;lightGrid.Controls.Add(editors[i],1,i);}AddButton(lightGrid,"照明を反映","lighting",4);pages.TabPages.Add(lights);
            status.Dock=DockStyle.Fill;status.Padding=new Padding(0,10,0,0);status.Text="本体をUSBケーブルで有線接続し、Swarm IIを終了してから読み取ってください。\n反映後は機器から読み戻して確認します。";root.Controls.Add(status,0,2);EnableEditors();
        }
        void AddButton(TableLayoutPanel grid,string text,string action,int row) {var button=new Button {Text=text,AutoSize=true,Margin=new Padding(0,8,0,12),Tag=action};button.Click+=async(s,e)=>await Operate((string)((Button)s).Tag);apply.Add(button);grid.Controls.Add(button,0,row);grid.SetColumnSpan(button,Math.Min(2,grid.ColumnCount));}
        void EnableEditors() {
            bool ready=!busy && snapshot!=null && snapshot.Success;foreach(var d in dpi)d.Enabled=ready;foreach(var e in enabled)e.Enabled=ready;stage.Enabled=rate.Enabled=motion.Enabled=ready;
            effect.Enabled=brightness.Enabled=speed.Enabled=color.Enabled=ready && snapshot.LightingRaw!=null && snapshot.Effect<=6 && snapshot.Speed>=1 && snapshot.Speed<=10;
            foreach(var b in apply)b.Enabled=(string)b.Tag=="lighting"?effect.Enabled:ready;read.Enabled=profile.Enabled=!busy;
        }
        async Task Operate(string action) {
            if(busy)return;if(action!="read" && snapshot==null)return;
            var request=new MouseRequest {Action=action,Profile=profile.SelectedIndex};
            if(snapshot!=null){request.EndpointId=snapshot.EndpointId;request.SensorBaseline=snapshot.SensorRaw;request.LightingBaseline=snapshot.LightingRaw;}
            if(action=="dpi"){request.Dpi=dpi.Select(x=>(int)x.Value).ToArray();request.Enabled=enabled.Select(x=>x.Checked).ToArray();request.CurrentStage=stage.SelectedIndex;}
            if(action=="polling"){if(rate.SelectedIndex<0)return;request.Polling=MouseProtocol.Rates[rate.SelectedIndex];request.MotionSync=motion.Checked;}
            if(action=="lighting"){request.Effect=effect.SelectedIndex;request.Brightness=(int)brightness.Value;request.Speed=(int)speed.Value;request.Color=rgb;}
            busy=true;EnableEditors();status.Text=action=="read"?"MC7の現在値を取得しています…":"MC7の変更前の値を確認し、設定を反映しています…";
            try {
                var result=await MouseWorker.Run(request);if(IsDisposed)return;snapshot=result;
                if(!result.Success){status.Text=result.Error;return;}
                for(int i=0;i<5;i++){dpi[i].Value=result.Dpi[i];enabled[i].Checked=result.Enabled[i];}stage.SelectedIndex=result.CurrentStage;rate.SelectedIndex=Array.IndexOf(MouseProtocol.Rates,result.Polling);motion.Checked=result.MotionSync;
                if(result.LightingRaw!=null){effect.SelectedIndex=result.Effect>=0 && result.Effect<=6?result.Effect:-1;brightness.Value=result.Brightness;speed.Value=Math.Max(1,Math.Min(10,result.Speed));rgb=result.Color;color.BackColor=Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
                status.Text=(action=="read"?"現在値を取得しました。":result.Written?"設定を反映し、機器からの読み戻しで一致を確認しました。":"設定に変更はありません。送信を省略しました。")+(result.Warning==null?"":"\n"+result.Warning);
            } catch(Exception ex){if(!IsDisposed){snapshot=null;status.Text=ex.Message;}}
            finally{busy=false;if(!IsDisposed)EnableEditors();}
        }
    }
}

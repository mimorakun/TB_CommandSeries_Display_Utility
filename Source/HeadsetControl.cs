// DeviceDesk headset control. Protocol research and framing adapted from
// lykosapps/Neap (GPL-3.0), commit bcd1b9d2d91030775b18318e60651b6d6f72bef9.
// Distributed with complete corresponding source under GPL-3.0; see LICENSE.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace DeviceDesk {
    internal sealed class HeadsetSetting {
        internal int Key,Min,Max,Step;internal string Label,Category;internal string[] Choices;
        internal HeadsetSetting(int key,string label,string category,int min,int max,int step,string[] choices) {
            Key=key;Label=label;Category=category;Min=min;Max=max;Step=step;Choices=choices;
        }
    }
    internal static class HeadsetProtocol {
        internal static readonly List<HeadsetSetting> Settings=CreateSettings();
        static List<HeadsetSetting> CreateSettings() {
            var list=new List<HeadsetSetting>();
            Action<int,string,string> toggle=(k,n,c)=>list.Add(new HeadsetSetting(k,n,c,0,1,1,new[]{"オフ","オン"}));
            list.Add(new HeadsetSetting(0x280,"自動電源オフ","GSI",0,4,1,new[]{"無効","5分","10分","20分","30分"}));
            toggle(0x750,"ノイズキャンセリング（ANC）","SAF");
            list.Add(new HeadsetSetting(0x760,"ANCの強さ","SAF",0,100,1,null));
            list.Add(new HeadsetSetting(0x620,"マイクモニターの音量","Mic",0,100,1,null));
            toggle(0x630,"マイクのAIノイズ低減","Mic");toggle(0x700,"マイクのノイズゲート","SAF");
            list.Add(new HeadsetSetting(0x710,"ノイズゲートの強さ","SAF",0,100,1,null));
            toggle(0x720,"Superhuman Hearing","SAF");
            list.Add(new HeadsetSetting(0x730,"Superhuman Hearingの種類","SAF",0,2,1,new[]{"Legacy","足音","銃声"}));
            list.Add(new HeadsetSetting(0x740,"Superhuman Hearingの強さ","SAF",0,100,1,null));
            list.Add(new HeadsetSetting(0xa20,"下側ダイヤルの機能","Enc",1,5,1,new[]{"マイクモニター","ゲーム／チャット比率","低音ブースト","高音ブースト","ノイズゲート"}));
            list.Add(new HeadsetSetting(0xb20,"Modeボタンの機能","Btn",0,2,1,new[]{"ANC切替","次のEQプリセット","ノイズゲート切替"}));
            string[] game={"32 Hz","63 Hz","125 Hz","250 Hz","500 Hz","1 kHz","2 kHz","4 kHz","8 kHz","16 kHz"};
            string[] mic={"100 Hz","160 Hz","250 Hz","400 Hz","630 Hz","1 kHz","1.6 kHz","2.5 kHz","4 kHz","6.3 kHz"};
            for(int i=0;i<10;i++) {
                list.Add(new HeadsetSetting(0x1220+i*16,game[i],"AQG",-90,90,5,null));
                list.Add(new HeadsetSetting(0x1320+i*16,mic[i],"AQM",-90,90,5,null));
            }
            return list;
        }
        internal static HeadsetSetting Rule(string key) {
            int number;if(!int.TryParse(key,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out number))throw new InvalidDataException("設定番号が不正です。");
            var rule=Settings.FirstOrDefault(s=>s.Key==number);if(rule==null)throw new InvalidDataException("対応していない設定です。");return rule;
        }
        internal static byte[] Frame(string category,string key,int value,int counter) {
            bool write=key!=null;
            if(!write && !new[]{"GSI","Mic","SAF","Enc","Btn","AQG","AQM"}.Contains(category))throw new InvalidDataException("未確認の読取コマンドです。");
            if(write) {
                var rule=Rule(key);
                if(value<rule.Min || value>rule.Max || (value-rule.Min)%rule.Step!=0)throw new InvalidDataException("設定値が範囲外です。");
            }
            var body=new List<byte> {2,0x99,0x48,write?(byte)3:(byte)1,0xfb,(byte)(counter>>8),(byte)counter};
            body.AddRange(new byte[7]);body.Add(write?(byte)0xb7:(byte)0x61);if(!write)body.Add(0);
            body.AddRange(Encoding.ASCII.GetBytes(write?"set_kvp":"S"+category));
            if(write){body.Add(0xff);body.AddRange(Encoding.ASCII.GetBytes("{\"0x"+Rule(key).Key.ToString("x")+"\":\""+value.ToString(CultureInfo.InvariantCulture)+"\"}"));}
            int total=body.Count+4;var data=new List<byte>{6,(byte)total,(byte)(total>>8),5,0x5a,(byte)body.Count,(byte)(body.Count>>8)};data.AddRange(body);
            if(data.Count>62)throw new InvalidDataException("設定コマンドが長すぎます。");
            var report=new byte[62];data.CopyTo(report);return report;
        }
        internal static List<Dictionary<string,object>> Consume(ref string buffer) {
            var result=new List<Dictionary<string,object>>();bool changed;
            do {
            changed=false;var starts=Regex.Matches(buffer,"\\{\"(OR|UP)\"\\s*:");
            for(int n=starts.Count-1;n>=0;n--) {
                Match start=starts[n];
                int depth=0,end=-1;bool quoted=false,escaped=false;
                for(int i=start.Index;i<buffer.Length;i++) {
                    char c=buffer[i];
                    if(quoted){if(escaped)escaped=false;else if(c=='\\')escaped=true;else if(c=='"')quoted=false;continue;}
                    if(c=='"')quoted=true;else if(c=='{')depth++;else if(c=='}' && --depth==0){end=i+1;break;}
                }
                if(end<0)continue;
                try {
                    var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(buffer.Substring(start.Index,end-start.Index));
                    if(json.ContainsKey("KVP")){result.Add(json);buffer=buffer.Remove(start.Index,end-start.Index);changed=true;break;}
                } catch(ArgumentException){}
            }
            } while(changed);
            if(buffer.Length>8192)buffer=buffer.Substring(buffer.Length-8192);
            return result;
        }
    }
    public sealed class HeadsetRequest {
        public string Action {get;set;}
        public string EndpointId {get;set;}
        public Dictionary<string,int> Values {get;set;}
        public Dictionary<string,int> Expected {get;set;}
    }
    public sealed class HeadsetResult {
        public bool Success {get;set;}
        public string Error {get;set;}
        public string EndpointId {get;set;}
        public Dictionary<string,int> State {get;set;}
        public List<string> Missing {get;set;}
        public int Written {get;set;}
    }
    internal sealed class HeadsetSession : IDisposable {
        readonly SafeFileHandle handle;readonly Mutex gate;int counter;byte[] last;string buffer="";
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,uint sharing,IntPtr security,uint mode,uint flags,IntPtr template);
        [DllImport("hid.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool HidD_SetOutputReport(SafeFileHandle h,byte[] data,uint size);
        [DllImport("hid.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool HidD_GetInputReport(SafeFileHandle h,byte[] data,uint size);
        internal HeadsetSession(Endpoint device) {
            if(device.Device!="Stealth Pro II" || device.VendorId!="10F5" || device.UsagePage!="FF13" || device.Usage!="0001" || device.InputBytes!=62 || device.OutputBytes!=62)
                throw new InvalidDataException("対応するStealth Pro IIの通信口ではありません。");
            gate=new Mutex(false,"Local\\DeviceDesk.Headset."+device.EndpointId);
            bool acquired=false;try{acquired=gate.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
            if(!acquired){gate.Dispose();throw new IOException("別のDeviceDeskが機器を操作中です。");}
            handle=CreateFile(device.DevicePath,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
            if(handle.IsInvalid){int code=Marshal.GetLastWin32Error();handle.Dispose();gate.ReleaseMutex();gate.Dispose();throw new Win32Exception(code,"機器の通信口を開けません。");}
        }
        void Send(byte[] data) {
            if(!HidD_SetOutputReport(handle,data,(uint)data.Length))throw new Win32Exception(Marshal.GetLastWin32Error(),"USB送信に失敗しました。");
        }
        byte[] Receive() {
            var data=new byte[62];data[0]=7;
            if(!HidD_GetInputReport(handle,data,62))throw new Win32Exception(Marshal.GetLastWin32Error(),"USB応答を取得できません。");return data;
        }
        void Drain() {
            buffer="";
            for(int i=0;i<20;i++) {
                byte[] data=Receive();if((last!=null && data.SequenceEqual(last)) || data[1]==0 && data[2]==0){last=data;break;}last=data;
                Thread.Sleep(10);
            }
        }
        internal Dictionary<string,int> Read(string category) {
            Drain();Send(HeadsetProtocol.Frame(category,null,0,++counter));var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<1400) {
                byte[] data=Receive();
                if(data[0]==7 && !(last!=null && data.SequenceEqual(last))) {
                    last=data;int length=Math.Min(data[1] | data[2]<<8,data.Length-3);
                    if(length>0)buffer+=Encoding.GetEncoding(28591).GetString(data,3,length);
                    foreach(var evt in HeadsetProtocol.Consume(ref buffer)) {
                        object origin,values;
                        if(!evt.TryGetValue("OR",out origin) || Convert.ToString(origin)!=category || !evt.TryGetValue("KVP",out values))continue;
                        var kvp=values as Dictionary<string,object>;if(kvp==null)continue;
                        var result=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
                        foreach(var item in kvp){int v;if(int.TryParse(Convert.ToString(item.Value,CultureInfo.InvariantCulture),NumberStyles.Integer,CultureInfo.InvariantCulture,out v))result[item.Key.Replace("0x","").ToLowerInvariant()]=v;}
                        return result;
                    }
                }
                Thread.Sleep(25);
            }
            throw new TimeoutException("機器から「"+category+"」の応答がありません。電源と接続先を確認してください。");
        }
        internal void Set(string key,int value) {
            Drain();Send(HeadsetProtocol.Frame(null,key,value,++counter));Thread.Sleep(120);
        }
        public void Dispose(){handle.Dispose();gate.ReleaseMutex();gate.Dispose();}
    }
    internal static class HeadsetWorker {
        internal static void Test(string output) {
            var checks=new List<string>();
            byte[] frame=HeadsetProtocol.Frame(null,"760",100,0xde44);
            byte[] prefix={6,42,0,5,90,38,0,2,153,72,3,251,222,68,0,0,0,0,0,0,0,183};
            byte[] expected=prefix.Concat(Encoding.ASCII.GetBytes("set_kvp")).Concat(new byte[]{255}).Concat(Encoding.ASCII.GetBytes("{\"0x760\":\"100\"}")).ToArray();
            if(frame.Length!=62 || !frame.Take(expected.Length).SequenceEqual(expected) || frame.Skip(expected.Length).Any(x=>x!=0))throw new InvalidDataException("Frame fixture mismatch");checks.Add("Captured ANC frame fixture matches including zero padding");
            foreach(var bad in new[]{Tuple.Create("300",1),Tuple.Create("760",101),Tuple.Create("1220",23)}) {
                bool refused=false;try{HeadsetProtocol.Frame(null,bad.Item1,bad.Item2,1);}catch(InvalidDataException){refused=true;}
                if(!refused)throw new InvalidDataException("Invalid write was allowed");
            }
            checks.Add("Unknown key, out-of-range value and off-step EQ value refused");
            string partial="binary{\"OR\":\"SAF\",\"KVP\":{\"750\":\"";
            if(HeadsetProtocol.Consume(ref partial).Count!=0)throw new InvalidDataException("Truncated JSON accepted");
            partial+="1\"}}";var complete=HeadsetProtocol.Consume(ref partial);if(complete.Count!=1 || Convert.ToString(complete[0]["OR"])!="SAF")throw new InvalidDataException("Fragment recovery failed");
            checks.Add("Fragmented response reassembled");
            string interleaved="{\"OR\":\"AQG\",\"KVP\":{\"1220\":\"{\"UP\":\"GSI\",\"KVP\":{\"240\":\"50\"}}0\"}}";
            if(HeadsetProtocol.Consume(ref interleaved).Count!=2)throw new InvalidDataException("Interleaved notification recovery failed");checks.Add("Interleaved notification removed without losing EQ response");
            JsonFiles.Write(output,new {Passed=true,Checks=checks,DeviceIo=false});
        }
        internal static HeadsetResult Execute(HeadsetRequest request) {
            var result=new HeadsetResult {State=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase),Missing=new List<string>()};
            try {
                if(request==null || request.Action!="read" && request.Action!="write")throw new InvalidDataException("操作が不正です。");
                if(Process.GetProcessesByName("Turtle Beach Swarm II").Length>0 || Process.GetProcessesByName("Neap").Length>0)
                    throw new IOException("機器通信の競合を避けるため、Swarm IIとNeapを終了してから操作してください。");
                var scan=HidInventory.Scan();if(scan.Errors.Count>0)throw new IOException(scan.Errors[0]);
                var matches=scan.Endpoints.Where(e=>e.Device=="Stealth Pro II" && e.UsagePage=="FF13" && e.Usage=="0001").ToList();
                Endpoint endpoint;
                if(string.IsNullOrEmpty(request.EndpointId)) {
                    if(matches.Count!=1)throw new IOException("Stealth Pro IIの通信口を1つに絞れません。接続する送信機を1台にしてください。");
                    endpoint=matches[0];
                } else endpoint=matches.SingleOrDefault(e=>e.EndpointId==request.EndpointId);
                if(endpoint==null)throw new IOException("選択した機器が切断または変更されています。現在値を読み直してください。");
                result.EndpointId=endpoint.EndpointId;
                using(var session=new HeadsetSession(endpoint)) {
                    if(request.Action=="write") {
                        if(request.Values==null || request.Expected==null || request.Values.Count==0 || request.Values.Count>10)throw new InvalidDataException("変更内容が不正です。");
                        var allRules=request.Values.Keys.Select(HeadsetProtocol.Rule).ToList();
                        foreach(var item in request.Values) {
                            var rule=HeadsetProtocol.Rule(item.Key);
                            HeadsetProtocol.Frame(null,item.Key,item.Value,0);
                            if(!request.Expected.ContainsKey(item.Key))throw new InvalidDataException("変更前の値がありません。");
                            if(rule.Category!=allRules[0].Category)throw new InvalidDataException("異なる設定ページの一括変更には対応していません。");
                        }
                        var current=session.Read(allRules[0].Category);
                        foreach(var item in request.Expected) {
                            var rule=HeadsetProtocol.Rule(item.Key);int actual;
                            if(rule.Category!=allRules[0].Category || !current.TryGetValue(item.Key,out actual) || actual!=item.Value)
                                throw new IOException("表示後に機器設定が変わりました。現在値を読み直してから変更してください。");
                        }
                        foreach(var item in request.Values) {
                            if(current[item.Key]==item.Value)continue;
                            session.Set(item.Key,item.Value);result.Written++;
                            var verify=session.Read(HeadsetProtocol.Rule(item.Key).Category);int actual;
                            if(!verify.TryGetValue(item.Key,out actual) || actual!=item.Value)throw new IOException("設定を送信しましたが一致を確認できません。現在値を読み直してください。");
                        }
                    }
                    foreach(string category in new[]{"GSI","Mic","SAF","Enc","Btn","AQG","AQM"}) {
                        try{foreach(var p in session.Read(category))result.State[p.Key]=p.Value;}
                        catch(TimeoutException){result.Missing.Add(category);}
                    }
                    if(!result.State.ContainsKey("240"))throw new IOException("ヘッドセットの状態を確認できません。電源と接続先を確認してください。");
                    result.Success=true;
                }
            } catch(Exception ex){result.Error=ex.Message+(result.Written>0 ? " 一部の設定は変更済みの可能性があります。":"");}
            return result;
        }
        internal static Task<HeadsetResult> Run(HeadsetRequest request) {
            return Task.Run(()=>{
                string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","commands",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
                string input=Path.Combine(directory,"request.json"),output=Path.Combine(directory,"result.json");
                try {
                    JsonFiles.Write(input,request);
                    var info=new ProcessStartInfo(HostProcess.ExecutablePath,"--headset-operation \""+input+"\" \""+output+"\"") {UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
                    using(var process=Process.Start(info)) {
                        if(!process.WaitForExit(30000)){process.Kill();process.WaitForExit(3000);throw new TimeoutException("機器処理を中止しました。適用状態は不明です。接続と現在値を確認してください。");}
                        if(!File.Exists(output))throw new IOException("機器処理の結果を取得できません。");
                        return new JavaScriptSerializer().Deserialize<HeadsetResult>(File.ReadAllText(output));
                    }
                } finally {
                    try{if(File.Exists(input))File.Delete(input);if(File.Exists(output))File.Delete(output);Directory.Delete(directory);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
            });
        }
    }
    internal sealed class HeadsetPanel : UserControl {
        internal bool IsBusy {get{return busy;}}
        internal Task ReadForVerification(){return Operate(new HeadsetRequest {Action="read"});}
        internal bool VerificationReady {get{return snapshot!=null && snapshot.Success;}}
        internal void SelectPageForVerification(int index){pages.SelectedIndex=index;}
        readonly Label status=new Label(),battery=new Label();readonly Button read=new Button();readonly TabControl pages=new TabControl();
        readonly Dictionary<string,Control> fields=new Dictionary<string,Control>();readonly List<Button> applyButtons=new List<Button>();
        HeadsetResult snapshot;bool busy;
        internal HeadsetPanel() {
            Dock=DockStyle.Fill;BackColor=Color.White;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Padding=new Padding(12)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,56));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,70));Controls.Add(root);
            var header=new FlowLayoutPanel {Dock=DockStyle.Fill};read.Text="機器から現在値を読む";read.AutoSize=true;read.Click+=async(s,e)=>await Operate(new HeadsetRequest {Action="read",EndpointId=snapshot==null?null:snapshot.EndpointId});header.Controls.Add(read);
            battery.AutoSize=true;battery.Text="未取得";battery.Padding=new Padding(16,8,0,0);header.Controls.Add(battery);root.Controls.Add(header,0,0);
            pages.Dock=DockStyle.Fill;root.Controls.Add(pages,0,1);
            foreach(string category in new[]{"Sound","Microphone","Controls","AQG","AQM"}) {
                bool isEq=category=="AQG" || category=="AQM";
                var page=new TabPage(category=="Sound"?"ANC・音":category=="Microphone"?"マイク":category=="Controls"?"電源・操作":category=="AQG"?"ゲームEQ":"マイクEQ");
                var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White};page.Controls.Add(scroll);
                var rows=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=3,Padding=new Padding(8)};
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,20));scroll.Controls.Add(rows);
                if(isEq){rows.ColumnCount=6;rows.ColumnStyles.Clear();for(int n=0;n<2;n++){rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,20));rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,22));rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,8));}}
                var rules=HeadsetProtocol.Settings.Where(r=>category=="Sound" ? r.Key>=0x720 && r.Key<=0x760 : category=="Microphone" ? r.Key==0x620 || r.Key==0x630 || r.Key==0x700 || r.Key==0x710 : category=="Controls" ? r.Key==0x280 || r.Key==0xa20 || r.Key==0xb20 : r.Category==category).ToList();int index=0;
                foreach(var rule in rules) {
                    int row=isEq?index%5:index,col=isEq?(index/5)*3:0;
                    string key=rule.Key.ToString("x");if(!isEq || index<5)rows.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
                    rows.Controls.Add(new Label {Text=rule.Label,AutoSize=true,Anchor=AnchorStyles.Left,MinimumSize=new Size(65,22),TextAlign=ContentAlignment.MiddleLeft},col,row);
                    Control editor;
                    if(rule.Choices!=null) {var choice=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};choice.Items.AddRange(rule.Choices);editor=choice;}
                    else {editor=new NumericUpDown {Minimum=isEq?-9:rule.Min,Maximum=isEq?9:rule.Max,Increment=isEq?0.5m:rule.Step,DecimalPlaces=isEq?1:0,Dock=DockStyle.Fill};}
                    editor.Enabled=false;fields[key]=editor;rows.Controls.Add(editor,col+1,row);
                    if(!isEq) {var button=new Button {Text="反映",Dock=DockStyle.Fill,Enabled=false};button.Tag=new[]{key};button.Click+=async(s,e)=>await Apply((string[])((Button)s).Tag);applyButtons.Add(button);rows.Controls.Add(button,2,row);}
                    else rows.Controls.Add(new Label {Text="dB",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},col+2,row);
                    index++;
                }
                if(isEq) {
                    var button=new Button {Text="このEQを機器に反映",AutoSize=true,Enabled=false};button.Tag=rules.Select(r=>r.Key.ToString("x")).ToArray();button.Click+=async(s,e)=>await Apply((string[])((Button)s).Tag);applyButtons.Add(button);rows.Controls.Add(button,0,5);rows.SetColumnSpan(button,6);
                    rows.Controls.Add(new Label {Text="0.5 dB単位。編集すると機器の選択中プリセットはカスタム状態になります。",AutoSize=true},0,6);rows.SetColumnSpan(rows.GetControlFromPosition(0,6),6);
                }
                pages.TabPages.Add(page);
            }
            status.Dock=DockStyle.Fill;status.Padding=new Padding(0,10,0,0);status.ForeColor=Color.FromArgb(70,85,105);status.Text="Swarm IIを終了してから現在値を読んでください。変更は反映ボタンで送信します。";root.Controls.Add(status,0,2);
        }
        void EnableFields() {
            foreach(var p in fields) {
                int value;bool available=!busy && snapshot!=null && snapshot.Success && snapshot.State.TryGetValue(p.Key,out value);
                p.Value.Enabled=available;
            }
            foreach(var b in applyButtons)b.Enabled=!busy && snapshot!=null && snapshot.Success && ((string[])b.Tag).All(k=>fields[k].Enabled);
            read.Enabled=!busy;
        }
        async Task Operate(HeadsetRequest request) {
            if(busy)return;busy=true;EnableFields();status.Text=request.Action=="read" ? "機器の現在値を読み取っています…":"変更前の値を確認し、設定を反映しています…";
            try {
                var result=await HeadsetWorker.Run(request);if(IsDisposed)return;
                snapshot=result;
                if(!result.Success){status.Text=result.Error;return;}
                int level;battery.Text=result.State.TryGetValue("240",out level) ? "バッテリー "+level+"%":"バッテリー未取得";
                foreach(var rule in HeadsetProtocol.Settings) {
                    string key=rule.Key.ToString("x");int value;if(!result.State.TryGetValue(key,out value))continue;
                    if(value<rule.Min || value>rule.Max || (value-rule.Min)%rule.Step!=0){result.State.Remove(key);continue;}
                    var editor=fields[key];var choice=editor as ComboBox;
                    if(choice!=null)choice.SelectedIndex=value-rule.Min;else ((NumericUpDown)editor).Value=rule.Category=="AQG" || rule.Category=="AQM" ? value/10m:value;
                }
                status.Text=request.Action=="read" ? "現在値を取得しました。" : result.Written+" 項目を反映し、機器からの読み戻しで一致を確認しました。";
                if(result.Missing.Count>0)status.Text+=" 一部の項目は応答がなく使用できません。";
            } catch(Exception ex){if(!IsDisposed){snapshot=null;status.Text=ex.Message;}}
            finally {busy=false;if(!IsDisposed)EnableFields();}
        }
        async Task Apply(string[] keys) {
            if(snapshot==null || !snapshot.Success || busy)return;
            var values=new Dictionary<string,int>();var expected=new Dictionary<string,int>();
            foreach(string key in keys) {
                var rule=HeadsetProtocol.Rule(key);var editor=fields[key];var choice=editor as ComboBox;
                int value=choice!=null ? choice.SelectedIndex+rule.Min:(int)(((NumericUpDown)editor).Value*(rule.Category=="AQG" || rule.Category=="AQM"?10:1));
                values[key]=value;expected[key]=snapshot.State[key];
            }
            await Operate(new HeadsetRequest {Action="write",EndpointId=snapshot.EndpointId,Values=values,Expected=expected});
        }
    }
}

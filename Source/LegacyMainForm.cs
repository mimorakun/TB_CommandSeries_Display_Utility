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
    internal sealed class MainForm : Form {
        readonly string[] devices={"KB7","KP7","MC7","Stealth Pro II"};
        readonly Dictionary<string,Button> cards=new Dictionary<string,Button>();
        readonly Label title=new Label(),subtitle=new Label(),status=new Label(),count=new Label();
        readonly ListView list=new ListView();
        readonly Button refresh=new Button(),export=new Button();
        readonly TabControl tabs=new TabControl();
        readonly TabPage connectionPage=new TabPage("接続"),settingsPage=new TabPage("保存済み設定"),audioPage=new TabPage("Windows音量");
        readonly TabPage headsetPage=new TabPage("ヘッドセット設定");readonly HeadsetPanel headset=new HeadsetPanel();
        readonly TabPage mousePage=new TabPage("マウス設定（有線）");readonly MousePanel mouse=new MousePanel();
        readonly TabPage keyboardPage=new TabPage("照明設定");readonly KeyboardPanel keyboard=new KeyboardPanel();
        readonly SettingsPanel settings=new SettingsPanel();readonly AudioPanel audio=new AudioPanel();
        readonly System.Windows.Forms.Timer debounce=new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer closingCheck=new System.Windows.Forms.Timer();
        ScanResult latest; string selected="KB7"; bool scanning,again; IntPtr notification;
        [StructLayout(LayoutKind.Sequential)] struct DeviceFilter {
            public int Size,DeviceType,Reserved; public Guid ClassGuid; public short Name;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr RegisterDeviceNotification(IntPtr recipient,ref DeviceFilter filter,uint flags);
        [DllImport("user32.dll")] static extern bool UnregisterDeviceNotification(IntPtr handle);
        internal MainForm(bool preview) {
            Text="DeviceDesk — 4機種のデバイス管理"; ClientSize=new Size(1080,710);MinimumSize=new Size(980,680);
            BackColor=Color.FromArgb(245,247,250);Font=new Font("Yu Gothic UI",10);AutoScaleMode=AutoScaleMode.Dpi;
            var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Padding=new Padding(24)};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,88));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));Controls.Add(layout);
            var heading=new Label {Text="DeviceDesk   /   デバイス管理",Dock=DockStyle.Fill,Font=new Font(Font.FontFamily,22,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};
            layout.Controls.Add(heading,0,0);layout.SetColumnSpan(heading,2);
            var nav=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(0,0,16,0)};
            layout.Controls.Add(nav,0,1);
            foreach(string device in devices) {
                string key=device;
                var card=new Button {Text=device+"\n未確認",Size=new Size(196,86),TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(14,0,8,0),FlatStyle=FlatStyle.Flat,BackColor=Color.White,Margin=new Padding(0,0,0,12)};
                card.FlatAppearance.BorderColor=Color.FromArgb(215,222,232);card.Click+=(s,e)=>{selected=key;ShowSelected();};nav.Controls.Add(card);cards.Add(device,card);
            }
            nav.Controls.Add(new Label {Text="機器設定は対応するページで変更できます。\n反映後は読み戻して確認します。\nKP7の設定変更は開発中です。",Width=198,Height=110,ForeColor=Color.FromArgb(85,96,111),Margin=new Padding(0,18,0,0)});
            var content=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,BackColor=Color.White,Padding=new Padding(24)};
            foreach(int h in new[]{48,58,44}) content.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            content.RowStyles.Add(new RowStyle(SizeType.Percent,100));content.RowStyles.Add(new RowStyle(SizeType.Absolute,70));layout.Controls.Add(content,1,1);
            title.Dock=DockStyle.Fill;title.Font=new Font(Font.FontFamily,22,FontStyle.Bold);content.Controls.Add(title,0,0);
            subtitle.Dock=DockStyle.Fill;subtitle.ForeColor=Color.FromArgb(85,96,111);content.Controls.Add(subtitle,0,1);
            count.Dock=DockStyle.Fill;count.Font=new Font(Font.FontFamily,11,FontStyle.Bold);content.Controls.Add(count,0,2);
            list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.HideSelection=false;list.GridLines=false;list.BorderStyle=BorderStyle.None;
            list.Columns.Add("PID",62);list.Columns.Add("Usage Page",100);list.Columns.Add("Usage",65);list.Columns.Add("入出力 / Feature",145);list.Columns.Add("状態",230);content.Controls.Add(list,0,3);
            var note=new Label {Text="一覧はWindowsが公開するHID情報です。検出は設定通信の成功を意味しません。\nこの一覧の取得では、機器設定を変更しません。",Dock=DockStyle.Fill,ForeColor=Color.FromArgb(85,96,111),Padding=new Padding(0,14,0,0)};
            content.Controls.Add(note,0,4);
            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Padding=new Padding(0,10,0,0)};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));
            layout.Controls.Add(footer,0,2);layout.SetColumnSpan(footer,2);status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;footer.Controls.Add(status,0,0);
            refresh.Text="再確認";refresh.Dock=DockStyle.Fill;refresh.Click+=async(s,e)=>await RefreshDevices();footer.Controls.Add(refresh,1,0);
            export.Text="診断結果を保存";export.Dock=DockStyle.Fill;export.Enabled=false;export.Click+=(s,e)=>SaveReport();footer.Controls.Add(export,2,0);
            tabs.Dock=DockStyle.Fill;connectionPage.Controls.Add(content);settingsPage.Controls.Add(settings);audioPage.Controls.Add(audio);headsetPage.Controls.Add(headset);mousePage.Controls.Add(mouse);keyboardPage.Controls.Add(keyboard);
            tabs.TabPages.Add(connectionPage);tabs.TabPages.Add(settingsPage);layout.Controls.Add(tabs,1,1);
            tabs.SelectedIndexChanged+=(s,e)=>{if(tabs.SelectedTab==settingsPage)settings.SelectDevice(selected);if(tabs.SelectedTab==audioPage)audio.Reload();};
            debounce.Interval=600;debounce.Tick+=async(s,e)=>{debounce.Stop();await RefreshDevices();};
            closingCheck.Interval=150;closingCheck.Tick+=(s,e)=>{if(!headset.IsBusy && !mouse.IsBusy && !keyboard.IsBusy){closingCheck.Stop();Close();}};
            if(!preview)Shown+=async(s,e)=>await RefreshDevices();ShowSelected();
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e); Guid guid;HidInventory.HidD_GetHidGuid(out guid);
            var filter=new DeviceFilter {Size=Marshal.SizeOf(typeof(DeviceFilter)),DeviceType=5,ClassGuid=guid};
            notification=RegisterDeviceNotification(Handle,ref filter,0);
        }
        protected override void OnHandleDestroyed(EventArgs e) {
            if(notification!=IntPtr.Zero) {UnregisterDeviceNotification(notification);notification=IntPtr.Zero;}
            base.OnHandleDestroyed(e);
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x219 && (m.WParam.ToInt64()==0x8000 || m.WParam.ToInt64()==0x8004)) {debounce.Stop();debounce.Start();}
            base.WndProc(ref m);
        }
        async Task RefreshDevices() {
            if(scanning) {again=true;return;}
            scanning=true;refresh.Enabled=false;export.Enabled=false;status.Text="接続情報を確認しています…";
            try {
                latest=await Task.Run(()=>HidInventory.Scan());
                if(IsDisposed)return;
                foreach(string device in devices) {
                    int n=latest.Endpoints.Count(x=>x.Device==device);
                    cards[device].Text=device+"\n"+(n>0 ? "検出 · "+n+" 接続口" : latest.Errors.Count>0 ? "確認できません" : "未検出");
                }
                status.Text=latest.Errors.Count>0 ? latest.Errors[0] : "最終接続確認 "+DateTime.Now.ToString("HH:mm:ss");
                if(notification==IntPtr.Zero)status.Text+=" · 自動検出通知を利用できません（再確認を利用）";
                ShowSelected();export.Enabled=true;
            } catch(Exception ex) {if(!IsDisposed)status.Text="接続情報の確認に失敗しました: "+ex.Message;}
            finally {
                scanning=false;
                if(!IsDisposed) {refresh.Enabled=true;if(again){again=false;debounce.Start();}}
            }
        }
        void ShowSelected() {
            title.Text=selected;
            subtitle.Text=selected=="Stealth Pro II" ? "ANC・マイク・EQは「ヘッドセット設定」から変更できます。\nWindowsの音量は「Windows音量」で操作します。" : selected=="MC7" ? "DPI・応答速度・照明は「マウス設定（有線）」から変更できます。\n本体をUSBケーブルで接続してください。" : selected=="KB7" ? "照明は「照明設定」から変更できます。\nキー割り当て・アナログ設定の変更は未対応です。" : "照明の現在値は「照明設定」で取得できます。\nKP7の設定変更は、現在読み取り専用です。";
            foreach(var pair in cards) {pair.Value.BackColor=pair.Key==selected ? Color.FromArgb(227,239,255) : Color.White;}
            if(selected=="Stealth Pro II") {if(!tabs.TabPages.Contains(audioPage))tabs.TabPages.Add(audioPage);if(!tabs.TabPages.Contains(headsetPage))tabs.TabPages.Add(headsetPage);}
            else {if(tabs.TabPages.Contains(audioPage))tabs.TabPages.Remove(audioPage);if(tabs.TabPages.Contains(headsetPage))tabs.TabPages.Remove(headsetPage);}
            if(selected=="MC7"){if(!tabs.TabPages.Contains(mousePage))tabs.TabPages.Add(mousePage);}else if(tabs.TabPages.Contains(mousePage))tabs.TabPages.Remove(mousePage);
            if(selected=="KB7" || selected=="KP7"){keyboard.SelectDevice(selected);if(!tabs.TabPages.Contains(keyboardPage))tabs.TabPages.Add(keyboardPage);}else if(tabs.TabPages.Contains(keyboardPage))tabs.TabPages.Remove(keyboardPage);
            if(tabs.SelectedTab==settingsPage)settings.SelectDevice(selected);
            list.BeginUpdate();list.Items.Clear();
            if(latest==null)count.Text="未確認";
            else {
                var rows=latest.Endpoints.Where(x=>x.Device==selected).ToList();
                count.Text=rows.Count>0 ? rows.Count+" 個のHID接続口を検出" : latest.Errors.Count>0 ? "接続情報を確認できませんでした" : "対象のHID接続口は見つかりませんでした";
                foreach(var r in rows)list.Items.Add(new ListViewItem(new[]{r.ProductId,r.UsagePage??"—",r.Usage??"—",r.InputBytes.HasValue ? r.InputBytes+" / "+r.OutputBytes+" / "+r.FeatureBytes : "—",r.Status}));
            }
            list.EndUpdate();
        }
        void SaveReport() {
            if(latest==null)return;
            using(var dialog=new SaveFileDialog {Filter="JSON 診断結果|*.json",FileName="DeviceDesk-diagnostics.json"}) {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try{JsonFiles.Write(dialog.FileName,latest);status.Text="診断結果を保存しました。";}
                catch(Exception ex){MessageBox.Show(this,"保存できませんでした。\n"+ex.Message,"保存エラー",MessageBoxButtons.OK,MessageBoxIcon.Error);}
            }
        }
        internal void RenderPreview(string file) {
            latest=HidInventory.Scan();ShowSelected();
            status.Text="接続情報を取得済み";
            foreach(string device in devices)cards[device].Text=device+"\n"+latest.Endpoints.Count(x=>x.Device==device)+" 接続口";
            StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);ShowInTaskbar=false;
            Show();Application.DoEvents();PerformLayout();
            using(var bitmap=new Bitmap(Width,Height)) {DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(file,System.Drawing.Imaging.ImageFormat.Png);}
        }
        internal void VerifyUi(string directory) {
            Directory.CreateDirectory(directory);
            RenderPreview(Path.Combine(directory,"KB7.png"));
            foreach(string device in devices.Skip(1)) {
                cards[device].PerformClick();Application.DoEvents();
                using(var bitmap=new Bitmap(Width,Height)) {
                    DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
                    bitmap.Save(Path.Combine(directory,device.Replace(" ","-")+".png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            foreach(string device in devices) {
                cards[device].PerformClick();tabs.SelectedTab=settingsPage;Application.DoEvents();
                using(var bitmap=new Bitmap(Width,Height)) {
                    DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
                    bitmap.Save(Path.Combine(directory,device.Replace(" ","-")+"-settings.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                if(device=="Stealth Pro II") {
                    tabs.SelectedTab=audioPage;Application.DoEvents();
                    using(var bitmap=new Bitmap(Width,Height)) {
                        DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
                        bitmap.Save(Path.Combine(directory,"Stealth-Pro-II-audio.png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                tabs.SelectedTab=connectionPage;
            }
            Action<System.Threading.Tasks.Task> complete=task=>{
                var deadline=System.Diagnostics.Stopwatch.StartNew();
                while(!task.IsCompleted && deadline.ElapsedMilliseconds<35000){Application.DoEvents();System.Threading.Thread.Sleep(20);}
                if(!task.IsCompleted)throw new TimeoutException("UI verification timed out");task.GetAwaiter().GetResult();Application.DoEvents();
            };
            Action<string> capture=name=>{
                Application.DoEvents();using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(Path.Combine(directory,name+".png"),System.Drawing.Imaging.ImageFormat.Png);}
            };
            foreach(string device in new[]{"KB7","KP7"}) {
                cards[device].PerformClick();tabs.SelectedTab=keyboardPage;complete(keyboard.ReadForVerification());
                if(!keyboard.VerificationReady)throw new InvalidOperationException(device+" UI read failed");capture(device+"-lighting");
            }
            cards["MC7"].PerformClick();tabs.SelectedTab=mousePage;complete(mouse.ReadForVerification());if(!mouse.VerificationReady)throw new InvalidOperationException("MC7 UI read failed");capture("MC7-dpi");mouse.SelectPageForVerification(1);capture("MC7-polling");mouse.SelectPageForVerification(2);capture("MC7-lighting");
            cards["Stealth Pro II"].PerformClick();tabs.SelectedTab=headsetPage;complete(headset.ReadForVerification());if(!headset.VerificationReady)throw new InvalidOperationException("Headset UI read failed");capture("Stealth-Pro-II-controls");headset.SelectPageForVerification(1);capture("Stealth-Pro-II-microphone");headset.SelectPageForVerification(2);capture("Stealth-Pro-II-assignments");headset.SelectPageForVerification(3);capture("Stealth-Pro-II-eq");
            tabs.SelectedTab=connectionPage;
            cards["KB7"].PerformClick();Application.DoEvents();
            using(var process=System.Diagnostics.Process.GetCurrentProcess()) {
                TimeSpan before=process.TotalProcessorTime;
                var watch=System.Diagnostics.Stopwatch.StartNew();
                using(var context=new ApplicationContext())
                using(var stop=new System.Windows.Forms.Timer {Interval=5000}) {
                    stop.Tick+=(s,e)=>{stop.Stop();context.ExitThread();};
                    stop.Start();Application.Run(context);
                }
                process.Refresh();
                JsonFiles.Write(Path.Combine(directory,"verification.json"),new {
                    UiNavigation="All four device buttons exercised; screenshots captured off-screen",
                    Measurement="Five-second idle sample, window off-screen, not a gaming/audio coexistence test",
                    IdleSampleSeconds=watch.Elapsed.TotalSeconds,
                    CpuPercentOfOneLogicalCore=(process.TotalProcessorTime-before).TotalSeconds/watch.Elapsed.TotalSeconds*100,
                    WorkingSetBytes=process.WorkingSet64,PrivateBytes=process.PrivateMemorySize64,
                    EndpointCounts=latest.Endpoints.GroupBy(x=>x.Device).ToDictionary(x=>x.Key,x=>x.Count()),
                    ScanErrors=latest.Errors
                });
            }
        }
        internal void VerifyClosing(string output) {
            StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);ShowInTaskbar=false;Show();Application.DoEvents();
            cards["Stealth Pro II"].PerformClick();tabs.SelectedTab=headsetPage;
            var pending=headset.ReadForVerification();Close();bool deferred=!IsDisposed;
            var deadline=System.Diagnostics.Stopwatch.StartNew();
            while(!IsDisposed && deadline.ElapsedMilliseconds<35000){Application.DoEvents();System.Threading.Thread.Sleep(20);}
            bool passed=deferred && IsDisposed && pending.IsCompleted;
            JsonFiles.Write(output,new {Passed=passed,CloseWasDeferred=deferred,WindowClosedAfterOperation=IsDisposed,OperationCompleted=pending.IsCompleted,SettingWrites=false});
            if(!passed)throw new InvalidOperationException("Close coordination failed");
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(e.CloseReason==CloseReason.UserClosing && (headset.IsBusy || mouse.IsBusy || keyboard.IsBusy)) {
                e.Cancel=true;status.Text="機器の処理が完了したら閉じます…";closingCheck.Start();
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) {if(disposing){debounce.Dispose();closingCheck.Dispose();}base.Dispose(disposing);}
    }
}

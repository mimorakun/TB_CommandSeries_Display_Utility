using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DeviceDesk {
 internal sealed class TrayResident : ApplicationContext {
  FxCalculatorWindow fxCalculator;
  readonly IDisposable displayInput;readonly NotifyIcon tray;readonly Control dispatcher;readonly ContextMenuStrip menu;readonly Icon icon;
  readonly ModuleWorkerHost moduleWorker;readonly string address;readonly EventWaitHandle openSignal;RegisteredWaitHandle openWait;readonly Action stop;readonly ToolStripMenuItem startup,quit;
  const string RunKey="Software\\Microsoft\\Windows\\CurrentVersion\\Run",RunName="DisplayDesk";
  [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr handle);
  internal TrayResident(string url,Action stopAction) {
   FxDesktopBridge.Execute=RunFx;
   address=url;stop=stopAction;dispatcher=new Control();IntPtr unused=dispatcher.Handle;displayInput=DisplayUpdateIdle.Listen(unused);SystemEvents.PowerModeChanged+=DisplayPowerChanged;moduleWorker=new ModuleWorkerHost(dispatcher,url);UserModuleExecutionBridge.Evaluate=moduleWorker.Evaluate;openSignal=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\DisplayDesk.OpenWindow");openWait=ThreadPool.RegisterWaitForSingleObject(openSignal,(state,timedOut)=>{if(!dispatcher.IsDisposed)try{dispatcher.BeginInvoke(new Action(OpenSettings));}catch(InvalidOperationException){}},null,Timeout.Infinite,false);
   using(var bitmap=new Bitmap(32,32))using(var g=Graphics.FromImage(bitmap))using(var blue=new SolidBrush(Color.FromArgb(57,75,210)))using(var font=new Font("Segoe UI",20,FontStyle.Bold,GraphicsUnit.Pixel)) {
    g.Clear(Color.Transparent);g.FillEllipse(blue,1,1,30,30);g.DrawString("D",font,Brushes.White,6,2);IntPtr handle=bitmap.GetHicon();try{icon=(Icon)Icon.FromHandle(handle).Clone();}finally{DestroyIcon(handle);}
   }
   menu=new ContextMenuStrip();menu.Opening+=(sender,e)=>{menu.Items[0].Text=LanguageFiles.T("設定画面を開く");startup.Text=LanguageFiles.T("Windows起動時に常駐する");quit.Text=LanguageFiles.T("エディターを終了");};menu.Items.Add("設定画面を開く",null,(s,e)=>OpenSettings());menu.Items.Add(new ToolStripSeparator());
   startup=new ToolStripMenuItem("Windows起動時に常駐する");startup.Checked=StartsWithWindows();startup.Click+=(s,e)=>ToggleStartup();menu.Items.Add(startup);menu.Items.Add(new ToolStripSeparator());
   quit=new ToolStripMenuItem("エディターを終了");quit.Click+=(s,e)=>{quit.Enabled=false;tray.Text="非公式ディスプレイエディター — 終了中";stop();};menu.Items.Add(quit);
   tray=new NotifyIcon{Icon=icon,Text="非公式ディスプレイエディター（常駐中）",ContextMenuStrip=menu,Visible=true};tray.DoubleClick+=(s,e)=>OpenSettings();
  }
  string RunFx(FxDisplayedRate quote,bool calculator){if(dispatcher.IsDisposed)throw new IOException("エディターは終了しています。");if(dispatcher.InvokeRequired)return (string)dispatcher.Invoke(new Func<string>(()=>RunFx(quote,calculator)));FxConversion.Rate(quote);FxCalculatorWindow.CopyNumber(FxConversion.Text(FxConversion.Rate(quote)));if(calculator){if(fxCalculator==null||fxCalculator.IsDisposed)fxCalculator=new FxCalculatorWindow();fxCalculator.SelectRate(quote);}return calculator?"レートをコピーし、換算電卓を開きました。":"レートをコピーしました。";}
  void DisplayPowerChanged(object sender,PowerModeChangedEventArgs e){if(e.Mode==PowerModes.Suspend)DisplayUpdateIdle.Suspend();else if(e.Mode==PowerModes.Resume)DisplayUpdateIdle.Resume();}
  static string StartupCommand {get{return "\""+HostProcess.ExecutablePath+"\" --background";}}
  static bool StartsWithWindows(){try{using(var key=Registry.CurrentUser.OpenSubKey(RunKey))return key!=null && string.Equals(key.GetValue(RunName) as string,StartupCommand,StringComparison.OrdinalIgnoreCase);}catch(System.Security.SecurityException){return false;}}
  void ToggleStartup(){try{using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){if(StartsWithWindows())key.DeleteValue(RunName,false);else key.SetValue(RunName,StartupCommand,RegistryValueKind.String);}startup.Checked=StartsWithWindows();}catch(Exception ex){MessageBox.Show("自動起動の設定を変更できませんでした。\n"+ex.Message,"DeviceDesk",MessageBoxButtons.OK,MessageBoxIcon.Information);}}
  internal void OpenSettings(){DesktopWindow.Open(address);}
  internal void Finish(){if(!dispatcher.IsDisposed)try{dispatcher.BeginInvoke(new Action(()=>ExitThread()));}catch(InvalidOperationException){}}
  internal static void Run(string url,bool openBrowser,Action listen,Action stop) {
   Application.EnableVisualStyles();Exception failure=null;
   using(var resident=new TrayResident(url,stop)){
    var thread=new Thread(()=>{try{listen();}catch(Exception ex){failure=ex;}finally{resident.Finish();}}){IsBackground=true,Name="DeviceDesk local connection"};thread.Start();
    if(openBrowser)resident.OpenSettings();Application.Run(resident);thread.Join(3000);
   }
   if(failure!=null)throw new IOException("ローカル接続を終了しました。",failure);
  }
  protected override void Dispose(bool disposing){if(disposing){SystemEvents.PowerModeChanged-=DisplayPowerChanged;displayInput.Dispose();FxDesktopBridge.Execute=null;if(fxCalculator!=null)fxCalculator.Dispose();UserModuleExecutionBridge.Evaluate=null;moduleWorker.Dispose();DesktopWindow.CloseAll();if(openWait!=null)openWait.Unregister(null);openSignal.Dispose();tray.Visible=false;tray.Dispose();menu.Dispose();icon.Dispose();dispatcher.Dispose();}base.Dispose(disposing);}
 }
}

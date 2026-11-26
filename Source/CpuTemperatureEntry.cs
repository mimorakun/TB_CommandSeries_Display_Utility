using System;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;
namespace DeviceDesk {
 internal sealed class CpuHostRequest {public string Token {get;set;}public int OwnerId {get;set;}public long OwnerStart {get;set;}public string UserSid {get;set;}}
 internal static class CpuTemperatureEntry {
  [STAThread]static int Main(){try{string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalState","cpu-host-request.json");if(!File.Exists(path)||new FileInfo(path).Length>4096)throw new IOException("先にDeviceDeskの「CPU温度を有効にする」を押してください。");var q=new JavaScriptSerializer().Deserialize<CpuHostRequest>(File.ReadAllText(path));if(q==null||q.Token==null||q.OwnerId<=0||q.OwnerStart<=0||q.UserSid==null)throw new IOException("温度補助の接続情報が不正です。");return CpuTemperatureHost.Run(q.Token,q.OwnerId,q.OwnerStart,q.UserSid);}catch(Exception ex){MessageBox.Show("CPU温度の補助機能を終了しました。\n"+ex.Message,"DeviceDesk CPU温度補助",MessageBoxButtons.OK,MessageBoxIcon.Information);return 2;}}
 }
}

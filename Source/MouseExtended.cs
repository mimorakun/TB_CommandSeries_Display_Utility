// Additional MC7 codecs and wireless handshake adapted from mc7_studio, GPL-3.0.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace DeviceDesk {
    internal static class MouseExtended {
        internal static readonly int[] Selectors={0x10,0x2a,0x1a,0x24,0x05,0x26,0x2b,0x09,0x15,0x16,0x25,0x12,0x29};
        internal static readonly Dictionary<string,int> Groups=new Dictionary<string,int>{{"debounce",0x1a},{"haptic",0x24},{"standby",5},{"eco",0x26},{"screen",0x2b},{"primary",0x15},{"shift",0x16}};
        internal static readonly int[] Slots={0,1,2,3,4,5,6,7,8,10,11};
        internal static readonly int[] Actions={0,0x0101,0x0102,0x0103,0x0104,0x0105,0x0106,0x0107,0x0108,0x0109,0x010a,0x0201,0x0202,0x0203,0x020d,0x0302,0x0303,0x0304,0x0305,0x0306,0x0307,0x0308,0x0801,0x0802,0x0803,0x0a01,0x0a03};
        static int Value(MouseRequest q,string key,int min,int max) {int v;if(q.Values==null || !q.Values.TryGetValue(key,out v) || v<min || v>max)throw new InvalidDataException("設定値が範囲外です: "+key);return v;}
        internal static byte[] Build(MouseRequest q,MouseResult s) {
            var required=new Dictionary<string,string[]>{{"angle",new[]{"Angle","AngleEnabled","Snapping"}},{"debounce",new[]{"Debounce"}},{"haptic",new[]{"Haptic"}},{"standby",new[]{"Standby"}},{"screen",new[]{"ScreenBrightness","ScreenTimeout"}}};
            if(required.ContainsKey(q.Action) && (q.Values==null || q.Values.Count!=required[q.Action].Length || required[q.Action].Any(k=>!q.Values.ContainsKey(k))))throw new InvalidDataException("設定項目の指定が一致しません。");
            if(q.Action=="angle")return MouseProtocol.Report(0x10,0x11,(byte)(q.Profile|(Value(q,"AngleEnabled",0,1)==0?0xa0:0)),unchecked((byte)Value(q,"Angle",-30,30)),(byte)Value(q,"Snapping",0,1),0);
            int selector=Groups[q.Action];byte[] raw=Convert.FromBase64String(s.ExtraRaw[q.Action]);
            if(q.Action=="primary" || q.Action=="shift") {
                if(q.Values==null || q.Values.Count==0 || q.Values.Keys.Any(k=>!Slots.Any(slot=>k=="Button"+slot)))throw new InvalidDataException("ボタンの変更指定が不正です。");
                byte[] records=raw.Skip(4).Take(48).ToArray();
                foreach(var entry in q.Values){int slot=int.Parse(entry.Key.Substring(6)),code=entry.Value;if(!Actions.Contains(code))throw new InvalidDataException("未対応のボタン機能です。");records[4*slot]=records[4*slot+1]=0;records[4*slot+2]=(byte)code;records[4*slot+3]=(byte)(code>>8);}
                if(q.Action=="primary" && new[]{0x0101,0x0102}.Any(code=>!Slots.Any(slot=>records[4*slot]==0 && records[4*slot+1]==0 && (records[4*slot+2]|records[4*slot+3]<<8)==code)))throw new InvalidDataException("通常レイヤーには左クリックと右クリックを残してください。");
                byte[] report=MouseProtocol.Report(0x10,(byte)selector,(byte)q.Profile);Array.Copy(records,0,report,3,48);return report;
            }
            if(q.Action=="debounce"){byte v=(byte)Value(q,"Debounce",0,10);return MouseProtocol.Report(0x10,0x1a,v,v,0);}
            if(q.Action=="haptic")return MouseProtocol.Report(0x10,0x24,(byte)Value(q,"Haptic",0,3),0);
            if(q.Action=="standby")return MouseProtocol.Report(0x10,5,(byte)Value(q,"Standby",1,30),0);
            if(q.Action=="eco")throw new InvalidDataException("ECOは他の省電力設定との組み合わせを確認できていないため、現在は表示のみです。");
            int brightness=Value(q,"ScreenBrightness",20,100),timeout=Value(q,"ScreenTimeout",0,30);
            if(brightness%20!=0 || !new[]{0,1,2,3,4,5,10,15,20,25,30}.Contains(timeout))throw new InvalidDataException("画面設定の値が不正です。");
            return MouseProtocol.Report(0x10,0x2b,(byte)brightness,(byte)timeout,0);
        }
        internal static void DecodeExtra(MouseResult s,string group,byte[] raw) {
            int selector=Groups[group],length=group=="primary"||group=="shift"?64:group=="debounce"||group=="screen"?6:5;
            if(raw.Length!=64 || raw[0]!=0x10 || raw[1]!=selector || raw[2]!=0 || raw.Skip(length).Any(b=>b!=0))throw new InvalidDataException("追加設定の応答形式が一致しません: "+group);
            var values=new Dictionary<string,int>();
            if(length==64){if(raw[3]!=s.Profile)throw new InvalidDataException("ボタンのプロファイルが一致しません。");foreach(int slot in Slots)values["Button"+slot]=raw[4+slot*4]==0 && raw[5+slot*4]==0 ? raw[6+slot*4]|raw[7+slot*4]<<8:-1;}
            else if(group=="debounce"){if(raw[3]>10 || raw[4]>10)throw new InvalidDataException("未対応のデバウンス値です。");values["Debounce"]=raw[3];values["DebounceSecondary"]=raw[4];}
            else if(group=="haptic"){if(raw[3]>3)throw new InvalidDataException("未対応の振動値です。");values["Haptic"]=raw[3];}
            else if(group=="standby"){if(raw[3]<1 || raw[3]>30)throw new InvalidDataException("未対応の待機値です。");values["Standby"]=raw[3];}
            else if(group=="eco"){if(raw[3]>1)throw new InvalidDataException("未対応のECO値です。");values["Eco"]=raw[3];}
            else {if(raw[3]>100 || raw[4]>30)throw new InvalidDataException("未対応の画面設定です。");values["ScreenBrightness"]=raw[3];values["ScreenTimeout"]=raw[4];}
            s.ExtraRaw[group]=Convert.ToBase64String(raw.Take(length).ToArray());foreach(var item in values)s.Extra[(length==64?group+".":"")+item.Key]=item.Value;
        }
        static MouseResult Read(MouseSession session,int profile,string endpoint) {
            byte[] raw=session.Read(0x10,profile);var s=MouseProtocol.Decode(raw,profile);s.Connection=session.Wireless?"wireless":"usb";s.EndpointId=endpoint;
            s.StageColors=Enumerable.Range(0,5).Select(i=>raw[13+7*i]<<16|raw[14+7*i]<<8|raw[15+7*i]).ToArray();s.Indicator=raw[16]==1;
            s.Polling=MouseProtocol.Rates[raw[session.Wireless?5:4]];
            s.Extra=new Dictionary<string,int>();s.ExtraRaw=new Dictionary<string,string>();
            if(raw[6]<=1 && raw[8]<=1 && unchecked((sbyte)raw[7])>=-30 && unchecked((sbyte)raw[7])<=30){s.Extra["Snapping"]=raw[6];s.Extra["Angle"]=unchecked((sbyte)raw[7]);s.Extra["AngleEnabled"]=raw[8];}
            int firmware=0;
            try{byte[] status=session.Read(9,0);if(status.Take(12).Skip(2).Sum(b=>(int)b)%256==0 && !status.Skip(12).Any(b=>b!=0) && (status[3]&15)<=9 && (status[3]>>4)<=9 && (status[4]&15)<=9 && (status[4]>>4)<=9){firmware=((status[4]>>4)*10+(status[4]&15))*100+(status[3]>>4)*10+(status[3]&15);if(status[9]<=100)s.Extra["Battery"]=status[9];}}catch(Exception){}
            try {
                byte[] light=session.Read(0x2a,profile);
                if(session.Wireless && firmware==509 && light[12]==0 && light[4]<=1 && !light.Skip(12).Any(b=>b!=0)) {
                    if(!light.SequenceEqual(session.Read(0x2a,profile)))throw new IOException("無線照明の2回の読み取りが一致しません。");
                    s.ReceiverLighting=true;s.LightingRaw=Convert.ToBase64String(light.Take(12).ToArray());s.Effect=light[4]==0?0:light[7];s.Brightness=(light[6]*100+127)/255;s.Speed=light[8];s.Color=light[9]<<16|light[10]<<8|light[11];s.LedTimeout=light[5];
                } else {MouseProtocol.Lighting(s,light);s.LedTimeout=light[Convert.FromBase64String(s.LightingRaw).Length==13?5:4];}
            }catch(Exception ex){s.Warning="照明は取得できません: "+ex.Message;}
            var errors=new List<string>();foreach(var group in Groups)try{DecodeExtra(s,group.Key,session.Read(group.Value,group.Value==0x15||group.Value==0x16?profile:0));}catch(Exception){errors.Add(group.Key);}
            if(errors.Count>0)s.Warning=(s.Warning??"")+" 取得できない追加項目: "+string.Join(", ",errors);
            return s;
        }
        static string Signature(MouseResult s,string group) {return group=="angle"?s.SensorRaw: s.ExtraRaw.ContainsKey(group)?s.ExtraRaw[group]:null;}
        internal static MouseResult Execute(MouseRequest q) {
            bool written=false;
            try {
                if(q==null || q.Profile<0 || q.Profile>4 || !new[]{"read","dpi","polling","lighting","angle"}.Concat(Groups.Keys).Contains(q.Action) || !new[]{null,"","auto","usb","wireless"}.Contains(q.Connection))throw new InvalidDataException("MC7の操作指定が不正です。");
                if(System.Diagnostics.Process.GetProcessesByName("Turtle Beach Swarm II").Length>0 || System.Diagnostics.Process.GetProcessesByName("MC7-Studio").Length>0)throw new IOException("Swarm IIとMC7 Studioを終了してから操作してください。");
                var scan=HidInventory.Scan();if(scan.Errors.Count>0)throw new IOException(scan.Errors[0]);
                var controls=scan.Endpoints.Where(e=>e.Device=="MC7" && new[]{"502C","502E"}.Contains(e.ProductId) && e.UsagePage=="FF01" && e.Usage=="0001" && e.FeatureBytes==64).ToList();
                if(!string.IsNullOrEmpty(q.EndpointId))controls=controls.Where(e=>e.EndpointId==q.EndpointId).ToList();
                else if(q.Connection=="wireless" || q.Connection=="usb")controls=controls.Where(e=>e.ProductId==(q.Connection=="wireless"?"502E":"502C")).ToList();
                else if(controls.Any(e=>e.ProductId=="502C"))controls=controls.Where(e=>e.ProductId=="502C").ToList();
                if(controls.Count!=1)throw new IOException("MC7の接続を1台に絞れません。接続方法を選び直し、現在値を取得してください。");
                var target=controls[0];var notifications=scan.Endpoints.Where(e=>e.Device=="MC7" && e.ProductId==target.ProductId && e.UsagePage=="FF01" && e.Usage=="0001" && e.InputBytes==8).ToList();
                if(notifications.Count!=1)throw new IOException("MC7の応答口を1つに絞れません。");
                using(var session=new MouseSession(target,notifications[0])) {
                    session.Configure();var current=Read(session,q.Profile,target.EndpointId);
                    if(q.Action!="read") {
                        byte[] packet;bool skip;
                        if(q.Action=="dpi" || q.Action=="polling" || q.Action=="angle") {
                            if(q.SensorBaseline!=current.SensorRaw)throw new IOException("センサー設定が変わりました。現在値を読み直してください。");
                            if(q.Action=="dpi"){packet=MouseProtocol.DpiReport(q,current);skip=q.Dpi.SequenceEqual(current.Dpi)&&q.Enabled.SequenceEqual(current.Enabled)&&q.CurrentStage==current.CurrentStage&&(q.StageColors==null||q.StageColors.SequenceEqual(current.StageColors))&&(!q.Indicator.HasValue||q.Indicator==current.Indicator);}
                            else if(q.Action=="angle"){if(!current.Extra.ContainsKey("Angle"))throw new IOException("角度設定を取得できません。");packet=Build(q,current);skip=q.Values.All(v=>current.Extra.ContainsKey(v.Key)&&current.Extra[v.Key]==v.Value);}
                            else{int rate=Array.IndexOf(MouseProtocol.Rates,q.Polling);if(rate<0)throw new InvalidDataException("未対応の応答速度です。");packet=MouseProtocol.Report(0x10,0x10,(byte)q.Profile,(byte)(rate|(q.MotionSync?16:0)),0);skip=q.Polling==current.Polling&&q.MotionSync==current.MotionSync;}
                        } else if(q.Action=="lighting") {
                            if(current.LightingRaw==null || q.LightingBaseline!=current.LightingRaw)throw new IOException("照明設定が変わったか取得できません。現在値を読み直してください。");packet=MouseProtocol.LightingReport(q,current);skip=q.Effect==current.Effect&&q.Speed==current.Speed&&q.Color==current.Color&&q.Brightness==current.Brightness&&(!q.LedTimeout.HasValue||q.LedTimeout==current.LedTimeout);
                        } else {
                            string signature=Signature(current,q.Action);if(signature==null || q.ExtraBaseline!=signature)throw new IOException("追加設定が変わったか取得できません。現在値を読み直してください。");
                            packet=Build(q,current);string prefix=q.Action=="primary"||q.Action=="shift"?q.Action+".":"";
                            skip=q.Values.All(v=>current.Extra.ContainsKey(prefix+v.Key)&&current.Extra[prefix+v.Key]==v.Value);
                            if(q.Action=="debounce")skip=skip&&current.Extra["DebounceSecondary"]==q.Values["Debounce"];
                        }
                        if(!skip){written=true;session.Send(packet);Thread.Sleep(120);if(q.Action=="polling" && session.Wireless)session.PrepareReadback();}
                        var after=Read(session,q.Profile,target.EndpointId);bool match;
                        if(q.Action=="dpi")match=q.Dpi.SequenceEqual(after.Dpi)&&q.Enabled.SequenceEqual(after.Enabled)&&q.CurrentStage==after.CurrentStage&&(q.StageColors==null||q.StageColors.SequenceEqual(after.StageColors))&&(!q.Indicator.HasValue||q.Indicator==after.Indicator);
                        else if(q.Action=="polling")match=q.Polling==after.Polling&&q.MotionSync==after.MotionSync;
                        else if(q.Action=="lighting")match=after.LightingRaw!=null&&q.Effect==after.Effect&&q.Brightness==after.Brightness&&q.Speed==after.Speed&&q.Color==after.Color&&(!q.LedTimeout.HasValue||q.LedTimeout==after.LedTimeout);
                        else {string prefix=q.Action=="primary"||q.Action=="shift"?q.Action+".":"";match=q.Values.All(v=>after.Extra.ContainsKey(prefix+v.Key)&&after.Extra[prefix+v.Key]==v.Value);if(q.Action=="debounce")match=match&&after.Extra.ContainsKey("DebounceSecondary")&&after.Extra["DebounceSecondary"]==q.Values["Debounce"];}
                        if(!match)throw new IOException("MC7設定の読み戻しが一致しません。現在値を再取得してください。");current=after;
                    }
                    current.Success=true;current.Written=written;return current;
                }
            }catch(Exception ex){return new MouseResult{Success=false,Error=ex.Message+(written?" 設定が変更済みの可能性があります。":""),Written=written};}
        }
    }
}

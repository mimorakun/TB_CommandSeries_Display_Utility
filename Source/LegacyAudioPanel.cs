using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DeviceDesk {
    internal sealed class AudioPanel : UserControl {
        readonly ComboBox devices=new ComboBox();readonly TrackBar volume=new TrackBar();readonly Label value=new Label(),status=new Label();
        readonly Button apply=new Button(),mute=new Button();bool? muted;
        internal AudioPanel() {
            Dock=DockStyle.Fill;BackColor=Color.White;
            var layout=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(18),RowCount=6,ColumnCount=1};
            foreach(int h in new[]{70,42,44,60,52})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(layout);
            layout.Controls.Add(new Label {Dock=DockStyle.Fill,Text="Windowsの音声デバイスの音量・ミュートを操作します。\n機器内EQ・ANC・ゲーム/チャット比率の変更には未対応です。"},0,0);
            devices.Dock=DockStyle.Fill;devices.DropDownStyle=ComboBoxStyle.DropDownList;devices.SelectedIndexChanged+=(s,e)=>ReadCurrent();layout.Controls.Add(devices,0,1);
            value.Dock=DockStyle.Fill;value.Text="音量 —";value.Padding=new Padding(0,10,0,0);layout.Controls.Add(value,0,2);
            volume.Dock=DockStyle.Fill;volume.Maximum=100;volume.TickFrequency=10;volume.Enabled=false;volume.ValueChanged+=(s,e)=>value.Text="音量 "+volume.Value+"%（反映ボタンで変更）";layout.Controls.Add(volume,0,3);
            var buttons=new FlowLayoutPanel {Dock=DockStyle.Fill};
            apply.Text="音量を反映";apply.AutoSize=true;apply.Enabled=false;apply.Click+=(s,e)=>Write(false);buttons.Controls.Add(apply);
            mute.Text="ミュート切替";mute.AutoSize=true;mute.Enabled=false;mute.Click+=(s,e)=>Write(true);buttons.Controls.Add(mute);
            var reload=new Button {Text="現在値を再取得",AutoSize=true};reload.Click+=(s,e)=>Reload();buttons.Controls.Add(reload);layout.Controls.Add(buttons,0,4);
            status.Dock=DockStyle.Fill;status.ForeColor=Color.FromArgb(85,96,111);layout.Controls.Add(status,0,5);
        }
        internal void Reload() {
            string selected=devices.SelectedItem is AudioDevice ? ((AudioDevice)devices.SelectedItem).Id:null;
            devices.Items.Clear();volume.Enabled=apply.Enabled=mute.Enabled=false;muted=null;
            try {
                foreach(var device in WindowsAudio.List())devices.Items.Add(device);
                if(devices.Items.Count==0){status.Text="対象のWindows音声デバイスが見つかりませんでした。";value.Text="音量 —";return;}
                int index=0;for(int i=0;i<devices.Items.Count;i++)if(((AudioDevice)devices.Items[i]).Id==selected)index=i;
                devices.SelectedIndex=index;
            } catch(Exception ex){status.Text="音声デバイスを取得できません: "+ex.Message;}
        }
        void ReadCurrent() {
            volume.Enabled=apply.Enabled=mute.Enabled=false;muted=null;
            if(!(devices.SelectedItem is AudioDevice))return;
            try {
                var state=WindowsAudio.Read((AudioDevice)devices.SelectedItem);volume.Value=state.Item1;muted=state.Item2;
                value.Text="現在の音量 "+state.Item1+"%";mute.Text=state.Item2 ? "ミュートを解除" : "ミュートにする";
                volume.Enabled=apply.Enabled=mute.Enabled=true;status.Text="現在値を取得しました。選択した音声デバイスだけを操作します。";
            } catch(Exception ex){status.Text="現在値を取得できません: "+ex.Message;}
        }
        void Write(bool toggleMute) {
            var target=devices.SelectedItem as AudioDevice;if(target==null || !muted.HasValue)return;
            try {
                if(toggleMute)WindowsAudio.SetMute(target,!muted.Value);else WindowsAudio.SetVolume(target,volume.Value);
                ReadCurrent();status.Text="変更を反映し、現在値を再取得しました。";
            } catch(Exception ex){status.Text="反映できません: "+ex.Message;}
        }
    }
}

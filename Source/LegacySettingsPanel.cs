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
    internal sealed class SettingsPanel : UserControl {
        readonly ComboBox files=new ComboBox();readonly ListView keys=new ListView();readonly Label message=new Label();
        string device;
        internal SettingsPanel() {
            Dock=DockStyle.Fill;BackColor=Color.White;
            var layout=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=4,ColumnCount=1,Padding=new Padding(12)};
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,68));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,58));Controls.Add(layout);
            var top=new FlowLayoutPanel {Dock=DockStyle.Fill};
            var reload=new Button {Text="保存内容を再確認",AutoSize=true};reload.Click+=(s,e)=>SelectDevice(device);
            var backup=new Button {Text="設定をバックアップ",AutoSize=true};backup.Click+=(s,e)=>SaveBackup();top.Controls.Add(reload);top.Controls.Add(backup);
            top.SetFlowBreak(backup,true);
            top.Controls.Add(new Label {Text="PC内の保存内容です。機器の現在値とは異なる場合があります。",AutoSize=true,Margin=new Padding(0,8,0,0)});
            layout.Controls.Add(top,0,0);files.Dock=DockStyle.Fill;files.DropDownStyle=ComboBoxStyle.DropDownList;files.SelectedIndexChanged+=(s,e)=>LoadSchema();layout.Controls.Add(files,0,1);
            keys.Dock=DockStyle.Fill;keys.View=View.Details;keys.FullRowSelect=true;keys.BorderStyle=BorderStyle.None;
            keys.Columns.Add("グループ",100);keys.Columns.Add("保存項目",270);keys.Columns.Add("形式",95);keys.Columns.Add("大きさ",110);layout.Controls.Add(keys,0,2);
            message.Dock=DockStyle.Fill;message.Padding=new Padding(0,10,0,0);message.ForeColor=Color.FromArgb(85,96,111);layout.Controls.Add(message,0,3);
        }
        internal void SelectDevice(string value) {
            device=value;files.Items.Clear();keys.Items.Clear();if(value==null)return;
            try {
                foreach(string p in LocalSettings.Files(device).Where(p=>p.EndsWith(".ini",StringComparison.OrdinalIgnoreCase)))files.Items.Add(Path.GetFileName(p));
                if(files.Items.Count>0)files.SelectedIndex=0;
                else message.Text="保存済み設定は見つかりませんでした。";
            } catch(Exception ex){message.Text="保存内容を確認できません: "+ex.Message;}
        }
        void LoadSchema() {
            keys.Items.Clear();if(files.SelectedItem==null)return;
            try {
                var rows=LocalSettings.Schema(Path.Combine(LocalSettings.DirectoryPath,files.SelectedItem.ToString()));
                keys.BeginUpdate();foreach(var row in rows)keys.Items.Add(new ListViewItem(row));keys.EndUpdate();
                message.Text=rows.Count+" 件の保存項目。元の設定は変更していません。";
            } catch(Exception ex){message.Text="読み込めません: "+ex.Message;}
        }
        void SaveBackup() {
            using(var dialog=new SaveFileDialog {Filter="設定バックアップ|*.zip",FileName="DeviceDesk-"+device.Replace(" ","-")+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip"}) {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                string temporary=dialog.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
                try {
                    LocalSettings.Backup(device,temporary);
                    if(File.Exists(dialog.FileName))File.Replace(temporary,dialog.FileName,null);
                    else File.Move(temporary,dialog.FileName);
                    message.Text="バックアップを保存しました。元の設定は変更していません。";
                } catch(Exception ex) {
                    if(File.Exists(temporary))try{File.Delete(temporary);}catch(IOException){}
                    message.Text="保存できません: "+ex.Message;
                }
            }
        }
    }

}

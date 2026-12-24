using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ultimate2Lab
{
    sealed partial class Dashboard
    {
        readonly Button review=new Button(),rehearse=new Button();
        bool updating,tested;
        UpdatePlan plan;
        void ClearPlan() { plan=null; tested=false; }

        sealed class ReviewDialog : Form
        {
            public readonly TextBox Input=new TextBox();
            public readonly Button Confirm=new Button();
            readonly bool previewDialog;
            protected override bool ShowWithoutActivation=>previewDialog;
            public ReviewDialog(Dashboard ui,UpdatePlan p,bool rehearsal)
            {
                previewDialog=ui.preview;
                var d=p.Current.Device;
                bool controller=d==Target.Controller;
                Text="Ultimate 2 Lab   /   "+(rehearsal?"Restart test":p.Action+" review");
                AutoScaleMode=AutoScaleMode.None;
                FormBorderStyle=FormBorderStyle.FixedDialog;
                StartPosition=FormStartPosition.CenterParent;
                MaximizeBox=MinimizeBox=false;
                BackColor=Ink;
                ClientSize=new Size(ui.U(712),ui.U(496));
                void Place(Control c,int x,int y,int w,int h)
                {
                    c.SetBounds(ui.U(x),ui.U(y),ui.U(w),ui.U(h));
                    Controls.Add(c);
                }
                void LineOf(string text,int y,int size,Color color,bool bold=false,int height=26)
                {
                    var l=new Label{Text=text,Font=ui.FontOf(size,bold),ForeColor=color,UseMnemonic=false,
                        TextAlign=ContentAlignment.MiddleLeft};
                    Place(l,26,y,660,height);
                }
                LineOf(d.Label+"  /  "+d.Firmware+"     ·     "+p.Current.Kind,16,15,Mint,true);
                LineOf(rehearsal?"Test USB restart":p.Restore?"Restore stock firmware":controller?
                    "Install wireless startup change":"Install fine stick reports",48,25,TextColor,true,40);
                string effect=rehearsal?"The device will enter update mode, then restart. No sectors will be erased.":
                    controller ? (p.Restore?"Home starts XInput. B + Home starts wireless HID.":
                    "Home starts wireless HID. B + Home starts XInput.") :
                    (p.Restore?"Returns to standard 8-bit HID axes and removes the extra stick data.":
                    "Adds fine stick data alongside the standard 8-bit axes in wireless HID.");
                LineOf(effect,98,16,TextColor,false,46);
                LineOf(rehearsal?"The app compares all 128 KiB before, during and after the restart.":
                    controller?"This changes the controller only. The receiver and Steam stay as they are.":
                    p.Restore?"The controller startup mode and Steam stay as they are.":
                    "Steam stays unchanged. Using fine data requires a compatible reader.",146,15,Muted,false,38);
                var r=p.Recipe;
                LineOf(rehearsal?"Flash writes    /    None":
                    $"Changes    /    {r.Changes} bytes      ·      Two 4 KiB sectors at 0x{r.First:X5} and 0x{r.Last:X5}",
                    195,15,TextColor,true);
                LineOf("Stock backup    /    "+p.Stock.Created.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+
                    "      ·      SHA-256  "+p.Stock.Digest.Substring(0,16)+"…",223,15,Muted);
                LineOf(rehearsal?"Keep this device connected. Leave all other 8BitDo devices unplugged.":
                    "Losing power or USB during a write can leave this device unusable.",264,16,Amber,true,40);
                LineOf(rehearsal?"A successful restart cannot prove that recovery will work after a failed write.":
                    "Keep USB connected. Recovery after an interrupted write is unproven.",304,15,Amber,false,36);
                var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel};
                CancelButton=cancel;
                Confirm.Text=rehearsal?"Test restart":p.Restore?"Restore stock":"Install patch";
                Confirm.DialogResult=DialogResult.OK;
                Confirm.Enabled=rehearsal;
                foreach(var b in new[]{cancel,Confirm})
                {
                    b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
                    b.Font=ui.FontOf(15,true); b.Cursor=Cursors.Hand;
                    b.UseVisualStyleBackColor=false;
                    b.ForeColor=b==cancel?TextColor:Ink;
                    b.BackColor=b==cancel?Line:rehearsal?Mint:Amber;
                }
                if(!rehearsal)
                {
                    LineOf("Type "+p.Phrase+" to enable the final button.",346,15,TextColor,true);
                    Input.Font=ui.FontOf(18); Input.BackColor=Card; Input.ForeColor=TextColor;
                    Input.BorderStyle=BorderStyle.FixedSingle;
                    Input.TextChanged+=(s,e)=>Confirm.Enabled=Input.Text==p.Phrase;
                    Place(Input,28,379,656,32);
                }
                else Input.Dispose();
                Place(cancel,330,430,145,42);
                Place(Confirm,488,430,196,42);
                ActiveControl=cancel;
            }
        }

        async void Review(bool rehearsal)
        {
            var item=plan;
            if(preview || !firmwareView || !available || updating || backupCancel!=null ||
               item==null || item.Current.Device!=parts[selected] || rehearsal==tested) return;
            try
            {
                item.RecheckFiles();
                using(var dialog=new ReviewDialog(this,item,rehearsal))
                {
                    if(dialog.ShowDialog(this)!=DialogResult.OK || (!rehearsal && dialog.Input.Text!=item.Phrase)) return;
                }
                if(plan!=item || !available || item.Current.Device!=parts[selected] || rehearsal==tested)
                    throw new IOException("Connection changed. Make a fresh backup.");
                updating=true;
                selection++;
                int id=++job;
                percent=0;
                confirmCable.Checked=false;
                UpdateFirmwareActions();
                FirmwareMessage("Checking the device and backup…");
                IProgress<Tuple<int,string>> ui=new Progress<Tuple<int,string>>(p=>{
                    if(id!=job || !updating) return;
                    percent=p.Item1;
                    FirmwareMessage(item.Current.Device.Label+"  ·  "+p.Item2);
                });
                await Task.Run(()=>DeviceJob.Run(item,rehearsal,(n,msg)=>ui.Report(Tuple.Create(n,msg))));
                percent=100;
                if(rehearsal)
                {
                    tested=true;
                    FirmwareMessage("Restart verified. No flash writes. Review the "+(item.Restore?"restore":"installation")+" when ready.");
                }
                else
                {
                    ClearPlan();
                    FirmwareMessage(item.Current.Device.Label+(item.Restore?" restored to stock":" patch installed")+
                        ". Verified 128 KiB after restart. Back up again to refresh the cards.");
                }
            }
            catch(Exception ex)
            {
                ClearPlan(); percent=0;
                FirmwareMessage("Stopped. "+ex.Message.Split('\r','\n')[0],true);
                MessageBox.Show(this,ex.Message+Environment.NewLine+Environment.NewLine+"Log folder"+Environment.NewLine+
                    Journal.Folder,"Ultimate 2 Lab   /   Check device",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
            finally
            {
                nextScan=0;
                updating=false;
                UpdateFirmwareActions();
                Invalidate();
            }
        }
    }
}

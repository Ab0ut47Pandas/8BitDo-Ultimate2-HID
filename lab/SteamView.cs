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
        readonly Button steamButton=new Button();

        void SetupSteam()
        {
            Setup(steamButton,"Steam",604,21,108,36,(s,e)=>OpenSteam());
            steamButton.ForeColor=Mint;
        }

        public void OpenSteam()
        {
            if(preview || updating || recording!=null || saving || backupCancel!=null || firmwareView) return;
            using(var window=new SteamView(this)) window.ShowDialog(this);
        }

        sealed partial class SteamView : Form
        {
            readonly Dashboard ui;
            readonly Button help=new Button(),browse=new Button(),rescan=new Button(),action=new Button(),back=new Button();
            readonly CheckBox agree=new CheckBox();
            readonly Label notice=new Label(),location=new Label(),hint=new Label();
            readonly Timer poll=new Timer{Interval=2500};
            readonly bool demo;
            bool busy,running,reviewing,failed;
            string path="";
            SteamInfo info;
            protected override bool ShowWithoutActivation=>demo;

            public SteamView(Dashboard dashboard)
            {
                ui=dashboard; demo=ui.preview;
                Text="Ultimate 2 Lab   /   Steam Input";
                AutoScaleMode=AutoScaleMode.None;
                BackColor=Ink; DoubleBuffered=true;
                StartPosition=FormStartPosition.CenterParent;
                FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=MinimizeBox=false;
                ClientSize=new Size(ui.U(828),ui.U(555));
                void Place(Control c,int x,int y,int w,int h)
                {
                    c.SetBounds(ui.U(x),ui.U(y),ui.U(w),ui.U(h)); Controls.Add(c);
                }
                void Btn(Button b,string text,int x,int y,int w,EventHandler click)
                {
                    b.Text=text; b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
                    b.ForeColor=TextColor; b.BackColor=Line; b.UseVisualStyleBackColor=false;
                    b.Cursor=Cursors.Hand; b.Font=ui.FontOf(15,true); b.Click+=click; Place(b,x,y,w,42);
                }
                foreach(var l in new[]{notice,location,hint})
                {
                    l.UseMnemonic=false; l.ForeColor=Muted; l.Font=ui.FontOf(15);
                    l.TextAlign=ContentAlignment.MiddleLeft;
                }
                location.AutoEllipsis=true;
                Place(location,26,68,486,41);
                Btn(browse,"Choose folder",524,68,146,(s,e)=>Choose());
                Btn(rescan,"Check again",680,68,122,(s,e)=>ScanSteam());
                Place(hint,26,314,776,59);
                Place(notice,26,374,776,52);
                agree.Text="I’ve closed Steam and all games. I understand this changes Steam’s SDL3.dll.";
                agree.Font=ui.FontOf(15); agree.ForeColor=TextColor;
                agree.CheckedChanged+=(s,e)=>ControlsState();
                Place(agree,26,436,776,32);
                Btn(back,"Close",26,487,144,(s,e)=>{if(reviewing) CancelReview(); else Close();});
                Btn(help,"Checklist",180,487,135,(s,e)=>{
                    if(busy || reviewing || demo) return;
                    using(var window=new Checklist(ui,3)) window.ShowDialog(this);
                });
                Btn(action,"Review patch",530,487,272,(s,e)=>Proceed());
                CancelButton=back;
                back.DialogResult=DialogResult.None;
                FormClosing+=(s,e)=>{ if(busy) e.Cancel=true; };
                FormClosed+=(s,e)=>poll.Stop();
                poll.Tick+=(s,e)=>{
                    if(busy || demo || info==null) return;
                    try
                    {
                        if(SteamReader.IsRunning()!=running) ScanSteam();
                    }
                    catch(Exception) { ScanSteam(); }
                };
                Shown+=(s,e)=>{if(!demo){ ScanSteam(); poll.Start(); }};
                ControlsState();
            }

            protected override void Dispose(bool disposing)
            {
                if(disposing) poll.Dispose();
                base.Dispose(disposing);
            }

            void Choose()
            {
                if(demo || busy || reviewing) return;
                using(var d=new FolderBrowserDialog
                {
                    Description="Select the Steam client folder containing steam.exe and SDL3.dll.",
                    ShowNewFolderButton=false,SelectedPath=path
                })
                {
                    if(d.ShowDialog(this)!=DialogResult.OK) return;
                    path=d.SelectedPath;
                    ScanSteam();
                }
            }
            static string Describe(Exception ex)
            {
                if(ex is UnauthorizedAccessException)
                    return "Windows denied access. Check Steam folder permissions and close any app using the reader.";
                return ex.Message;
            }
            void ScanSteam(string result="",bool problem=false)
            {
                if(demo || busy) return;
                reviewing=false; agree.Checked=false; info=null; failed=problem;
                try
                {
                    if(string.IsNullOrEmpty(path)) path=SteamReader.Locate()??"";
                    running=SteamReader.IsRunning();
                    info=SteamReader.Inspect(path);
                }
                catch(Exception ex)
                {
                    if(!problem) result=string.IsNullOrEmpty(path)?"Choose your Steam client folder to begin.":Describe(ex);
                    failed=true;
                }
                Message(result);
            }
            void Message(string result="")
            {
                bool known=info?.Build!=null;
                location.Text=path.Length==0?"Steam folder unavailable":path;
                location.AccessibleName=location.Text;
                hint.Text=reviewing ?
                    (info.Patched?"Restore the original Valve reader for this build. The receiver and controller firmware will stay as they are.":
                    "Lab saves the original and replaces SDL3.dll. This invalidates Valve’s signature. Steam may reject the file or replace it during an update.") :
                    !known?"Lab only changes the two tested Windows reader builds. A Steam update may change the file even if the version looks familiar.":
                    "Fine stick input needs the modified receiver in wireless HID mode. Stock receivers keep their standard 8-bit axes. The four extra buttons work without this patch.";
                notice.ForeColor=failed || !known || running || reviewing?Amber:Mint;
                notice.Text=result!=""?result:!known?"Unknown reader. Install and restore are disabled. Keep the installed file.":
                    running?"Exit Steam and all games before making changes. This window will check again automatically.":
                    reviewing?"Keep Steam closed until verification finishes. No automatic patching after updates.":
                    info.Patched?"Recognized patch. Lab can restore the exact original, even without a separate backup.":
                    "Patching this file invalidates Valve’s signature. You can restore the original here.";
                ControlsState();
            }
            void ControlsState()
            {
                bool available=info?.Build!=null && !running && !busy;
                help.Enabled=browse.Enabled=rescan.Enabled=!busy && !reviewing;
                back.Enabled=!busy; back.Text=reviewing?"Cancel":"Close";
                agree.Visible=reviewing; agree.Enabled=!busy;
                action.Enabled=available && (!reviewing || agree.Checked);
                action.Text=busy?"Verifying…":reviewing?(info.Patched?"Restore stock reader":"Install reader patch"):
                    info?.Patched==true?"Review restore":"Review patch";
                action.BackColor=action.Enabled?(reviewing?Amber:Mint):Line;
                action.ForeColor=action.Enabled?Ink:Muted;
                Invalidate();
            }
            void CancelReview()
            {
                reviewing=false; agree.Checked=false; failed=false; Message();
                if(!demo) ScanSteam();
            }
            async void Proceed()
            {
                if(!action.Enabled || busy || info?.Build==null || running) return;
                if(!reviewing)
                {
                    if(!demo)
                    {
                        var seen=info;
                        ScanSteam();
                        if(info==null || running || info.Hash!=seen.Hash || info.Client!=seen.Client || info.ClientBuild!=seen.ClientBuild) return;
                    }
                    failed=false; reviewing=true; agree.Checked=false; Message(); agree.Focus(); return;
                }
                if(demo || !agree.Checked) return;
                var reviewed=info;
                busy=true;
                notice.Text="Checking Steam and verifying the exact reader on disk…"; ControlsState();
                string outcome; bool problem=false;
                try
                {
                    await Task.Run(()=>SteamReader.Apply(reviewed));
                    outcome=reviewed.Patched?"Stock reader restored and verified. You can reopen Steam.":
                        "Patched reader verified. Reopen Steam and check here again after any client update.";
                }
                catch(Exception ex) { outcome=Describe(ex); problem=true; }
                busy=false; ScanSteam(outcome,problem);
                if(problem) MessageBox.Show(this,outcome,"Steam reader",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                var g=e.Graphics;
                bool supported=info?.Build!=null;
                var accent=supported?Mint:Amber;
                ui.Write(g,"Steam Input",26,13,322,45,29,TextColor,true);
                ui.Write(g,reviewing?"REVIEW":"EXPERIMENTAL",560,20,242,30,14,Amber,true);
                ui.Box(g,26,127,376,99,Card); ui.Box(g,414,127,388,99,Card);
                string clientHeader="STEAM CLIENT";
                if(!string.IsNullOrEmpty(info?.ClientBuild)) clientHeader+="    /    BUILD "+info.ClientBuild;
                ui.Write(g,clientHeader,43,136,334,23,13,Muted,true);
                ui.Write(g,info?.Client??"—",43,158,338,35,23,TextColor,true);
                ui.Write(g,info==null?"Waiting for client":running?"Running":"Closed",43,193,332,23,14,
                    info==null?Muted:running?Amber:Mint);
                ui.Write(g,"SDL3.DLL    /    FILE VERSION",431,136,350,23,13,Muted,true);
                ui.Write(g,info?.Reader??"—",431,158,358,35,23,TextColor,true);
                ui.Write(g,info==null?"Unchecked":!supported?"Unsupported build":info.Patched?
                    "Modified   ·   Fine HID reader":"Stock   ·   Supported",431,193,352,23,14,accent,true);
                ui.Box(g,26,238,776,71,Card);
                ui.Write(g,"Reader SHA-256",43,244,380,23,14,Muted,true);
                ui.Write(g,info?.Hash??"—",43,267,744,31,15,TextColor);
                if(!reviewing)
                    ui.Write(g,"Steam updates may replace this file. Lab never runs in the background.",26,432,776,34,15,Muted);
                ui.Box(g,26,475,776,1,Line);
            }
        }
    }
}

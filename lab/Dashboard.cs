using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ultimate2Lab
{
    sealed partial class Dashboard : Form
    {
        readonly object gate=new object();
        readonly ComboBox sources = new ComboBox();
        readonly Button refresh=new Button(), capture=new Button(), results=new Button(), replay=new Button();
        readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer {Interval=40};
        readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Ultimate 2 Lab");
        CancellationTokenSource reader;
        Source device;
        Live live=new Live();
        Session recording;
        long start, retry;
        bool demo, populating, saving;
        string status="", saved="", error="";
        float scale;
        static long Now => Stopwatch.GetTimestamp();
        static readonly Color Ink=Color.FromArgb(13,20,30), Card=Color.FromArgb(23,34,49),
            TextColor=Color.FromArgb(239,245,249), Muted=Color.FromArgb(162,182,204),
            Mint=Color.FromArgb(88,232,190), Amber=Color.FromArgb(255,191,109),
            Line=Color.FromArgb(53,74,96);

        public Dashboard()
        {
            Text="Ultimate 2 Lab   •   "+Program.Version+"   |   8BitDo Ultimate 2 Wireless for PC";
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;
            BackColor=Ink;
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            using(var g=CreateGraphics())
                scale=Math.Min(g.DpiX/96f,Math.Min((area.Height-68)/646f,(area.Width-32)/908f));
            ClientSize=new Size(U(908),U(646));
            sources.DropDownStyle=ComboBoxStyle.DropDownList;
            sources.FlatStyle=FlatStyle.Flat;
            sources.BackColor=Card; sources.ForeColor=TextColor;
            sources.Font=FontOf(15);
            sources.SetBounds(U(26),U(82),U(446),U(32));
            sources.SelectedIndexChanged+=(s,e)=>{ if(!populating) Connect(sources.SelectedItem as Source); };
            Controls.Add(sources);
            SetupComparison();
            SetupFirmware();
            SetupGuide();
            SetupSteam();
            Setup(refresh,"Refresh",486,78,108,34,(s,e)=>Scan());
            Setup(replay,"Replay a capture",608,78,166,34,(s,e)=>{ if(demo) Scan(); else Replay(); });
            Setup(capture,"Record 40 s",26,574,186,44,(s,e)=>{ if(recording==null) Begin(); else Finish("stopped early"); },true);
            Setup(results,"Open results",226,574,146,44,(s,e)=>{
                try { Directory.CreateDirectory(folder); Process.Start("explorer.exe","\""+folder+"\""); }
                catch(Exception ex) { MessageBox.Show(this,ex.Message,Text); }
            });
            clock.Tick+=(s,e)=>TickView();
            FormClosing+=(s,e)=>{
                if(updating) { e.Cancel=true; return; }
                if(backupCancel!=null) { e.Cancel=true; closeAfterBackup=true; backupCancel.Cancel(); return; }
                if(saving) { e.Cancel=true; return; }
                if(recording!=null) { Finish("window closed",true); }
                Stop();
                clock.Stop();
            };
            Shown+=(s,e)=>{ if(!preview) { if(!firmwareView) Scan(); clock.Start(); } };
            ControlsState();
        }
        int U(float px) => (int)Math.Round(px*scale);
        Font FontOf(float px,bool bold=false) => new Font("Segoe UI",px*scale,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        void Setup(Button b,string title,int x,int y,int w,int h,EventHandler click,bool primary=false)
        {
            b.SetBounds(U(x),U(y),U(w),U(h)); b.Text=title;
            b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
            b.UseVisualStyleBackColor=false; b.BackColor=primary?Mint:Line;
            b.ForeColor=primary?Ink:TextColor; b.Font=FontOf(15,true); b.Cursor=Cursors.Hand;
            b.Click+=click; Controls.Add(b);
        }
        void ControlsState()
        {
            firmware.Enabled=recording==null && !saving && backupCancel==null && !updating;
            compare.Enabled=recording==null && !firmwareView;
            steamButton.Visible=!firmwareView;
            guide.Visible=!comparing;
            guide.Enabled=firmware.Enabled;
            if(!firmwareView) guide.SetBounds(U(784),U(78),U(98),U(34));
            steamButton.Enabled=firmware.Enabled && !firmwareView;
            sources.Enabled=recording==null && (device!=null || sources.Items.Count>1);
            replay.Text=demo?"Return to live input":"Replay a capture";
            refresh.Enabled=replay.Enabled=recording==null;
            capture.Enabled=device!=null && !demo && !saving && error=="";
            capture.Text=saving?"Saving…":recording==null?"Record 40 s":"Stop and save";
        }
        void Stop()
        {
            lock(gate) { reader?.Cancel(); reader=null; }
            demo=false;
            device=null;
            start=Now; retry=0;
            live=new Live(); error="";
        }
        void Scan()
        {
            Stop();
            populating=true; sources.Items.Clear();
            List<Source> list;
            try { list=Source.Scan(out status); }
            catch(Exception ex) { status=ex.Message; list=new List<Source>(); }
            sources.Items.AddRange(list.Cast<object>().ToArray());
            if(list.Count==0)
            {
                sources.Items.Add("Waiting for controller"); sources.SelectedIndex=0;
                retry=Now+Stopwatch.Frequency*2;
            }
            else if(list.Count==1) sources.SelectedIndex=0;
            else status="Choose the correct slot above. Disconnect other controllers if unsure.";
            populating=false;
            if(list.Count==1) Connect(list[0]);
            ControlsState();
        }
        void Connect(Source d)
        {
            Stop();
            if(d==null) return;
            device=d;
            status=d.Hid ? "Move the sticks to see changes. Counts reset on Refresh." :
                "Check the slot by moving a stick. XInput cannot identify the connection or USB rate.";
            var cts=reader=new CancellationTokenSource();
            var token=cts.Token;
            Task.Factory.StartNew(()=>{
                try { d.Read(f=>Accept(cts,f),token); }
                catch(Exception ex) { Fail(cts,ex.Message); }
                finally { lock(gate) if(reader!=cts) cts.Dispose(); }
            },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
            ControlsState();
        }
        void Accept(CancellationTokenSource cts, Frame f)
        {
            lock(gate)
            {
                if(cts!=reader) return;
                live.Add(f);
                if(recording!=null && f.Time>=recording.Start && f.Time<recording.Start+Session.Length*Stopwatch.Frequency)
                    recording.Samples.Add(f);
            }
        }
        void Fail(CancellationTokenSource cts,string message)
        {
            lock(gate) if(reader==cts) error=message;
        }
        void Replay()
        {
            using(var dialog=new OpenFileDialog {Title="Choose a bundled HID replay",Filter="HID replay (*.csv.gz)|*.csv.gz",
                InitialDirectory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"replays")})
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                List<Frame> frames;
                try { frames=TraceFile.Read(dialog.FileName,125000); }
                catch(Exception ex) { MessageBox.Show(this,ex.Message,Text); return; }
                Stop(); demo=true; device=new Source();
                populating=true; sources.Items.Clear(); sources.Items.Add("REPLAY  /  "+Path.GetFileName(dialog.FileName)); sources.SelectedIndex=0; populating=false;
                status="Replay in progress. Live input is paused.";
                var cts=reader=new CancellationTokenSource();
                Task.Run(()=>{
                    try
                    {
                        long t=Now;
                        foreach(var f in frames)
                        {
                            f.Time+=t;
                            while(Now<f.Time && !cts.IsCancellationRequested) Thread.Sleep(1);
                            if(cts.IsCancellationRequested) return;
                            Accept(cts,f);
                        }
                        Fail(cts,"Replay complete. Totals are retained until you return to live input.");
                    }
                    finally { lock(gate) if(reader!=cts) cts.Dispose(); }
                });
                ControlsState();
            }
        }
        void Begin()
        {
            if(demo || device==null || saving) return;
            lock(gate) { live=new Live(); recording=new Session(Now,device); start=recording.Start; }
            saved="";
            ControlsState();
        }
        async void Finish(string reason,bool sync=false)
        {
            Session take;
            long end;
            lock(gate)
            {
                take=recording; recording=null;
                if(take==null) return;
                end=Math.Min(Now,take.Start+Session.Length*Stopwatch.Frequency);
            }
            saving=true; ControlsState();
            try
            {
                string path=sync ? take.Save(folder,reason,end) : await Task.Run(()=>take.Save(folder,reason,end));
                saved="Saved  "+Path.GetFileName(path);
            }
            catch(Exception ex) { saved="Save failed"; MessageBox.Show(this,ex.Message,"Cannot save results"); }
            finally { saving=false; ControlsState(); }
        }
        void TickView()
        {
            if(firmwareView) { CheckConnection(); return; }
            long now=Now;
            string err;
            lock(gate) err=error;
            if(err!="")
            {
                if(recording!=null) Finish("disconnected or read error");
                if(!demo && retry==0) retry=now+3*Stopwatch.Frequency;
                ControlsState();
            }
            if(recording!=null && now-recording.Start>=Session.Length*Stopwatch.Frequency) Finish("completed");
            if(retry>0 && now>=retry) Scan();
            Invalidate();
        }
    }
}

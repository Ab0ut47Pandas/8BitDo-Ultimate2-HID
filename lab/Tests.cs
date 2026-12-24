using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Ultimate2Lab
{
    sealed partial class Dashboard
    {
        bool preview;
        public void ComparePreview(string folder,List<Frame> stock,List<Frame> fine)
        {
            preview=true;
            StartPosition=System.Windows.Forms.FormStartPosition.Manual;
            Location=new Point(-25000,-25000);
            Show();
            void Render(string name)
            {
                using(var bitmap=new Bitmap(ClientSize.Width,ClientSize.Height))
                using(var g=Graphics.FromImage(bitmap))
                {
                    g.Clear(BackColor);
                    using(var e=new System.Windows.Forms.PaintEventArgs(g,ClientRectangle)) OnPaint(e);
                    foreach(System.Windows.Forms.Control control in Controls)
                        if(control.Visible)
                            using(var c=new Bitmap(control.Width,control.Height))
                            {
                                control.DrawToBitmap(c,control.ClientRectangle);
                                g.DrawImageUnscaled(c,control.Location);
                            }
                    bitmap.Save(Path.Combine(folder,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            if(!guide.Visible || !guide.Enabled) throw new Exception("Checklist unavailable");
            using(var checklist=new Checklist(this,0)) checklist.TestPages(folder);
            if(notes.Count!=0 || guidePage!=5) throw new Exception("Unexpected checklist state");
            compare.PerformClick();
            if(guide.Visible || !comparing || capture.Visible || !axes.All(b=>b.Visible))
                throw new Exception("Comparison not accessible without a controller");
            Render("compare");
            if(!steamButton.Enabled || !steamButton.Visible) throw new Exception("Steam view missing");
            using(var view=new SteamView(this)) view.TestViews(folder);
            device=new Source();
            demo=true;
            live.Add(fine[0]);
            Render("compare-replay");
            demo=false;
            live=new Live();
            long end=Now;
            long origin=stock.Last().Time;
            start=end-origin;
            foreach(var f in stock) live.Add(Frame.FromHid(f.Time+start,f.Raw));
            for(int i=0;i<4;i++)
            {
                axes[i].PerformClick();
                if(axis!=i) throw new Exception("Axis selector");
                Render("compare-"+Frame.Names[i]);
            }
            cursor=50; Render("compare-hover");
            compare.PerformClick();
            if(comparing || !capture.Visible || axes.Any(b=>b.Visible) || live.Total.N!=stock.Count)
                throw new Exception("Returning from comparison changed the live session");
            device=new Source { Slot=0 };
            live=new Live();
            live.Add(new Frame {Time=Now,Axes=new[]{0,0,0,0}});
            compare.PerformClick();
            Render("compare-xinput");
            backupDirectory=Path.Combine(folder,"empty-"+Guid.NewGuid().ToString("N"));
            firmware.PerformClick();
            if(!firmwareView || !guide.Visible || !guide.Enabled || comparing || compare.Visible || steamButton.Visible || doBackup.Enabled)
                throw new Exception("Firmware view gating");
            confirmCable.Checked=true;
            Render("firmware");
            if(!doBackup.Enabled) throw new Exception("Backup setup confirmation");
            pick[1].PerformClick();
            if(selected!=1 || doBackup.Enabled) throw new Exception("Reconfirm changed target");
            Render("firmware-receiver");
            firmware.PerformClick();
            if(firmwareView || !comparing || !compare.Visible || !steamButton.Visible || doBackup.Visible)
                throw new Exception("Firmware return navigation");
            Stop();
        }
        protected override bool ShowWithoutActivation => preview;
        public void Preview(string file, List<Frame> frames, bool guided, string replayName="stall.csv.gz")
        {
            preview=true;
            StartPosition=System.Windows.Forms.FormStartPosition.Manual;
            Location=new Point(-25000,-25000);
            Show();
            device=new Source();
            populating=true; sources.Items.Add(device); sources.SelectedIndex=0; populating=false;
            start=Now-frames.Last().Time;
            demo=true;
            foreach(var f in frames) { f.Time+=start; live.Add(f); }
            if(guided) { recording=new Session(Now-8*Stopwatch.Frequency,device); demo=false; }
            else error="Replay complete. Totals are retained until you return to live input.";
            ControlsState();
            if(!guided) { populating=true; sources.Items.Clear(); sources.Items.Add("REPLAY  /  "+replayName); sources.SelectedIndex=0; populating=false; }
            using(var b=new Bitmap(Width,Height))
            {
                DrawToBitmap(b,new Rectangle(0,0,Width,Height));
                b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
            }
            recording=null;
            Stop();
        }
    }

    static class Tests
    {
        static void Check(bool ok,string msg) { if(!ok) throw new Exception(msg); }
        public static void Run(string dir,string output,StreamWriter log)
        {
            List<Frame> Read(string name) => TraceFile.Read(Path.Combine(dir,name+".csv.gz"),125000);
            Stats Count(List<Frame> frames)
            {
                var s=new Stats();
                foreach(var f in frames) s.Add(f);
                log.WriteLine($"{s.N} samples | {s.Fine} fine | {s.Stick} changes | {s.Sensor} sensor | {s.Counts}");
                Check(s.Invalid==0 && s.Switches==0,"Bad extension");
                return s;
            }
            FirmwareTests.Run(log);
            var stock=Read("wireless-hid/windows-hid");
            var a=Count(stock);
            Check(a.N==119982 && a.Fine==0 && a.Stick==20244 && a.Counts=="255 / 256 / 255 / 256","Stock");
            var paired=Read("direct-steam/windows-hid");
            var b=Count(paired);
            Check(Reference.Reports==b.N && Reference.Fine.SequenceEqual(b.Codes.Select(c=>c.Count)) &&
                Reference.Standard.SequenceEqual(b.Bytes.Select(c=>c.Count)) &&
                Reference.Standard.SequenceEqual(a.Codes.Select(c=>c.Count)) &&
                Reference.Steam.SequenceEqual(new[]{6554,6469,6910,7120}),"Comparison totals");
            Check(Math.Abs(Reference.StockRate-a.Rate(a.N-1))<.001 &&
                Math.Abs(Reference.FineRate-b.Rate(b.N-1))<.001,"Report rates");
            for(int i=0;i<4;i++)
            {
                int offset=new[]{30346,16594,14732,34074}[i];
                var rows=paired.Skip(offset).Take(100).ToArray();
                Check(Reference.Bytes[i].SequenceEqual(rows.Select(f=>(int)f.Raw[2+i])) &&
                    Reference.Signed[i].SequenceEqual(rows.Select(f=>f.Axes[i])) &&
                    Reference.Ticks[i].Select((t,k)=>Math.Abs(t/1e7-Stats.Seconds(rows[k].Time-rows[0].Time))<.00001).All(ok=>ok),
                    "Trace match "+Frame.Names[i]);
            }
            using(var form=new Dashboard()) form.ComparePreview(output,stock,paired);
            Check(b.N==59969 && b.Fine==b.N && b.Press.All(n=>n==2) &&
                b.Counts=="10658 / 10656 / 11506 / 11736","Fine");
            var damaged=(byte[])b.Last.Raw.Clone();
            damaged[12]^=1;
            var mismatch=Frame.FromHid(0,damaged);
            Check(mismatch.Suspect && !mismatch.Fine && mismatch.Axes[0]==damaged[2],"Fallback");
            var trip=Read("round-trip/receiver-hid");
            var trial=Count(trip);
            Check(trial.N==40001 && trial.Fine==40001 && trial.Counts=="8181 / 8495 / 9252 / 9018" &&
                trial.Stick==14556 && trial.Legacy==11984 && trial.Press.All(n=>n==1) &&
                trial.MaxLT==255 && trial.MaxRT==255,"Receiver round trip");
            using(var form=new Dashboard())
                form.Preview(Path.Combine(output,"roundtrip.png"),trip,false,"receiver-hid.csv.gz");
            var stalled=Read("wireless-stall/stall");
            var c=Count(stalled);
            Check(c.N==14285 && c.Stick==13 && c.Legacy==10 && c.Sensor==0 && c.RawChanges==26,"Stall");
            var moving=Read("wireless-stall/moving");
            var d=Count(moving);
            Check(d.N==21993 && d.Stick==7590 && d.Legacy==4472 && d.Sensor==2746,"Moving");
            var e=Count(Read("wireless-stall/idle"));
            Check(e.N==24991 && e.Stick==0 && e.Sensor==3238,"Idle");
            var live=new Live();
            foreach(var f in stalled) live.Add(f);
            live.Trim(c.Last.Time);
            Check(live.Reports>=998 && live.Reports<=1002,"One-second window");
            live.Trim(c.Last.Time+Stopwatch.Frequency);
            Check(live.Reports==0 && live.Sticks==0,"Stale");
            var session=new Session(0,new Source());
            session.Samples.AddRange(stalled);
            string name=session.Save(output,"disconnected",c.Last.Time);
            using(var zip=ZipFile.OpenRead(name))
            using(var csv=new StreamReader(zip.GetEntry("samples.csv").Open()))
            using(var summary=new StreamReader(zip.GetEntry("summary.txt").Open()))
            {
                Check(csv.ReadToEnd().Count(x=>x=='\n')==14286,"Sample count");
                var s=summary.ReadToEnd();
                Check(s.Contains("disconnected") && s.Contains("Stick changes  13 "),"Summary");
                Check(s.Contains("Ref Steam*") && s.Contains("10,656") && s.Contains("6,469"),"Reference export");
            }
            var standard=new Session(a.First.Time,new Source());
            standard.Samples.Add(a.First);
            Check(standard.Describe("test",a.First.Time).Contains("--"),"No projected personal gains on stock");
            var x=new Session(0,new Source{Slot=0});
            x.Samples.Add(new Frame{Time=0,Axes=new[]{-32768,0,32767,0}});
            x.Samples.Add(new Frame{Time=100,Axes=new[]{0,0,32767,0}});
            var txt=x.Describe("test",100);
            Check(txt.Contains("USB report rate unavailable") && !txt.Contains("Arrivals/s") &&
                !txt.Contains("Ref Steam*") && txt.Contains("Stick changes  1 "),"XInput");
            using(var form=new Dashboard()) form.Preview(Path.Combine(output,"live.png"),moving,true);
            using(var form=new Dashboard()) form.Preview(Path.Combine(output,"stall.png"),stalled,false);
        }
    }
}

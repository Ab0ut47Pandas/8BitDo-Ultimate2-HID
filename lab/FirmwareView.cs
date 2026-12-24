using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ultimate2Lab
{
    sealed partial class Dashboard
    {
        readonly Button firmware=new Button(), doBackup=new Button(), backFolder=new Button(), checkFile=new Button();
        readonly Button[] pick={new Button(),new Button()};
        readonly CheckBox confirmCable=new CheckBox();
        readonly Target[] parts={Target.Controller,Target.Receiver};
        readonly Backup[] latest=new Backup[2];
        readonly string[] archiveErrors=new string[2];
        CancellationTokenSource backupCancel;
        bool firmwareView,closeAfterBackup,previousComparison,fwWarning;
        int selected,percent;
        string firmwareLine="",connection="";
        long nextScan;
        bool checking,available;
        int selection;
        int job;
        string backupDirectory=Backup.Folder;

        void SetupFirmware()
        {
            Setup(firmware,"Firmware",484,21,110,36,(s,e)=>ShowFirmware(!firmwareView));
            firmware.ForeColor=Mint;
            for(int i=0;i<2;i++)
            {
                int index=i;
                Setup(pick[i],parts[i].Label,42+434*i,137,390,35,(s,e)=>SelectPart(index));
            }
            confirmCable.SetBounds(U(45),U(360),U(810),U(32));
            confirmCable.BackColor=Card; confirmCable.ForeColor=TextColor;
            confirmCable.Font=FontOf(15);
            confirmCable.CheckedChanged+=(s,e)=>{ UpdateFirmwareActions(); Invalidate(); };
            Controls.Add(confirmCable);
            Setup(doBackup,"Check and back up",26,519,197,44,(s,e)=>StartBackup(),true);
            Setup(rehearse,"Test restart",235,519,154,44,(s,e)=>Review(true));
            Setup(review,"Review change",401,519,177,44,(s,e)=>Review(false));
            Setup(checkFile,"Verify file",590,519,120,44,(s,e)=>CheckArchive());
            Setup(backFolder,"Open backups",722,519,160,44,(s,e)=>{
                try
                {
                    Directory.CreateDirectory(backupDirectory);
                    Process.Start("explorer.exe","\""+backupDirectory+"\"");
                }
                catch(Exception ex) { FirmwareMessage(ex.Message,true); }
            });
            FirmwareControls(false);
        }

        void FirmwareControls(bool visible)
        {
            pick[0].Visible=pick[1].Visible=doBackup.Visible=checkFile.Visible=
                backFolder.Visible=confirmCable.Visible=review.Visible=rehearse.Visible=visible;
        }

        public void ShowFirmware(bool show)
        {
            if(updating || backupCancel!=null || saving || recording!=null || firmwareView==show) return;
            ClearPlan();
            firmwareView=show;
            if(show)
            {
                previousComparison=comparing;
                if(comparing) ShowComparison(false);
                sources.Visible=refresh.Visible=replay.Visible=capture.Visible=results.Visible=compare.Visible=false;
                guide.SetBounds(U(302),U(21),U(165),U(36));
                firmware.SetBounds(U(477),U(21),U(235),U(36));
                firmware.Text=previousComparison?"Back to comparison":"Back to dashboard";
                Stop();
                LoadLatest();
                SelectPart(0);
            }
            else
            {
                firmware.SetBounds(U(484),U(21),U(110),U(36));
                firmware.Text="Firmware";
                compare.Visible=true;
                ShowComparison(previousComparison);
                if(!preview) Scan();
            }
            FirmwareControls(show);
            ControlsState();
            UpdateFirmwareActions();
            Invalidate();
        }
        void FirmwareMessage(string message,bool warn=false)
        {
            firmwareLine=message; fwWarning=warn;
            Invalidate();
        }
        void SelectPart(int i)
        {
            ClearPlan();
            selected=i; percent=0;
            selection++; nextScan=0; available=preview;
            connection=preview?"USB interface found":"Checking USB…";
            for(int k=0;k<2;k++)
            {
                pick[k].BackColor=k==i?Mint:Line;
                pick[k].ForeColor=k==i?Ink:TextColor;
            }
            confirmCable.Checked=false;
            confirmCable.Text=i==0?"I connected the controller by USB and unplugged the receiver.":
                "I turned the controller off, removed its cable and connected only the receiver.";
            UpdateFirmwareActions();
            FirmwareMessage("Confirm the setup above to check the "+parts[i].Key+" and save a new backup.");
        }
        async void CheckConnection()
        {
            if(checking || updating || backupCancel!=null || preview || Now<nextScan) return;
            int revision=selection;
            var part=parts[selected];
            checking=true;
            try
            {
                bool found=await Task.Run(()=>{
                    try { Source.FirmwarePath(part); return true; }
                    catch(Exception) { return false; }
                });
                if(!firmwareView || updating || selection!=revision || backupCancel!=null || IsDisposed) return;
                available=found;
                connection=found?"USB interface found":"Waiting for USB";
                if(!available)
                {
                    confirmCable.Checked=false;
                    if(plan!=null)
                    {
                        ClearPlan(); percent=0;
                        FirmwareMessage("Connection lost. Check the device and make a new backup.",true);
                    }
                }
                UpdateFirmwareActions();
                nextScan=Now+2*Stopwatch.Frequency;
                Invalidate();
            }
            finally { checking=false; }
        }
        void UpdateFirmwareActions()
        {
            bool busy=backupCancel!=null || updating;
            pick[0].Enabled=pick[1].Enabled=confirmCable.Enabled=firmware.Enabled=
                checkFile.Enabled=backFolder.Enabled=!busy;
            guide.Enabled=!busy;
            doBackup.Enabled=!updating && (backupCancel!=null || (confirmCable.Checked && available));
            doBackup.Text=backupCancel!=null?"Cancel read":"Check and back up";
            doBackup.BackColor=doBackup.Enabled?Mint:Muted;
            bool ready=!busy && available && plan!=null && plan.Current.Device==parts[selected];
            rehearse.Enabled=ready && !tested;
            rehearse.Text=tested?"Restart verified":"Test restart";
            review.Text=plan==null?"Review change":plan.Restore?"Review restore":"Review install";
            review.Enabled=ready && tested;
            review.BackColor=review.Enabled?Amber:Line;
            review.ForeColor=review.Enabled?Ink:TextColor;
            rehearse.BackColor=rehearse.Enabled?Mint:Line;
            rehearse.ForeColor=rehearse.Enabled?Ink:TextColor;
        }

        void LoadLatest()
        {
            for(int i=0;i<2;i++)
            {
                latest[i]=null;
                archiveErrors[i]="";
                try
                {
                    if(!Directory.Exists(backupDirectory)) continue;
                    var files=Directory.EnumerateFiles(backupDirectory,"U2-"+parts[i].Key+"-*.u2backup")
                        .OrderByDescending(File.GetLastWriteTimeUtc);
                    string file=files.FirstOrDefault();
                    if(file==null) continue;
                    var b=Backup.Verify(file);
                    if(b.Device!=parts[i]) throw new InvalidDataException("Component mismatch.");
                    latest[i]=b;
                }
                catch(Exception) { archiveErrors[i]="Latest file failed verification"; }
            }
        }
        void CheckArchive()
        {
            using(var dlg=new OpenFileDialog{Title="Verify a local backup",Filter="Ultimate 2 backup (*.u2backup)|*.u2backup",
                InitialDirectory=backupDirectory,CheckFileExists=true})
            {
                if(dlg.ShowDialog(this)!=DialogResult.OK) return;
                percent=0;
                try
                {
                    var item=Backup.Verify(dlg.FileName);
                    FirmwareMessage($"File verified  ·  {item.Device.Label} {item.Device.Firmware}  ·  {item.Kind}  ·  {item.Created.ToLocalTime():yyyy-MM-dd HH:mm}");
                }
                catch(Exception) { FirmwareMessage("Invalid or unreadable backup. Keep the original and make a fresh backup.",true); }
                LoadLatest();
            }
        }

        async void StartBackup()
        {
            if(updating) return;
            if(backupCancel!=null)
            {
                backupCancel.Cancel();
                doBackup.Enabled=false;
                FirmwareMessage("Stopping the read…");
                return;
            }
            if(!firmwareView || !confirmCable.Checked || !available || preview) return;
            ClearPlan(); selection++;
            var selectedDevice=parts[selected];
            var tokenSource=backupCancel=new CancellationTokenSource();
            var token=tokenSource.Token;
            int id=++job;
            percent=0;
            UpdateFirmwareActions();
            FirmwareMessage("Checking the USB connection…");
            IProgress<Tuple<int,string>> ui=new Progress<Tuple<int,string>>(p=>{
                if(id!=job || backupCancel==null || token.IsCancellationRequested) return;
                percent=p.Item1;
                FirmwareMessage(selectedDevice.Label+"  ·  "+p.Item2);
            });
            try
            {
                var b=await Task.Run(()=>{
                    using(var channel=new ReadChannel(selectedDevice))
                        return Backup.Run(selectedDevice,channel,backupDirectory,
                            (n,msg)=>ui.Report(Tuple.Create(n,msg)),token);
                });
                percent=100;
                LoadLatest();
                try
                {
                    if(File.Exists(Journal.Marker(Journal.Folder,b.Device)))
                        throw new IOException("Unresolved write. Check the maintenance log.");
                    plan=UpdatePlan.Open(b);
                    FirmwareMessage($"{b.Device.Label} {b.Device.Firmware}  ·  {b.Kind}  ·  Backup verified. "+
                        (plan.Restore?"To restore, click Test restart.":"To install, click Test restart."));
                }
                catch(Exception ex) { ClearPlan(); FirmwareMessage("Backup saved. "+ex.Message,true); }
            }
            catch(OperationCanceledException) { percent=0; FirmwareMessage("Read cancelled. No new backup saved."); }
            catch(Exception ex) { percent=0; FirmwareMessage("Stopped. "+ex.Message,true); }
            finally
            {
                backupCancel=null; tokenSource.Dispose();
                confirmCable.Checked=false;
                UpdateFirmwareActions();
                if(closeAfterBackup) Close();
            }
        }

        void DrawFirmware(Graphics g)
        {
            Box(g,730,23,152,32,Card);
            Write(g,updating?"IN PROGRESS":backupCancel!=null?"READING":fwWarning?"CHECK STATUS":tested?"REVIEW":plan!=null?"BACKED UP":"FIRMWARE",730,23,152,32,14,Amber,true,true);
            Write(g,"Firmware   /   Install and restore",26,64,610,32,22,TextColor,true);
            Write(g,"Last saved backups on this PC. Check the connected device before each change.",26,94,856,23,15,Muted);
            for(int i=0;i<2;i++)
            {
                int x=26+434*i;
                var b=latest[i];
                bool bad=archiveErrors[i]!="";
                Box(g,x,123,422,159,Card);
                Box(g,x,123,422,3,i==selected?Mint:Line);
                Write(g,b!=null?b.Device.Firmware+"   /   "+b.Kind:bad?"Unverified":"No backup yet",
                    x+17,180,385,32,21,bad?Amber:TextColor,true);
                string status=b!=null?"Known build   ·   Verified "+b.Created.ToLocalTime().ToString("yyyy-MM-dd   HH:mm"):
                    bad?archiveErrors[i]:"Tested firmware   "+parts[i].Firmware;
                Write(g,status,x+17,216,389,22,15,bad?Amber:b!=null?Mint:Muted);
                Write(g,b!=null?"SHA-256   "+b.Digest.Substring(0,24)+"…":
                    i==0?"USB cable   /   2DC8:310B":"Idle receiver   /   2DC8:6013",
                    x+17,243,389,22,14,Muted);
            }
            Box(g,26,296,856,114,Card);
            Write(g,"Prepare the "+parts[selected].Key,43,304,550,26,17,TextColor,true);
            Write(g,updating?"Keep USB connected":backupCancel!=null?"Reading…":connection,627,304,237,26,15,updating || !available?Amber:Mint,true,true);
            Write(g,selected==0?"Close 8BitDo software. Wireless XInput has the same ID as USB. Use a direct cable.":
                "Close 8BitDo software. Keep the controller powered off so the receiver stays in idle mode.",
                43,332,816,24,15,Muted);
            string line=firmwareLine;
            if(!fwWarning && percent==0 && firmwareLine.StartsWith("Confirm"))
            {
                if(!available) line="Waiting for one supported "+parts[selected].Key+". Check the setup and disconnect other 8BitDo devices.";
                else if(confirmCable.Checked) line="Ready to check firmware compatibility and save a verified backup.";
            }
            Write(g,line,26,421,856,30,16,fwWarning?Amber:TextColor,true);
            Box(g,26,462,856,7,Line);
            if(percent>0) Box(g,26,462,856*percent/100,7,Mint);
            Write(g,updating?"Keep the device connected and leave 8BitDo software closed until verification finishes.":
                "1   Check and back up       2   Test restart       3   Review and confirm       4   Check and back up again",26,475,800,26,14,Muted);
            Write(g,percent+"%",826,475,56,26,14,Mint,true,true);
            Write(g,selected==0?"Controller patch    ·    Home starts wireless HID. B + Home starts XInput.":
                "Receiver patch    ·    Adds fine stick data. Games need a compatible reader to use it.",26,580,856,23,15,TextColor);
            Write(g,"Each change rewrites two sectors. A power loss can disable the device. Keep your backups private.",26,606,856,23,14,Amber);
        }
    }
}

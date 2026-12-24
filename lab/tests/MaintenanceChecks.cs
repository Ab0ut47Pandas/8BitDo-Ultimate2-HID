// Compiled only into the offline test harness, never the interactive app.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Ultimate2Lab
{
    sealed partial class Dashboard
    {
        public void VerifyReview(UpdatePlan p,string output)
        {
            preview=true;
            StartPosition=FormStartPosition.Manual;
            Location=new Point(-25000,-25000);
            backupDirectory=Path.GetDirectoryName(p.Current.FileName);
            Show(); ShowFirmware(true);
            SelectPart(p.Current.Device==Target.Controller?0:1);
            if(review.Enabled || rehearse.Enabled) throw new Exception("Cached files enabled action.");
            plan=p; UpdateFirmwareActions();
            if(review.Enabled || !rehearse.Enabled) throw new Exception("Restart gate.");
            tested=true; UpdateFirmwareActions();
            if(!review.Enabled || rehearse.Enabled) throw new Exception("Review gate.");
            updating=true; UpdateFirmwareActions();
            if(review.Enabled || doBackup.Enabled || rehearse.Enabled || firmware.Enabled || pick[0].Enabled ||
                pick[1].Enabled || checkFile.Enabled || backFolder.Enabled || confirmCable.Enabled || guide.Enabled)
                throw new Exception("Interaction during write.");
            updating=false; UpdateFirmwareActions();
            foreach(bool dry in new[]{false,true})
            {
                using(var dialog=new ReviewDialog(this,p,dry))
                {
                    dialog.StartPosition=FormStartPosition.Manual;
                    dialog.Location=new Point(-25000,-25000); dialog.Show();
                    if(dialog.Confirm.Enabled!=dry || dialog.CancelButton==null || dialog.AcceptButton!=null)
                        throw new Exception("Confirmation defaults.");
                    if(!dry)
                    {
                        dialog.Input.Text=p.Phrase+" ";
                        if(dialog.Confirm.Enabled) throw new Exception("Accepted inexact phrase.");
                        dialog.Input.Clear();
                    }
                    using(var b=new Bitmap(dialog.Width,dialog.Height))
                    {
                        dialog.DrawToBitmap(b,new Rectangle(0,0,dialog.Width,dialog.Height));
                        b.Save(Path.Combine(output,p.Current.Device.Key+"-"+(dry?(p.Restore?"restart-restore":"restart"):p.Action)+".png"));
                    }
                    if(!dry)
                    {
                        dialog.Input.Text=p.Phrase;
                        if(!dialog.Confirm.Enabled) throw new Exception("Valid phrase rejected.");
                    }
                }
            }
            SelectPart(1-selected);
            if(review.Enabled || rehearse.Enabled || plan!=null || tested) throw new Exception("Stale target.");
        }
    }

    static class MaintenanceChecks
    {
        static void Require(bool ok,string why) { if(!ok) throw new Exception(why); }
        static void Reject(Action act)
        {
            try { act(); }
            catch(InvalidDataException) { return; }
            catch(IOException) { return; }
            throw new Exception("Missing guard");
        }
        // Independent, byte-level NOR model. Writes can only clear bits.
        sealed class Model : IUpdatePort
        {
            public byte[] Data;
            public int Sent,Entered,Restarted,Stop=-1;
            public bool DropAfter;
            public string Fault="";
            public Model(byte[] initial) { Data=(byte[])initial.Clone(); }
            public void Check() {}
            public void Enter()
            {
                Entered++;
                if(Fault=="other boot") Data[8191]^=1;
                if(Fault=="boot payload") Data[0x10045]^=1;
            }
            public void Restart()
            {
                Restarted++;
                if(Fault=="final") Data[0x5000]^=1;
            }
            public byte[] ReadBlock(int address,int count)
            {
                var b=new byte[count];
                Buffer.BlockCopy(Data,address,b,0,count);
                if(Fault=="short" && Entered==1) Array.Resize(ref b,count-1);
                return b;
            }
            public byte[] Submit(UpdatePlan p,int index)
            {
                Require(Entered==1 && Restarted==0 && Sent==index,"Order");
                if(Stop==index && !DropAfter) throw new IOException("Disconnected before");
                var b=p.Packet(index);
                int cmd=BitConverter.ToUInt16(b,2), at=BitConverter.ToInt32(b,14), n=BitConverter.ToInt32(b,10);
                int sector=index<97?p.Recipe.First:p.Recipe.Last;
                Require(b.Length==65 && b[0]==0 && b[1]==5 && (at&~4095)==sector,"Sector bound");
                if(index%97==0)
                {
                    Require(cmd==4 && n==4096 && at==sector,"Erase size");
                    for(int j=0;j<n;j++) Data[at+j]=255;
                }
                else
                {
                    Require(cmd==3 && n>0 && n<=46 && (at&255)+n<=256 && n==BitConverter.ToUInt16(b,6),"Write size");
                    for(int j=0;j<n;j++) Data[at+j]&=b[18+j];
                }
                Sent++;
                if(Stop==index && DropAfter) throw new IOException("Disconnected after");
                if(Fault=="first sector" && Sent==97) Data[sector]^=1;
                if(Fault=="second sector" && Sent==194) Data[sector]^=1;
                if(Fault=="outside" && Sent==194) Data[0x1ffff]^=1;
                var reply=new byte[65];
                reply[2]=5; reply[5]=(byte)cmd;
                Buffer.BlockCopy(b,14,reply,15,4);
                if(Fault=="ack") reply[3]=1;
                return reply;
            }
        }
        static void Test(UpdatePlan p,byte[] before,byte[] after,string output)
        {
            Require(p.Count==194 && p.Current.Digest==Target.Hash(before) && p.Expected==Target.Hash(after),"Identity");
            using(var d=new Dashboard()) d.VerifyReview(p,output);
            var root=Path.GetDirectoryName(p.Current.FileName);
            foreach(bool dry in new[]{true,false})
            {
                var sim=new Model(before);
                int progress=-1;
                using(var journal=new Journal(root,p,dry))
                {
                    var work=new Maintenance(p,dry,(n,s)=>{Require(n>=progress && n<=100,"Progress");progress=n;},journal.Record);
                    work.Run(sim);
                    Require(work.Finished && work.Verified && sim.Restarted==1 && sim.Entered==1 && progress==100,"Completion");
                }
                Require(sim.Sent==(dry?0:194) && sim.Data.SequenceEqual(dry?before:after),"Round trip");
                Require(!File.Exists(Journal.Marker(root,p.Current.Device)),"Dangling marker");
            }
            foreach(string fault in new[]{"wrong normal","other boot","boot payload","short","ack","first sector","second sector","outside","final"})
            {
                var sim=new Model(before){Fault=fault};
                if(fault=="wrong normal") sim.Data[0x1fff0]^=1;
                var work=new Maintenance(p,false,(n,s)=>{},s=>{});
                Reject(()=>work.Run(sim));
                int n=fault=="ack"?1:fault=="first sector"?97:fault=="second sector" || fault=="outside" || fault=="final"?194:0;
                Require(!work.Finished && sim.Sent==n && sim.Restarted==(fault=="final"?1:0),"Fault "+fault);
                Require(sim.Entered==(fault=="wrong normal"?0:1),"Unexpected boot");
            }
            for(int i=0;i<194;i++)
                foreach(bool afterCommand in new[]{false,true})
                {
                    var sim=new Model(before){Stop=i,DropAfter=afterCommand};
                    var work=new Maintenance(p,false,(n,s)=>{},s=>{});
                    Reject(()=>work.Run(sim));
                    Require(work.WriteAttempted && !work.Finished && sim.Restarted==0 &&
                        sim.Sent==i+(afterCommand?1:0),"Unexpected restart/retry");
                }
            var sub=Path.Combine(root,Guid.NewGuid().ToString("N"));
            using(var journal=new Journal(sub,p,false))
            {
                var work=new Maintenance(p,false,(n,s)=>{},journal.Record);
                Reject(()=>work.Run(new Model(before){Stop=0,DropAfter=true}));
            }
            Require(File.Exists(Journal.Marker(sub,p.Current.Device)),"Missing interruption marker");
            Reject(()=>new Journal(sub,p,false).Dispose());
            Console.WriteLine("PASS "+p.Current.Device.Key+" "+p.Action+" / restart / 194 packet reference / 388 interruptions / fault guards / UI gates");
        }
        static void Protocol()
        {
            string boot="hid#vid_2dc8&pid_3208#test";
            Require(Source.OneBoot(new[]{boot})==boot,"Boot path");
            Reject(()=>Source.OneBoot(new[]{boot,boot}));
            Reject(()=>Source.OneBoot(new[]{boot,"hid#vid_2dc8&pid_310b#x"}));
            Require(BitConverter.ToString(ReadChannel.Transition(true)).Replace("-","").ToLower()=="8105005100".PadRight(128,'0'),"Entry");
            Require(BitConverter.ToString(ReadChannel.Transition(false)).Replace("-","").ToLower()=="0005070000000800000008000000".PadRight(130,'0'),"Reset");
            byte[] raw=Enumerable.Range(0,65).Select(i=>Convert.ToByte("000005000005002000000020000000005000000e806a0000005d024b4e4c5470028800b680000000000000749d0000136001000000000000000000000000000000".Substring(2*i,2),16)).ToArray();
            Require(ReadChannel.DecodeBoot(raw,0x5000,32).SequenceEqual(raw.Skip(19).Take(32)),"Measured boot reply");
            for(int i=0;i<19;i++) { raw[i]^=1; Reject(()=>ReadChannel.DecodeBoot(raw,0x5000,32)); raw[i]^=1; }
            var request=ReadChannel.BootRead(0x5000,32);
            Require(BitConverter.ToString(request).Replace("-","")=="000505000000200000002000000000500000".PadRight(130,'0'),"Read request");
            var packet=new byte[65]; packet[2]=4; packet[15]=0xb0;
            byte[] ack=new byte[65];ack[2]=5;ack[5]=4;ack[16]=0xb0;
            Maintenance.CheckReply(packet,ack);
            foreach(int i in new[]{0,1,2,3,4,5,6,15,16,17,18}) { ack[i]^=1; Reject(()=>Maintenance.CheckReply(packet,ack)); ack[i]^=1; }
        }
        [STAThread]
        public static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Protocol();
            string dir=args[0],output=args[1];
            foreach(var device in new[]{Target.Controller,Target.Receiver})
            {
                string root=Path.Combine(dir,device.Key);
                var stock=File.ReadAllBytes(args[device==Target.Controller?2:4]);
                var mod=File.ReadAllBytes(args[device==Target.Controller?3:5]);
                Backup Save(byte[] image)=>Backup.Run(device,new Fixture(device,image),root,(n,s)=>{},CancellationToken.None);
                var changed=Save(mod);
                Reject(()=>UpdatePlan.Open(changed));
                var orig=Save(stock);
                var install=UpdatePlan.Open(orig);
                var restore=UpdatePlan.Open(changed);
                Test(install,stock,mod,output);
                Test(restore,mod,stock,output);
                var unknown=(byte[])stock.Clone(); unknown[0x1ffff]^=1;
                var unexpected=Save(unknown);
                Reject(()=>UpdatePlan.Open(unexpected));
                File.WriteAllBytes(orig.FileName,new byte[]{0,1,2});
                Reject(()=>install.RecheckFiles()); Reject(()=>restore.RecheckFiles()); Reject(()=>UpdatePlan.Open(changed));
            }
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Ultimate2Lab
{
    // No UI calls, cancellations, retries or automatic resets on failure. The same
    // transaction runs against a simulated device and the real USB channel.
    sealed class Maintenance
    {
        public bool EnterRequested, WriteAttempted, Verified, RestartRequested, Finished;
        readonly UpdatePlan plan;
        readonly bool rehearse;
        readonly Action<int,string> progress;
        readonly Action<string> record;
        public Maintenance(UpdatePlan plan,bool rehearse,Action<int,string> progress,Action<string> record)
        {
            this.plan=plan; this.rehearse=rehearse; this.progress=progress; this.record=record;
        }

        public static void CheckReply(byte[] packet,byte[] reply)
        {
            if(packet.Length!=65 || reply.Length!=65 || reply[0]!=0 || reply[1]!=0 || reply[2]!=5 ||
                BitConverter.ToUInt16(reply,3)!=0 || BitConverter.ToUInt16(reply,5)!=BitConverter.ToUInt16(packet,2) ||
                BitConverter.ToUInt32(reply,15)!=BitConverter.ToUInt32(packet,14))
                throw new InvalidDataException("Update acknowledgement failed.");
        }
        byte[] Read(IUpdatePort port,int start,int length,int low,int high,string label)
        {
            progress(low,label);
            var data=new byte[length];
            int last=low;
            for(int offset=0;offset<length;offset+=46)
            {
                int n=Math.Min(46,length-offset);
                var block=port.ReadBlock(start+offset,n);
                if(block.Length!=n) throw new InvalidDataException("Short device read.");
                Buffer.BlockCopy(block,0,data,offset,n);
                int step=low+(high-low)*(offset+n)/length;
                if(step>last) { progress(step,label); last=step; }
            }
            return data;
        }
        void Verify(IUpdatePort port,string hash,int low,int high,string label)
        {
            port.Check();
            byte[] image=Read(port,0,Target.Length,low,high,label);
            port.Check();
            if(Target.Hash(image)!=hash) throw new InvalidDataException(label+" failed. Image mismatch.");
            record("matched "+hash);
        }
        public void Run(IUpdatePort port)
        {
            if(EnterRequested) throw new InvalidOperationException("Each transaction can run only once.");
            plan.RecheckFiles();
            Verify(port,plan.Current.Digest,0,20,"Checking the connected device");
            progress(21,"Entering update mode");
            record("enter");
            EnterRequested=true;
            port.Enter();
            Verify(port,plan.Current.Digest,22,rehearse?63:42,"Checking all 128 KiB in update mode");
            string expected=plan.Current.Digest;
            if(!rehearse)
            {
                plan.RecheckFiles();
                for(int s=0;s<2;s++)
                {
                    int sector=s==0?plan.Recipe.First:plan.Recipe.Last;
                    string id="sector "+(s+1)+" of 2";
                    int start=42+s*10;
                    progress(start,"Writing "+id);
                    port.Check();
                    record("before erase "+sector.ToString("X5"));
                    WriteAttempted=true;
                    for(int i=0;i<UpdatePlan.PerSector;i++)
                    {
                        int index=s*UpdatePlan.PerSector+i;
                        var reply=port.Submit(plan,index);
                        CheckReply(plan.Packet(index),reply);
                        if(i%16==15) progress(start+(i+1)/16,"Writing "+id);
                    }
                    byte[] data=Read(port,sector,UpdatePlan.SectorSize,start+6,start+10,"Verifying "+id);
                    if(!plan.MatchesSector(sector,data)) throw new InvalidDataException("Sector verification failed.");
                    record("verified sector "+sector.ToString("X5"));
                }
                expected=plan.Expected;
                Verify(port,expected,62,80,"Verifying the full 128 KiB before restart");
            }
            Verified=true;
            port.Check();
            record("restart");
            RestartRequested=true;
            progress(rehearse?64:81,"Waiting for normal USB mode");
            port.Restart();
            Verify(port,expected,rehearse?65:82,99,"Checking firmware after restart");
            record("complete");
            Finished=true;
            progress(100,rehearse?"Rehearsal complete":"Verified after restart");
        }
        public string Failure()
        {
            if(WriteAttempted && !Verified) return "Write incomplete. Keep USB connected. Do not restart or retry.";
            if(WriteAttempted) return "Write verified in update mode. Restart or final check unconfirmed. Keep USB connected.";
            if(EnterRequested) return "No erase attempted. Check USB mode before continuing. Keep the device connected.";
            return "Stopped before entering update mode.";
        }
    }

    // Persist the intent before erasing. An unresolved write disables further
    // automated writes for this part, even on the next launch.
    sealed class Journal : IDisposable
    {
        public static string Folder=>Path.Combine(Path.GetDirectoryName(Backup.Folder),"Maintenance");
        readonly string pending;
        readonly FileStream log;
        bool started;
        public static string Marker(string root,Target d)=>Path.Combine(root,d.Key+".pending");
        public Journal(string root,UpdatePlan plan,bool rehearsal)
        {
            Directory.CreateDirectory(root);
            pending=Marker(root,plan.Current.Device);
            if(File.Exists(pending)) throw new IOException("Unresolved write. Check the maintenance log before continuing.");
            string path=Path.Combine(root,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+plan.Current.Device.Key+
                "-"+Guid.NewGuid().ToString("N")+".log");
            log=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
            try
            {
                Record(Program.Version+" "+(rehearsal?"rehearse":plan.Action)+" "+plan.Current.Device.Key);
                Record("source "+Path.GetFileName(plan.Current.FileName));
                Record("stock "+Path.GetFileName(plan.Stock.FileName));
                Record("expected "+(rehearsal?plan.Current.Digest:plan.Expected));
            }
            catch { log.Dispose(); throw; }
        }
        public void Record(string line)
        {
            if(!started && line.StartsWith("before erase "))
            {
                using(var flag=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
                {
                    var name=Encoding.UTF8.GetBytes(Path.GetFileName(log.Name));
                    flag.Write(name,0,name.Length);
                    flag.Flush(true);
                }
                started=true;
            }
            byte[] row=Encoding.UTF8.GetBytes(DateTime.UtcNow.ToString("O")+" "+line+Environment.NewLine);
            log.Write(row,0,row.Length);
            log.Flush(true);
            if(started && line=="complete") File.Delete(pending);
        }
        public void Dispose()=>log.Dispose();
    }

    static class DeviceJob
    {
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        public static void Run(UpdatePlan plan,bool rehearsal,Action<int,string> report)
        {
            using(var channel=new ReadChannel(plan.Current.Device))
            using(var journal=new Journal(Journal.Folder,plan,rehearsal))
            {
                if(SetThreadExecutionState(0x80000001)==0) throw new IOException("Could not inhibit idle sleep.");
                var work=new Maintenance(plan,rehearsal,report,journal.Record);
                try { work.Run(channel); }
                catch(Exception e)
                {
                    try { journal.Record("stopped "+e.Message); } catch(Exception) { }
                    throw new IOException(work.Failure()+Environment.NewLine+e.Message,e);
                }
                finally { SetThreadExecutionState(0x80000000); }
            }
        }
    }
}

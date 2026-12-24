using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace Ultimate2Lab
{
    static class FirmwareTests
    {
        static void Check(bool ok,string reason)
        {
            if(!ok) throw new Exception(reason);
        }
        static void Reject<T>(Action test) where T:Exception
        {
            try { test(); }
            catch(T) { return; }
            throw new Exception("Expected "+typeof(T).Name);
        }

        sealed class Simulation:IDeviceReader
        {
            public int Reported=106, Reads;
            public bool Short;
            public int Version()=>Reported;
            public byte[] Read(int address,int length)
            {
                Reads++;
                return new byte[Short?length-1:length];
            }
            public void Recheck() { throw new IOException("Unrecognized header reached bulk read"); }
            public void Dispose() { }
        }

        public static void Run(TextWriter log)
        {
            var controller=Target.Controller;
            var receiver=Target.Receiver;
            var path="hid#vid_2dc8&pid_310b&mi_02#alpha";
            var rx="hid#vid_2dc8&pid_6013#beta";
            string Select(Target d,params string[] p)=>Source.SelectInterface(d,p,_=>true);
            Check(Select(receiver,rx)==rx && Select(controller,path)==path,"Known interfaces");
            Reject<IOException>(()=>Select(controller));
            Reject<IOException>(()=>Select(receiver,path,rx));
            Reject<IOException>(()=>Select(receiver,rx,rx));
            Reject<IOException>(()=>Select(controller,path,path));
            Reject<IOException>(()=>Select(controller,"hid#vid_2dc8&pid_3208#boot"));
            Reject<IOException>(()=>Select(receiver,"hid#vid_2dc8&pid_6012#active"));
            Reject<IOException>(()=>Source.SelectInterface(controller,new[]{path},_=>false));
            var caps=new ushort[32];
            caps[0]=1; caps[1]=0xffa0; caps[2]=caps[3]=64;
            Check(Source.CompatibleCaps(receiver,caps) && !Source.CompatibleCaps(controller,caps),"Vendor collection");
            caps[2]=65;
            Check(!Source.CompatibleCaps(receiver,caps),"Report size");
            Reject<ArgumentOutOfRangeException>(()=>ReadChannel.Request(0,47));
            Reject<ArgumentOutOfRangeException>(()=>ReadChannel.Request(Target.Length-1,2));
            Reject<ArgumentOutOfRangeException>(()=>ReadChannel.Request(-1,46));
            Reject<ArgumentOutOfRangeException>(()=>ReadChannel.Request(0,0));
            for(int offset=0;offset<Target.Length;offset+=46)
            {
                int n=Math.Min(46,Target.Length-offset);
                var r=ReadChannel.Request(offset,n);
                Check(r.Length==64 && r[0]==0x81 && r[1]==5 && BitConverter.ToInt32(r,2)==5 &&
                    BitConverter.ToInt32(r,6)==n && BitConverter.ToInt32(r,10)==n &&
                    BitConverter.ToInt32(r,14)==offset && r.Skip(18).All(x=>x==0),"Read bounds");
            }
            var good=ReadChannel.Request(0x5000,32);
            good[0]=2; good[2]=0; good[4]=5; good[18]=99;
            Check(ReadChannel.Decode(good,0x5000,32)[0]==99,"Reply data");
            for(int j=0;j<18;j++)
            {
                var bad=(byte[])good.Clone(); bad[j]^=1;
                Reject<InvalidDataException>(()=>ReadChannel.Decode(bad,0x5000,32));
            }
            Reject<InvalidDataException>(()=>ReadChannel.Decode(new byte[63],0x5000,32));
            string folder=Path.Combine(Path.GetTempPath(),"U2Sim-"+Guid.NewGuid().ToString("N"));
            var sim=new Simulation{Reported=107};
            void Test(CancellationToken token=default)=>Backup.Run(receiver,sim,folder,(n,s)=>{},token);
            Reject<InvalidDataException>(()=>Test());
            Check(sim.Reads==0,"Unknown version must stop before flash read");
            sim.Reported=106;
            Reject<OperationCanceledException>(()=>Test(new CancellationToken(true)));
            Check(sim.Reads==0,"Cancellation");
            Reject<InvalidDataException>(()=>Test());
            Check(sim.Reads==1,"Wrong header guard");
            sim.Short=true;
            Reject<InvalidDataException>(()=>Test());
            Check(!Directory.Exists(folder),"Unexpected backup");
            Reject<InvalidDataException>(()=>Target.Parse("other"));
            Reject<InvalidDataException>(()=>receiver.Classify(new byte[Target.Length]));
            string garbage=Path.GetTempFileName();
            try
            {
                Reject<InvalidDataException>(()=>Backup.Verify(garbage));
                using(var output=File.Open(garbage,FileMode.Truncate))
                using(var zip=new ZipArchive(output,ZipArchiveMode.Create))
                {
                    zip.CreateEntry("unexpected");
                    zip.CreateEntry("unexpected");
                }
                Reject<InvalidDataException>(()=>Backup.Verify(garbage));
            }
            finally { File.Delete(garbage); }
            log.WriteLine("PASS  firmware interface, read bounds, reply checks, cancellation and invalid archive guards");
        }
    }
}

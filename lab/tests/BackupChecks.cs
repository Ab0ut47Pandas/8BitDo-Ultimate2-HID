// Optional local integration test. Compile with Firmware.cs only. No HID dependency.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace Ultimate2Lab
{
    sealed class Fixture : IDeviceReader
    {
        public int Reads,Checks;
        readonly byte[] image;
        readonly Target part;
        public string Fault="";
        public Fixture(Target target,byte[] input) { part=target; image=input; }
        public int Version()=>part.Version+(Fault=="version" && Checks>=3 ? 1:0);
        public byte[] Read(int address,int count)
        {
            Reads++;
            if(Fault=="disconnect" && Reads==15) throw new IOException("Simulated disconnect.");
            byte[] data=new byte[count];
            Buffer.BlockCopy(image,address,data,0,count);
            if(Fault=="pass2" && Checks==2 && address==0) data[0]^=1;
            if(Fault=="short" && Reads==3) Array.Resize(ref data,count-1);
            return data;
        }
        public void Recheck() { Checks++; }
        public void Dispose() { }
    }

    static class BackupChecks
    {
        static void Assert(bool ok) { if(!ok) throw new Exception("Assertion failed."); }
        static void Reject(Action test)
        {
            try { test(); }
            catch(InvalidDataException) { return; }
            catch(IOException) { return; }
            catch(OperationCanceledException) { return; }
            throw new Exception("Expected test to fail.");
        }

        public static int Main(string[] args)
        {
            string output=args[0];
            var device=Target.Parse(args[1]);
            var data=File.ReadAllBytes(args[2]);
            string state=args[3];
            Assert(data.Length==Target.Length && device.Classify(data)==state);
            foreach(var fault in new[]{"disconnect","pass2","short","version","cancel","save-cancel"})
            {
                var reader=new Fixture(device,data){Fault=fault};
                using(var cts=new CancellationTokenSource())
                    Reject(()=>Backup.Run(device,reader,output,(n,s)=>{
                        if((fault=="cancel" && n>25) || (fault=="save-cancel" && n==97)) cts.Cancel();
                    },cts.Token));
                Assert(!Directory.Exists(output) || Directory.GetFiles(output).Length==0);
            }
            foreach(int index in new[]{0,Target.Base,Target.Base+64})
            {
                var damaged=(byte[])data.Clone(); damaged[index]^=1;
                Reject(()=>device.Classify(damaged));
            }
            var a=Backup.Run(device,new Fixture(device,data),output,(n,s)=>{},CancellationToken.None);
            var b=Backup.Run(device,new Fixture(device,data),output,(n,s)=>{},CancellationToken.None);
            Assert(a.FileName!=b.FileName && File.Exists(a.FileName));
            Assert(a.Digest==Target.Hash(data) && a.State==state && b.Device==device);
            using(var z=ZipFile.Open(a.FileName,ZipArchiveMode.Update))
            using(var w=z.GetEntry("lower.bin").Open())
            {
                w.Position=Target.Length-1;
                w.WriteByte((byte)(data.Last()^1));
            }
            Reject(()=>Backup.Verify(a.FileName));
            using(var z=ZipFile.Open(b.FileName,ZipArchiveMode.Update))
            using(var w=z.GetEntry("manifest.txt").Open())
                w.WriteByte(0);
            Reject(()=>Backup.Verify(b.FileName));
            Console.WriteLine("PASS "+device.Key+" "+state+"   read, failure paths, two saves, image and manifest corruption");
            return 0;
        }
    }
}

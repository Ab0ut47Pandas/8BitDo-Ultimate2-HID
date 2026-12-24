#if REHEARSAL_ONLY
using System;
using System.IO;
using System.Threading;
namespace Ultimate2Lab
{
    static class RestartOnly
    {
        public static int Main(string[] args)
        {
            if(args.Length!=2 || args[0]!="--verify-restart") return 2;
            try
            {
                var d=Target.Parse(args[1]);
                int last=-1;
                void Report(int n,string info)
                {
                    if(n/10!=last || n==100) Console.WriteLine($"{DateTime.Now:HH:mm:ss} {n}% {info}");
                    last=n/10;
                }
                Backup b;
                using(var c=new ReadChannel(d))
                    b=Backup.Run(d,c,Backup.Folder,Report,CancellationToken.None);
                Console.WriteLine(d.Label+" "+d.Firmware+" "+b.State+" "+b.Digest);
                Console.WriteLine(Path.GetFileName(b.FileName));
                if(b.State!="stock") throw new InvalidDataException("Requires stock.");
                var plan=UpdatePlan.Open(b);
                DeviceJob.Run(plan,true,Report);
                Console.WriteLine("PASS "+d.Label+" stock verified before, during and after restart. Flash commands disabled.");
                return 0;
            }
            catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
#endif

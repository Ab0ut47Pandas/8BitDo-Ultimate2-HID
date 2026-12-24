using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("Ultimate 2 Lab")]
[assembly:System.Reflection.AssemblyVersion("0.4.0.1")]
[assembly:System.Reflection.AssemblyInformationalVersion(Ultimate2Lab.Program.Version)]

namespace Ultimate2Lab
{
    static class TraceFile
    {
        public static List<Frame> Read(string path,int limit)
        {
            var list=new List<Frame>();
            long start=0,prev=0;
            using(var file=File.OpenRead(path))
            using(var zip=new GZipStream(file,CompressionMode.Decompress))
            using(var r=new StreamReader(zip))
            {
                if(r.ReadLine()!="qpc_ticks,report_hex") throw new InvalidDataException("Expected qpc_ticks,report_hex.");
                string line;
                while((line=r.ReadLine())!=null)
                {
                    int comma=line.IndexOf(',');
                    if(list.Count>=limit || comma<1 || comma>17 || line.Length!=comma+69)
                        throw new InvalidDataException("Replay exceeds the size limit or has a malformed line.");
                    long t=long.Parse(line.Substring(0,comma),NumberStyles.None,CultureInfo.InvariantCulture);
                    if(list.Count==0) start=t;
                    if(t<prev || t-start>1300000000) throw new InvalidDataException("Invalid replay time.");
                    var data=new byte[34];
                    for(int i=0;i<34;i++) data[i]=byte.Parse(line.Substring(comma+1+i*2,2),NumberStyles.HexNumber);
                    list.Add(Frame.FromHid((long)Math.Round((t-start)*Stopwatch.Frequency/1e7),data));
                    prev=t;
                }
            }
            if(list.Count==0) throw new InvalidDataException("Empty replay.");
            return list;
        }
    }

    static class Program
    {
        public const string Version="0.4.0-beta.1";
        [STAThread]
        static int Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==0 || (args.Length==1 && (args[0]=="--compare" || args[0]=="--firmware" || args[0]=="--steam")))
            {
                var dashboard=new Dashboard();
                if(args.Length==1 && args[0]=="--compare") dashboard.ShowComparison(true);
                if(args.Length==1 && args[0]=="--firmware") dashboard.ShowFirmware(true);
                if(args.Length==1 && args[0]=="--steam") dashboard.Shown+=(s,e)=>dashboard.OpenSteam();
                Application.Run(dashboard);
                return 0;
            }
            if(args.Length!=3 || (args[0]!="--test" && args[0]!="--probe")) return 2;
            string output=Directory.CreateDirectory(args[2]).FullName;
            using(var log=new StreamWriter(Path.Combine(output,"test.txt")))
            {
                try
                {
                    if(args[0]=="--test") Tests.Run(args[1],output,log);
                    else
                    {
                        var devices=Source.Scan(out var message);
                        foreach(var d in devices) log.WriteLine(d.ToString());
                        if(devices.Count!=1) throw new IOException(message+" Need exactly one source.");
                        var d0=devices.Single();
                        var s=new Session(Stopwatch.GetTimestamp(),d0);
                        using(var cts=new CancellationTokenSource(TimeSpan.FromSeconds(3)))
                        {
                            try { d0.Read(f=>s.Samples.Add(f),cts.Token); }
                            catch(OperationCanceledException) when(cts.IsCancellationRequested) { }
                        }
                        log.WriteLine(s.Describe("probe",Stopwatch.GetTimestamp()));
                        if(s.Samples.Count==0) throw new IOException("No input.");
                    }
                    log.WriteLine("PASS");
                    return 0;
                }
                catch(Exception ex) { log.WriteLine(ex); return 1; }
            }
        }
    }
}

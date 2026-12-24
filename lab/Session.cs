using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Ultimate2Lab
{
    sealed class Session
    {
        public readonly long Start;
        public readonly Source Device;
        public readonly List<Frame> Samples=new List<Frame>();
        public const int Length=40;
        public Session(long start, Source source) { Start=start; Device=source; }
        public static string Guide(double t) =>
            t<4 ? "Leave both sticks centered." :
            t<16 ? "Circle both sticks continuously, all the way to the rim." :
            t<26 ? "Sweep slowly left and right, then up and down." :
            t<31 ? "Squeeze and release both triggers fully." :
            t<38 ? "Press PL, PR, L4 and R4 separately." : "Release the controls.";
        public static string Hex(byte[] bytes) => bytes==null ? "" : BitConverter.ToString(bytes).Replace("-","");
        static string F(double value) => value.ToString("0.###",CultureInfo.InvariantCulture);
        public string Describe(string outcome, long end)
        {
            var s=new Stats(true);
            foreach(var f in Samples) s.Add(f);
            var b=new StringBuilder();
            b.AppendLine("Ultimate 2 Lab "+Program.Version+" | "+outcome);
            b.AppendLine(Device.ToString());
            b.AppendLine("Window (seconds)  "+F(Stats.Seconds(end-Start)));
            if(s.N==0) return b.AppendLine("No samples arrived in this window.").ToString();
            b.AppendLine("First to last (seconds)  "+F(s.Span));
            b.AppendLine("Wait for first / time since last sample (ms)  "+F(Stats.Seconds(s.First.Time-Start)*1000)+" / "+F(Stats.Seconds(end-s.Last.Time)*1000));
            b.AppendLine("Last format  "+s.Last.Format);
            if(Device.Hid)
            {
                b.AppendLine("HID reads  "+s.N+"     Arrivals/s  "+F(s.Rate(s.N-1)));
                s.Gaps.Sort();
                if(s.Gaps.Count>0)
                {
                    double ms(double p) => 1000*Stats.Seconds(s.Gaps[(int)Math.Ceiling(p*s.Gaps.Count)-1]);
                    b.AppendLine("Read gap p50 / p95 / p99 / max (ms)  "+F(ms(.5))+" / "+F(ms(.95))+" / "+F(ms(.99))+" / "+F(s.LongestGap));
                }
                b.AppendLine("Fine reports / rejected extensions / format transitions  "+s.Fine+" / "+s.Invalid+" / "+s.Switches);
                b.AppendLine("Standard stick changes  "+s.Legacy+"     Changes/s  "+F(s.Rate(s.Legacy)));
                b.AppendLine("Sensor field changes  "+s.Sensor+"     Changes/s  "+F(s.Rate(s.Sensor)));
                b.AppendLine("Full report changes  "+s.RawChanges);
                b.AppendLine("Standard 8-bit codes LX / LY / RX / RY  "+string.Join(" / ",s.Bytes.Select(x=>x.Count)));
                b.AppendLine("Presses PL / PR / L4 / R4  "+string.Join(" / ",s.Press));
            }
            else b.AppendLine("Cached XInput samples  "+s.N+"     USB report rate unavailable. Verify the selected slot manually.");
            b.AppendLine("Stick changes  "+s.Stick+"     Changes/s  "+F(s.Rate(s.Stick)));
            b.AppendLine("Longest repeated stick state (s)  "+F(s.LongestHold));
            b.AppendLine("Distinct codes LX / LY / RX / RY (last uninterrupted format)  "+s.Counts);
            b.AppendLine("Trigger maxima LT / RT  "+s.MaxLT+" / "+s.MaxRT);
            b.AppendLine();
            b.AppendLine("Window (s)       Samples     Stick changes     Sensor changes");
            int pos=0;
            var windows=new Stats();
            for(int second=0;second<Math.Ceiling(Stats.Seconds(end-Start));second++)
            {
                int old=pos, a=windows.Stick, c=windows.Sensor;
                while(pos<Samples.Count && Samples[pos].Time<Start+(second+1)*Stopwatch.Frequency)
                    windows.Add(Samples[pos++]);
                b.AppendLine($"{second,2} - {second+1,-2}          {pos-old,6}       {windows.Stick-a,6}            {(Device.Hid ? (windows.Sensor-c).ToString() : "-"),6}");
            }
            b.AppendLine();
            b.AppendLine("Rates use first-to-last sample time. See the per-second counts for gaps at either end.");
            b.AppendLine("Windows timing includes buffering and scheduling. XInput reads can repeat or skip states.");
            b.AppendLine("Changes depend on motion. Distinct values do not measure sensor bits, latency or Steam output.");
            b.AppendLine("HID axes use signed fine values when validated, otherwise original bytes. Positive Y points down.");
            b.AppendLine("Firmware versions and device serials were not queried.");
            if(Device.Hid)
            {
                b.AppendLine();
                b.AppendLine("Wireless HID comparison | distinct values by axis");
                b.AppendLine("Your capture uses all standard fields. Fine counts require a valid extension throughout.");
                b.AppendLine("The reference uses both fields from the same 60-second run on one receiver.");
                b.AppendLine("Axis    Your 8-bit    Your fine    Ref 8-bit    Ref fine    Ref Steam*");
                for(int i=0;i<4;i++)
                {
                    string fine=s.Fine==s.N?s.Codes[i].Count.ToString("N0"):"--";
                    b.AppendLine($"{Frame.Names[i],-4} {s.Bytes[i].Count,12:N0} {fine,12} {Reference.Standard[i],12:N0} {Reference.Fine[i],11:N0} {Reference.Steam[i],13:N0}");
                }
                b.AppendLine("* Steam output was measured separately with a modified Steam reader during the reference run.");
                b.AppendLine($"Reference reads/s, stock and patched receiver runs   {Reference.StockRate:N3} / {Reference.FineRate:N3}");
                b.AppendLine("The reference is an example. Movement and observation time affect counts. No gain is guaranteed.");
                b.AppendLine("The handheld startup change only swaps Home and B + Home.");
            }
            return b.ToString();
        }
        public string Save(string dir, string outcome, long end)
        {
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"U2-"+(Device.Hid?"HID":"XInput")+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".zip");
            string temp=path+".part";
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var zip=new ZipArchive(output,ZipArchiveMode.Create))
            {
                using(var w=new StreamWriter(zip.CreateEntry("summary.txt").Open()))
                    w.Write(Describe(outcome,end));
                using(var w=new StreamWriter(zip.CreateEntry("samples.csv",CompressionLevel.Fastest).Open()))
                {
                    w.WriteLine("elapsed_us,format,lx,ly,rx,ry,lt,rt,buttons,hat,hid_hex");
                    foreach(var f in Samples)
                    {
                        w.Write(((long)Math.Round(Stats.Seconds(f.Time-Start)*1e6)).ToString(CultureInfo.InvariantCulture));
                        w.Write(f.Raw==null ? ",xinput," : f.Fine ? ",fine," : f.Suspect ? ",fallback," : ",standard,");
                        foreach(int v in f.Axes) { w.Write(v); w.Write(','); }
                        w.WriteLine($"{f.LT},{f.RT},{f.Buttons},{f.Hat},{Hex(f.Raw)}");
                    }
                }
            }
            File.Move(temp,path);
            return path;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Ultimate2Lab
{
    sealed class Frame
    {
        public long Time;
        public int[] Axes;
        public int LT, RT, Buttons, Hat;
        public byte[] Raw;
        public bool Fine, Suspect;
        public static readonly int[] Extra = {32,4,65536,131072};
        public static readonly string[] Names = {"LX","LY","RX","RY"};
        static readonly int[] offsets = {11,27,29,31};

        public static Frame FromHid(long time, byte[] d)
        {
            if (d.Length != 34 || d[0] != 1) throw new InvalidDataException("Unsupported HID report.");
            var f = new Frame { Time=time, Raw=d, Hat=d[1]&15, LT=d[7], RT=d[6],
                Buttons=d[8]|(d[9]<<8)|(d[10]<<16), Axes=new int[4] };
            bool any=false, valid=true;
            for(int i=0;i<4;i++)
            {
                int p=offsets[i], hi=d[p+1], word=d[p]+(hi<<8);
                any |= word!=0;
                bool x=(i%2)==0;
                valid &= d[i+2]==(x && hi!=127 ? 255-hi : hi);
                f.Axes[i]=x ? 32767-word : word-32768;
            }
            f.Fine=any && valid;
            f.Suspect=any && !valid;
            if (!f.Fine) for(int i=0;i<4;i++) f.Axes[i]=d[i+2];
            return f;
        }

        public double Position(int i) => Raw!=null && !Fine ?
            (Axes[i]-127.5)/127.5 : Axes[i]/32768.0;

        public string Format => Raw==null ? "XInput signed 16-bit fields" : Fine ?
            "Fine HID 16-bit + 8-bit" : Suspect ? "8-bit fallback" : "Standard 8-bit HID";

        public static bool Changed(byte[] a, byte[] b, int start, int n)
        {
            for(int i=start;i<start+n;i++) if(a[i]!=b[i]) return true;
            return false;
        }
    }

    sealed class Stats
    {
        public Frame First, Last;
        public int N, Stick, Sensor, Legacy, Fine, Invalid, RawChanges, Switches;
        public readonly HashSet<int>[] Codes = Frame.Names.Select(_=>new HashSet<int>()).ToArray();
        public readonly HashSet<int>[] Bytes = Frame.Names.Select(_=>new HashSet<int>()).ToArray();
        public readonly int[] Press = new int[4];
        public int MaxLT, MaxRT;
        public long LastMotion;
        public double LongestGap, LongestHold;
        public readonly List<long> Gaps = new List<long>();
        readonly bool keepGaps;
        public Stats(bool gaps=false) { keepGaps=gaps; }
        public static double Seconds(long dt) => dt/(double)Stopwatch.Frequency;
        public double Span => First==null ? 0 : Seconds(Last.Time-First.Time);
        public double Rate(int count) => Span<=0 ? 0 : count/Span;
        public string Counts => string.Join(" / ",Codes.Select(c=>c.Count.ToString()));
        public void Add(Frame f)
        {
            if(First==null) { First=f; LastMotion=f.Time; }
            N++;
            if(f.Fine) Fine++;
            if(f.Suspect) Invalid++;
            if(Last!=null)
            {
                long gap=f.Time-Last.Time;
                if(gap<0) throw new InvalidDataException("Timestamps out of order.");
                if(keepGaps) Gaps.Add(gap);
                LongestGap=Math.Max(LongestGap,Seconds(gap)*1000);
                bool same=f.Fine==Last.Fine;
                if(!same)
                {
                    Switches++;
                    foreach(var codes in Codes) codes.Clear();
                    LastMotion=f.Time;
                }
                if(same && (f.Axes[0]!=Last.Axes[0] || f.Axes[1]!=Last.Axes[1] ||
                    f.Axes[2]!=Last.Axes[2] || f.Axes[3]!=Last.Axes[3]))
                {
                    Stick++;
                    LastMotion=f.Time;
                }
                LongestHold=Math.Max(LongestHold,Seconds(f.Time-LastMotion));
                if(f.Raw!=null)
                {
                    if(Frame.Changed(f.Raw,Last.Raw,2,4)) Legacy++;
                    if(Frame.Changed(f.Raw,Last.Raw,15,12)) Sensor++;
                    if(Frame.Changed(f.Raw,Last.Raw,0,34)) RawChanges++;
                    for(int i=0;i<4;i++)
                        if((f.Buttons & ~Last.Buttons & Frame.Extra[i])!=0) Press[i]++;
                }
            }
            for(int i=0;i<4;i++)
            {
                Codes[i].Add(f.Axes[i]);
                if(f.Raw!=null) Bytes[i].Add(f.Raw[2+i]);
            }
            MaxLT=Math.Max(MaxLT,f.LT);
            MaxRT=Math.Max(MaxRT,f.RT);
            Last=f;
        }
    }

    // Use a moving one-second window, including time with no reads.
    sealed class Live
    {
        public readonly Stats Total = new Stats();
        readonly Queue<long> frames=new Queue<long>(), sticks=new Queue<long>(), sensors=new Queue<long>();
        public int Reports=>frames.Count;
        public int Sticks=>sticks.Count;
        public int Sensors=>sensors.Count;
        public void Trim(long now)
        {
            long limit=now-Stopwatch.Frequency;
            foreach(var q in new[]{frames,sticks,sensors})
                while(q.Count>0 && q.Peek()<=limit) q.Dequeue();
        }
        public void Add(Frame f)
        {
            int before=Total.Stick, sensor=Total.Sensor;
            Total.Add(f);
            frames.Enqueue(f.Time);
            if(Total.Stick!=before) sticks.Enqueue(f.Time);
            if(Total.Sensor!=sensor) sensors.Enqueue(f.Time);
            if((Total.N&255)==0) Trim(f.Time);
        }
    }
}

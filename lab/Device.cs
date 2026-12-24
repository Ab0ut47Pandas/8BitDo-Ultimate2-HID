using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Ultimate2Lab
{
    // Discovery uses only the two tested PC identities. Device paths stay in memory.
    sealed partial class Source
    {
        public string Path;
        public int Slot = -1;
        public bool Hid => Slot < 0;
        public override string ToString() => Hid ? "Wireless HID  ·  2DC8:6012" :
            "XInput  ·  slot " + Slot + "  ·  2DC8:310B present";

        [StructLayout(LayoutKind.Sequential)]
        struct Interface { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        struct State
        {
            public uint Packet;
            public ushort Buttons;
            public byte LT, RT;
            public short LX, LY, RX, RY;
        }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] static extern byte HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
        [DllImport("hid.dll")] static extern byte HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr SetupDiGetClassDevsW(ref Guid guid,string enumerator,IntPtr parent,uint flags);
        [DllImport("setupapi.dll",SetLastError=true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set,IntPtr info,ref Guid guid,uint index,ref Interface data);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode)]
        static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set,ref Interface data,IntPtr detail,uint size,out uint needed,IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint slot,out State state);

        static bool IsGamepad(string path)
        {
            using (var h=CreateFileW(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero))
            {
                if (h.IsInvalid || HidD_GetPreparsedData(h,out var data)==0) return false;
                try
                {
                    var caps=new ushort[32];
                    return HidP_GetCaps(data,caps)==0x110000 && caps[0]==5 && caps[1]==1 && caps[2]==34;
                }
                finally { HidD_FreePreparsedData(data); }
            }
        }

        static List<string> Interfaces(bool strict)
        {
            var paths=new List<string>();
            HidD_GetHidGuid(out var guid);
            var set=SetupDiGetClassDevsW(ref guid,null,IntPtr.Zero,0x12);
            if (set==new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                for (uint n=0; ; n++)
                {
                    var iface=new Interface { Size=Marshal.SizeOf(typeof(Interface)) };
                    if (!SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref guid,n,ref iface))
                    {
                        int code=Marshal.GetLastWin32Error();
                        if(strict && code!=259) throw new Win32Exception(code);
                        break;
                    }
                    SetupDiGetDeviceInterfaceDetailW(set,ref iface,IntPtr.Zero,0,out var len,IntPtr.Zero);
                    if (len<8 || len>65536)
                    {
                        if(strict) throw new IOException("USB device list changed. Refresh and retry.");
                        continue;
                    }
                    var mem=Marshal.AllocHGlobal((int)len);
                    try
                    {
                        Marshal.WriteInt32(mem,IntPtr.Size==8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetailW(set,ref iface,mem,len,out _,IntPtr.Zero))
                        {
                            if(strict) throw new IOException("Cannot enumerate every interface. Please refresh.");
                            continue;
                        }
                        paths.Add(Marshal.PtrToStringUni(mem+4));
                    }
                    finally { Marshal.FreeHGlobal(mem); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return paths;
        }

        public static List<Source> Scan(out string hint)
        {
            var sources=new List<Source>();
            bool xinput=false, idle=false, unknown=false;
            foreach(string path in Interfaces(false))
            {
                string key=path.ToLowerInvariant();
                if (key.Contains("vid_2dc8&pid_6013")) idle=true;
                if (key.Contains("vid_2dc8&pid_310b")) xinput=true;
                if (key.Contains("vid_2dc8&pid_6012"))
                {
                    if (IsGamepad(path)) sources.Add(new Source {Path=path});
                    else unknown=true;
                }
            }
            if (sources.Count>1)
            {
                hint="Multiple Ultimate 2 receivers found. Connect one at a time.";
                return new List<Source>();
            }
            if (xinput)
                for (int slot=0;slot<4;slot++)
                    if (XInputGetState((uint)slot,out _)==0) sources.Add(new Source {Slot=slot});
            hint=unknown ? "Unrecognized HID layout. Requires a 34-byte gamepad report." :
                idle ? "Receiver connected. Turn on the controller in 2.4G mode." :
                xinput ? "Waiting for a live XInput slot." : "Connect an Ultimate 2 Wireless for PC using its receiver or a USB cable.";
            return sources;
        }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes, string name, uint flags, uint access);
        [DllImport("kernel32.dll")]
        static extern bool SetWaitableTimer(SafeWaitHandle h, ref long due, int period, IntPtr callback, IntPtr arg, bool resume);

        public void Read(Action<Frame> publish,CancellationToken token)
        {
            if (Hid)
            {
                using (var h=CreateFileW(Path,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero))
                {
                    if (h.IsInvalid) throw new IOException("Cannot open the gamepad. Close other test tools and refresh.");
                    using (var stream=new FileStream(h,FileAccess.Read,1,true))
                    {
                        while (!token.IsCancellationRequested)
                        {
                            var data=new byte[34];
                            int count=stream.ReadAsync(data,0,data.Length,token).GetAwaiter().GetResult();
                            long now=Stopwatch.GetTimestamp();
                            if (count!=34 || data[0]!=1) throw new InvalidDataException("Unexpected HID report. Recording stopped.");
                            publish(Frame.FromHid(now,data));
                        }
                    }
                }
            }
            else
            {
                // Only the changes in cached XInput state are meaningful here.
                using (var timer=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x100002))
                using (var wait=new EventWaitHandle(false,EventResetMode.AutoReset))
                {
                    if(!timer.IsInvalid) wait.SafeWaitHandle=timer;
                    while (!token.IsCancellationRequested)
                    {
                        if (XInputGetState((uint)Slot,out var state)!=0) throw new IOException("XInput slot disconnected.");
                        long now=Stopwatch.GetTimestamp();
                        publish(new Frame {
                            Time=now, Axes=new int[]{state.LX,-(int)state.LY,state.RX,-(int)state.RY},
                            LT=state.LT,RT=state.RT,Buttons=state.Buttons, Hat=-1
                        });
                        long due=-2500; // 250 us request. Scheduler granularity varies.
                        if (!timer.IsInvalid && SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false))
                            wait.WaitOne(10);
                        else Thread.Sleep(1);
                    }
                }
            }
        }
    }
}

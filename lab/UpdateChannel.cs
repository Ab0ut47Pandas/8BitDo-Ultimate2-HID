using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Ultimate2Lab
{
    sealed partial class Source
    {
        internal static string OneBoot(string[] paths)
        {
            var seen=paths.Select(p=>p.ToLowerInvariant()).Where(p=>p.Contains("vid_2dc8&pid_")).ToArray();
            if(seen.Length!=1 || !seen[0].Contains("vid_2dc8&pid_3208#"))
                throw new IOException("Expected one isolated 8BitDo update interface.");
            return seen[0];
        }
        public static string BootPath()=>OneBoot(Interfaces(true).ToArray());

        public static SafeFileHandle OpenBoot(string path)
        {
            // Both products use this interface. No flash command is allowed until
            // the whole lower image has been matched on this same open handle.
            var h=CreateFileW(path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
            try
            {
                var a=new Attributes{Size=Marshal.SizeOf(typeof(Attributes))};
                if(h.IsInvalid || HidD_GetAttributes(h,ref a)==0 || a.Vendor!=0x2dc8 || a.Product!=0x3208 ||
                    HidD_GetPreparsedData(h,out var data)==0)
                    throw new IOException("Cannot open the update interface.");
                try
                {
                    var c=new ushort[32];
                    if(HidP_GetCaps(data,c)!=0x110000 || c[0]!=1 || c[1]!=0x8c || c[2]!=65 || c[3]!=65 || c[4]!=0)
                        throw new InvalidDataException("Unexpected update report descriptor.");
                }
                finally { HidD_FreePreparsedData(data); }
                return h;
            }
            catch { h.Dispose(); throw; }
        }
    }

    interface IUpdatePort
    {
        void Check();
        void Enter();
        void Restart();
        byte[] ReadBlock(int address,int count);
        byte[] Submit(UpdatePlan plan,int index);
    }

    sealed partial class ReadChannel : IUpdatePort
    {
        string bootPath;
        internal static byte[] BootRead(int address,int count)
        {
            var data=new byte[65];
            Buffer.BlockCopy(Request(address,count),1,data,1,63);
            return data;
        }
        internal static byte[] DecodeBoot(byte[] reply,int address,int count)
        {
            if(reply.Length!=65 || reply[0]!=0 || reply[1]!=0)
                throw new InvalidDataException("Incorrect update read framing.");
            var normal=new byte[64];
            normal[0]=2;
            Buffer.BlockCopy(reply,2,normal,1,63);
            return Decode(normal,address,count);
        }
        internal static byte[] Transition(bool enter)
        {
            if(enter)
            {
                var normal=new byte[64];
                normal[0]=0x81; normal[1]=5; normal[3]=0x51;
                return normal;
            }
            var r=new byte[65];
            r[1]=5; r[2]=7; r[6]=r[10]=8;
            return r;
        }
        static string WaitFor(Func<string> find)
        {
            for(int i=0;i<60;i++)
            {
                Thread.Sleep(250);
                try { return find(); }
                catch(IOException) { }
                catch(System.ComponentModel.Win32Exception) { }
            }
            throw new IOException("USB did not return in the expected mode.");
        }
        void Switch(bool enter)
        {
            if((bootPath==null)!=enter) throw new InvalidOperationException("Wrong device mode.");
            var request=Transition(enter);
            using(var output=new Transfer(handle,request.Length))
            {
                output.Start(request);
                output.Finish();
            }
            handle.Dispose();
            if(enter)
            {
                bootPath=WaitFor(Source.BootPath);
                handle=Source.OpenBoot(bootPath);
            }
            else
            {
                if(WaitFor(()=>Source.FirmwarePath(target))!=path)
                    throw new IOException("USB path changed after restart.");
                handle=Source.OpenForReads(path,target);
                bootPath=null;
            }
        }
        void IUpdatePort.Check()
        {
            if(bootPath!=null)
            {
                if(Source.BootPath()!=bootPath) throw new IOException("Update connection changed.");
                return;
            }
            Recheck();
            if(Version()!=target.Version) throw new InvalidDataException("Firmware version changed.");
        }
        void IUpdatePort.Enter()=>Switch(true);
        void IUpdatePort.Restart()=>Switch(false);
        byte[] IUpdatePort.ReadBlock(int address,int count)=>bootPath==null ? Read(address,count) :
            DecodeBoot(Exchange(BootRead(address,count)),address,count);
        byte[] IUpdatePort.Submit(UpdatePlan plan,int index)
        {
#if REHEARSAL_ONLY
            throw new InvalidOperationException("No flash operations in the restart test.");
#else
            if(bootPath==null || target!=plan.Current.Device) throw new InvalidOperationException("Target mismatch.");
            return Exchange(plan.Packet(index));
#endif
        }
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Ultimate2Lab
{
    sealed partial class Source
    {
        [DllImport("hid.dll")] static extern byte HidD_GetAttributes(SafeFileHandle h,ref Attributes attributes);
        [DllImport("hid.dll",CharSet=CharSet.Unicode)] static extern byte HidD_GetProductString(SafeFileHandle h,StringBuilder value,int bytes);
        [StructLayout(LayoutKind.Sequential)]
        struct Attributes { public int Size; public ushort Vendor, Product, Revision; }

        static bool Matches(SafeFileHandle h,Target d)
        {
            var a=new Attributes{Size=Marshal.SizeOf(typeof(Attributes))};
            var product=new StringBuilder(128);
            if(h.IsInvalid || HidD_GetAttributes(h,ref a)==0 || a.Vendor!=0x2dc8 ||
                a.Product!=Convert.ToUInt16(d.Pid,16) || a.Revision!=d.Revision ||
                HidD_GetProductString(h,product,256)==0 || product.ToString().Trim()!=d.Product ||
                HidD_GetPreparsedData(h,out var data)==0) return false;
            try
            {
                var c=new ushort[32];
                return HidP_GetCaps(data,c)==0x110000 && CompatibleCaps(d,c);
            }
            finally { HidD_FreePreparsedData(data); }
        }
        internal static bool CompatibleCaps(Target d,ushort[] c) =>
            c.Length==32 && c[0]==1 && c[1]==d.Page && c[2]==64 && c[3]==64 && c[4]==0;

        internal static string SelectInterface(Target device,IEnumerable<string> paths,Func<string,bool> matches)
        {
            string[] all=paths.Where(p=>p.ToLowerInvariant().Contains("vid_2dc8&pid_")).ToArray();
            if(all.Length==0) throw new IOException("No 8BitDo device found.");
            string prefix="vid_2dc8&pid_"+device.Pid;
            if(all.Any(p=>!p.ToLowerInvariant().Contains(prefix)))
                throw new IOException(device==Target.Controller?"Unplug the receiver and use the controller USB cable only.":
                    "Turn off the controller and unplug its cable. Leave only the idle receiver.");
            if(device==Target.Controller && all.Count(p=>p.IndexOf("&mi_02#",StringComparison.OrdinalIgnoreCase)>=0)>1)
                throw new IOException("Multiple controller interfaces. Connect only one device.");
            var candidates=all.Where(matches).ToArray();
            if(candidates.Length!=1 || (device==Target.Receiver && all.Length!=1))
                throw new IOException("Expected one supported "+device.Key+" interface. Check the connection.");
            return candidates[0];
        }

        public static string FirmwarePath(Target device)
        {
            return SelectInterface(device,Interfaces(true),path=>{
                using(var h=CreateFileW(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)) return Matches(h,device);
            });
        }
        public static SafeFileHandle OpenForReads(string path,Target device)
        {
            // Windows requires write access to send the version and read requests.
            var h=CreateFileW(path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
            if(h.IsInvalid || !Matches(h,device))
            {
                h.Dispose();
                throw new IOException("Cannot open the verified interface. Close the 8BitDo utility and retry.");
            }
            return h;
        }
    }

    // Normal and update modes share the same overlapped IO implementation.
    sealed partial class ReadChannel : IDeviceReader
    {
        readonly Target target;
        readonly string path;
        SafeFileHandle handle;
        readonly Mutex mutex=new Mutex(false,@"Local\Ultimate2Lab_FirmwareReader");
        bool owns;
        public ReadChannel(Target d)
        {
            try
            {
                try { owns=mutex.WaitOne(0); } catch(AbandonedMutexException) { owns=true; }
                if(!owns) throw new IOException("Another backup is running.");
                target=d; path=Source.FirmwarePath(d);
                handle=Source.OpenForReads(path,d);
            }
            catch { Dispose(); throw; }
        }
        public void Recheck()
        {
            if(path!=Source.FirmwarePath(target)) throw new IOException("Device changed. Backup stopped.");
        }
        public void Dispose()
        {
            handle?.Dispose();
            if(owns) { mutex.ReleaseMutex(); owns=false; }
            mutex.Dispose();
        }
        public int Version()
        {
            var request=new byte[64];
            request[0]=0x81; request[1]=5; request[3]=0x21; request[4]=1;
            var reply=Exchange(request);
            if(reply[0]!=2 || reply[1]!=0x22 || BitConverter.ToUInt32(reply,2)>9999)
                throw new InvalidDataException("Unexpected version reply.");
            return BitConverter.ToUInt16(reply,2);
        }
        internal static byte[] Request(int address,int count)
        {
            if(count<1 || count>46 || address<0 || address>Target.Length-count)
                throw new ArgumentOutOfRangeException();
            var r=new byte[64];
            r[0]=0x81; r[1]=5; r[2]=5;
            r[6]=r[10]=(byte)count;
            Buffer.BlockCopy(BitConverter.GetBytes(address),0,r,14,4);
            return r;
        }
        internal static byte[] Decode(byte[] b,int address,int count)
        {
            if(count<1 || count>46 || address<0 || address>Target.Length-count ||
                b.Length!=64 || b[0]!=2 || b[1]!=5 || BitConverter.ToUInt16(b,2)!=0 ||
                BitConverter.ToUInt16(b,4)!=5 || BitConverter.ToInt32(b,6)!=count ||
                BitConverter.ToInt32(b,10)!=count || BitConverter.ToInt32(b,14)!=address)
                throw new InvalidDataException("Unexpected address, length or status in the reply.");
            var result=new byte[count];
            Buffer.BlockCopy(b,18,result,0,count);
            return result;
        }
        public byte[] Read(int address,int count)=>Decode(Exchange(Request(address,count)),address,count);

        [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadFile(SafeFileHandle h,IntPtr data,int n,out int count,IntPtr op);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteFile(SafeFileHandle h,IntPtr data,int n,out int count,IntPtr op);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle h,IntPtr op,out int count,bool wait);
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h,IntPtr op);
        // Unmanaged buffers and OVERLAPPED structures remain valid until cancellation completes.
        sealed class Transfer : IDisposable
        {
            readonly SafeFileHandle handle;
            readonly ManualResetEvent ready=new ManualResetEvent(false);
            readonly IntPtr op=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            public readonly IntPtr Buffer=Marshal.AllocHGlobal(65);
            readonly int size;
            bool pending;
            public Transfer(SafeFileHandle handle,int size=64)
            {
                if(size!=64 && size!=65) throw new ArgumentOutOfRangeException();
                this.size=size;
                this.handle=handle;
                Marshal.StructureToPtr(new NativeOverlapped{EventHandle=ready.SafeWaitHandle.DangerousGetHandle()},op,false);
            }
            public void Start(byte[] request)
            {
                int n;
                if(request!=null)
                {
                    if(request.Length!=size) throw new InvalidDataException("Report framing mismatch.");
                    Marshal.Copy(request,0,Buffer,size);
                }
                bool ok=request==null?ReadFile(handle,Buffer,size,out n,op):WriteFile(handle,Buffer,size,out n,op);
                if(!ok)
                {
                    int code=Marshal.GetLastWin32Error();
                    if(code!=997) throw new Win32Exception(code);
                    pending=true;
                }
                else if(n!=size) throw new IOException("Incomplete report.");
            }
            public void Finish()
            {
                if(!pending) return;
                if(!ready.WaitOne(size==65?3500:2000)) throw new TimeoutException("Device timed out.");
                if(!GetOverlappedResult(handle,op,out int n,false)) throw new Win32Exception(Marshal.GetLastWin32Error());
                pending=false;
                if(n!=size) throw new IOException("Incomplete report.");
            }
            public void Dispose()
            {
                if(pending) { CancelIoEx(handle,op); GetOverlappedResult(handle,op,out _,true); }
                Marshal.FreeHGlobal(op); Marshal.FreeHGlobal(Buffer); ready.Dispose();
            }
        }
        byte[] Exchange(byte[] request)
        {
            int size=request.Length;
            using(var input=new Transfer(handle,size))
            using(var output=new Transfer(handle,size))
            {
                input.Start(null);
                output.Start(request);
                output.Finish();
                input.Finish();
                var reply=new byte[size];
                Marshal.Copy(input.Buffer,reply,0,size);
                return reply;
            }
        }
    }
}

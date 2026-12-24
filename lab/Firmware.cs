using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Ultimate2Lab
{
    sealed class Target
    {
        public readonly string Key, Pid, Product, Header, Boot, Stock, Patched;
        public readonly int Page, Revision, Version, Size;
        public string Label=>Key=="receiver"?"Receiver":"Controller";
        public string Firmware=>FormatVersion(Version);
        public static string FormatVersion(int n)=>$"{n/100}.{n%100:D2}";
        public const int Length=0x20000, Base=0x5000;
        public static readonly Target Receiver=new Target("receiver","6013",0xffa0,0x0200,"Ultimate 2",106,40448,
            "be407d959ef4d52fcd3824f57c21f50b6432a57bc3b4ba32478e4d957210478b",
            "20b9904986708ffae77491630faa24a5fb98ef073cdb557488a82be05e9ce5e7",
            "e5bc101ea9b9f1c970a7fbffe4a92261400ad49cbdb58d4190d08a6fd404b3fe",
            "7f47efe7dd3bb08f648a7602ec600a7d6675cb377bbfc3bf8925bbbccfa63e01");
        public static readonly Target Controller=new Target("controller","310b",0xff7a,0x0114,
            "8BitDo Ultimate 2 Wireless Controller for PC",110,96872,
            "38dc26695e69d57a9ebd3f945c3c1f5f98f920f219ae44168083c6382c68c6f6",
            "faab5fff75e88556749d15980f84926592fc04329da2866e9af36919af529fa5",
            "d7fdb52f7e5a2f632eb850358c674833e73324bfdb426927e4cadfd71fc0ced2",
            "14694a61ab1fd6fe525622e71b7c37fc4e1cfaca22e77c79d4e15eeafff6db25");
        Target(string key,string pid,int page,int revision,string product,int version,int size,
            string header,string boot,string stock,string patched)
        {
            Key=key; Pid=pid; Page=page; Revision=revision; Product=product; Version=version;
            Size=size; Header=header; Boot=boot; Stock=stock; Patched=patched;
        }
        public static Target Parse(string key)
        {
            if(key=="controller") return Controller;
            if(key=="receiver") return Receiver;
            throw new InvalidDataException("Unknown component.");
        }
        public static string Hash(byte[] bytes,int offset=0,int size=-1)
        {
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes,offset,size<0?bytes.Length-offset:size))
                    .Replace("-","").ToLowerInvariant();
        }
        public string Classify(byte[] data)
        {
            if(data.Length!=Length || Hash(data,Base,32)!=Header)
                throw new InvalidDataException("Unrecognized application header.");
            if(Hash(data,0,Base)!=Boot)
                throw new InvalidDataException("Boot area differs from the tested unit. Compatibility unknown.");
            var program=Hash(data,Base,Size);
            if(program==Stock) return "stock";
            if(program==Patched) return "modified";
            throw new InvalidDataException("Unknown program hash. This firmware is unsupported.");
        }
    }

    interface IDeviceReader : IDisposable
    {
        int Version();
        byte[] Read(int address,int length);
        void Recheck();
    }

    sealed class Backup
    {
        public static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Ultimate 2 Lab","Backups");
        public readonly Target Device;
        public readonly string FileName, State, Digest;
        public readonly DateTime Created;
        public string Kind=>State=="stock"?"Stock":Device==Target.Controller?"Modified · startup":"Modified · fine HID";
        Backup(Target device,string file,string state,string digest,DateTime created)
        {
            Device=device; FileName=file; State=state; Digest=digest; Created=created;
        }

        // Only the lower 128 KiB, including complete application sectors.
        // No upper settings region or USB identifiers are requested.
        public static Backup Run(Target device,IDeviceReader reader,string folder,Action<int,string> progress,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            progress(0,"Checking version");
            int reported=reader.Version();
            if(reported!=device.Version)
                throw new InvalidDataException("Reported "+Target.FormatVersion(reported)+". Only "+device.Firmware+" is supported here.");
            progress(0,"Version "+device.Firmware+"  ·  checking program header");
            if(Target.Hash(reader.Read(Target.Base,32))!=device.Header)
                throw new InvalidDataException("Unexpected header. Check the cable and hardware revision.");
            byte[] first=null;
            string state=null;
            for(int pass=0;pass<2;pass++)
            {
                var data=new byte[Target.Length];
                reader.Recheck();
                for(int offset=0;offset<data.Length;offset+=46)
                {
                    token.ThrowIfCancellationRequested();
                    int n=Math.Min(46,data.Length-offset);
                    byte[] chunk=reader.Read(offset,n);
                    if(chunk.Length!=n) throw new InvalidDataException("Short firmware read.");
                    Buffer.BlockCopy(chunk,0,data,offset,n);
                    if(offset%(46*32)==0)
                        progress(pass*48+48*offset/data.Length,device.Firmware+"  ·  Read "+(pass+1)+" of 2");
                }
                if(pass==0)
                {
                    state=device.Classify(data);
                    first=data;
                }
                else if(!first.SequenceEqual(data))
                    throw new InvalidDataException("The two reads differ. No backup saved.");
            }
            token.ThrowIfCancellationRequested();
            reader.Recheck();
            if(reader.Version()!=reported) throw new InvalidDataException("Version changed during backup.");
            progress(97,"Reopening and checking the backup");
            var result=Save(folder,device,first,state,token);
            progress(100,"Backup verified");
            return result;
        }

        static string Manifest(Target device,byte[] image,string state,DateTime created)
        {
            return string.Join("\n",new[]{"Ultimate2Lab backup 1",device.Key,created.ToString("O",System.Globalization.CultureInfo.InvariantCulture),
                "firmware="+device.Firmware,"state="+state,"base=0","length=131072","passes=2",
                "program_sha256="+Target.Hash(image,Target.Base,device.Size),
                "image_sha256="+Target.Hash(image),""});
        }
        static Backup Save(string folder,Target device,byte[] image,string state,CancellationToken token)
        {
            Directory.CreateDirectory(folder);
            var now=DateTime.UtcNow;
            string file=Path.Combine(folder,$"U2-{device.Key}-{device.Firmware}-{state}-{now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.u2backup");
            string temp=file+".partial";
            bool own=false;
            try
            {
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                {
                    own=true;
                    using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true))
                    {
                        using(var w=zip.CreateEntry("lower.bin",CompressionLevel.NoCompression).Open())
                            w.Write(image,0,image.Length);
                        using(var w=new StreamWriter(zip.CreateEntry("manifest.txt").Open(),new UTF8Encoding(false)))
                            w.Write(Manifest(device,image,state,now));
                    }
                    stream.Flush(true);
                }
                var saved=Verify(temp);
                if(saved.Device!=device || saved.State!=state || saved.Digest!=Target.Hash(image))
                    throw new InvalidDataException("On-disk backup verification failed.");
                token.ThrowIfCancellationRequested();
                File.Move(temp,file);
                return new Backup(device,file,state,saved.Digest,now);
            }
            finally { if(own && File.Exists(temp)) File.Delete(temp); }
        }

        static byte[] Entry(ZipArchive zip,string name,int max)
        {
            var e=zip.GetEntry(name);
            if(e==null || e.Length<1 || e.Length>max) throw new InvalidDataException("Invalid backup entry.");
            using(var stream=e.Open())
            using(var r=new BinaryReader(stream))
            {
                var data=r.ReadBytes((int)e.Length);
                if(data.Length!=e.Length || stream.ReadByte()!=-1) throw new InvalidDataException("Bad entry length.");
                return data;
            }
        }
        public static Backup Verify(string file)=>Verify(file,out _);
        public static Backup Verify(string file,out byte[] image)
        {
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length>Target.Length+8192) throw new InvalidDataException("Unexpected backup size.");
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
                {
                    if(zip.Entries.Count!=2) throw new InvalidDataException("Expected two backup entries.");
                    string text=Encoding.UTF8.GetString(Entry(zip,"manifest.txt",1024));
                    var fields=text.Split('\n');
                    if(fields.Length!=11 || fields[0]!="Ultimate2Lab backup 1" ||
                        !DateTime.TryParseExact(fields[2],"O",System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.RoundtripKind,out var created) || created.Kind!=DateTimeKind.Utc)
                        throw new InvalidDataException("Unsupported backup manifest.");
                    var device=Target.Parse(fields[1]);
                    image=Entry(zip,"lower.bin",Target.Length);
                    string state=device.Classify(image);
                    if(text!=Manifest(device,image,state,created)) throw new InvalidDataException("Backup failed verification.");
                    return new Backup(device,file,state,Target.Hash(image),created);
                }
            }
        }
    }
}

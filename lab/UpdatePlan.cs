using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Ultimate2Lab
{
    // Full lower-image hashes and serialized plan hashes come from
    // the four prior hardware runs. No caller-supplied patches or sector addresses.
    sealed class Recipe
    {
        public static readonly Recipe Controller=new Recipe(Target.Controller,0x10000,0x1c000,
            "46c40755caf8ee2d3da734ee378cf7a9322ef51ee3c35cd9af0a8d5f54d0e4af",
            "368cb3a54993761ddbadf1640950bc3b821d34596893ef421fda946f1f1f22bf",
            "6fd89868425fa25e155a1356d52b964e0d867ef97df7367aa9bcef03fbf8d344",
            "f8c4e4f60651e5107523fb3f038272cf7b2fdaa1c7f2f7491f18638680bb43af",
            new int[] {
                0x10045,0x03,0x10046,0x1a,0x10048,0x96,0x10049,0xaa,0x1004a,0x93,
                0x1004b,0xf0,0x1004c,0x0a,0x1004d,0xc2,0x1004e,0x03,0x1004f,0x61,
                0x10050,0x11,0x10051,0xa9,0x10052,0x1d,0x10053,0xc0,0x10054,0x85,
                0x10055,0x01,0x10056,0x94,0x10057,0xfb,0x10058,0x12,0x1005a,0x02,
                0x1005c,0x03,0x1ca60,0xb9,0x1ca61,0xc6,0x1ca62,0x0e,0x1ca63,0x35,
                0x1ca64,0xab,0x1ca65,0x01,
            });
        public static readonly Recipe Receiver=new Recipe(Target.Receiver,0xb000,0xe000,
            "d54dd177017aa94d19c7adf2ad927f2c6cd9ea24c1085d504a051582459ac624",
            "9815ce7d60c6f8cafb3ed910da3c170df3def11a12758222681dd82a36ee7404",
            "bb610bf8abb5e8573e7f6b7df8f7585eed78961a484edf2a08d77159b3e09165",
            "f761e22ab955850bcab9c6e790e8a195dc7015e04bc30a5ed74cfb3aabd17348",
            new int[] {
                0xbb7e,0x62,0xbb7f,0xf2,0xbb80,0x55,0xbb81,0xdf,0xbb82,0x4f,
                0xbb83,0x5e,0xbb84,0x37,0xbb85,0x88,0xbb86,0x8d,0xbb87,0xe3,
                0xbb88,0xe2,0xbb89,0xff,0xbb8a,0xda,0xbb8b,0xd5,0xbb8c,0x21,
                0xbb8d,0x0a,0xbb8e,0x2d,0xbb90,0x46,0xbb91,0x5f,0xbb92,0x09,
                0xbb93,0x3e,0xbb94,0xa4,0xbb95,0xa0,0xbb96,0x34,0xbb97,0xe9,
                0xbb98,0x34,0xbb99,0x3e,0xbb9a,0x45,0xbb9b,0x43,0xbb9c,0x20,
                0xbb9d,0x02,0xbba0,0x2e,0xbba1,0xad,0xbba2,0x4a,0xbba3,0x80,
                0xbba4,0x55,0xbba5,0x43,0xed70,0xf6,0xed71,0x35,0xed72,0x97,
                0xed73,0x6b,0xed74,0x8a,0xed75,0x0e,
            });
        public static Recipe For(Target d)=>d==Target.Controller ? Controller :
            d==Target.Receiver ? Receiver : throw new InvalidDataException("Unknown device.");
        public readonly Target Device;
        public readonly int First, Last;
        public readonly string Stock, Modified, RestoreHash, InstallHash;
        readonly int[] delta;
        public int Changes=>delta.Length/2;
        Recipe(Target d,int first,int last,string stock,string modified,string restore,string install,int[] delta)
        {
            Device=d; First=first; Last=last; Stock=stock; Modified=modified;
            RestoreHash=restore; InstallHash=install; this.delta=delta;
        }
        public byte[] Apply(byte[] stock)
        {
            if(Target.Hash(stock)!=Stock || Device.Classify(stock)!="stock")
                throw new InvalidDataException("Stock backup differs from the tested 128 KiB image.");
            var result=(byte[])stock.Clone();
            int previous=0;
            for(int i=0;i<delta.Length;i+=2)
            {
                int a=delta[i], sector=a&~4095;
                if(a<=previous || a<Target.Base || a>=Target.Base+Device.Size ||
                    (sector!=First && sector!=Last) || delta[i+1]<1 || delta[i+1]>255)
                    throw new InvalidDataException("Patch is outside the approved region.");
                previous=a;
                result[a]^=(byte)delta[i+1];
            }
            if(Target.Hash(result)!=Modified || Device.Classify(result)!="modified")
                throw new InvalidDataException("Patch differs from the tested result.");
            return result;
        }
    }

    sealed class UpdatePlan
    {
        public readonly Recipe Recipe;
        public readonly Backup Current, Stock;
        public bool Restore=>Current.State=="modified";
        public string Action=>Restore?"Restore":"Install";
        public string Phrase=>(Action+" "+Current.Device.Key).ToUpperInvariant();
        public string Expected=>Restore?Recipe.Stock:Recipe.Modified;
        readonly byte[][] packets;
        readonly byte[] image;
        public const int SectorSize=4096, PerSector=97;
        public int Count=>packets.Length;
        public byte[] Packet(int i)=>(byte[])packets[i].Clone();
        public bool MatchesSector(int start,byte[] read)=>read.Length==SectorSize &&
            (start==Recipe.First || start==Recipe.Last) && image.Skip(start).Take(SectorSize).SequenceEqual(read);

        public static UpdatePlan Open(Backup saved)
        {
            var current=Backup.Verify(saved.FileName,out var actual);
            var recipe=Recipe.For(saved.Device);
            if(current.Device!=saved.Device || current.Digest!=saved.Digest || current.State!=saved.State ||
                current.Digest!=(current.State=="stock"?recipe.Stock:recipe.Modified))
                throw new InvalidDataException("This 128 KiB image does not match the tested image.");
            if(current.State=="stock") return new UpdatePlan(current,current,actual);
            foreach(var path in Directory.EnumerateFiles(Path.GetDirectoryName(saved.FileName),
                "U2-"+saved.Device.Key+"-*-stock-*.u2backup").OrderByDescending(File.GetLastWriteTimeUtc))
            {
                Backup stock;
                byte[] data;
                try { stock=Backup.Verify(path,out data); }
                catch(InvalidDataException) { continue; }
                catch(IOException) { continue; }
                if(stock.Device==saved.Device && stock.State=="stock" && stock.Digest==recipe.Stock)
                    return new UpdatePlan(current,stock,data);
            }
            throw new InvalidDataException("Matching original stock backup missing. Restore disabled.");
        }
        public void RecheckFiles()
        {
            foreach(var b in new[]{Current,Stock})
            {
                var copy=Backup.Verify(b.FileName);
                if(copy.Device!=b.Device || copy.State!=b.State || copy.Digest!=b.Digest)
                    throw new InvalidDataException("Backup changed since review.");
            }
        }
        UpdatePlan(Backup current,Backup stock,byte[] original)
        {
            Current=current; Stock=stock; Recipe=Recipe.For(current.Device);
            byte[] modified=Recipe.Apply(original);
            image=Restore?original:modified;
            packets=Build().ToArray();
            if(packets.Length!=2*PerSector ||
                Target.Hash(packets.SelectMany(x=>x).ToArray())!=(Restore?Recipe.RestoreHash:Recipe.InstallHash))
                throw new InvalidDataException("Update requests differ from the tested plan.");
        }
        IEnumerable<byte[]> Build()
        {
            foreach(int sector in new[]{Recipe.First,Recipe.Last})
            {
                var erase=new byte[65];
                erase[1]=5; erase[2]=4; erase[11]=16;
                Buffer.BlockCopy(BitConverter.GetBytes(sector),0,erase,14,4);
                yield return erase;
                for(int at=sector;at<sector+SectorSize;)
                {
                    int n=Math.Min(46,256-(at&255));
                    var write=new byte[65];
                    write[1]=5; write[2]=3; write[6]=write[10]=(byte)n;
                    int crc=0xffff;
                    for(int i=0;i<n;i++)
                    {
                        crc^=image[at+i];
                        for(int bit=0;bit<8;bit++) crc=(crc&1)!=0?(crc>>1)^0xa001:crc>>1;
                    }
                    write[8]=(byte)crc; write[9]=(byte)(crc>>8);
                    Buffer.BlockCopy(BitConverter.GetBytes(at),0,write,14,4);
                    Buffer.BlockCopy(image,at,write,18,n);
                    yield return write;
                    at+=n;
                }
            }
        }
    }
}

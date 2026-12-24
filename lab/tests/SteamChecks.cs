#if STEAM_FIXTURE_TEST
using System;
using System.IO;
using System.Linq;

namespace Ultimate2Lab
{
    // Separate executable. Copies only, never calls Apply on the real client.
    static class SteamChecks
    {
        static void Check(bool pass,string reason)
        {
            if(!pass) throw new Exception(reason);
        }

        static void Blocked(Action attempt,string reason)
        {
            try { attempt(); }
            catch(IOException) { return; }
            catch(InvalidDataException) { return; }
            catch(UnauthorizedAccessException) { return; }
            throw new Exception("Failure expected: "+reason);
        }

        public static void Main(string[] args)
        {
            if(args.Length!=1+SteamBuild.Supported.Length) throw new ArgumentException("Expected Steam folder and both reference directories.");
            string live=Path.GetFullPath(args[0]);
            string found=SteamReader.Locate();
            var real=SteamReader.Inspect(live);
            Console.WriteLine("READ ONLY  Steam {0}, SDL file {1}, automatic detection {2}, running {3}, supported {4}, patched {5}",
                real.Client+" / build "+real.ClientBuild,real.Reader,string.Equals(found,live,StringComparison.OrdinalIgnoreCase),SteamReader.IsRunning(),real.Build!=null,real.Patched);
            string root=Path.Combine(Path.GetTempPath(),"U2ReaderTests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                for(int i=0;i<SteamBuild.Supported.Length;i++)
                {
                    var build=SteamBuild.Supported[i];
                    string dir=Path.Combine(root,"client"+i);
                    Directory.CreateDirectory(dir);
                    string backups=Path.Combine(root,"backups"+i);
                    string exe=Path.Combine(dir,"steam.exe"),dll=Path.Combine(dir,"SDL3.dll");
                    var stock=File.ReadAllBytes(Path.Combine(args[i+1],"original","SDL3.dll"));
                    var patch=File.ReadAllBytes(Path.Combine(args[i+1],"candidate","SDL3.dll"));
                    Check(build.Stock==Target.Hash(stock) && build.Patched==Target.Hash(patch),"Fixtures");
                    Check(build.ConvertReader(stock,false).SequenceEqual(patch) &&
                        build.ConvertReader(patch,true).SequenceEqual(stock),"Exact tested binaries");
                    File.WriteAllBytes(dll,stock);
                    Blocked(()=>SteamReader.Inspect(dir),"No client executable");
                    File.Copy(Path.Combine(live,"steam.exe"),exe);
                    var review=SteamReader.Inspect(dir);
                    Check(review.ClientBuild=="","Must handle a missing manifest");
                    Check(review.Reader==build.Version && review.Build==build && !review.Patched,"Wrong version");
                    void Change(SteamInfo r,Func<bool> busy=null)
                    {
                        if(!string.Equals(r.Folder,dir,StringComparison.OrdinalIgnoreCase))
                            throw new Exception("Expected disposable directory only");
                        SteamReader.Change(r,backups,busy??(()=>false));
                    }
                    var oldInfo=new SteamInfo(review.Folder,review.Client,review.Reader,review.Hash,"0000000000");
                    Blocked(()=>Change(oldInfo),"Package changed");
                    Blocked(()=>Change(review,()=>true),"Steam running");
                    if(SteamReader.IsRunning()) Blocked(()=>Change(review,SteamReader.IsRunning),"Live process detection");
                    Check(!Directory.Exists(backups),"Touched backups while blocked");
                    byte[] other=(byte[])stock.Clone();
                    other[other.Length-1]^=1;
                    File.WriteAllBytes(dll,other);
                    var unknown=SteamReader.Inspect(dir);
                    Check(unknown.Reader==build.Version && unknown.Build==null,"Same-version modified client");
                    Blocked(()=>Change(unknown),"Unsupported");
                    Blocked(()=>Change(review),"Steam updated during review");
                    Check(File.ReadAllBytes(dll).SequenceEqual(other),"Changed unknown build");
                    File.WriteAllBytes(dll,stock);
                    int calls=0;
                    Blocked(()=>Change(review,()=>++calls==3),"Late Steam launch");
                    Check(File.ReadAllBytes(dll).SequenceEqual(stock) && calls==3,"Late start");
                    var backup=Directory.GetFiles(backups,"*.stock").Single();
                    Check(File.ReadAllBytes(backup).SequenceEqual(stock),"Backup differs");
                    File.WriteAllBytes(backup,other);
                    Blocked(()=>Change(review),"Corrupt backup");
                    Check(File.ReadAllBytes(backup).SequenceEqual(other) && File.ReadAllBytes(dll).SequenceEqual(stock),"Bad backup overwritten");
                    File.Delete(backup);
                    using(var handle=new FileStream(dll,FileMode.Open,FileAccess.Read,FileShare.Read))
                        Blocked(()=>Change(review),"Reader locked");
                    Check(File.ReadAllBytes(dll).SequenceEqual(stock),"Locked file changed");
                    calls=0;
                    Blocked(()=>Change(review,()=>{
                        if(++calls==2) File.WriteAllBytes(dll,other);
                        return false;
                    }),"File changed while preparing");
                    Check(File.ReadAllBytes(dll).SequenceEqual(other),"Concurrent update lost");
                    File.WriteAllBytes(dll,stock);
                    calls=0;
                    Blocked(()=>Change(review,()=>{
                        if(++calls==3) File.WriteAllBytes(dll,other);
                        return false;
                    }),"File changed just before replace");
                    Check(File.ReadAllBytes(dll).SequenceEqual(other),"Late update lost");
                    File.WriteAllBytes(dll,stock);
                    File.Delete(backup);
                    Change(review);
                    Check(File.ReadAllBytes(dll).SequenceEqual(patch) && File.ReadAllBytes(backup).SequenceEqual(stock),"Install and backup");
                    var modified=SteamReader.Inspect(dir);
                    Check(modified.Patched,"Patched reader unrecognized");
                    Blocked(()=>Change(review),"Double install");
                    Blocked(()=>Change(modified,()=>true),"Running during restore");
                    Change(modified);
                    Check(File.ReadAllBytes(dll).SequenceEqual(stock),"Restore");
                    Blocked(()=>Change(modified),"Double restore");
                    Change(review);
                    File.Delete(backup);
                    Change(modified);
                    Check(File.ReadAllBytes(dll).SequenceEqual(stock),"Restore without backup");
                    File.WriteAllBytes(dll,other);
                    Blocked(()=>Change(modified),"Never restore over a new version");
                    Check(File.ReadAllBytes(dll).SequenceEqual(other),"Overwrote an unknown update");
                    Check(!Directory.EnumerateFiles(dir,".u2-*").Any(),"Staging leftovers");
                    Check(Target.Hash(File.ReadAllBytes(exe))==Target.Hash(File.ReadAllBytes(Path.Combine(live,"steam.exe"))),"Client executable changed");
                    Console.WriteLine("PASS  {0}  hash match, backup, patch, restore with and without backup, running/locked/unknown/changed reader, corrupt backup, races",build.Version);
                }
                Check(real.Hash==SteamReader.Inspect(live).Hash,"Installed Steam changed during test");
            }
            finally
            {
                // This test owns only the newly allocated, randomly named temp directory.
                if(Path.GetDirectoryName(root)==Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                   Path.GetFileName(root).StartsWith("U2ReaderTests-",StringComparison.Ordinal))
                    Directory.Delete(root,true);
            }
        }
    }
}
#endif

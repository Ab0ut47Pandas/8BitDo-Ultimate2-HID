using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Ultimate2Lab
{
    sealed partial class SteamBuild
    {
        public readonly string Version, Revision, Stock, Patched;
        readonly int size, checksum, axis;
        readonly byte[] delta;

        SteamBuild(string version,string revision,int length,int checksumOffset,int axisOffset,
                   string stock,string patched,string difference)
        {
            Version=version; Revision=revision; Stock=stock; Patched=patched;
            size=length; checksum=checksumOffset; axis=axisOffset;
            delta=Enumerable.Range(0,difference.Length/2)
                .Select(i=>Convert.ToByte(difference.Substring(2*i,2),16)).ToArray();
            if(delta.Length!=302 || delta.Count(x=>x!=0)!=296 || checksum+4>axis || axis+298>size)
                throw new InvalidDataException("Invalid Steam reader definition.");
        }

        public static SteamBuild Find(string hash) =>
            Supported.SingleOrDefault(b=>b.Stock==hash || b.Patched==hash);

        // Reconstructing stock also works for the original command-line installation.
        // No backup file is ever accepted as caller-supplied executable code.
        public byte[] ConvertReader(byte[] source,bool restore)
        {
            if(source.Length!=size || Target.Hash(source)!=(restore?Patched:Stock))
                throw new InvalidDataException("Reader changed or unsupported. Scan again.");
            var result=(byte[])source.Clone();
            for(int i=0;i<delta.Length;i++)
                result[i<4?checksum+i:axis+i-4]^=delta[i];
            if(Target.Hash(result)!=(restore?Stock:Patched))
                throw new InvalidDataException("Reader output check failed. No replacement made.");
            return result;
        }
    }

    sealed class SteamInfo
    {
        public readonly string Folder,Client,Reader,Hash,ClientBuild;
        public readonly SteamBuild Build;
        public bool Patched=>Build!=null && Build.Patched==Hash;
        public string FileName=>Path.Combine(Folder,"SDL3.dll");
        public SteamInfo(string folder,string client,string reader,string hash,string clientBuild="")
        {
            Folder=folder; Client=client; Reader=reader; Hash=hash; ClientBuild=clientBuild;
            Build=SteamBuild.Find(Hash);
        }
    }

    static class SteamReader
    {
        public static string Backups=>Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData),"Ultimate 2 Lab","Steam backups");

        static IEnumerable<string> Candidates()
        {
            foreach(string key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"})
            {
                string path=null;
                try { path=Registry.GetValue(key,key.StartsWith("HKEY_CURRENT_USER",StringComparison.Ordinal)?
                    "SteamPath":"InstallPath",null) as string; }
                catch(System.Security.SecurityException) {}
                catch(UnauthorizedAccessException) {}
                catch(IOException) {}
                if(!string.IsNullOrWhiteSpace(path)) yield return path;
            }
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
        }

        public static string Locate()
        {
            foreach(string item in Candidates())
            {
                try
                {
                    string path=LocalPath(item);
                    if(File.Exists(Path.Combine(path,"steam.exe")) && File.Exists(Path.Combine(path,"SDL3.dll")))
                        return path;
                }
                catch(Exception ex) when(ex is ArgumentException || ex is IOException || ex is NotSupportedException) {}
            }
            return null;
        }

        static string LocalPath(string root)
        {
            if(string.IsNullOrWhiteSpace(root) || root.Length<3 || root[1]!=':' ||
               (root[2]!='\\' && root[2]!='/') || root.IndexOf(':',2)>=0)
                throw new IOException("Choose a local Steam installation folder.");
            string path=Path.GetFullPath(root);
            if(new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)
                throw new IOException("Select a Steam folder on a local fixed drive.");
            return new DirectoryInfo(path).FullName;
        }

        static void CheckLocation(string path)
        {
            for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
                if(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Choose the actual folder rather than a link or junction.");
        }
        static void RegularFile(string path)
        {
            if(!File.Exists(path) || (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)
                throw new IOException("Select the Steam folder containing steam.exe and SDL3.dll.");
        }
        static byte[] Read(string path)
        {
            RegularFile(path);
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(f.Length<=0 || f.Length>32*1024*1024)
                    throw new IOException("Unrecognized reader size. No changes allowed.");
                var data=new byte[(int)f.Length];
                for(int i=0;i<data.Length;)
                {
                    int count=f.Read(data,i,data.Length-i);
                    if(count==0) throw new EndOfStreamException("Incomplete reader. Scan again.");
                    i+=count;
                }
                return data;
            }
        }
        // The Steam package manifest uses a different version from Windows file properties.
        // Read only the active architecture's first few lines. The label never authorizes writes.
        static string PackageVersion(string root,string exe)
        {
            try
            {
                string arch;
                using(var bin=new BinaryReader(File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.Read)))
                {
                    bin.BaseStream.Position=60;
                    bin.BaseStream.Position=bin.ReadInt32()+4L;
                    var machine=bin.ReadUInt16();
                    if(machine!=0x8664 && machine!=0x14c) return "";
                    arch=machine==0x8664?"win64":"win32";
                }
                var dir=Path.Combine(root,"package");
                CheckLocation(dir);
                string file=Path.Combine(dir,"steam_client_"+arch+".manifest");
                if(!File.Exists(file)) return "";
                RegularFile(file);
                using(var f=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                {
                    var buffer=new byte[1024];
                    string text=System.Text.Encoding.UTF8.GetString(buffer,0,f.Read(buffer,0,buffer.Length));
                    var match=System.Text.RegularExpressions.Regex.Match(text,
                        @"(?m)^\s*""version""\s+""([0-9]{6,18})""");
                    return match.Groups[1].Value;
                }
            }
            catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException ||
                ex is ArgumentException || ex is NotSupportedException) { return ""; }
        }

        public static SteamInfo Inspect(string folder)
        {
            string root=LocalPath(folder);
            CheckLocation(root);
            string exe=Path.Combine(root,"steam.exe"),file=Path.Combine(root,"SDL3.dll");
            RegularFile(exe); RegularFile(file);
            var client=FileVersionInfo.GetVersionInfo(exe);
            if(!string.Equals(client.OriginalFilename,"steam.exe",StringComparison.OrdinalIgnoreCase) ||
               !string.Equals(client.ProductName,"Steam",StringComparison.OrdinalIgnoreCase))
                throw new IOException("This folder does not contain a recognized Steam client.");
            string hash=Target.Hash(Read(file));
            return new SteamInfo(root,client.FileVersion??"Unknown",
                FileVersionInfo.GetVersionInfo(file).FileVersion??"Unknown",hash,PackageVersion(root,exe));
        }

        static bool SameReader(SteamInfo first,SteamInfo next) =>
            first.Client==next.Client && first.ClientBuild==next.ClientBuild && first.Hash==next.Hash;

        public static bool IsRunning()
        {
            foreach(var name in new[]{"steam","steamwebhelper","gameoverlayui","steamerrorreporter","steamerrorreporter64"})
            {
                Process[] p=Process.GetProcessesByName(name);
                foreach(var item in p) item.Dispose();
                if(p.Length!=0) return true;
            }
            return false;
        }

        static void SaveNew(string path,byte[] data)
        {
            bool created=false;
            try
            {
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;
                    file.Write(data,0,data.Length);
                    file.Flush(true);
                }
            }
            catch
            {
                if(created) try { File.Delete(path); } catch(IOException) {} catch(UnauthorizedAccessException) {}
                throw;
            }
        }
        static string BackupName(string dir,SteamBuild build) =>
            Path.Combine(dir,"SDL3-"+build.Stock+".stock");
        static void KeepOriginal(string dir,SteamBuild build,byte[] stock)
        {
            if(Target.Hash(stock)!=build.Stock) throw new IOException("Original reader verification failed.");
            CheckLocation(dir);
            Directory.CreateDirectory(dir);
            CheckLocation(dir);
            string backup=BackupName(dir,build);
            if(!File.Exists(backup))
            {
                string stage=backup+"."+Guid.NewGuid().ToString("N")+".tmp";
                SaveNew(stage,stock);
                try { File.Move(stage,backup); }
                finally { if(File.Exists(stage)) File.Delete(stage); }
            }
            if(Target.Hash(Read(backup))!=build.Stock)
                throw new IOException("Existing Steam backup is damaged. Keep it separately before trying again.");
        }

        static void RequireClosed(Func<bool> running)
        {
            if(running()) throw new IOException("Exit Steam and its games completely, then check again.");
        }

        public static void Apply(SteamInfo review)
        {
            Change(review,Backups,IsRunning);
        }

        // Only the offline test harness supplies its own running-state check and backup directory.
#if STEAM_FIXTURE_TEST
        internal
#else
        private
#endif
        static void Change(SteamInfo review,string backups,Func<bool> running)
        {
            if(review==null || review.Build==null) throw new IOException("Unsupported reader. No changes allowed.");
            RequireClosed(running);
            var current=Inspect(review.Folder);
            if(!SameReader(review,current))
                throw new IOException("Steam changed since review. Scan again.");
            string file=current.FileName;
            var build=current.Build;
            bool restore=current.Patched;
            byte[] before=Read(file);
            byte[] after=build.ConvertReader(before,restore);
            string wanted=restore?build.Stock:build.Patched;
            if(!restore) KeepOriginal(backups,build,before);

            string key=Path.Combine(current.Folder,".u2-"+Guid.NewGuid().ToString("N"));
            string temp=key+".tmp",prior=key+".previous";
            bool staged=false;
            try
            {
                SaveNew(temp,after); staged=true;
                RequireClosed(running);
                var now=Inspect(current.Folder);
                if(!SameReader(review,now))
                    throw new IOException("Steam changed while preparing the file. Check again.");
                if(Target.Hash(Read(temp))!=wanted) throw new IOException("Staged reader verification failed.");
                RequireClosed(running);
                File.Replace(temp,file,prior);
                staged=false;
                try
                {
                    if(Target.Hash(Read(prior))!=current.Hash || Target.Hash(Read(file))!=wanted)
                        throw new IOException("Files changed during replacement.");
                }
                catch(Exception ex)
                {
                    // Preserve the actual displaced file if a separate updater raced the operation.
                    // Never roll back over an unrecognized live file.
                    if(!running() && File.Exists(prior) && Target.Hash(Read(file))==wanted)
                    {
                        File.Replace(prior,file,null);
                        throw new IOException("A concurrent change was detected. The displaced file was put back.",ex);
                    }
                    throw new IOException("Verification failed. Keep Steam closed. Previous file at "+prior,ex);
                }
                try { File.Delete(prior); } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
            finally
            {
                if(staged) try { File.Delete(temp); } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
    }
}

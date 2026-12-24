using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Ultimate2Lab
{
    sealed partial class Dashboard
    {
        sealed partial class SteamView
        {
            internal void TestViews(string output)
            {
                if(!demo) throw new InvalidOperationException("Preview only.");
                StartPosition=FormStartPosition.Manual;
                Location=new Point(-25000,-25000);
                Show();
                void Check(bool success)
                {
                    if(!success) throw new Exception("Steam review UI guard failed.");
                }
                void Capture(string name)
                {
                    using(var bitmap=new Bitmap(Width,Height))
                    {
                        DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
                        bitmap.Save(Path.Combine(output,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                path=@"C:\Program Files (x86)\Steam";
                Message(); Check(!action.Enabled);
                foreach(var build in SteamBuild.Supported)
                {
                    Check(SteamBuild.Find(build.Stock)==build && SteamBuild.Find(build.Patched)==build);
                    info=new SteamInfo(path,build.Version,build.Version,new string('0',64));
                    Message(); Check(!action.Enabled); Capture("steam-unsupported");
                    foreach(bool patched in new[]{false,true})
                    {
                        info=new SteamInfo(path,build.Version,build.Version,patched?build.Patched:build.Stock,"1797911173");
                        running=true;
                        Message(); Check(!action.Enabled && browse.Enabled);
                        if(!patched) Capture("steam-running");
                        running=false; Message();
                        Check(action.Enabled && action.Text==(patched?"Review restore":"Review patch"));
                        if(!patched) Capture("steam-ready");
                        action.PerformClick();
                        Check(reviewing && !action.Enabled && !help.Enabled && !browse.Enabled && !rescan.Enabled && agree.Visible);
                        agree.Checked=true;
                        Check(action.Enabled && action.Text==(patched?"Restore stock reader":"Install reader patch"));
                        Capture(patched?"steam-restore":"steam-install");
                        back.PerformClick();
                        Check(!reviewing && !agree.Checked && !agree.Visible && Visible);
                    }
                }
                Check(SteamBuild.Supported.SelectMany(b=>new[]{b.Stock,b.Patched}).Distinct().Count()==4);
            }
        }
    }
}

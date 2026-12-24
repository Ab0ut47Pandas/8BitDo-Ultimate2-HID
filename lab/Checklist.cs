using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Ultimate2Lab
{
    sealed partial class Dashboard
    {
        readonly Button guide=new Button();
        // These marks are personal notes. DeviceJob and SteamReader never use them.
        readonly HashSet<string> notes=new HashSet<string>();
        int guidePage;

        void SetupGuide()
        {
            Setup(guide,"Checklist",302,21,165,36,(s,e)=>OpenChecklist(firmwareView?selected+1:guidePage));
            guide.ForeColor=Mint;
        }
        void OpenChecklist(int page)
        {
            if(preview || updating || backupCancel!=null || recording!=null || saving) return;
            using(var window=new Checklist(this,page)) window.ShowDialog(this);
        }

        sealed class Checklist : Form
        {
            readonly Dashboard ui;
            readonly List<Button> tabs=new List<Button>();
            readonly List<Panel> panels=new List<Panel>();
            readonly Label status=new Label();
            readonly Button next=new Button(), close=new Button();
            int index;
            protected override bool ShowWithoutActivation=>ui.preview;
            public Checklist(Dashboard owner,int page)
            {
                ui=owner;
                Text="Ultimate 2 Lab   /   Setup checklist";
                FormBorderStyle=FormBorderStyle.FixedDialog;
                StartPosition=FormStartPosition.CenterParent;
                AutoScaleMode=AutoScaleMode.None;
                MaximizeBox=MinimizeBox=false;
                BackColor=Ink;
                ClientSize=new Size(ui.U(886),ui.U(624));
                var heading=new Label{Text="Setup checklist",ForeColor=TextColor,Font=ui.FontOf(23,true)};
                Add(heading,21,12,242,38);
                status.ForeColor=Muted; status.Font=ui.FontOf(14);
                status.TextAlign=ContentAlignment.MiddleRight;
                Add(status,257,12,606,35);
                string[] doc;
                using(var stream=typeof(Checklist).Assembly.GetManifestResourceStream("Ultimate2Lab.checklist.md"))
                using(var input=new StreamReader(stream))
                    doc=input.ReadToEnd().Replace("\r","").Split(new[]{"\n## "},StringSplitOptions.None);
                if(doc.Length!=7) throw new InvalidDataException("Checklist sections missing.");
                for(int i=0;i<6;i++)
                {
                    int section=i;
                    string[] lines=doc[i+1].Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
                    var tab=new Button();
                    Style(tab,lines[0],(s,e)=>SelectPage(section));
                    Add(tab,21+141*i,56,136,36);
                    tabs.Add(tab);
                    var panel=new Panel{AutoScroll=true,BackColor=Card,Visible=false};
                    Add(panel,21,102,841,450);
                    panels.Add(panel);
                    int y=ui.U(9);
                    for(int j=1;j<lines.Length;j++)
                    {
                        string text=lines[j].Trim();
                        if(text.Length==0) continue;
                        Control row;
                        bool item=text.StartsWith("- [ ] ");
                        if(item)
                        {
                            string id=section+"-"+j;
                            var check=new CheckBox{Checked=ui.notes.Contains(id),CheckAlign=ContentAlignment.MiddleLeft};
                            check.CheckedChanged+=(s,e)=>{
                                if(check.Checked) ui.notes.Add(id); else ui.notes.Remove(id);
                                check.ForeColor=check.Checked?Mint:TextColor;
                            };
                            check.ForeColor=check.Checked?Mint:TextColor;
                            check.UseMnemonic=false;
                            text=text.Substring(6);
                            row=check;
                        }
                        else row=new Label{ForeColor=j==1?Muted:Amber,UseMnemonic=false};
                        row.Text=text;
                        row.Font=ui.FontOf(15);
                        int w=ui.U(782);
                        int h=TextRenderer.MeasureText(text,row.Font,new Size(w-ui.U(item?33:12),int.MaxValue),
                            TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+ui.U(7);
                        row.SetBounds(ui.U(17),y,w,h);
                        panel.Controls.Add(row);
                        y+=h+ui.U(2);
                    }
                    panel.AutoScrollMinSize=new Size(0,y+ui.U(8));
                }
                Style(close,"Close",(s,e)=>Close()); CancelButton=close;
                Add(close,21,567,137,39);
                var note=new Label{Text="Tick to keep track. Marks clear when you quit Lab. No changes are made here.",
                    Font=ui.FontOf(13),ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft};
                Add(note,172,566,523,42);
                Style(next,"Next",(s,e)=>{ if(index>=tabs.Count-2) Close(); else SelectPage(index+1); });
                Add(next,702,567,160,39);
                next.BackColor=Mint; next.ForeColor=Ink;
                SelectPage(page);
            }
            void Add(Control c,int x,int y,int w,int h)
            {
                c.SetBounds(ui.U(x),ui.U(y),ui.U(w),ui.U(h));
                Controls.Add(c);
            }
            void Style(Button b,string text,EventHandler click)
            {
                b.Text=text; b.Font=ui.FontOf(15,true); b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
                b.BackColor=Line; b.ForeColor=TextColor; b.UseVisualStyleBackColor=false;
                b.Cursor=Cursors.Hand; b.Click+=click;
            }
            void SelectPage(int page)
            {
                index=page;
                ui.guidePage=page;
                for(int i=0;i<tabs.Count;i++)
                {
                    bool selected=page==i;
                    panels[i].Visible=selected;
                    tabs[i].BackColor=selected?Mint:Line;
                    tabs[i].ForeColor=selected?Ink:TextColor;
                }
                status.Text=page==5?"Optional    /    Only use this page to undo changes":
                    "Page "+(page+1)+" of "+tabs.Count+"    /    "+tabs[page].Text+"    ·    Choose only the parts you need";
                next.Text=page>=tabs.Count-2?"Done":"Next";
            }

            public void TestPages(string folder)
            {
                if(!ui.preview) throw new InvalidOperationException("Preview only.");
                StartPosition=FormStartPosition.Manual;
                Location=new Point(-25000,-25000);
                Show();
                for(int i=0;i<tabs.Count;i++)
                {
                    tabs[i].PerformClick();
                    if(index!=i || panels.Count(p=>p.Visible)!=1 || !panels[i].Visible)
                        throw new Exception("Checklist navigation");
                    var boxes=panels[i].Controls.OfType<CheckBox>().ToArray();
                    if(boxes.Length<5 || boxes.Any(b=>b.Checked || b.Text.Contains("[ ]")) ||
                        (i==4 && next.Text!="Done")) throw new Exception("Checklist defaults");
                    boxes[0].Checked=true;
                    if(ui.notes.Count!=1 || ui.plan!=null || ui.updating || ui.tested) throw new Exception("Checklist isolation");
                    tabs[(i+1)%tabs.Count].PerformClick();
                    tabs[i].PerformClick();
                    if(!boxes[0].Checked) throw new Exception("Checklist lost progress");
                    boxes[0].Checked=false;
                    using(var bitmap=new Bitmap(Width,Height))
                    {
                        DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
                        bitmap.Save(Path.Combine(folder,"guide-"+i+".png"));
                    }
                }
            }
        }
    }
}

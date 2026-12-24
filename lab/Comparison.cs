using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Ultimate2Lab
{
    sealed partial class Dashboard
    {
        readonly Button compare=new Button();
        readonly Button[] axes=new Button[4];
        readonly int[] standardSamples=Reference.Bytes.Select(a=>a.Distinct().Count()).ToArray();
        readonly int[] fineSamples=Reference.Signed.Select(a=>a.Distinct().Count()).ToArray();
        static readonly Color Sky=Color.FromArgb(131,192,255);
        static readonly Color Guide=Color.FromArgb(46,65,85);
        static readonly string[] directions={"Left stick X","Left stick Y","Right stick X","Right stick Y"};
        bool comparing;
        int axis=1, cursor=-1;
        const int GraphTop=186,GraphHeight=111,GraphWidth=382;
        const int LeftPlot=46,RightPlot=480;

        void SetupComparison()
        {
            Setup(compare,"Stock vs. patched",302,21,172,36,(s,e)=>ShowComparison(!comparing));
            compare.ForeColor=Mint;
            for(int i=0;i<axes.Length;i++)
            {
                int k=i;
                axes[i]=new Button { AccessibleName=directions[i] };
                Setup(axes[i],Frame.Names[i],568+80*i,76,74,34,(s,e)=>ChooseAxis(k));
                axes[i].Visible=false;
            }
            ChooseAxis(axis);
            MouseMove+=(s,e)=>{
                if(!comparing) return;
                int pos=-1;
                if(e.Y>=U(GraphTop) && e.Y<=U(GraphTop+GraphHeight))
                {
                    foreach(int x in new[]{LeftPlot,RightPlot})
                    {
                        if(e.X<U(x) || e.X>U(x+GraphWidth)) continue;
                        var t=Reference.Ticks[axis];
                        double elapsed=(e.X-U(x))*(double)t.Last()/(U(x+GraphWidth)-U(x));
                        pos=0;
                        while(pos<t.Length-1 && elapsed>(t[pos]+t[pos+1])*.5) pos++;
                    }
                }
                cursor=pos;
            };
            MouseLeave+=(s,e)=>cursor=-1;
        }
        void ChooseAxis(int value)
        {
            axis=value; cursor=-1;
            for(int i=0;i<axes.Length;i++)
            {
                axes[i].ForeColor=i==axis?Ink:TextColor;
                axes[i].BackColor=i==axis?Mint:Line;
            }
            Invalidate();
        }
        public void ShowComparison(bool show)
        {
            if(show && recording!=null) return;
            comparing=show;
            guide.Visible=!show;
            cursor=-1;
            compare.Text=show?"Back to dashboard":"Stock vs. patched";
            sources.Visible=refresh.Visible=replay.Visible=capture.Visible=results.Visible=!show;
            foreach(var b in axes) b.Visible=show;
            Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(firmwareView && keys==Keys.Escape && backupCancel==null) { ShowFirmware(false); return true; }
            if(comparing && keys==Keys.Escape) { ShowComparison(false); return true; }
            return base.ProcessCmdKey(ref msg,keys);
        }

        // The two plots use one time base and one spatial scale. Draw each sample
        // as a held level until the next report. The coarse mark is the bin center.
        void Plot(Graphics g,bool fine)
        {
            int x=fine?RightPlot:LeftPlot;
            var color=fine?Mint:Sky;
            var bytes=Reference.Bytes[axis];
            var signed=Reference.Signed[axis];
            var ticks=Reference.Ticks[axis];
            int low=bytes.Min()*256, high=(bytes.Max()+1)*256;
            Box(g,x-20,124,422,211,Card);
            Write(g,fine?"Patched receiver":"Stock fields",x,134,212,26,18,color,true);
            int count=fine?fineSamples[axis]:standardSamples[axis];
            Write(g,count+" values",x+245,132,139,32,21,TextColor,true,true);
            Write(g,fine?"Extra 16-bit fields":"Original 8-bit fields",x,157,370,22,14,Muted);
            float X(int i)=>U(x+GraphWidth*ticks[i]/(float)ticks.Last());
            float Y(int i)
            {
                double n=fine?signed[i]+32768:bytes[i]*256+127.5;
                return U(GraphTop)+(float)((high-n)/(high-low)*U(GraphHeight));
            }
            using(var grid=new Pen(Guide,1))
            using(var p=new Pen(color,Math.Max(1.5f,2.1f*scale)))
            {
                for(int i=0;i<=4;i++)
                {
                    int y=U(GraphTop+i*GraphHeight/4f);
                    g.DrawLine(grid,U(x),y,U(x+GraphWidth),y);
                }
                var points=new PointF[2*ticks.Length-1];
                points[0]=new PointF(X(0),Y(0));
                for(int i=1;i<ticks.Length;i++)
                {
                    points[i*2-1]=new PointF(X(i),Y(i-1));
                    points[i*2]=new PointF(X(i),Y(i));
                }
                p.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
                using(var area=new System.Drawing.Drawing2D.GraphicsPath())
                using(var fill=new SolidBrush(Color.FromArgb(21,color)))
                {
                    area.AddLines(points);
                    area.AddLine(X(ticks.Length-1),U(GraphTop+GraphHeight),X(0),U(GraphTop+GraphHeight));
                    area.CloseFigure();
                    g.FillPath(fill,area);
                }
                g.DrawLines(p,points);
            }
            if(cursor>=0)
            {
                using(var p=new Pen(TextColor,1))
                    g.DrawLine(p,X(cursor),U(GraphTop),X(cursor),U(GraphTop+GraphHeight));
                using(var b=new SolidBrush(TextColor))
                    g.FillEllipse(b,X(cursor)-U(4),Y(cursor)-U(4),U(8),U(8));
                Write(g,"Report "+(cursor+1)+"    /    "+(ticks[cursor]/10000.0).ToString("0.00")+" ms    /    "+
                    (fine?"signed ":"byte ")+(fine?signed[cursor]:bytes[cursor]),x,302,390,26,14,TextColor,true);
            }
            else
            {
                Write(g,"0 ms",x,301,96,26,13,Muted);
                Write(g,"100 reports",x+100,301,182,26,13,Muted,false,true);
                Write(g,(ticks.Last()/10000.0).ToString("0.0")+" ms",x+324,301,72,26,13,Muted);
            }
        }
        void DrawComparison(Graphics g,bool active,Frame f,int[] codes,int reads,bool replaying)
        {
            Box(g,730,23,152,32,Card);
            Write(g,"REFERENCE",730,23,152,32,14,Sky,true,true);
            Write(g,"Wireless HID   /   "+directions[axis],26,65,522,30,21,TextColor,true);
            Write(g,"Same 100 reports and scale. Hover over either plot to inspect the values.",26,93,530,24,14,Muted);
            Plot(g,false); Plot(g,true);

            int coarse=Reference.Standard[axis],fine=Reference.Fine[axis];
            Write(g,"Distinct "+Frame.Names[axis]+" values in the full 60-second test",26,341,579,32,18,TextColor,true);
            Write(g,"Stock fields",26,375,170,24,15,Sky,true);
            Write(g,"Patched receiver",26,403,170,24,15,Mint,true);
            Write(g,"Patched Steam",26,431,170,24,15,TextColor,true);
            for(int i=0;i<3;i++)
            {
                int n=i==0?coarse:i==1?fine:Reference.Steam[axis];
                int y=375+i*28;
                Box(g,193,y+8,315,9,Line);
                Box(g,193,y+8,(int)Math.Round(315.0*n/12000),9,i==0?Sky:i==1?Mint:TextColor);
                Write(g,n.ToString("N0"),523,y,92,24,16,TextColor,true);
            }
            Box(g,618,348,264,109,Card);
            Write(g,(fine/(double)coarse).ToString("0.0")+"×",618,352,264,48,34,Mint,true,true);
            Write(g,"as many distinct values",618,400,264,23,15,TextColor,true,true);
            Write(g,"Receiver output in this test",618,424,264,22,13,Muted,false,true);

            Box(g,26,470,856,63,Card);
            bool valid=active && f!=null && !replaying;
            string title=replaying?"Replay selected":!valid?"No live reading":
                f.Raw==null?"XInput selected":f.Fine?"Live  ·  Fine HID":f.Suspect?"Live  ·  HID fallback":"Live  ·  Standard HID";
            string detail=replaying?"Return to live input to compare your controller.":!valid?"Connect an Ultimate 2 in wireless HID mode to see your own readings.":
                f.Raw==null?"The receiver patch applies to wireless HID. XInput uses a different path.":
                "Move the stick to collect values. Live counts cover your current session.";
            Write(g,title,42,475,294,27,16,TextColor,true);
            if(valid)
            {
                Write(g,Frame.Names[axis]+"    "+codes[axis].ToString("N0")+(codes[axis]==1?" value":" values"),345,475,250,27,16,Mint,true);
                Write(g,f.Raw==null?"HID rate unavailable":reads<0?"Measuring…":reads.ToString("N0")+" reports/s",623,475,240,27,16,TextColor,true);
            }
            Write(g,detail,42,502,810,24,14,Muted);
            Write(g,$"Stock and patched receivers both averaged about {Reference.StockRate:N0} reports/s. The extra values show finer stick movement.",26,541,856,24,14,TextColor);
            Write(g,"See Steam for the optional fine stick reader. The four extra buttons already work in stock wireless HID.",26,566,856,24,14,TextColor);
            Write(g,"The separate handheld patch swaps Home and B + Home at startup. It leaves stick precision unchanged.",26,591,856,24,14,TextColor);
            Write(g,"One pair tested. Counts vary with movement and do not measure accuracy or latency. This view is read-only.",26,615,856,22,13,Muted);
        }
    }
}

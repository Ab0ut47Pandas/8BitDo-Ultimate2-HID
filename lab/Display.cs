using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Ultimate2Lab
{
    sealed partial class Dashboard
    {
        void Write(Graphics g,string text,int x,int y,int width,int height,float size,Color color,bool bold=false,bool center=false)
        {
            using(var font=FontOf(size,bold))
                TextRenderer.DrawText(g,text,font,new Rectangle(U(x),U(y),U(width),U(height)),color,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|
                    TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        void Box(Graphics g,int x,int y,int w,int h,Color c)
        {
            using(var b=new SolidBrush(c)) g.FillRectangle(b,U(x),U(y),U(w),U(h));
        }
        void Meter(Graphics g,int x,string label,string number,string sub,Color color)
        {
            Box(g,x,134,277,106,Card);
            Write(g,label,x+16,142,250,20,13,Muted,true);
            Write(g,number,x+16,162,250,44,32,color,true);
            Write(g,sub,x+16,207,250,24,14,Muted);
        }
        void Stick(Graphics g,Frame f,int i,int x,int[] counts)
        {
            Box(g,x,251,422,164,Card);
            int cx=x+86,cy=333,r=61;
            using(var ring=new Pen(Line,Math.Max(1,U(1.5f))))
            {
                g.DrawEllipse(ring,U(cx-r),U(cy-r),U(2*r),U(2*r));
                g.DrawLine(ring,U(cx-r),U(cy),U(cx+r),U(cy));
                g.DrawLine(ring,U(cx),U(cy-r),U(cx),U(cy+r));
            }
            if(f!=null)
            {
                float px=cx+(float)f.Position(i)*r,py=cy+(float)f.Position(i+1)*r;
                using(var p=new Pen(Mint,Math.Max(1,U(2)))) g.DrawLine(p,U(cx),U(cy),U(px),U(py));
                using(var b=new SolidBrush(Mint)) g.FillEllipse(b,U(px-6),U(py-6),U(12),U(12));
            }
            Write(g,i==0?"LEFT STICK":"RIGHT STICK",x+170,266,240,22,14,Muted,true);
            for(int j=0;j<2;j++)
            {
                int y=289+j*33;
                Write(g,Frame.Names[i+j],x+170,y,32,32,14,Muted,true);
                Write(g,f==null?"—":f.Axes[i+j].ToString(),x+204,y,94,32,20,TextColor,true);
                Write(g,counts[i+j].ToString("N0")+" codes",x+300,y,116,32,14,Mint);
            }
            int v=f==null?0:i==0?f.LT:f.RT;
            Write(g,(i==0?"LT   ":"RT   ")+(f==null?"—":v.ToString()),x+170,363,78,32,15,TextColor,true);
            Box(g,x+248,376,150,7,Line);
            Box(g,x+248,376,150*v/255,7,Mint);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
            long now=Now;
            Frame f;
            int[] codes,press;
            int reads,changes,sensors,rejected;
            double held,age,elapsed;
            string err;
            lock(gate)
            {
                if(demo && error!="" && live.Total.Last!=null) now=live.Total.Last.Time;
                live.Trim(now);
                var s=live.Total;
                f=s.Last;
                codes=s.Codes.Select(c=>c.Count).ToArray();
                press=(int[])s.Press.Clone();
                reads=live.Reports; changes=live.Sticks; sensors=live.Sensors;
                held=Stats.Seconds(now-s.LastMotion); age=f==null?0:Stats.Seconds(now-f.Time);
                elapsed=Stats.Seconds(now-start); rejected=s.Invalid; err=error;
            }
            bool hid=device!=null && device.Hid, stale=age>.25 && !demo;
            bool active=f!=null && !stale;
            string state=demo?"REPLAY":recording!=null?"RECORDING":err!=""?"DISCONNECTED":stale?"NO NEW READS":active?"LIVE":"WAITING";
            Color accent=demo || stale || err!=""?Amber:Mint;
            Write(g,"Ultimate 2 Lab",26,14,238,45,30,TextColor,true);
            Write(g,Program.Version,255,23,140,34,14,Muted);
            if(firmwareView) { DrawFirmware(g); return; }
            if(comparing)
            {
                DrawComparison(g,active && err=="",f,codes,elapsed>=1?reads:-1,demo);
                return;
            }
            Box(g,730,23,152,32,Card);
            Write(g,state,730,23,152,32,14,accent,true,true);
            bool ready=f!=null && elapsed>=1;
            Meter(g,26,"HID REPORTS / S",ready && hid?reads.ToString("N0"):"—",
                device!=null && !hid?"Unavailable through XInput":"Windows read completions",TextColor);
            Meter(g,315,"STICK CHANGES / S",ready?changes.ToString("N0"):"—",
                f==null?"Any of the four axes":stale?"Last read "+age.ToString("0.0")+" s ago":
                "Unchanged for "+Math.Max(0,held).ToString("0.00")+" s",accent);
            Meter(g,605,"SENSOR CHANGES / S",ready && hid?sensors.ToString("N0"):"—",
                device!=null && !hid?"Unavailable through XInput":"Changes in HID bytes 15–26",TextColor);
            Stick(g,f,0,26,codes); Stick(g,f,2,460,codes);
            Box(g,26,426,856,61,Card);
            Write(g,f==null?"No samples":f.Format,42,431,267,26,17,TextColor,true);
            Write(g,rejected>0?rejected+" rejected fine reports":"Distinct codes since reset",42,458,274,21,13,rejected>0?Amber:Muted);
            if(hid)
            {
                string[] labels={"PL","PR","L4","R4"};
                for(int i=0;i<4;i++)
                {
                    int x=325+i*137; bool down=active && (f.Buttons&Frame.Extra[i])!=0;
                    Box(g,x,438,124,37,down?Mint:Line);
                    Write(g,labels[i]+"    "+press[i],x,438,124,37,16,down?Ink:TextColor,true,true);
                }
            }
            else Write(g,device==null?"Connect a controller or open a sample replay.":"XInput has no separate PL, PR, L4 or R4 fields.",325,433,540,47,16,Muted);
            string line=err!=""?err:status;
            if(recording!=null)
            {
                double progress=Stats.Seconds(now-recording.Start);
                line=Math.Max(0,(int)Math.Ceiling(Session.Length-progress))+" s left     "+Session.Guide(progress);
                Box(g,26,538,856,4,Line);
                Box(g,26,538,(int)(856*Math.Min(1,progress/Session.Length)),4,Mint);
            }
            Write(g,line,26,495,856,35,17,err!=""?Amber:TextColor,true);
            string note=demo?"Replay rates cover the last second. Code counts cover the full replay so far.":stale?"No new samples. Check the connection.":hid && ready && reads>50 && changes==0 && sensors==0?
                "No stick or sensor changes in the last second. Move both sticks to check for a stall.":
                "Rates cover the last second. Code counts depend on movement. This view cannot measure game input.";
            Write(g,note,26,recording!=null?544:532,856,24,14,Muted);
            Write(g,saved==""?"Live measurements stay on this PC.":saved,392,572,492,27,14,saved==""?TextColor:Mint,true);
            Write(g,"Results are saved under Documents  /  Ultimate 2 Lab",392,596,492,23,14,Muted);
        }
    }
}

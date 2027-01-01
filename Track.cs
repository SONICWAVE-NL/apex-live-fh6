using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Apex {
    class Sample {
        public double x,y,z,speed,dist;
        public uint ms;
        public int gas,brake,gear,flags;
        public bool gap;
        public string issue="";
        public double[] wheels=new double[12];
        public double Distance(Sample b){return Math.Sqrt((x-b.x)*(x-b.x)+(z-b.z)*(z-b.z));}
        public string Line(){
            return String.Join("|",new[]{ms.ToString(),x.ToString("F3",inv),y.ToString("F3",inv),z.ToString("F3",inv),
                speed.ToString("F1",inv),gas.ToString(),brake.ToString(),gear.ToString(),gap?"1":"0",flags.ToString(),issue}
                .Concat(wheels.Select(v=>v.ToString("F3",inv))));
        }
        public static Sample Parse(string line){
            string[] c=line.Split('|');if(c.Length!=23||c[10].Length>80)throw new FormatException();
            Func<int,double> num=i=>{double v=double.Parse(c[i],inv);if(!(Math.Abs(v)<1000000))throw new FormatException();return v;};
            var p=new Sample{ms=uint.Parse(c[0]),x=num(1),y=num(2),z=num(3),speed=num(4),gas=int.Parse(c[5]),brake=int.Parse(c[6]),gear=int.Parse(c[7]),gap=c[8]=="1",flags=int.Parse(c[9]),issue=c[10]};
            for(int i=0;i<12;i++)p.wheels[i]=num(11+i);
            return p;
        }
    }
    class Bend { public int start,end,center; public double angle; }
    class Route {
        public List<Sample> pts=new List<Sample>();
        public List<int> markers=new List<int>();
        public List<Bend> bends=new List<Bend>();
        public double minX,maxX,minZ,maxZ,minH,maxH;
        public string label="";
        public bool split;
        public int saved;
        int anchor,begin,tail;
        double bearing=double.NaN,angle;
        Bend bend;
        public void Add(Sample p){
            int i=pts.Count;
            if(i==0){minX=maxX=p.x;minZ=maxZ=p.z;minH=maxH=p.y;p.gap=true;}
            minX=Math.Min(minX,p.x);maxX=Math.Max(maxX,p.x);minZ=Math.Min(minZ,p.z);maxZ=Math.Max(maxZ,p.z);
            minH=Math.Min(minH,p.y);maxH=Math.Max(maxH,p.y);
            Sample prev=i==0?null:pts[i-1];
            if(prev!=null)p.dist=prev.dist+(p.gap?0:p.Distance(prev));
            pts.Add(p);
            if(p.issue!=""&&(p.gap||prev.issue!=p.issue||(p.flags & ~prev.flags)!=0))markers.Add(i);
            if(p.gap){anchor=begin=tail=i;bearing=double.NaN;angle=0;bend=null;return;}
            Sample b=pts[anchor];
            if(p.Distance(b)<8)return;
            double direction=Math.Atan2(p.z-b.z,p.x-b.x);
            if(!double.IsNaN(bearing)){
                double delta=Math.Atan2(Math.Sin(direction-bearing),Math.Cos(direction-bearing))*180/Math.PI;
                if(Math.Abs(delta)>125||p.dist-pts[tail].dist>32||delta*angle<0&&Math.Abs(delta)>3){
                    angle=0;bend=null;
                }
                if(Math.Abs(delta)>1.65&&Math.Abs(delta)<=125){
                    if(angle==0)begin=anchor;
                    angle+=delta;tail=i;
                    if(Math.Abs(angle)>=23&&bend==null){bend=new Bend{start=begin};bends.Add(bend);}
                    if(bend!=null){bend.end=i;bend.center=(begin+i)/2;bend.angle=angle;}
                }
            }
            anchor=i;bearing=direction;
        }
        public string Location(int i){
            for(int k=bends.Count-1;k>=0;k--){
                var b=bends[k];if(i>=b.start&&i<=b.end)return "Turn "+(k+1);
                if(i>b.end)break;
            }
            return "Straight";
        }
        public void Save(string path){
            if(saved>=pts.Count)return;
            var text=new StringBuilder();
            if(saved==0)text.AppendLine("APEX1|"+label);
            for(int k=saved;k<pts.Count;k++)text.AppendLine(pts[k].Line());
            if(saved==0)File.WriteAllText(path,text.ToString());else File.AppendAllText(path,text.ToString());
            saved=pts.Count;
        }
        public static Route Open(string path){
            var route=new Route();
            using(var sr=File.OpenText(path)){
                string h=sr.ReadLine();
                if(h==null||!h.StartsWith("APEX1|"))throw new FormatException();
                route.label=h.Substring(6);
                string row;while((row=sr.ReadLine())!=null){
                    if(route.pts.Count>=500000)throw new FormatException();
                    if(row.Length>0)route.Add(Sample.Parse(row));
                }
            }
            if(route.pts.Count==0)throw new FormatException();
            return route;
        }
    }
    Route route=new Route();
    string RouteFile(){return Path.ChangeExtension(run,"track");}
    void SaveTrack(){
        if(run==""||route.pts.Count==0)return;
        try{route.Save(RouteFile());}catch(Exception e){Problem(e);}
    }
    void SampleTrack(byte[] p,double v){
        double x=F(p,244),y=F(p,248),z=F(p,252);
        if(!(Math.Abs(x)<1000000&&Math.Abs(y)<1000000&&Math.Abs(z)<1000000))return;
        int n=route.pts.Count;
        if(n==0&&v<2)return;
        var q=new Sample{ms=BitConverter.ToUInt32(p,4),x=x,y=y,z=z,speed=v,gas=p[315]*100/255,brake=p[316]*100/255,gear=p[319]};
        if(v>=35){
            if(grip==activeLabel&&active!="")q.issue=grip;
            if(grip=="Unloaded suspension")q.issue=grip;
        }
        for(int i=0;i<4;i++){
            int j=i*4;
            q.wheels[i]=Math.Abs(F(p,180+j));q.wheels[4+i]=F(p,68+j)*100;q.wheels[8+i]=(F(p,268+j)-32)/1.8;
            if(v>=35&&q.wheels[4+i]>98.5)q.flags|=1;
            if(v>=35&&q.wheels[8+i]>=115)q.flags|=2;
        }
        if(q.issue=="")q.issue=(q.flags&1)!=0?"Full compression":(q.flags&2)!=0?"Hot tire":"";
        if(n>0){
            var lastPoint=route.pts[n-1];double d=q.Distance(lastPoint);
            uint elapsed=unchecked(q.ms-lastPoint.ms);
            if(d<.4&&lastPoint.issue==q.issue&&lastPoint.flags==q.flags)return;
            q.gap=route.split||elapsed>1800||d>Math.Max(12,5+Math.Max(v,lastPoint.speed)/3.6*elapsed*.0015);
            if(!q.gap&&d<3&&elapsed<170&&lastPoint.issue==q.issue&&lastPoint.flags==q.flags)return;
        }
        route.split=false;route.Add(q);
        if(route.pts.Count-route.saved>=80)SaveTrack();
    }
    partial class Scope {
        Route archive,shown;
        int focus=-1;
        float zoom=1,panX,panY;
        double mapScale,midX,midZ;
        PointF dragStart,dragLast;
        bool dragging;
        PointF ScreenPoint(Sample p){return new PointF(366+panX+(float)((p.x-midX)*mapScale),372+panY-(float)((p.z-midZ)*mapScale));}
        PointF Logical(MouseEventArgs e){
            float s=Math.Min(ClientSize.Width/1100f,ClientSize.Height/780f);
            return new PointF((e.X-(ClientSize.Width-1100*s)/2)/s,(e.Y-(ClientSize.Height-780*s)/2)/s);
        }
        void Fit(){zoom=1;panX=panY=0;}
        void Zoom(float x,float y,float factor){
            float next=Math.Max(1,Math.Min(40,zoom*factor));
            panX=x-366-(x-366-panX)*next/zoom;panY=y-372-(y-372-panY)*next/zoom;
            zoom=next;if(zoom==1)Fit();Invalidate();
        }
        void Pick(int index){
            focus=index;
            if(index>=0&&zoom>1){
                PointF p=ScreenPoint(shown.pts[index]);panX+=366-p.X;panY+=372-p.Y;
            }
            Invalidate();
        }
        void StepMarker(int step){
            if(shown==null||shown.markers.Count==0)return;
            int k=shown.markers.BinarySearch(focus);
            k=k>=0?k+step:~k+(step<0?-1:0);
            Pick(shown.markers[(k+shown.markers.Count)%shown.markers.Count]);
        }
        void TrackClick(float x,float y){
            if(y>=65&&y<111){
                if(x>=548&&x<671){offset=0;SwitchPage(5);return;}
                if(x>=935) {archive=null;focus=-1;Fit();}
                else if(x>=775){
                    a.SaveTrack();
                    using(var dlg=new OpenFileDialog{Title="Open a saved test route",Filter="Apex track|*.track",InitialDirectory=a.folder==""?a.root:a.folder}){
                        if(dlg.ShowDialog(this)==DialogResult.OK)try{archive=Route.Open(dlg.FileName);focus=-1;Fit();}
                        catch{MessageBox.Show(this,"This route file is incomplete or unreadable.");}
                    }
                }else if(x>=680)Fit();
                return;
            }
            if(shown==null||shown.pts.Count==0)return;
            if(y>123&&y<586&&x>=24&&x<708){
                dragging=true;dragStart=dragLast=new PointF(x,y);Capture=true;
            }else if(y>=630&&y<=699&&x>=24&&x<708){
                double distance=(x-24)/684*shown.pts.Last().dist;
                int index=shown.pts.FindIndex(p=>p.dist>=distance);if(index>=0)Pick(index);
            }else if(x>=728&&y>=632&&y<=675)StepMarker(x<902?-1:1);
            else if(x>=728&&y>675&&y<716)Pick(-1);
        }
        void TrackControls(){
            MouseWheel+=delegate(object src,MouseEventArgs ev){
                if(page!=6)return;var m=Logical(ev);
                if(m.X<708&&m.Y>123&&m.Y<586)Zoom(m.X,m.Y,ev.Delta>0?1.3f:1/1.3f);
                else StepMarker(ev.Delta<0?1:-1);
            };
            MouseMove+=delegate(object src,MouseEventArgs e){
                if(!dragging)return;var p=Logical(e);
                panX+=p.X-dragLast.X;panY+=p.Y-dragLast.Y;dragLast=p;Invalidate();
            };
            MouseUp+=delegate(object src,MouseEventArgs e){
                if(!dragging)return;dragging=false;Capture=false;var m=Logical(e);
                if(shown==null||Math.Abs(m.X-dragStart.X)+Math.Abs(m.Y-dragStart.Y)>5)return;
                int best=-1;float min=500;
                for(int i=0;i<shown.pts.Count;i++){
                    var p=ScreenPoint(shown.pts[i]);float d=(p.X-m.X)*(p.X-m.X)+(p.Y-m.Y)*(p.Y-m.Y);
                    if(d<=min){best=i;min=d;}
                }
                float closest=145;
                foreach(int i in shown.markers){var p=ScreenPoint(shown.pts[i]);float d=(p.X-m.X)*(p.X-m.X)+(p.Y-m.Y)*(p.Y-m.Y);if(d<=closest){best=i;closest=d;}}
                if(best>=0)Pick(best);
            };
        }
        Color TypeColor(string issue){
            if(issue.Contains("understeer"))return amber;
            if(issue.Contains("oversteer"))return red;
            if(issue=="Hot tire"||issue=="Full compression"||issue=="Unloaded suspension"||issue=="Brake lock")return Color.FromArgb(240,148,255);
            return issue==""?Color.FromArgb(139,172,198):cyan;
        }
        void Dot(float x,float y,float radius,Color color){
            using(var b=new SolidBrush(color))g.FillEllipse(b,x-radius,y-radius,radius*2,radius*2);
        }
        void DrawTrack(){
            Route r=archive??a.route;
            if(r!=shown){Fit();shown=r;focus=-1;}
            int n=r.pts.Count;
            string name=demo?"SIMULATED  /  TEST CIRCUIT":r.label;
            if(name=="")name="Track recorder";
            Txt(name.Length>54?name.Substring(0,54):name,24,61,16,white);
            Txt((archive!=null?"SAVED ROUTE":a.finished?"FINISHED":a.paused?"STANDBY":"RECORDING")+"   /   "+r.bends.Count+" turns   /   "+r.markers.Count+" alerts",24,88,14,cyan);
            Box(548,65,123,41,card);Txt("Events",570,75,15,white);
            Box(680,65,84,41,card);Txt("Fit",707,75,15,white);
            Box(775,65,149,41,card);Txt("Open track",797,75,15,white);
            Box(935,65,141,41,archive==null?lime:card);Txt("Current run",948,75,15,archive==null?BackColor:white);
            Box(24,123,684,463,card);Box(724,123,352,588,card);
            for(int x=44;x<708;x+=38)Box(x,124,1,461,Color.FromArgb(37,49,65));
            for(int y=141;y<586;y+=38)Box(25,y,682,1,Color.FromArgb(37,49,65));
            Txt("Understeer",24,595,14,amber);Txt("Oversteer",145,595,14,red);Txt("Slide / spin",263,595,14,cyan);Txt("Brake / heat / travel",389,595,14,TypeColor("Hot tire"));Txt("Car",644,595,14,lime);
            if(n==0){
                Txt("Drive to start drawing your route.",114,307,23,white);
                Txt("Select Open track to review a previous test.",118,352,17,muted);
                Txt("YOUR NEXT DRIVE",746,155,17,lime);
                Txt("Turn numbers follow your path.\n\nGrip alerts start at 35 km/h.\n\nClick a colored point for details.\n\nUse the mouse wheel to zoom\nand drag to move the map.\n\nReset run starts a new track.",746,205,16,white);
                return;
            }
            int selected=focus>=0&&focus<n?focus:n-1;
            Sample chosen=r.pts[selected],last=r.pts[n-1];
            mapScale=Math.Min(588/Math.Max(60,r.maxX-r.minX),358/Math.Max(60,r.maxZ-r.minZ))*zoom;
            midX=(r.maxX+r.minX)*.5;midZ=(r.maxZ+r.minZ)*.5;
            GraphicsState state=g.Save();g.SetClip(new Rectangle(24,123,684,463));
            using(var under=new Pen(BackColor,9))using(var line=new Pen(white,4)){
                under.StartCap=under.EndCap=line.StartCap=line.EndCap=LineCap.Round;
                for(int pass=0;pass<2;pass++){
                    var p=ScreenPoint(r.pts[0]);
                    for(int i=1;i<n;i++){
                        var pt=r.pts[i];var q=ScreenPoint(pt);
                        if(!pt.gap&&Math.Max(p.X,q.X)>15&&Math.Min(p.X,q.X)<720&&Math.Max(p.Y,q.Y)>115&&Math.Min(p.Y,q.Y)<600){
                            if(pass==1)line.Color=TypeColor(pt.issue);
                            g.DrawLine(pass==0?under:line,p,q);
                        }
                        p=q;
                    }
                }
            }
            foreach(int i in r.markers){
                Sample m=r.pts[i];var p=ScreenPoint(m);
                if(p.X<18||p.X>715||p.Y<115||p.Y>595)continue;
                Dot(p.X,p.Y,7,BackColor);Dot(p.X,p.Y,5,TypeColor(m.issue));
            }
            var used=new List<RectangleF>();
            for(int i=0;i<r.bends.Count;i++){
                var p=ScreenPoint(r.pts[r.bends[i].center]);
                var rect=new RectangleF(p.X-17,p.Y-32,39,20);
                if(rect.X<24||rect.Right>708||rect.Y<125||rect.Bottom>586||used.Any(b=>b.IntersectsWith(rect)))continue;
                used.Add(rect);Box(rect.X,rect.Y,39,20,BackColor);Txt("T"+(i+1),rect.X+3,rect.Y+1,13,white);
            }
            PointF start=ScreenPoint(r.pts[0]),end=ScreenPoint(last),sel=ScreenPoint(chosen);
            Dot(start.X,start.Y,6,white);Txt("START",start.X+9,start.Y+4,12,white);
            Dot(end.X,end.Y,10,BackColor);Dot(end.X,end.Y,7,lime);
            if(focus>=0)using(var pen=new Pen(white,2))g.DrawEllipse(pen,sel.X-12,sel.Y-12,24,24);
            g.Restore(state);
            Box(24,627,684,84,card);
            double distance=Math.Max(1,last.dist);
            using(var pen=new Pen(cyan,1.6f)){
                PointF old=new PointF();
                foreach(var m in r.pts){
                    var point=new PointF(24+(float)(684*m.dist/distance),700-(float)(43*(m.y-r.minH)/Math.Max(1,r.maxH-r.minH)));
                    if(!m.gap)g.DrawLine(pen,old,point);old=point;
                }
            }
            Box(24+(float)(684*chosen.dist/distance),655,2,48,lime);
            Txt("ELEVATION   /   "+(r.maxH-r.minH).ToString("0")+" m range",36,633,13,muted);
            Txt((last.dist/1000).ToString("0.00")+" km driven",536,633,13,white);
            Txt(r.Location(selected)+"    /    "+(chosen.dist/1000).ToString("0.00")+" km",742,139,17,white);
            string issue=chosen.issue;
            Txt(issue==""?(chosen.speed<35?"Below grip test speed":"No marked issue"):issue,742,174,16,issue==""?muted:TypeColor(issue));
            Txt(chosen.speed.ToString("0")+" km/h     G "+chosen.gear,742,213,25,white);
            Txt("Throttle "+chosen.gas+"%     Brake "+chosen.brake+"%",742,259,16,muted);
            Txt("Wheel",742,309,14,muted);Txt("Slip",818,309,14,muted);Txt("Travel",898,309,14,muted);Txt("Temp",993,309,14,muted);
            for(int i=0;i<4;i++){
                int y=343+i*35;Txt(new[]{"FL","FR","RL","RR"}[i],742,y,16,white);
                double slip=chosen.wheels[i],travel=chosen.wheels[i+4],temp=chosen.wheels[i+8];
                Txt(slip.ToString("0.00"),818,y,16,Level(slip,.8,1.1));Txt(travel.ToString("0")+"%",898,y,16,Level(travel,90,98.5));Txt(temp.ToString("0")+"°C",993,y,16,Level(temp,100,115));
            }
            Txt("Click the route or elevation chart.\nScroll to zoom. Drag to pan.",742,503,15,muted);
            Txt("Turn numbers are estimates.",742,571,14,muted);
            Box(740,632,152,38,BackColor);Box(903,632,155,38,BackColor);
            Txt("‹  Prev alert",759,641,15,white);Txt("Next alert  ›",926,641,15,white);
            Txt(focus<0?"Showing latest point":"Return to latest point",743,678,15,lime);
        }
    }
}
partial class Apex {
    void TestTrack(){
        Reset();
        var p=new byte[324];p[0]=1;p[224]=1;p[315]=168;p[319]=4;Put(p,256,33);Put(p,20,7);
        for(int i=0;i<800;i++){
            double t=i*Math.PI/400;
            BitConverter.GetBytes(50*i).CopyTo(p,4);
            Put(p,244,(float)(220*Math.Sin(t)+38*Math.Cos(4*t)));
            Put(p,252,(float)(139*Math.Cos(t)+19*Math.Sin(3*t)));
            Put(p,248,(float)(25*Math.Cos(t)+6*Math.Sin(t*5)));
            for(int j=0;j<4;j++){
                float value=(i>=60&&i<99&&j<2||i>=298&&i<339&&j>=2)?1.24f:.31f;
                Put(p,164+j*4,value);Put(p,180+j*4,i>=520&&i<554&&j>=2?1.6f:value);
                Put(p,84+j*4,i>=520&&i<554&&j>=2?1.4f:0);
                Put(p,68+j*4,i>=670&&i<679&&j==0?.999f:.55f);
                Put(p,268+j*4,182+j*4);
            }
            Read(p);
        }
        SaveTrack();
        var test=Route.Open(RouteFile());
        if(test.pts.Count!=route.pts.Count||test.bends.Count<3||test.markers.Count<4||!test.pts.Any(m=>m.issue.Contains("wheelspin"))||!test.pts.Any(m=>m.issue.Contains("understeer"))||!test.pts.Any(m=>m.issue.Contains("oversteer")))throw new Exception("Track replay failed");
        using(var view=new Scope(this))view.PreviewTrack();
        double length=route.pts.Last().dist;
        Put(p,244,8500);Read(p);
        if(!route.pts.Last().gap||route.pts.Last().dist!=length)throw new Exception("Teleport bridge");
        Reset();if(route.pts.Count>0)throw new Exception("Track reset");
    }
    partial class Scope {
        public void PreviewTrack(){
            page=6;demo=true;FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(1100,780);
            shown=a.route;focus=shown.markers[1];
            using(var image=new Bitmap(1100,780)){
                using(var graphics=Graphics.FromImage(image))OnPaint(new PaintEventArgs(graphics,new Rectangle(0,0,1100,780)));
                image.Save("preview-track.png");
            }
        }
    }
}

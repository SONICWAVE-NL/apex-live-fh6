using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;

partial class Apex {
    Scope scope;
    byte[] live;
    bool paused=true;
    string[] targets;
    static readonly string[] fields=("Front PSI|Rear PSI|Final drive|Gear 1|Gear 2|Gear 3|Gear 4|Gear 5|Gear 6|Gear 7|Gear 8|Gear 9|Gear 10|Front camber °|Rear camber °|Front toe °|Rear toe °|Caster °|Front anti-roll|Rear anti-roll|Front spring|Rear spring|Front height|Rear height|Front rebound|Rear rebound|Front bump|Rear bump|Front downforce|Rear downforce|Brake balance %|Brake pressure %|Front accel %|Front decel %|Rear accel %|Rear decel %|Rear split %").Split('|');
    string[] LoadTargets(){
        string[] t=new string[fields.Length];
        if(folder!=""&&Directory.Exists(folder))try{
            string file=Directory.GetFiles(folder,"Settings *.txt").OrderByDescending(x=>x).FirstOrDefault();
            if(file!=null)foreach(string row in File.ReadAllLines(file)){
                string[] s=row.Split('=');
                int i=Array.IndexOf(fields,s[0]);
                double parsed;if(i>=0&&s.Length==2&&double.TryParse(s[1],NumberStyles.Float,CultureInfo.InvariantCulture,out parsed)&&!double.IsNaN(parsed)&&!double.IsInfinity(parsed))t[i]=s[1];
            }
        }catch(Exception e){Problem(e);}
        return t;
    }
    static string Pressure(string val){
        double d;
        return double.TryParse(val,NumberStyles.Float,CultureInfo.InvariantCulture,out d)?
            String.Format("{0:0.0} psi  /  {1:0.00} bar",d,d/14.503774):"Not set";
    }
    void SettingsWindow(){
        if(folder==""){MessageBox.Show("Drive a car first to identify the build.");return;}
        string dir=folder;
        using(Form w=new Form{Text="Setup targets   /   "+id,ClientSize=new Size(750,604),StartPosition=FormStartPosition.CenterParent,Font=Font,BackColor=BackColor,ForeColor=ForeColor}){
            var grid=new DataGridView{Left=15,Top=88,Width=720,Height=438,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,ForeColor=Color.Black,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
            grid.Columns.Add("key","Control");grid.Columns.Add("val","Target");grid.Columns.Add("bar","Pressure (bar)");
            grid.Columns.Add("next","Test suggestion");grid.Columns[3].ReadOnly=true;grid.Columns[0].ReadOnly=true;
            foreach(DataGridViewColumn col in grid.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
            for(int i=0;i<fields.Length;i++){
                string delta=Suggestion(i);string next=Proposed(i,targets[i],delta);grid.Rows.Add(fields[i],targets[i],"",next==""?delta:delta+" → "+next);
                var cell=grid.Rows[i].Cells[2];
                if(i>=2){cell.ReadOnly=true;cell.Style.BackColor=Color.Gainsboro;}
                else if(targets[i]!=null)cell.Value=(double.Parse(targets[i],CultureInfo.InvariantCulture)/14.503774).ToString("0.000",CultureInfo.InvariantCulture);
            }
            grid.CellEndEdit+=delegate(object sender,DataGridViewCellEventArgs e){
                if(e.RowIndex>1||e.ColumnIndex<1||e.ColumnIndex>2)return;
                var cells=grid.Rows[e.RowIndex].Cells;
                double n;string raw=Convert.ToString(cells[e.ColumnIndex].Value).Replace(',','.');
                if(double.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out n))
                    cells[3-e.ColumnIndex].Value=(e.ColumnIndex==1?n/14.503774:n*14.503774).ToString("0.000",CultureInfo.InvariantCulture);
                else {cells[1].Value=raw;cells[2].Value="";}
            };
            var note=new Label{Left=16,Top=12,Width=718,Height=72,Text="Enter current values in game units. Leave locked fields blank. Select one row to fill a numeric suggestion in this draft. Saving starts a new test. Apply changes manually in FH6."};
            var fill=new Button{Left=15,Top=542,Width=340,Height=44,Text="Fill selected suggestion",FlatStyle=FlatStyle.Flat,ForeColor=green};
            fill.Click+=delegate{
                if(grid.CurrentCell==null||dir!=folder)return;
                int i=grid.CurrentCell.RowIndex;
                string val=Proposed(i,targets[i],Suggestion(i));
                if(val==""){MessageBox.Show("No numeric target for this row. Enter current values before testing. Click adjustments and tire checks require manual review.");return;}
                grid.Rows[i].Cells[1].Value=val;
            };
            w.Controls.Add(fill);
            var save=new Button{Left=370,Top=542,Width=365,Height=44,Text="Save new settings version",FlatStyle=FlatStyle.Flat,ForeColor=green};
            save.Click+=delegate{
                grid.EndEdit();string[] values=new string[fields.Length];
                for(int i=0;i<fields.Length;i++){
                    string v=Convert.ToString(grid.Rows[i].Cells[1].Value).Trim().Replace(',','.');
                    if(v=="")continue;
                    double n;
                    if(!double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out n)||double.IsNaN(n)||double.IsInfinity(n)||Math.Abs(n)>1000000||(i<13&&n<=0)||(i>=30&&(n<0||n>(i==31?200:100)))){
                        MessageBox.Show("Check "+fields[i]);return;
                    }
                    values[i]=n.ToString(CultureInfo.InvariantCulture);
                }
                try{
                    File.WriteAllLines(Path.Combine(dir,"Settings "+Stamp()+".txt"),fields.Select((s,i)=>s+"="+values[i]));
                    if(folder==dir){Reset();targets=LoadTargets();baseline=String.Join("\r\n",fields.Select((key,i)=>key+"="+targets[i]));SaveRun();}
                    w.Close();
                }catch(Exception ex){MessageBox.Show(ex.Message);}
            };
            w.Controls.AddRange(new Control[]{note,grid,save});w.ShowDialog(scope);
        }
    }
    void OpenScope(){
        if(scope==null||scope.IsDisposed)scope=new Scope(this);
        if(!scope.Visible)scope.Show(this);
        scope.WindowState=FormWindowState.Normal;scope.Activate();
    }
    partial class Scope:Form {
        Apex a;
        int page;bool demo;
        Graphics g;
        Color lime=Color.FromArgb(190,249,83), muted=Color.FromArgb(161,179,201), white=Color.White, cyan=Color.FromArgb(102,212,246), amber=Color.FromArgb(255,195,79),red=Color.FromArgb(255,100,107),card=Color.FromArgb(26,35,48);
        public Scope(Apex owner){
            a=owner;Text="Apex Live    /    1 Wheels    2 Dynamics    3 Run    4 Surface    5 Tune    6 Log    S Edit    T Pin    Esc Close";
            DoubleBuffered=true;BackColor=Color.FromArgb(12,18,27);ClientSize=new Size(1100,780);
            MinimumSize=new Size(630,450);StartPosition=FormStartPosition.CenterScreen;
            Rectangle area=Screen.PrimaryScreen.WorkingArea;
            ClientSize=new Size(Math.Min(1100,area.Width-40),Math.Min(780,area.Height-60));
            Resize+=delegate{PositionCalculator();};KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode>=Keys.D1&&e.KeyCode<=Keys.D6)page=e.KeyValue-49;
                if(e.KeyCode==Keys.S)a.SettingsWindow();
                if(e.KeyCode==Keys.T)TopMost=!TopMost;
                if(e.KeyCode==Keys.Escape)Close();
                Invalidate();
            };
            MouseWheel+=delegate(object src,MouseEventArgs ev){if(page==5)Scroll(Math.Sign(ev.Delta)*3);};MouseDown+=delegate(object sender,MouseEventArgs e){
                float scale=Math.Min(ClientSize.Width/1100f,ClientSize.Height/780f);
                float y=(e.Y-(ClientSize.Height-scale*780)/2)/scale,x=(e.X-(ClientSize.Width-scale*1100)/2)/scale;
                if(y>=724&&y<=770&&x>=548&&x<1076){
                    if(x<724)a.Reset();else if(x<900)a.Garage();else Calculator();return;
                }
                if(y>=636&&y<=711){page=5;offset=0;Invalidate();return;}
                if(a.live!=null&&y>=131&&y<166){
                    if(page==4&&x>=710&&x<885)a.SettingsWindow();
                    if((page==4||page==5)&&x>=896&&x<=1076)a.Garage();
                    return;
                }
                if(y<0||y>58||x<320||x>=1076)return;
                int hit=(int)((x-320)/108);
                if(hit<6){CloseCalc();page=hit;}else TopMost=!TopMost;
                Invalidate();
            };
        }
        void Box(float x,float y,float w,float h,Color c){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
        void Txt(string s,float x,float y,float size,Color c){
            using(var f=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(c))g.DrawString(s,f,b,x,y);
        }
        void Poly(Color c,params int[] pts){
            Point[] p=new Point[pts.Length/2];for(int i=0;i<p.Length;i++)p[i]=new Point(pts[i*2],pts[2*i+1]);
            using(var b=new SolidBrush(c))g.FillPolygon(b,p);
        }
        static float Clamp(float f){return Math.Max(0,Math.Min(1,f));}
        Color Level(double v,double warn,double high){return v>=high?red:v>=warn?amber:lime;}
        float V(int i){return F(a.live,i);}
        void Body(){
            Color steel=Color.FromArgb(104,135,157),glass=Color.FromArgb(28,48,66);
            Poly(steel,460,208,485,180,520,173,580,173,615,180,640,208,653,272,642,335,642,432,654,491,646,547,610,567,490,567,454,547,446,491,458,432,458,335,446,272);
            Poly(Color.FromArgb(169,192,209),465,214,508,188,592,188,635,214,618,294,482,294);
            Poly(glass,477,295,515,280,585,280,623,295,601,354,499,354);
            Poly(glass,472,310,491,356,491,431,475,463);
            Poly(glass,628,310,609,356,609,431,625,463);
            Poly(glass,499,443,601,443,619,497,481,497);
            Box(499,363,102,71,Color.LightSteelBlue);
            Box(477,202,39,7,cyan);Box(584,202,39,7,cyan);
            Box(468,532,54,8,red);Box(578,532,54,8,red);
            Box(542,224,16,43,glass);Poly(glass,550,205,529,231,571,231);
            for(int i=0;i<4;i++){
                int x=i%2==0?410:654,y=i<2?222:452;
                float t=a.live==null?0:Clamp(V(68+i*4));Color c=a.live==null?muted:Level(t,.9,.985);
                Box(x-3,y-3,42,96,Color.Black);Box(x,y,36,90,card);
                Box(x,y+90-90*t,36,90*t,c);
                for(int j=1;j<9;j++)Box(x,y+10*j,36,2,BackColor);
                int sx=x+(i%2==0?-23:59);
                using(var pen=new Pen(c,3)){
                    float h=81-54*t;
                    for(int j=0;j<8;j++)g.DrawLine(pen,sx+(j%2==0?-7:7),y+j*h/8,sx+(j%2==0?7:-7),y+(j+1)*h/8);
                    g.DrawLine(pen,sx-12,y+h,sx+12,y+h);
                }
            }
        }
        void Wheel(int i){
            int x=i%2==0?24:748,y=i<2?147:375,j=i*4;
            double temp=(V(268+j)-32)/1.8;
            float t=V(68+j),s=Math.Abs(V(180+j));
            Box(x,y,328,215,card);
            Txt(new[]{"FRONT LEFT","FRONT RIGHT","REAR LEFT","REAR RIGHT"}[i],x+13,y+10,15,muted);
            Txt((t*100).ToString("0.0")+"%",x+209,y+4,25,Level(t,.9,.985));
            Box(x+15,y+42,298,6,BackColor);Box(x+15,y+42,298*Clamp(t),6,Level(t,.9,.985));
            Txt("Travel   "+(V(196+j)*1000).ToString("0.0")+" mm",x+12,y+56,16,white);
            Txt(temp.ToString("0")+" °C",x+227,y+56,16,temp<60?cyan:Level(temp,100,115));
            Txt("Combined slip",x+12,y+84,16,muted);
            Txt(s.ToString("0.00"),x+224,y+80,21,Level(s,.8,1.1));
            Txt("Ratio  "+V(84+j).ToString("0.00"),x+12,y+114,15,Level(Math.Abs(V(84+j)),.8,1.1));
            Txt("Lateral  "+V(164+j).ToString("0.00"),x+165,y+114,15,Level(Math.Abs(V(164+j)),.8,1.1));
            Txt((V(100+j)*9.5493).ToString("0")+" wheel rpm",x+12,y+144,15,white);
            Txt(BitConverter.ToInt32(a.live,116+j)!=0?"KERB":V(132+j)>.01?"WATER":"",x+224,y+144,14,amber);
            Txt("Target  "+Pressure(a.targets[i/2]),x+12,y+177,15,cyan);
        }
        void Rows(int col,string title,string[] lines){
            int x=24+col*355;Box(x,147,342,440,card);Txt(title,x+14,162,17,cyan);
            for(int i=0;i<lines.Length;i++){
                string[] r=lines[i].Split('|');
                Txt(r[0],x+13,201+i*31,16,muted);Txt(r[1],x+176,201+i*31,16,white);
            }
        }
        void Dynamics(){
            byte[] p=a.live;
            Rows(0,"POWER & INPUTS",new[]{
                "Power|"+(V(260)/1000).ToString("0.0")+" kW","Torque|"+V(264).ToString("0")+" Nm","Boost|"+V(284).ToString("0.0")+" psi","Fuel|"+V(288).ToString("P0"),
                "Idle RPM|"+V(12).ToString("0"),"Max RPM|"+V(8).ToString("0"),
                "Throttle|"+(p[315]/255f).ToString("P0"),"Brake|"+(p[316]/255f).ToString("P0"),"Clutch|"+(p[317]/255f).ToString("P0"),"Handbrake|"+(p[318]/255f).ToString("P0"),"Steering|"+((sbyte)p[320]/127f).ToString("P0"),"Cylinders|"+BitConverter.ToInt32(p,228)});
            string[] rows=new string[12];
            for(int i=0;i<3;i++){
                rows[i]="Acceleration "+"XYZ"[i]+"|"+(V(20+i*4)/9.80665).ToString("0.00")+" g";
                rows[i+3]="Velocity "+"XYZ"[i]+"|"+V(32+i*4).ToString("0.00")+" m/s";
                rows[i+6]="Rotation "+"XYZ"[i]+"|"+V(44+i*4).ToString("0.00")+" rad/s";
                rows[i+9]=new[]{"Yaw","Pitch","Roll"}[i]+"|"+(V(56+i*4)*180/Math.PI).ToString("0.0")+"°";
            }
            Rows(1,"CHASSIS",rows);
            Rows(2,"SESSION",new[]{"Lap number|"+BitConverter.ToUInt16(p,312),"Position|"+p[314],"Best lap|"+V(296).ToString("0.000")+" s","Last lap|"+V(300).ToString("0.000")+" s","Current lap|"+V(304).ToString("0.000")+" s","Race time|"+V(308).ToString("0.0")+" s","Distance|"+V(292).ToString("0")+" m","World X|"+V(244).ToString("0.0"),"World Y|"+V(248).ToString("0.0"),"World Z|"+V(252).ToString("0.0"),"Class ID|"+BitConverter.ToInt32(p,216),"Packet time|"+BitConverter.ToUInt32(p,4)+" ms"});
        }
        void Run(){
            int[] n={a.fullF,a.fullR,a.push,a.loose,a.spin};
            int[] total={a.frames,a.frames,a.corners,a.corners,a.power};
            string[] title={"Front near full travel","Rear near full travel","Front slip bias","Rear slip bias","High rear slip under power"};
            for(int i=0;i<5;i++){
                int y=150+i*69;Box(24,y,1052,62,card);
                double ratio=n[i]/(double)Math.Max(1,total[i]);
                bool enough=a.frames>=600&&total[i]>=(i<2?600:i==4?150:180);
                double threshold=i<2?.03:i==4?.2:.15;
                double risk=i==2||i==3?ratio-n[5-i]/(double)Math.Max(1,total[i]):ratio;
                Color c=!enough?muted:risk>threshold?red:risk>threshold*.7?amber:lime;
                Txt(title[i],39,y+16,19,white);Txt(P(n[i],total[i]),357,y+12,24,c);
                Txt(n[i]+" / "+total[i]+" samples",545,y+17,17,muted);
                Txt(!enough?"COLLECTING":risk>threshold?"CHECK":risk>threshold*.7?"WATCH":"NORMAL",860,y+16,17,c);
            }
            Txt("Check above 3% near full travel, 15 points of corner slip imbalance or 20% high rear slip.",30,515,17,white);
            Txt("Compare repeat runs on pavement. Curbs, weather, driving inputs and drifting can trigger alerts.",30,549,16,muted);
        }
        protected override void OnPaint(PaintEventArgs e){
            g=e.Graphics;g.Clear(BackColor);
            float scale=Math.Min(ClientSize.Width/1100f,ClientSize.Height/780f);
            g.TranslateTransform((ClientSize.Width-1100*scale)/2,(ClientSize.Height-780*scale)/2);g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Txt("///  APEX     /     TELEMETRY",23,16,20,lime);
            string[] tabs={"1   Wheels","2   Dynamics","3   Run","4  Surface","5   Tune","6   Log",TopMost?"T   Pinned":"T   Pin"};
            for(int i=0;i<7;i++){Box(320+108*i,10,103,39,i==page?lime:card);Txt(tabs[i],327+108*i,19,14,i==page?BackColor:white);}
            ToolsBar();if(a.live==null){
                Txt(a.state.Text,25,75,21,white);
                Body();
                for(int i=0;i<4;i++){
                    int x=i%2==0?24:748,y=i<2?147:375;
                    Box(x,y,328,215,card);
                    Txt(new[]{"FRONT LEFT","FRONT RIGHT","REAR LEFT","REAR RIGHT"}[i],x+16,y+18,16,cyan);
                    Txt("Travel       — %",x+16,y+60,20,muted);
                    Txt("Tire temp   — °C",x+16,y+103,20,muted);
                    Txt("Slip            —",x+16,y+146,20,muted);
                }
                Txt("Waiting for the first driving sample. Leave the game menu and enter Free Roam.",25,612,20,white);
                Txt("Car Dash   /   127.0.0.1   /   UDP 5300",25,655,17,cyan);return;
            }
            string caption=demo?"SIMULATED   /   ROAD TEST":a.model;
            Txt(caption.Length>48?caption.Substring(0,46)+"…":caption,24,57,caption.Length>36?14:18,white);
            Txt((a.paused?"PAUSED":"LIVE")+"   /   "+a.id,24,86,14,a.paused?amber:cyan);
            Txt((V(256)*3.6).ToString("0")+" km/h",449,66,29,white);
            Txt("G "+a.live[319],635,66,29,white);
            Txt(V(16).ToString("0")+" rpm",758,66,29,white);
            Txt((a.live[315]/255f).ToString("P0")+" gas",963,80,15,muted);
            Box(24,118,1052,5,card);Box(24,118,1052*Clamp(V(16)/Math.Max(1,V(8))),5,Level(V(16)/Math.Max(1,V(8)),.88,.97));
            if(page==0){Body();for(int i=0;i<4;i++)Wheel(i);}
            if(page==1)Dynamics();
            if(page==2)Run();
            if(page==3){
                string[] names={"FRONT LEFT","FRONT RIGHT","REAR LEFT","REAR RIGHT"};
                for(int i=0;i<4;i++){
                    int x=24+i*266,j=i*4;
                    Box(x,147,254,295,card);Txt(names[i],x+13,164,18,cyan);
                    Txt("Rumble strip",x+13,211,15,muted);
                    bool kerb=BitConverter.ToInt32(a.live,116+j)!=0;
                    Txt(kerb?"CONTACT":"CLEAR",x+13,234,19,kerb?amber:white);
                    Txt("Puddle depth (raw)",x+13,278,15,muted);
                    Txt(V(132+j).ToString("0.000"),x+13,301,19,white);
                    Txt("Surface rumble (raw)",x+13,344,15,muted);
                    Txt(V(148+j).ToString("0.000"),x+13,367,19,white);
                }
                Txt("Driving line signal   "+(sbyte)a.live[321]+"      /      AI brake difference   "+(sbyte)a.live[322],24,468,18,white);
                Txt("Raw assist channels may stay at zero. Surface contact can explain short spikes in wheel slip.",24,515,17,muted);
            }
            Txt("NORMAL",24,604,14,lime);Txt("WATCH",111,604,14,amber);Txt("CHECK",186,604,14,red);
            Txt(page==0?"Travel 90 / 98.5%    •    Slip 0.8 / 1.1    •    Temp 100 / 115°C    •    Blue below 60°C":"Road-grip estimates only. Zero values may indicate unavailable session data.",275,602,16,muted);
            if(page==4)DrawTune();if(page==5)DrawLog();Footer();
        }
        public void Preview(){demo=true;
            FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(1100,780);
            using(Bitmap img=new Bitmap(1100,780)){
                for(page=0;page<6;page++){
                    using(Graphics gr=Graphics.FromImage(img))OnPaint(new PaintEventArgs(gr,new Rectangle(0,0,1100,780)));img.Save("preview"+page+".png");
                }
            }
        }
    }
    void TestScope(){
        byte[] p=new byte[324];p[0]=1;p[224]=1;p[315]=216;p[319]=4;
        Put(p,256,42);Put(p,8,8300);Put(p,16,6450);Put(p,20,7);
        for(int i=0;i<4;i++){
            Put(p,68+4*i,new[]{.99f,.53f,.78f,.36f}[i]);
            Put(p,196+4*i,F(p,68+4*i)*.12f);
            Put(p,268+4*i,205-i*8);Put(p,100+4*i,122+i);
            Put(p,180+4*i,1.22f-i*.24f);Put(p,164+4*i,.91f-i*.19f);
        }
        Reset();for(int i=0;i<610;i++)Read(p);
        File.WriteAllText(Path.Combine(folder,"Settings 1.txt"),"Front PSI=28\r\nRear PSI=29\r\nGear 1=");
        targets=LoadTargets();
        if(targets[0]!="28"||targets[1]!="29"||targets[3]!=null||step!=2)throw new Exception("Test failed");
        if(!current.ContainsKey("Front compression")||!current.ContainsKey("FL high combined slip")||events.Count<2||Proposed(18,"24","-0.5")!="23.5")throw new Exception("Findings test failed");
        SaveRun();
        if(!File.Exists(Path.ChangeExtension(run,"csv"))||!File.ReadAllText(run).Contains("Front compression"))throw new Exception("Run persistence failed");
        using(var view=new Scope(this))view.Preview();
        Reset();if(events.Count!=0||current.Count!=0)throw new Exception("Reset failed");
        Read(new byte[324]);if(!paused)throw new Exception("Pause failed");live=null;using(var view=new Scope(this))using(var img=new Bitmap(1100,780)){view.DrawToBitmap(img,new Rectangle(0,0,1100,780));img.Save("preview-waiting.png");}
    }
}






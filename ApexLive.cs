using System;
using System.Drawing;
using System.Windows.Forms;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;

 using System.IO;
 using System.Linq;
 using System.Collections.Generic;
 partial class Apex {
 string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ApexLive","Garage");
 string folder="",run="",lastAdvice="";
  
 string Stamp(){return DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff");}
 string DefaultSheet(){return "ROAD GRIP  /  suggested baseline only. Replace with actual values.\r\n"+id+"\r\nName / build: \r\nTires (psi) F/R: 28 / 28\r\nFinal drive: \r\nGear ratios: \r\nCamber: -1.7 / -1.2\r\nToe: 0 / 0\r\nCaster: 6\r\nAnti-roll bars: 24 / 28\r\nSprings: \r\nHeight: 20% / 20% of range\r\nRebound: 10 / 10\r\nBump: 6 / 6\r\nAero: 75% / 60% of range\r\nBrakes: 50% / 100%\r\nDiff front accel / decel if fitted: 25 / 10\r\nDiff rear accel / decel if fitted: 60 / 20\r\nAWD rear split: 68%\r\nNotes: ";}
 void Problem(Exception e){action.Text="Garage error: "+e.Message;}
 void SetupGarage(bool test){
 
 if(test)root=Path.Combine(Application.StartupPath,"test-"+Guid.NewGuid().ToString("N"));
 try{Directory.CreateDirectory(root);}catch(Exception e){Problem(e);}
 Button g=Btn("Garage",580,140,delegate{Garage();});g.Top=10;Button dash=Btn("Telemetry",428,140,delegate{OpenScope();});dash.Top=10;dash.BringToFront();g.BringToFront();
 
 }
 void SelectCar(string name){
 SaveRun();run="";folder="";Reset();id=name;model=Model(id);car.Text=name;
 folder=Path.Combine(root,name.Replace("     /     "," - "));targets=LoadTargets();LoadReports();ResumeReview();
 try{Directory.CreateDirectory(folder);
 if(!Directory.EnumerateFiles(folder,"Tune *.txt").Any())File.WriteAllText(Path.Combine(folder,"Tune "+Stamp()+" baseline.txt"),DefaultSheet());
 }catch(Exception e){Problem(e);}
 StartRun();
 }
 void StartRun(){route=new Route{label=model+"  /  "+id+"  /  "+DateTime.Now.ToString("HH:mm")};linkedBuild=folder==""?"":ReadBuild(folder);baseline=targets==null?"":String.Join("\r\n",fields.Select((key,i)=>key+"="+targets[i]));run=folder==""?"":Path.Combine(folder,"Test "+Stamp()+"-"+Guid.NewGuid().ToString("N").Substring(0,4)+".txt");lastAdvice="";SaveRun();}
 void SaveRun(){
 if(run=="")return;
 try{
 SaveTrack();FlushTrace();RecordProposal();string body=model+"\r\n"+id+"\r\nSaved targets: "+Path.GetFileName(Directory.GetFiles(folder,"Settings *.txt").OrderByDescending(x=>x).FirstOrDefault())+"\r\nLatest sheet at save: "+Path.GetFileName(Directory.GetFiles(folder,"Tune *.txt").OrderByDescending(x=>x).FirstOrDefault())+"\r\n"+"\r\n"+DateTime.Now.ToString("s")+"   /   "+(frames>=600?"TESTED":"Collecting")+"\r\n"+stats.Text.Replace("\n","\r\n")+"\r\n"+RunSummary()+ReportText()+FindingsReport()+"\r\n"+String.Join("\r\n",Compare())+"\r\n\r\nCalculator draft at start (unverified)\r\n"+linkedBuild;
 string tmp=run+".tmp";File.WriteAllText(tmp,body);
 if(File.Exists(run))File.Replace(tmp,run,null);else File.Move(tmp,run);
 if(frames>=600&&step!=0&&lastAdvice!=reason){
 File.WriteAllText(Path.Combine(folder,Path.GetFileName(run).Replace("Test ","Plan ")),body+"\r\nSuggested change only. Check against the current in-game setup.");lastAdvice=reason;}
 }catch(Exception e){Problem(e);}
 }
 void Garage(){
 SaveRun();
 try{using(Form w=new Form{Text="Apex  /  Garage and tune history",ClientSize=new Size(850,590),BackColor=BackColor,ForeColor=ForeColor,Font=Font,StartPosition=FormStartPosition.CenterParent,AutoScroll=true}){
 ComboBox cars=new ComboBox{Left=18,Top=18,Width=540,DropDownStyle=ComboBoxStyle.DropDownList};
 ListBox files=new ListBox{Left=18,Top=103,Width=310,Height=416,HorizontalScrollbar=true};
 TextBox sheet=new TextBox{Left=344,Top=103,Width=485,Height=416,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.FromArgb(32,38,49),ForeColor=Color.White};
 Label help=new Label{Left=18,Top=60,Width=805,Height=42,Text="Calculator draft updates automatically. Build files are snapshots. Select a Tune file to edit.\nTest files show samples and advice. Plans are suggestions."};
 Button save=new Button{Text="Save tune version",Left=344,Top=532,Width=195,Height=38,FlatStyle=FlatStyle.Flat,ForeColor=green};
 Button open=new Button{Text="Open files",Left=600,Top=14,Width=215,Height=34,FlatStyle=FlatStyle.Flat};
 Button refresh=new Button{Text="Refresh list",Left=18,Top=532,Width=160,Height=38,FlatStyle=FlatStyle.Flat};
 Button attach=new Button{Text="Attach screen",Left=565,Top=532,Width=210,Height=38,FlatStyle=FlatStyle.Flat};
 w.Controls.Add(attach);
 w.Controls.AddRange(new Control[]{cars,files,sheet,help,save,open,refresh});
 string dir="";bool dirty=false;
 Func<bool> discard=()=>!dirty||MessageBox.Show(w,"Discard unsaved edits?","Garage",MessageBoxButtons.YesNo)==DialogResult.Yes;
 int prev=-1;bool changing=false;
 sheet.TextChanged+=delegate{if(!sheet.ReadOnly)dirty=true;};
 files.SelectedIndexChanged+=delegate{
 if(changing||files.SelectedIndex<0)return;
 if(!discard()){changing=true;files.SelectedIndex=prev;changing=false;return;}
 prev=files.SelectedIndex;string file=files.Text;
 try{sheet.ReadOnly=!file.StartsWith("Tune ");save.Enabled=!sheet.ReadOnly;sheet.Text=file.EndsWith(".png")?"Double-click the file to open the saved tuning screen.":ReadGarageFile(Path.Combine(dir,file));dirty=false;}catch(Exception ex){MessageBox.Show(ex.Message);}
 };
 Action reload=delegate{
 files.Items.Clear();prev=-1;save.Enabled=false;sheet.ReadOnly=true;sheet.Clear();
 if(dir=="")return;
 foreach(string file in Directory.GetFiles(dir).Where(x=>x.EndsWith(".txt")||x.EndsWith(".png")).OrderByDescending(x=>Path.GetFileName(x).StartsWith("Tune ")).ThenByDescending(x=>x))files.Items.Add(Path.GetFileName(file));
 if(files.Items.Count>0)files.SelectedIndex=0;
 };
 cars.SelectedIndexChanged+=delegate{if(changing)return;if(!discard()){changing=true;cars.SelectedItem=Path.GetFileName(dir);changing=false;return;}dirty=false;dir=Path.Combine(root,(string)cars.SelectedItem);reload();};
 attach.Click+=delegate{
 if(dir==""||!discard())return;
 using(OpenFileDialog dlg=new OpenFileDialog{Filter="Screenshots|*.png;*.jpg;*.jpeg",Multiselect=true}){
 if(dlg.ShowDialog(w)!=DialogResult.OK)return;
 try{foreach(string path in dlg.FileNames)using(Image img=Image.FromFile(path))img.Save(Path.Combine(dir,"Screen "+Stamp()+"-"+Guid.NewGuid().ToString("N").Substring(0,4)+".png"),System.Drawing.Imaging.ImageFormat.Png);
 dirty=false;reload();}catch(Exception ex){MessageBox.Show(ex.Message);}
 }};
 refresh.Click+=delegate{if(discard()){dirty=false;reload();}};
 open.Click+=delegate{Process.Start(dir==""?root:dir);};
 files.DoubleClick+=delegate{if(files.Text.EndsWith(".png"))Process.Start(Path.Combine(dir,files.Text));};
 save.Click+=delegate{try{File.WriteAllText(Path.Combine(dir,"Tune "+Stamp()+".txt"),sheet.Text);dirty=false;reload();}catch(Exception ex){MessageBox.Show(ex.Message);}};
 w.FormClosing+=delegate(object s,FormClosingEventArgs e){e.Cancel=!discard();};
 cars.FormattingEnabled=true;cars.Format+=delegate(object src,ListControlConvertEventArgs ev){string key=Convert.ToString(ev.ListItem);ev.Value=Model(key)+"   /   "+key;};foreach(string d in Directory.GetDirectories(root).OrderByDescending(x=>Directory.GetLastWriteTime(x)))cars.Items.Add(Path.GetFileName(d));
 if(cars.Items.Count>0)cars.SelectedIndex=Math.Max(0,cars.Items.IndexOf(Path.GetFileName(folder)));
 else help.Text="No cars recorded yet. Enable Data Out, drive in FH6, then reopen Garage.";
 w.ShowDialog(scope);
 }}catch(Exception ex){Problem(ex);}
 }
}

partial class Apex:Form {
 UdpClient udp; Timer tick=new Timer();
 Label state,car,data,stats,advice,action;
 
 Color green=Color.FromArgb(195,253,83);
 Label Line(string s,int y,int size,int h,Color c){
 Label l=new Label{Text=s,Location=new Point(24,y),Size=new Size(694,h),Font=new Font("Segoe UI",size,FontStyle.Bold),ForeColor=c};Controls.Add(l);return l;}
 Button Btn(string s,int x,int w,EventHandler click){
 Button b=new Button{Text=s,Location=new Point(x,482),Size=new Size(w,42),FlatStyle=FlatStyle.Flat,ForeColor=green};b.Click+=click;Controls.Add(b);return b;}
 int frames,corners,push,loose,fullF,fullR,power,spin,step;
 string id="",reason=""; DateTime last;
 Apex(bool test){
 Text="Apex Live  /  FH6";Font=new Font("Segoe UI",10);ClientSize=new Size(744,655);BackColor=Color.FromArgb(19,22,30);ForeColor=Color.White;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
 Line("///  APEX LIVE     /     FH6     +     ROAD GRIP",18,12,30,green).Width=390;
 state=Line("Waiting for Car Dash  ·  127.0.0.1  /  UDP 5300",55,16,40,Color.White);
 Line("Settings > HUD & Gameplay > Data Out ON    /    IP 127.0.0.1    /    Port 5300\nChoose Car Dash if available. Drive on pavement, then open Custom Tuning.",103,10,54,Color.LightSteelBlue);
 car=Line("No car yet",165,12,30,green);data=Line("— km/h      — RPM      — throttle",202,17,45,Color.White);
 stats=Line("",254,11,65,Color.LightSteelBlue);
 Line("NEXT TEST    /    ONE CHANGE PER RUN",326,10,28,green);
 advice=Line("",358,13,80,Color.White);
 Line("Apply the suggested clicks in Custom Tuning, then reset the run.",439,10,38,Color.LightSteelBlue);
 Btn("Reset run",24,293,delegate{Reset();});
 
 Btn("Always on top: off",496,218,delegate(object s,EventArgs e){TopMost=!TopMost;((Button)s).Text="Always on top: "+(TopMost?"on":"off");});
 action=Line("",540,10,70,Color.LightSteelBlue);
 state.TextChanged+=delegate{Text="Apex Live  /  "+state.Text;};SetupGarage(test);Line("Garage   /   Runs save automatically. Edit a tune or attach your tuning screenshots.",612,10,38,green);Reset();if(test)return;
 try{udp=new UdpClient(new IPEndPoint(IPAddress.Loopback,5300));}catch(SocketException){state.Text="Port 5300 unavailable. Close other listeners and restart.";return;}
 tick.Interval=50;tick.Tick+=delegate{Poll();if(scope!=null&&!scope.IsDisposed){scope.UpdateEditor();scope.Invalidate();}};tick.Start();
 }
 void Reset(){SaveRun();finished=false;evidence=new Evidence();EndGrip();incidents.Clear();ClearFindings();frames=corners=push=loose=fullF=fullR=power=spin=0;action.Text="Read-only telemetry. Verify each change on the same road.\nUse Reset run after each change. The app cannot see which slider is selected.";Recommend();StartRun();}
 protected override void OnFormClosing(FormClosingEventArgs e){SaveRun();if(udp!=null)udp.Close();base.OnFormClosing(e);}
 void Poll(){
 try{IPEndPoint ep=null;for(int n=0;n<100&&udp.Available>0;n++)Read(udp.Receive(ref ep));}
 catch(SocketException){state.Text="UDP error. Restart Apex Live.";}
 if(last!=default(DateTime)&&(DateTime.UtcNow-last).TotalSeconds>2){route.split=true;EndGrip();paused=true;state.Text="Feed paused   /   last readings retained";}
 }
 static float F(byte[] p,int i){return BitConverter.ToSingle(p,i);}
 static double Pair(byte[] p,int i){return (Math.Abs(F(p,i))+Math.Abs(F(p,i+4)))*.5;}
 void Read(byte[] p){
 paused=true;last=DateTime.UtcNow;
 if(p.Length!=324){state.Text="Unexpected packet size "+p.Length+"  /  select Car Dash";return;}
 if(BitConverter.ToInt32(p,0)!=1){if(!route.split)SaveTrack();route.split=true;EndGrip();state.Text="Connected   /   menu or paused";return;}
 int drive=BitConverter.ToInt32(p,224);
 double v=F(p,256)*3.6;
 if(drive<0||drive>2||!(v>=0&&v<1500))return;
 string name="CAR #"+BitConverter.ToInt32(p,212)+"     /     PI "+BitConverter.ToInt32(p,220)+"     /     "+new[]{"FWD","RWD","AWD"}[drive];
 if(id!=name){SelectCar(name);}live=p;paused=false;
 state.Text="LIVE    /    Car Dash   ·   UDP 5300";
 data.Text=String.Format("{0:0} km/h      {1:0} RPM      {2:0}% throttle",v,F(p,16),p[315]*100/255);
 if(finished){EndGrip();return;} if(v<35){EndGrip();SampleTrack(p,v);return;} bool clean=ReadGrip(p,drive);SampleTrack(p,v);
 frames++;
 if(clean&&Math.Max(F(p,68),F(p,72))>.985)fullF++;
 if(clean&&Math.Max(F(p,76),F(p,80))>.985)fullR++;
 double f=Pair(p,164),r=Pair(p,172);
 if(clean&&Math.Abs(F(p,20))>4&&p[316]<30){
 corners++;if(f>.8&&f>1.3*r)push++;if(r>.8&&r>1.3*f)loose++;}
 if(clean&&drive!=0&&p[315]>190&&p[316]<10){power++;if(Pair(p,92)>1.1)spin++;}Collect(p,drive,clean);
 Recommend();
 }
 static string P(int n,int total){return total==0?"—":(100.0*n/total).ToString("0.0")+"%";}
 void Recommend(){
 stats.Text=String.Format("{0} moving samples   /   {1} corner samples   /   {2} high-power samples\nFront slip bias {3}    Rear {4}    Near full travel F/R {5} / {6}",frames,corners,power,P(push,corners),P(loose,corners),P(fullF,frames),P(fullR,frames));
 step=0;reason="Drive above 35 km/h for 600 samples. Include several corners and hard exits.";
 if(frames>=600){
 if(Math.Max(fullF,fullR)>.03*frames){step=2;reason="Frequent full compression. Springs > "+(fullF>=fullR?"front":"rear")+" ride height";}
 else if(power>=150&&spin>.2*power){step=-3;reason="High rear slip under power ("+P(spin,power)+"). Differential > rear acceleration";}
 else if(corners>=180&&Math.Abs(push-loose)>.15*corners){step=-5;reason=(push>loose?"Possible understeer. Anti-roll bars > front":"Possible oversteer. Anti-roll bars > rear");}
 else reason=corners<180?"Collect more loaded corners. Avoid heavy braking through the turn.":"No consistent imbalance detected. Keep this setup and compare lap times.";}
 advice.Text=reason+(step==0?"":"\nTry "+Math.Abs(step)+(step>0?" clicks RIGHT":" clicks LEFT")+" and retest on the same road.");
 if(frames>0&&frames%300==0)SaveRun();
 }
 static void Put(byte[] p,int i,float x){BitConverter.GetBytes(x).CopyTo(p,i);}
 [STAThread] static void Main(string[] args){
 Application.EnableVisualStyles();
 if(args.Length==0){using(var controller=new Apex(false)){controller.scope=new Scope(controller);Application.Run(controller.scope);controller.tick.Stop();controller.SaveRun();if(controller.udp!=null)controller.udp.Close();}return;}
 using(Apex a=new Apex(true))
 using(UdpClient receiver=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
 using(UdpClient sender=new UdpClient()){
 receiver.Client.ReceiveTimeout=1000;
 a.udp=receiver;
 for(int k=0;k<5;k++){
 a.Reset();byte[] p=new byte[324];p[0]=1;p[224]=1;Put(p,256,30);Put(p,20,6);
 if(k<2){Put(p,164+k*8,1);Put(p,168+k*8,1);}
 if(k==2){p[315]=255;Put(p,92,2);Put(p,96,2);}
 if(k==3)Put(p,68,1);
 sender.Send(p,p.Length,(IPEndPoint)receiver.Client.LocalEndPoint);
 IPEndPoint remote=null;byte[] input=receiver.Receive(ref remote);
 for(int i=0;i<610;i++){BitConverter.GetBytes(i*16).CopyTo(input,4);a.Read(input);}
 Console.WriteLine(a.advice.Text);
 if(a.step!=new[]{-5,-5,-3,2,0}[k])Environment.Exit(1);
 p[212]=1;a.Read(p);if(a.frames!=1)Environment.Exit(2);
 }
 a.SaveRun();if(Directory.GetDirectories(a.root).Length!=2||Directory.GetFiles(a.root,"Tune *.txt",SearchOption.AllDirectories).Length!=2||Directory.GetFiles(a.root,"Plan *.txt",SearchOption.AllDirectories).Length<4||Directory.GetFiles(a.root,"Test *.txt",SearchOption.AllDirectories).Count(f=>File.ReadAllText(f).Contains("TESTED"))<5)Environment.Exit(3);a.TestScope();a.TestLink();a.TestAuto();a.TestGrip();a.TestChecks();a.TestEvidence();a.TestTrack();a.TestLogbook();a.TestReports();Console.WriteLine("Passed");
 }
 }
}


















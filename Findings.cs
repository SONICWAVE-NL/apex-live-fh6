using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
using System.Collections.Generic;

partial class Apex {
    class Finding {
        public string Name, Evidence, Action;
        public int Field;
    }
    readonly Dictionary<string,Finding> current = new Dictionary<string,Finding>();
    readonly List<string> events = new List<string>();
    int[] hot=new int[4], sliding=new int[4], bottom=new int[4];
    int braking,lockup,frontPower,frontSpin;
    string baseline="";
    int logVersion;
    void ClearFindings(){
        trace.Clear();current.Clear(); events.Clear(); logVersion++;
        hot=new int[4]; sliding=new int[4]; bottom=new int[4];
        braking=lockup=frontPower=frontSpin=0;
    }
    readonly System.Text.StringBuilder trace=new System.Text.StringBuilder();
    void FlushTrace(){
        if(trace.Length==0||run=="")return;
        string path=Path.ChangeExtension(run,"csv");
        if(!File.Exists(path))File.WriteAllText(path,"packet_ms,kmh,rpm,gear,throttle,brake,steer,lateral_ms2,travel_fl,travel_fr,travel_rl,travel_rr,slip_fl,slip_fr,slip_rl,slip_rr,tempC_fl,tempC_fr,tempC_rl,tempC_rr,slipAngleFL,slipAngleFR,slipAngleRL,slipAngleRR,ratioFL,ratioFR,ratioRL,ratioRR,yawRate,grip\r\n");
        File.AppendAllText(path,trace.ToString());trace.Clear();
    }
    void Collect(byte[] p,int drive,bool clean){
        if(frames%6==0){evidence.Live(p);
            trace.AppendFormat(CultureInfo.InvariantCulture,"{0},{1:F1},{2:F0},{3},{4},{5},{6},{7:F2}",BitConverter.ToUInt32(p,4),F(p,256)*3.6,F(p,16),p[319],p[315],p[316],(sbyte)p[320],F(p,20));
            foreach(int start in new[]{68,180,268})for(int i=0;i<4;i++){
                double v=F(p,start+i*4);trace.AppendFormat(CultureInfo.InvariantCulture,",{0:F3}",start==268?(v-32)/1.8:v);
            }
            foreach(int k in new[]{164,168,172,176,84,88,92,96,48})trace.AppendFormat(inv,",{0:F3}",F(p,k));trace.Append(",").AppendLine(grip);
        }
        for(int i=0;i<4;i++){
            int j=i*4;
            if(F(p,268+j)>=239)hot[i]++;
            if(Math.Abs(F(p,180+j))>=1.1)sliding[i]++;
            if(F(p,68+j)>.985)bottom[i]++;
        }
        if(clean&&p[316]>150&&p[318]==0){
            braking++;
            for(int i=0;i<4;i++)if(Math.Abs(F(p,100+4*i))<2){lockup++;break;}
        }
        if(clean&&drive!=1&&p[315]>190&&p[316]<10){
            frontPower++;if(Pair(p,84)>1.1)frontSpin++;
        }
        if(frames%30==0)Evaluate();
    }
    void Track(string name,bool active,int field,string change,int hits,int samples){
        string proof=P(hits,samples)+"  ("+hits+"/"+samples+")";
        Finding item;
        if(current.TryGetValue(name,out item)){
            item.Evidence=proof;
            if(active)return;
            current.Remove(name);
        }else{
            if(!active)return;
            current[name]=new Finding{Name=name,Field=field,Action=change,Evidence=proof};
        }
        string line=DateTime.Now.ToString("HH:mm:ss")+"   "+(active?"CHECK   ":"CLEARED   ")+name+"   "+proof+"   "+(active?fields[field]+"   "+change:"Below run threshold");
        events.Add(line);
        if(events.Count>500)events.RemoveAt(0);
        if(run!="")try{File.AppendAllText(Path.Combine(folder,Path.GetFileName(run).Replace("Test ","Log ")),line+Environment.NewLine);}
        catch(Exception ex){Problem(ex);}
    }
    void Evaluate(){
        if(frames<600)return;
        Track("Front compression",fullF>.03*frames,22,"+2 clicks",fullF,frames);
        Track("Rear compression",fullR>.03*frames,23,"+2 clicks",fullR,frames);
        Track("Possible understeer",corners>=180&&push-loose>.15*corners,18,"-0.5",push,corners);
        Track("Possible oversteer",corners>=180&&loose-push>.15*corners,19,"-0.5",loose,corners);
        Track("Rear slip on power",power>=150&&spin>.2*power,34,"-3 points",spin,power);
        Track("Front slip on power",frontPower>=150&&frontSpin>.2*frontPower,32,"-3 points",frontSpin,frontPower);
        Track("Possible wheel lock",braking>=90&&lockup>.10*braking,31,"-3 points",lockup,braking);
        for(int i=0;i<4;i++){
            string wheel=new[]{"FL","FR","RL","RR"}[i];
            Track(wheel+" hot (115°C+)",hot[i]>.15*frames,i/2,"Check heat",hot[i],frames);
            Track(wheel+" high combined slip",sliding[i]>.2*frames,i/2,"Check grip",sliding[i],frames);
        }
    }
    string Suggestion(int index){
        return String.Join(" / ",current.Values.Where(x=>x.Field==index).Select(x=>x.Action).Distinct());
    }
    static string Proposed(int i,string value,string change){
        double n;
        if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out n))return "";
        if(change=="-0.5")n=Math.Max(1,n-.5);
        else if(change=="-3 points")n=Math.Max(0,n-3);
        else return "";
        return n.ToString("0.##",CultureInfo.InvariantCulture);
    }
    string FindingsReport(){
        string text="\r\n\r\nRUN FINDINGS   /   road grip, manual review\r\n";
        if(current.Count==0)text+=frames<600?"Collecting samples\r\n":"No active flags\r\n";
        foreach(var f in current.Values){
            string v=targets[f.Field],next=Proposed(f.Field,v,f.Action);
            text+=f.Name+"  "+f.Evidence+"  "+fields[f.Field]+"  "+(v??"unknown")+"  "+f.Action+(next==""?"":"  -> "+next)+"\r\n";
        }
        for(int i=0;i<4;i++)text+=new[]{"FL","FR","RL","RR"}[i]+"   High travel "+P(bottom[i],frames)+"   Hot "+P(hot[i],frames)+"   High slip "+P(sliding[i],frames)+"\r\n";
        return text+"\r\nGrip events\r\n"+EpisodeReport()+"\r\nSettings entered at run start\r\n"+baseline;
    }
    partial class Scope {
        int offset,seen=-1;
        void Scroll(int amount){
            offset=Math.Max(0,Math.Min(Math.Max(0,a.events.Count-10),offset+amount));Invalidate();
        }
        void DrawTune(){
            Txt("SAVED VALUES   /   proposed tests in amber",24,135,16,cyan);
            Box(710,131,175,34,lime);Txt("S    Edit settings",722,137,15,BackColor);
            Box(896,131,180,34,card);Txt("Open saved runs",912,137,15,white);
            for(int i=0;i<fields.Length;i++){
                int x=24+(i/13)*354,y=175+(i%13)*30;
                string delta=a.Suggestion(i),v=a.targets[i],n=Proposed(i,v,delta);
                if(delta.StartsWith("Check"))delta="Inspect tire";
                Box(x,y,346,28,delta==""?card:Color.FromArgb(66,48,29));
                Txt(fields[i],x+6,y+4,14,muted);
                Txt(v??"—",x+154,y+4,14,white);
                Txt(n!=""?"→ "+n:delta,x+232,y+4,14,amber);
            }
            Txt("Use your installed parts and units. Blank means unknown. Review one change at a time in FH6.",24,571,15,muted);
        }
        void DrawLog(){
            if(seen!=a.logVersion){offset=0;seen=a.logVersion;}
            Txt(a.current.Count+" ACTIVE    /    "+a.events.Count+" RECENT EVENTS",24,141,18,amber);
            Txt("Wheel to scroll    •    Newest first",475,144,14,muted);
            Box(896,131,180,34,card);Txt("Open saved runs",912,137,15,white);
            if(a.events.Count==0)Txt("No alerts yet. Collect 600 moving samples above 35 km/h.",24,209,18,white);
            for(int i=0;i<10&&i+offset<a.events.Count;i++){
                string line=a.events[a.events.Count-1-offset-i];int y=179+i*38;
                Box(24,y,1052,35,card);Txt(line,35,y+6,16,line.Contains("CLEARED")?lime:amber);
            }
            Txt("Run thresholds   •   Travel >3%   /   Heat >15%   /   Slip >20%   /   Lock >10% of braking   /   Corner bias >15 pts",24,566,15,muted);
        }
        void Footer(){
            Box(24,636,1052,75,card);
            Box(24,636,5,75,a.current.Count>0?amber:cyan);
            Txt("6   LOG",41,645,15,cyan);
            Txt(a.current.Count+" active",41,675,15,white);
            if(!a.paused&&!a.finished&&a.live!=null&&a.grip!="Waiting for motion"){Txt(a.grip,160,642,19,a.active!=""?amber:a.grip=="Stable"?lime:cyan);Txt(a.events.Count==0?"Monitoring grip   /   5 Tune for recommendations":a.events.Last(),160,676,14,muted);}else if(a.events.Count==0){
                Txt(a.frames<600?"Collecting road data   •   "+a.frames+" / 600 moving samples above 35 km/h":"No issues above the current thresholds.",160,646,17,white);
                Txt("Click here for the issue history. Press 5 for tuning settings.",160,676,15,muted);
            }else for(int i=0;i<2&&i<a.events.Count;i++){
                string line=a.events[a.events.Count-i-1];
                Txt(line,160,646+i*29,15,line.Contains("CLEARED")?lime:amber);
            }
        }
    }
}




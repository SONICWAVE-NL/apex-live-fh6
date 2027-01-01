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
    readonly List<Entry> events = new List<Entry>();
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
        AddEntry(Pattern(name,proof,!active));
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
        string text="\r\n\r\nWhat happened during the run\r\n";
        if(current.Count==0)text+=frames<600?"Collecting samples\r\n":"No recurring issues above the warning thresholds\r\n";
        foreach(var f in current.Values){
            text+=Plain(f.Name)+"   "+Frequency(f.Name,f.Evidence)+"\r\n"+Tip(f.Name)+"\r\n\r\n";
        }
        for(int i=0;i<4;i++)text+=wheelNames[i]+"   High travel "+P(bottom[i],frames)+"   Hot "+P(hot[i],frames)+"   High slip "+P(sliding[i],frames)+"\r\n";
        return text+"\r\nGrip events\r\n"+EpisodeReport()+"\r\nSettings entered at run start\r\n"+baseline;
    }
    partial class Scope {
        int offset,seen=-1;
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
    }
}


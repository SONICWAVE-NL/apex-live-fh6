using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class Apex {
    class Episode {
        public string title;
        public int field,count,abrupt;
        public double seconds;
    }
    readonly Dictionary<string,Episode> incidents=new Dictionary<string,Episode>();
    string grip="Waiting for motion",candidate="",active="";
    double timeOn,quiet,sinceInput,liftTime,coastTime,priorSteer,priorGas,priorBrake;
    uint packetTime;
    bool previous,roughStart;
    public bool driftMode;
    bool[] locks=new bool[37];
    void EndGrip(){
        previous=false;candidate=active="";quiet=timeOn=0;grip="Waiting for motion";
        sinceInput=liftTime=coastTime=0;
    }
    void Notice(string line){
        string msg=DateTime.Now.ToString("HH:mm:ss")+"   "+line;
        events.Add(msg);if(events.Count>500)events.RemoveAt(0);
        if(run!="")try{File.AppendAllText(Path.Combine(folder,Path.GetFileName(run).Replace("Test ","Log ")),msg+Environment.NewLine);}
        catch(Exception ex){Problem(ex);}
    }
    static int GripField(string name,int drive){
        if(name=="Rear wheelspin"||name=="Power oversteer")return drive==0?19:34;
        if(name=="Front wheelspin"||name=="Power understeer")return drive==1?18:32;
        if(name=="Brake lock")return 31;
        if(name.Contains("understeer"))return 18;
        if(name.Contains("oversteer"))return 19;
        return -1;
    }
    bool ReadGrip(byte[] p,int drive){
        uint t=BitConverter.ToUInt32(p,4);
        double dt=previous?unchecked(t-packetTime):0;
        if(dt>250){EndGrip();dt=0;}
        double steer=(sbyte)p[320]/127.0,gas=p[315]/255.0,brake=p[316]/255.0;
        if(previous&&dt>0){
            if(gas-priorGas>.24||brake-priorBrake>.28||Math.Abs(steer-priorSteer)>.30)sinceInput=400;
            if(priorGas-gas>.17)liftTime=650;
        }
        packetTime=t;previous=true;priorSteer=steer;priorBrake=brake;priorGas=gas;
        sinceInput=Math.Max(0,sinceInput-dt);liftTime=Math.Max(0,liftTime-dt);
        double f=Pair(p,164),r=Pair(p,172),sf=Pair(p,84),sr=Pair(p,92);
        double lateral=Math.Abs(F(p,20)),yaw=Math.Abs(F(p,48));
        bool corner=lateral>3.5||Math.Abs(steer)>.18&&yaw>.1;
        bool airborne=true,kerb=false,wheelLock=false;
        for(int i=0;i<4;i++){
            int j=i*4;
            airborne&=F(p,68+j)<.006;
            kerb|=BitConverter.ToInt32(p,116+j)!=0||F(p,132+j)>.12;
            wheelLock|=Math.Abs(F(p,100+j))<2;
        }
        // Require motion across a crest as well as unloaded suspension.
        airborne&=Math.Abs(F(p,36))>1.5||Math.Abs(F(p,24))>6;
        string state="",phase="";
        if(airborne||kerb||p[318]>30){
            coastTime=220;candidate=active="";timeOn=quiet=0;
            grip=airborne?"Unloaded suspension":kerb?"Kerb or water":"Handbrake";
            return false;
        }
        coastTime=Math.Max(0,coastTime-dt);
        if(coastTime>0){grip="Settling";return false;}
        if(brake>.55&&wheelLock)state="Brake lock";
        else if(f>.9&&r>.9&&Math.Max(f,r)<1.32*Math.Min(f,r))state="Four-wheel slide";
        else if(r>.85&&r>f*1.22&&(corner||yaw>.25)){
            state=gas>.6&&drive!=0?"Power oversteer":liftTime>0?"Lift oversteer":"Rear oversteer";
        }else if(f>.85&&f>r*1.22&&corner){
            state=brake>.2?"Brake understeer":gas>.65&&drive!=1?"Power understeer":"Front understeer";
        }else if(gas>.55&&brake<.1&&Math.Max(sf,sr)>.95){
            if(drive!=0&&sr>.95&&(drive==1||sr>=sf))state="Rear wheelspin";
            else if(drive!=1&&sf>.95)state="Front wheelspin";
        }
        if(state==""&&Math.Max(Pair(p,180),Pair(p,188))>1.18)state="Grip loss";
        if(state==""){
            timeOn=0;candidate="";quiet+=dt;
            if(quiet>=350)active="";
            grip=Math.Max(f,r)>.7?"Near grip limit":"Stable";
            return true;
        }
        if(state!=candidate){
            candidate=state;timeOn=0;roughStart=sinceInput>0;
        }
        timeOn+=dt;
        phase=brake>.15||liftTime>0?"entry":corner?(gas>.60?"exit":"mid-corner"):"straight";
        if(timeOn<150){grip="Near limit  /  "+state;return false;}
        quiet=0;
        if(driftMode&&state.Contains("oversteer")&&timeOn>=750)state="Sustained drift";
        if(active!=state){
            active=state;
            string label=state+" · "+phase;
            Episode record;
            if(!incidents.TryGetValue(label,out record)){
                record=new Episode{title=label,field=GripField(state,drive)};
                incidents.Add(label,record);
            }
            record.count++;
            if(roughStart)record.abrupt++;
            record.seconds+=Math.Max(0,timeOn-dt)/1000;
            Notice(label+"   "+(F(p,256)*3.6).ToString("0")+" km/h   "+(roughStart?"Abrupt input nearby":"Sustained slip"));
            activeLabel=label;
        }
        incidents[activeLabel].seconds+=dt/1000;
        grip=activeLabel;
        return !roughStart&&!driftMode&&state!="Four-wheel slide";
    }
    string activeLabel="";
    class Card {
        public Card(){} public string title,why,setting,from,to,change,reason;
        public int field,priority;
    }
    static string Explain(int i){
        switch(i){
            case 18:return "Soften the front bar slightly. Check whether the car holds a tighter line at the same entry speed.";
            case 19:return "Soften the rear bar slightly. Check whether the rear stays settled as you turn.";
            case 32:case 34:return "Lower this value and accelerate smoothly through the same turn. Check whether the car stays on your line.";
            case 31:return "Try less brake pressure. Retest the same braking zone with the same assists.";
            case 22:case 23:return "Allow more suspension travel. Check for full compression on the same bumps.";
            default:return "Check the tire temperature and driving line. Slip alone cannot establish a pressure change.";
        }
    }
    string EpisodeReport(){
        return String.Join("\r\n",incidents.Values.OrderByDescending(x=>x.seconds).Select(x=>x.title+"   "+x.count+" events, "+x.seconds.ToString("0.0")+" s, "+x.abrupt+" close to abrupt input"));
    }
    void TestGrip(){
        Reset();byte[] p=new byte[324];p[0]=1;p[224]=1;Put(p,256,30);Put(p,20,6);Put(p,172,1.3f);Put(p,176,1.3f);p[315]=204;
        for(int i=0;i<100;i++){
            BitConverter.GetBytes(i*20).CopyTo(p,4);
            bool slide=i<16||i>=60&&i<80;
            Put(p,172,slide?1.3f:0);Put(p,176,slide?1.3f:0);Read(p);
        }
        if(incidents.Count!=1||incidents.Values.First().count!=2||incidents.Values.First().field!=34)throw new Exception("Slide detection");
        frames=600;var plan=Generate();if(plan.changes!=1||plan.cards[0].field!=34)throw new Exception("Repeat slide");
        locks[34]=true;if(Generate().changes!=0)throw new Exception("Locked field");
        locks[34]=false;Reset();
        Put(p,20,0);Put(p,92,1.2f);Put(p,96,1.2f);
        for(int i=0;i<30;i++){BitConverter.GetBytes(i*20).CopyTo(p,4);Read(p);}
        if(!grip.StartsWith("Rear wheelspin"))throw new Exception("Wheelspin detection");
        Reset();
        for(int i=0;i<40;i++){BitConverter.GetBytes(i*20).CopyTo(p,4);p[116]=(byte)(i<35?1:0);Read(p);}
        if(incidents.Count!=0)throw new Exception("Kerb filter");
        Reset();p[116]=0;Put(p,164,1.1f);Put(p,168,1.1f);Put(p,172,1.1f);Put(p,176,1.1f);
        for(int i=0;i<30;i++){BitConverter.GetBytes(i*20).CopyTo(p,4);Read(p);}
        if(!grip.StartsWith("Four-wheel"))throw new Exception("Four wheel slide");
    }
}



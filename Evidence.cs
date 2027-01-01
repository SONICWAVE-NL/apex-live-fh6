using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class Apex {
    class Pull {
        public int samples,hits,passes,attempts;
        public uint last;
        public bool counted;
        public double low=9999,high;
        public void Add(uint ms,double speed,bool spinBoth){
            if(samples==0||unchecked(ms-last)>1200){counted=false;attempts++;}
            last=ms;samples++;
            if(!spinBoth)return;
            hits++;low=Math.Min(low,speed);high=Math.Max(high,speed);
            if(!counted){passes++;counted=true;}
        }
    }
    class Evidence {
        public Pull[] gears=Enumerable.Range(0,11).Select(x=>new Pull()).ToArray();
        public void Add(uint ms,int gear,double speed,double gas,double brake,double steer,double lateral,double yaw,double rl,double rr,double tl,double tr){
            if(gear<1||gear>10||gas<=190||brake>=10||Math.Abs(steer)>15||Math.Abs(lateral)>2||Math.Abs(yaw)>.10||tl>=115||tr>=115)return;
            gears[gear].Add(ms,speed,rl>1.1&&rr>1.1);
        }
        public void Live(byte[] p){
            if(p[318]>0||BitConverter.ToInt32(p,124)!=0||BitConverter.ToInt32(p,128)!=0||F(p,140)>.12||F(p,144)>.12)return;
            Add(BitConverter.ToUInt32(p,4),p[319],F(p,256)*3.6,p[315],p[316],(sbyte)p[320],F(p,20),F(p,48),F(p,92),F(p,96),(F(p,276)-32)/1.8,(F(p,280)-32)/1.8);
        }
        public void ReadCsv(string path){
            if(!File.Exists(path))return;
            foreach(string row in File.ReadLines(path).Skip(1)){
                string[] c=row.Split(',');
                if(c.Length<30)continue;
                uint t;int gear;
                if(!uint.TryParse(c[0],out t)||!int.TryParse(c[3],out gear))continue;
                try{
                    Func<int,double> n=k=>double.Parse(c[k],inv);
                    Add(t,gear,n(1),n(4),n(5),n(6),n(7),n(28),n(26),n(27),n(18),n(19));
                }catch(FormatException){}catch(OverflowException){}
            }
        }
    }
    Evidence evidence=new Evidence();
    static bool IsGear(int i){return i>=3&&i<=12;}
    Card GearTrial(Evidence e){
        if(!id.EndsWith("RWD")||driftMode)return null;
        for(int gear=1;gear<=10;gear++){
            Pull p=e.gears[gear];int i=gear+2;
            if(locks[i]||p.passes<2||p.hits<3||p.samples<5||p.hits<.35*p.samples)continue;
            double old,lower;
            if(!double.TryParse(targets[i],System.Globalization.NumberStyles.Float,inv,out old)||old<=.1)continue;
            double fractionSpinning=(double)p.hits/p.samples;
            double trial=Math.Round(old*(1-.03*fractionSpinning),2);
            if(trial>=old||trial<.1)continue;
            if(i<12&&double.TryParse(targets[i+1],System.Globalization.NumberStyles.Float,inv,out lower)&&trial<=lower)continue;
            if(comparison!=null&&comparison.chosen.Contains(i))continue;
            return new Card{field=i,setting=fields[i],from=targets[i],to=trial.ToString("0.00",inv),
                title="Both rear tires spun in gear "+gear,change="trial",priority=9,
                why=p.hits+" of "+p.samples+" sampled readings across "+p.passes+" separate bursts, "+p.low.ToString("0")+"–"+p.high.ToString("0")+" km/h.",
                reason="A taller gear reduces wheel torque at the same engine torque. Repeat three straight pulls in gear "+gear+". Keep it only if spin drops without hurting acceleration."};
        }
        return null;
    }
    void RefreshOldReview(){
        if(review==null||review.source==null||Path.GetFileName(review.source)!=review.source||review.cards.Any(c=>!String.IsNullOrEmpty(c.to)))return;
        try{
            var old=new Evidence();old.ReadCsv(Path.Combine(folder,Path.ChangeExtension(review.source,".csv")));
            var card=GearTrial(old);if(card==null)return;
            review.cards.Insert(0,card);
            Pull p=old.gears[card.field-2];
            review.before[card.field.ToString()]=100.0*p.hits/p.samples;
        }catch(IOException ex){Problem(ex);}
    }
    void TestEvidence(){
        string oldID=id; id="CAR #1 - PI 900 - RWD";
        var v=new string[37];v[6]="1.25";v[7]="1.00";v[8]="0.78";
        BeginSetup(v,"");frames=650;
        for(uint k=0;k<8;k++)evidence.Add(k*200,5,120,255,0,110,8,1,2,2,90,90);
        if(GearTrial(evidence)!=null)throw new Exception("Corner leaked into straight samples");
        for(uint k=0;k<4;k++)evidence.Add(k*200,5,120,255,0,0,0,0,2,2,90,90);
        if(GearTrial(evidence)!=null)throw new Exception("One burst was sufficient");
        for(uint k=0;k<4;k++)evidence.Add(4000+k*200,5,120,255,0,0,0,0,2,2,90,90);
        if(Generate().values[7]!="0.97")throw new Exception("Gear trial");
        locks[7]=true;if(GearTrial(evidence)!=null)throw new Exception("Locked gear");
        id=oldID;Reset();
    }
}

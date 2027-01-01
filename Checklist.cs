using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

partial class Apex {
    class Review {
        public string source,signature;
        public List<Card> cards;
        public List<int> chosen;
        public Dictionary<string,double> before;
        public Review(){}
    }
    Review review,comparison;
    string reviewPath {get{return Path.Combine(folder,"Checklist.json");}}
    string comparePath {get{return Path.Combine(folder,"Comparison.json");}}
    string Signature(){return SettingsText(targets);}
    Review LoadReview(string path){
        if(!File.Exists(path))return null;
        try{
            var data=serializer.Deserialize<Review>(File.ReadAllText(path));
            return data!=null&&data.signature==Signature()?data:null;
        }catch(Exception e){Problem(e);return null;}
    }
    void ResumeReview(){
        review=LoadReview(reviewPath);comparison=LoadReview(comparePath);RefreshOldReview();
    }
    double Metric(int i){
        if(IsGear(i)){var p=evidence.gears[i-2];return p.samples>=5&&p.attempts>=2?100.0*p.hits/p.samples:-1;}int n=0,total=0,min=0;
        switch(i){
            case 18:case 19:n=i==18?push:loose;total=corners;min=180;break;
            case 22:case 23:n=i==22?fullF:fullR;total=frames;min=600;break;
            case 31:n=lockup;total=braking;min=90;break;
            case 32:n=frontSpin;total=frontPower;min=150;break;
            case 34:n=spin;total=power;min=150;break;
        }
        return total>0&&total>=min?100.0*n/total:-1;
    }
    string MetricName(int i){
        if(IsGear(i))return "Straight wheelspin in "+fields[i];if(i==18||i==19)return i==18?"Front push in turns":"Rear slip in turns";
        if(i==22||i==23)return i==22?"Front suspension at limit":"Rear suspension at limit";
        if(i==31)return "Possible lock while braking";
        return i==32?"Front wheelspin under power":"Rear wheelspin under power";
    }
    List<string> Compare(){
        var lines=new List<string>();
        if(comparison==null)return lines;
        foreach(int i in comparison.chosen){
            double old=comparison.before[i.ToString()],now=Metric(i);
            string label=MetricName(i);
            if(old<0||now<0){lines.Add(label+" · Not enough comparable driving yet.");continue;}
            string trend=Math.Abs(now-old)<2?"Similar":now<old?"Less frequent":"More frequent";
            lines.Add(label+"  "+old.ToString("0.#")+"% → "+now.ToString("0.#")+"%  ·  "+trend);
        }
        return lines;
    }
    void CreateChecklist(){
        var p=Generate();
        review=new Review{source=Path.GetFileName(run),signature=Signature(),cards=p.cards,chosen=new List<int>(),
            before=p.cards.ToDictionary(c=>c.field.ToString(),c=>Metric(c.field))};
        WriteSafe(reviewPath,serializer.Serialize(review));
    }
    void SelectChecks(int[] ids){
        if(review==null||review.signature!=Signature())throw new Exception("Finish the current test first.");
        var allowed=review.cards.Where(c=>c.to!=""&&!locks[c.field]).Select(c=>c.field).ToList();
        if(ids.Any(i=>!allowed.Contains(i)))throw new Exception("This change is no longer available.");
        review.chosen=ids.Distinct().ToList();
        WriteSafe(reviewPath,serializer.Serialize(review));
    }
    void SaveChecks(){
        if(review==null||review.chosen.Count==0)throw new Exception("Check at least one setting.");
        var rec=review;
        var copy=(string[])targets.Clone();
        var report=new List<string>{model,id,"Based on "+rec.source,"Checked by driver. Verify in FH6."};
        foreach(var c in rec.cards){
            bool yes=rec.chosen.Contains(c.field);
            if(yes)copy[c.field]=c.to;
            report.Add((yes?"[x] ":"[ ] ")+c.setting+"  "+c.from+" → "+(c.to==""?c.change:c.to)+"   "+c.title);
        }
        BeginSetup(copy,heightStep,locks,driftMode);
        rec.signature=Signature();comparison=rec;review=null;
        WriteSafe(comparePath,serializer.Serialize(comparison));
        WriteSafe(Path.Combine(folder,"Checklist "+Stamp()+".txt"),String.Join("\r\n",report)+"\r\n\r\n"+Signature());
        WriteSafe(reviewPath,"null");
    }
    void TestChecks(){
        Reset();
        var v=new string[37];v[18]="20";v[19]="30";v[34]="65";
        BeginSetup(v,"");incidents["Power oversteer · exit"]=new Episode{field=34,count=3,seconds=1,title="Power oversteer · exit"};frames=610;power=200;spin=70;corners=210;push=100;Evaluate();
        finished=true;CreateChecklist();SelectChecks(new[]{34});ResumeReview();
        if(review==null||review.chosen.Count!=1)throw new Exception("Lost selection");
        SaveChecks();ResumeReview();
        if(targets[18]!="20"||targets[34]!="62"||LoadTargets()[19]!="30"||review!=null||comparison==null)throw new Exception("Partial save");
        frames=650;power=200;spin=15;
        if(!Compare().First().Contains("Less frequent"))throw new Exception("Comparison missing");
    }
}


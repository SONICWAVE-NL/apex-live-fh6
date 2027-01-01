using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Web.Script.Serialization;

partial class Apex {
    class DriverReport{
        public DriverReport(){}
        public int problem,phase;
        public string text,note;
    }
    DriverReport[] reports=new DriverReport[0];
    string ReportsFile(){return Path.Combine(folder,"Handling.json");}
    void LoadReports(){
        reports=new DriverReport[0];
        try{if(File.Exists(ReportsFile()))reports=serializer.Deserialize<DriverReport[]>(File.ReadAllText(ReportsFile()))??new DriverReport[0];}
        catch(Exception ex){Problem(ex);}
    }
    string ReportText(){
        if(reports.Length==0)return "";
        return "\r\nDriver reports for this build\r\n"+String.Join("\r\n",reports.Select(x=>x.text+(String.IsNullOrWhiteSpace(x.note)?"":" — "+x.note)))+"\r\n";
    }
    void StoreReports(string payload){
        var items=serializer.Deserialize<DriverReport[]>(payload);
        int[] counts={4,3,2,1,2,2,2};
        if(items==null||items.Length>16||items.Any(x=>x==null||x.problem<0||x.problem>=counts.Length||x.phase<0||x.phase>=counts[x.problem]||x.text==null||x.text.Length>200||x.note==null||x.note.Length>160))throw new Exception("Invalid driver report");
        WriteSafe(ReportsFile(),serializer.Serialize(items));reports=items;
        WriteSafe(Path.Combine(folder,"Handling reports.txt"),items.Length==0?"No current driver reports":ReportText());
        SaveRun();
    }
    void TestReports(){
        StoreReports(serializer.Serialize(new[]{new DriverReport{problem=0,phase=0,text="Rear slides on exit",note="Turn 4"}}));
        LoadReports();
        if(reports.Length!=1||!File.ReadAllText(run).Contains("Turn 4"))throw new Exception("Report archive failed");
        StoreReports("[]");LoadReports();if(reports.Length!=0)throw new Exception("Report removal failed");
    }
    bool finished;
    string heightStep="";
    static readonly CultureInfo inv=CultureInfo.InvariantCulture;
    static readonly JavaScriptSerializer serializer=new JavaScriptSerializer();
    class Proposal {
        public string[] values;
        public List<string> notes=new List<string>();
        public int changes;public List<Card> cards=new List<Card>();
    }
    Proposal Generate(){
        var result=new Proposal{values=(string[])targets.Clone()};
        if(frames<600 && !incidents.Values.Any(item=>item.count-item.abrupt>=2 && item.seconds>=.45) && GearTrial(evidence)==null)return result;
        var choices=new Dictionary<int,Finding>();
        foreach(var f in current.Values)if(frames>=600 && !choices.ContainsKey(f.Field))choices.Add(f.Field,f);
        foreach(var item in incidents.Values.OrderByDescending(x=>x.seconds)){
            if(item.field<0||item.count-item.abrupt<2||item.seconds<.45||driftMode||item.abrupt*2>item.count||item.title.Contains("wheelspin"))continue;
            int k=item.field;
            choices[k]=new Finding{Name=item.title,Field=k,Action=k==18||k==19?"-0.5":"-3 points",Evidence=item.count+" events, "+item.seconds.ToString("0.0")+" s"};
        }
        foreach(var f in choices.Values){
            int i=f.Field;
            if(i==32||i==34){if(!incidents.Values.Any(e=>e.field==i&&e.title.StartsWith("Power ")&&e.count-e.abrupt>=2&&e.abrupt*2<=e.count&&e.seconds>=.45))continue;}if(locks[i]||driftMode&&i!=22&&i!=23&&i!=31)continue;
            string old=targets[i], next=Proposed(i,old,f.Action);
            double h,delta;
            if((i==22||i==23)&&double.TryParse(old,NumberStyles.Float,inv,out h)&&double.TryParse(heightStep,NumberStyles.Float,inv,out delta)&&delta>0)
                next=(h+2*delta).ToString("0.####",inv);
            if((i==18||i==19)&&next!=""&&double.Parse(old,inv)<1)next="";
            if(next==old)next="";
            if(next!=""){result.values[i]=next;result.changes++;}
            result.cards.Add(new Card{field=i,title=f.Name,setting=fields[i],why=f.Evidence,from=old??"—",to=next,
                change=f.Action,reason=Explain(i),priority=(next==""?20:0)+(i==31?0:i==22||i==23?1:i>=32?2:i>=18?3:5)});
        }
        {
            var gear=GearTrial(evidence);
            if(gear!=null){result.cards.Add(gear);result.values[gear.field]=gear.to;result.changes++;}
        }
        result.cards=result.cards.OrderBy(c=>c.priority).ToList();
        if(result.cards.Count==0)result.notes.Add("Cause unresolved. Repeat the same corner twice and report when grip breaks. For straight-line wheelspin, enter your ratios and repeat two pulls in the affected gear.");
        foreach(var item in incidents.Values.OrderByDescending(x=>x.seconds).Take(5)){
            if(item.abrupt>0)result.notes.Add(item.title+" followed a sharp input "+item.abrupt+" time(s). Repeat with smoother inputs before adjusting.");
            if(item.field<0)result.notes.Add(item.title+" for "+item.seconds.ToString("0.0")+" s. "+(item.title.StartsWith("Four")?"Try less entry speed before changing balance.":"Compare a clean run on dry pavement."));
        }
        if(driftMode)result.notes.Add("Drift practice. Lateral slip and wheelspin are logged without grip corrections.");
        if(corners<180)result.notes.Add("Collect more loaded corners to assess handling balance.");
        if(power<150&&frontPower<150)result.notes.Add("More high-throttle exits needed to assess traction.");
        if(braking<90)result.notes.Add("Braking coverage is limited.");
        return result;
    }
    string SettingsText(string[] vals){
        return String.Join("\r\n",fields.Select((key,i)=>key+"="+vals[i]))+"\r\nHeight step="+heightStep+"\r\nDrift="+driftMode+"\r\nLock mask="+String.Concat(locks.Select(b=>b?"1":"0"));
    }
    void RecordProposal(){
        if(frames<600||targets==null||!targets.Any(x=>!String.IsNullOrEmpty(x)))return;
        var r=Generate();
        string file=Path.Combine(folder,Path.GetFileName(run).Replace("Test ","AutoTune "));
        WriteSafe(file,model+"\r\n"+id+"\r\n"+Path.GetFileName(run)+"   /   "+frames+" samples\r\n"+
            (finished?"Finished":"Run snapshot")+"   /   Road grip   /   Manual transfer to FH6\r\n"+
            String.Join("\r\n",r.cards.Select(c=>c.title+" | "+c.why+" | "+c.setting+" "+c.from+" → "+(c.to==""?c.change:c.to)+" | "+c.reason))+"\r\n"+String.Join("\r\n",r.notes)+"\r\n\r\nProposed settings\r\n"+SettingsText(r.values)+"\r\n\r\nOriginal settings\r\n"+baseline);
    }
    static string Number(string raw,int i){
        if(String.IsNullOrWhiteSpace(raw))return null;
        double n;
        if(!double.TryParse(raw.Replace(',','.'),NumberStyles.Float,inv,out n)||double.IsNaN(n)||Math.Abs(n)>1000000||
          ((i<13||i==37)&&n<=0)||(i>=30&&i<=36&&(n<0||n>(i==31?200:100)))||(i>=18&&i<=29&&n<0))
            throw new Exception("Check "+(i==37?"height step":fields[i]));
        return n.ToString("0.######",inv);
    }
    void BeginSetup(string[] values,string stepSize,bool[] options=null,bool drift=false){
        if(values.Length!=fields.Length)throw new Exception("Incomplete settings");
        var clean=values.Select((x,i)=>Number(x,i)).ToArray();
        if(!clean.Any(x=>x!=null))throw new Exception("Enter at least one current setting.");
        var inc=Number(stepSize,37);
        SaveRun();
        var previous=heightStep;var oldLocks=locks;bool oldDrift=driftMode;if(options!=null&&options.Length==37)locks=options;driftMode=drift;heightStep=inc;
        try{WriteSafe(Path.Combine(folder,"Settings "+Stamp()+".txt"),SettingsText(clean));}
        catch{heightStep=previous;locks=oldLocks;driftMode=oldDrift;throw;}
        run="";targets=clean;review=comparison=null;Reset();
    }
    void TestAuto(){
        var vals=new string[fields.Length];vals[18]="28";vals[22]="10";vals[34]="65";vals[0]="29";
        BeginSetup(vals,"0.1");
        incidents["Power oversteer · exit"]=new Episode{field=34,count=3,seconds=1,title="Power oversteer · exit"};frames=600;fullF=50;power=200;spin=70;corners=210;push=100;Evaluate();
        var r=Generate();
        if(r.changes!=3||r.values[22]!="10.2"||r.values[18]!="27.5"||r.values[34]!="62"||r.values[0]!="29"||targets[34]!="65")throw new Exception("Bad proposal");
        SaveRun();
        if(!Directory.GetFiles(folder,"AutoTune *.txt").Any())throw new Exception("Missing tune");
        incidents.Clear();spin=0;Evaluate();if(Generate().values[34]!="65")throw new Exception("Stale change");
        BeginSetup(r.values,"0.1");
        if(frames!=0||LoadTargets()[34]!="62"||Generate().changes!=0)throw new Exception("Retest failed");
    }
    partial class Scope {
        bool tuning,ready;
        int previousSamples=-1;
        string previousRun="";
        void TuneUpdate(bool init){
            if(!tuning||!ready||calc==null||calc.CoreWebView2==null||activeDir!=a.folder)return;
            if(previousRun!=a.run)init=true;
            if(!init&&a.frames/30==previousSamples/30)return;
            previousSamples=a.frames;previousRun=a.run;
            var proposal=a.Generate();
            string draft=Path.Combine(a.folder,"Editor.json");
            calc.CoreWebView2.PostWebMessageAsJson(serializer.Serialize(new{
                init=init,reports=init?a.reports:null,keys=fields,values=a.targets,increment=a.heightStep,car=a.model,drive=a.id.Split(' ').Last(),
                frames=a.frames,finished=a.finished,proposal=proposal,locks=a.locks,drift=a.driftMode,grip=a.grip,comparison=a.Compare(),checklist=a.review,
                draft=init&&File.Exists(draft)?File.ReadAllText(draft):null
            }));
        }
        void EditorMessage(string msg){
            if(activeDir!=a.folder){CloseCalc();return;}
            if(msg=="ready"){ready=true;TuneUpdate(true);return;}
            var web=calc.CoreWebView2;
            if(msg=="garage"){a.Garage();return;}
            if(msg=="finish"){
                if(a.frames<600)throw new Exception("Collect 600 moving samples first.");
                a.Evaluate();a.finished=true;a.CreateChecklist();a.SaveRun();previousSamples=-60;TuneUpdate(false);return;
            }
            var input=serializer.Deserialize<Dictionary<string,string>>(msg);
            string path=Path.Combine(a.folder,"Editor.json");
            if(input["cmd"]=="reports"){a.StoreReports(input["items"]);web.PostWebMessageAsString("Handling reports saved for this car.");return;}if(input["cmd"]=="check"||input["cmd"]=="apply"){
                a.SelectChecks(serializer.Deserialize<int[]>(input["ids"]));
                if(input["cmd"]=="apply"){
                    a.SaveChecks();WriteSafe(path,"");TuneUpdate(true);
                    web.PostWebMessageAsString("Checked settings saved. Drive the same route to compare.");
                }
                return;
            }
            if(input["cmd"]=="draft"){WriteSafe(path,msg);return;}
            if(input["cmd"]=="discard"){WriteSafe(path,"");TuneUpdate(true);return;}
            if(input["cmd"]!="save")return;
            a.BeginSetup(serializer.Deserialize<string[]>(input["values"]),input["inc"],serializer.Deserialize<bool[]>(input["locks"]),input["drift"]=="true");
            WriteSafe(path,"");TuneUpdate(true);
            web.PostWebMessageAsString("Saved. Drive above 35 km/h to test this setup.");
        }
    }
}






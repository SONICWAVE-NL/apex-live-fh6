using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Text.RegularExpressions;

partial class Apex {
    class Entry {
        public string hour,title,detail,context,key;
        public bool cleared,pattern;
        public int point=-1;
        public string Summary(){return hour+"    "+(cleared?"Less frequent now: ":"")+title;}
        public string Report(){
            return hour+"    "+(pattern?(cleared?"LESS FREQUENT":"RUN PATTERN"):"DRIVING EVENT")+"\r\n"+title+"\r\n"+context+"\r\n"+detail+"\r\n\r\n";
        }
    }
    static string[] wheelNames={"front-left","front-right","rear-left","rear-right"};
    static string Plain(string key){
        string[] pair=key.Split(new[]{" · "},StringSplitOptions.None);
        string name=pair[0],phase=pair.Length>1?pair[1]:"";
        string when=phase=="entry"?" entering a turn":phase=="exit"?" leaving a turn":phase=="mid-corner"?" mid-turn":phase=="straight"?" on a straight":"";
        for(int i=0;i<4;i++){
            string wheel=new[]{"FL ","FR ","RL ","RR "}[i];
            if(name.StartsWith(wheel))return "The "+wheelNames[i]+" tire "+(name.Contains("hot")?"reached 115°C or more":"showed high slip");
        }
        if(name.Contains("understeer"))return "The front tires pushed wide"+when;
        if(name.Contains("oversteer"))return "The rear slid sideways"+when;
        if(name=="Rear wheelspin"||name=="Rear slip on power")return "The rear tires spun under power"+when;
        if(name=="Front wheelspin"||name=="Front slip on power")return "The front tires spun under power"+when;
        if(name=="Four-wheel slide")return "All four tires slid"+when;
        if(name=="Front compression"||name=="Rear compression")return (name.StartsWith("Front")?"Front":"Rear")+" suspension nearly bottomed out";
        if(name=="Possible wheel lock"||name=="Brake lock")return "A wheel may have locked while braking"+when;
        if(name=="Grip loss")return "The tires lost grip"+when;
        if(name=="Sustained drift")return "The car held a drift"+when;
        if(name=="Stable")return "Grip looks steady";
        if(name.StartsWith("Near limit"))return "Approaching the grip limit";
        return name;
    }
    static string Tip(string key,bool abrupt=false){
        if(key.Contains("hot"))return "Let the tires cool. Repeat the run before changing pressure.";
        if(key.Contains("combined slip"))return "Check the track for slides or wheelspin. Slip alone cannot tell you which pressure to use.";
        if(key.Contains("compression"))return "Check for bumps or curbs. If it repeats on smooth pavement, review ride height in Tune.";
        if(key.Contains("lock"))return "Brake more gradually and compare the same braking zone.";
        if(key.Contains("Lift oversteer"))return "Ease off the accelerator more gradually before turning.";
        if(key.Contains("understeer"))return "Slow down before the turn and steer smoothly. Check whether the car holds its line.";
        if(key.Contains("Power oversteer")||key.Contains("wheelspin")||key.Contains("slip on power"))return "Add throttle more gradually. Check whether the tires still spin.";
        if(key.Contains("oversteer"))return "Make one smooth steering input and hold steady throttle through the turn.";
        if(key.Contains("Four-wheel"))return "Try a lower entry speed on the same line. Check for water or curbs.";
        if(key.Contains("drift"))return "If you intended to drift, no adjustment is needed.";
        return abrupt?"Repeat with smoother steering and pedals.":"Repeat this section on a dry road to see whether it happens again.";
    }
    static string Frequency(string key,string proof){
        string pct=proof.Split(' ')[0];
        string group=key.Contains("on power")?"high-throttle":key.Contains("lock")?"braking":key.Contains("steer")?"cornering":"driving";
        return pct+" of "+group+" readings";
    }
    static Entry Pattern(string name,string proof,bool clear){
        return new Entry{hour=DateTime.Now.ToString("HH:mm:ss"),key=name,title=Plain(name),pattern=true,cleared=clear,
            context=Frequency(name,proof),detail=clear?"This is below the warning threshold now. The car settings have not changed.":Tip(name)};
    }
    void AddEntry(Entry entry){
        events.Add(entry);
        if(events.Count>500)events.RemoveAt(0);
        if(run!="")try{File.AppendAllText(Path.Combine(folder,Path.GetFileName(run).Replace("Test ","Log ")),entry.Report());}
        catch(Exception ex){Problem(ex);}
    }
    void LogDrive(string name,double speed,bool rough){
        var e=new Entry{key=name,hour=DateTime.Now.ToString("HH:mm:ss"),title=Plain(name),point=route.pts.Count,
            context=speed.ToString("0")+" km/h"+(rough?"  •  Sudden steering or pedal input nearby":""),
            detail=Tip(name,rough)};
        AddEntry(e);
    }
    static string ReadGarageFile(string path){
        string text=File.ReadAllText(path);
        if(!Path.GetFileName(path).StartsWith("Log ")||text.Contains("DRIVING EVENT")||text.Contains("RUN PATTERN")||text.Contains("LESS FREQUENT"))return text;
        var result=new System.Text.StringBuilder();
        foreach(string row in File.ReadLines(path)){
            var match=Regex.Match(row,@"^(\d\d:\d\d:\d\d)\s+(CHECK|CLEARED)\s+(.+?)\s+([\d.,]+%)");
            if(match.Success){
                var item=Pattern(match.Groups[3].Value,match.Groups[4].Value,match.Groups[2].Value=="CLEARED");
                item.hour=match.Groups[1].Value;result.Append(item.Report());continue;
            }
            var parts=Regex.Split(row,@"\s{3,}");
            if(parts.Length==4&&parts[2].Contains("km/h")){
                bool rough=parts[3].Contains("Abrupt");
                var item=new Entry{hour=parts[0],title=Plain(parts[1]),context=parts[2]+(rough?" • Sudden input nearby":""),detail=Tip(parts[1],rough)};
                result.Append(item.Report());
            }else result.AppendLine(row);
        }
        return result.ToString();
    }
    string RunSummary(){
        if(frames<600)return "Still collecting data. Drive above 35 km/h for "+(600-frames)+" more readings.";
        var plan=Generate().cards.Where(c=>!String.IsNullOrEmpty(c.to)).ToList();
        if(plan.Count==0)return "Cause unresolved. Report where grip breaks, then repeat the same turn or acceleration test.";
        return "Settings to test one at a time in FH6\r\n"+String.Join("\r\n",plan.Select(c=>c.setting+"   "+c.from+" → "+c.to+"   "+c.reason));
    }
    partial class Scope {
        int logMode;
        List<Entry> LogRows(){
            if(logMode==1)return a.current.Values.Select(f=>Pattern(f.Name,f.Evidence,false)).ToList();
            return a.events.AsEnumerable().Reverse().Where(e=>logMode!=2||!e.pattern).ToList();
        }
        void Scroll(int amount){
            offset=Math.Max(0,Math.Min(Math.Max(0,LogRows().Count-5),offset+amount));Invalidate();
        }
        void LogClick(float x,float y){
            if(y>=131&&y<170&&x>=24&&x<594){logMode=(int)((x-24)/190);offset=0;Invalidate();return;}
            if(y>=581&&y<=622){if(x>=960)Scroll(5);else if(x>=837)Scroll(-5);return;}
            if(y<182||y>=577)return;
            var rows=LogRows();int idx=offset+(int)((y-182)/79);
            if(idx>=rows.Count)return;
            int pt=rows[idx].point;
            if(pt<0||pt>=a.route.pts.Count)return;
            archive=null;shown=a.route;Fit();focus=pt;SwitchPage(6);
        }
        void LogLine(string text,int x,int y,int width,int size,Color color){
            using(var font=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(color))
            using(var fmt=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
                g.DrawString(text,font,brush,new RectangleF(x,y,width,25),fmt);
        }
        void DrawLog(){
            if(seen!=a.logVersion){offset=0;seen=a.logVersion;}
            var rows=LogRows();
            offset=Math.Min(offset,Math.Max(0,rows.Count-5));
            string[] filters={"Latest first","Active issues ("+a.current.Count+")","Driving events"};
            for(int i=0;i<3;i++){Box(24+i*190,131,184,38,i==logMode?lime:card);Txt(filters[i],39+i*190,139,15,i==logMode?BackColor:white);}
            Box(896,131,180,38,card);Txt("Open saved runs",912,139,15,white);
            if(rows.Count==0){
                Txt(logMode==1?"No active patterns": "No events recorded yet",44,229,22,white);
                Txt(a.frames<600?"Drive above 35 km/h. Patterns appear after 600 readings.":"Nothing has crossed the warning threshold in this view.",44,271,17,muted);
            }
            for(int i=0;i<5&&i+offset<rows.Count;i++){
                var e=rows[i+offset];int y=182+i*79;
                Color tone=e.cleared?lime:e.pattern?amber:cyan;
                Box(24,y,1052,74,card);Box(24,y,4,74,tone);
                Txt(logMode==1?"ACTIVE":e.cleared?"EASING":e.pattern?"PATTERN":"EVENT",40,y+11,14,tone);
                Txt(logMode==1?"This run":e.hour,40,y+38,14,muted);
                LogLine(e.title,138,y+8,546,18,white);
                LogLine(e.detail,138,y+40,792,15,muted);
                LogLine(e.context,695,y+10,369,13,tone);
                if(e.point>=0&&e.point<a.route.pts.Count){
                    string loc=a.route.Location(e.point);
                    Txt(loc+"  ›",944,y+38,15,cyan);
                }
            }
            Txt(rows.Count==0?"No entries":(offset+1)+"–"+Math.Min(offset+5,rows.Count)+" of "+rows.Count,25,591,15,white);
            Txt(logMode==1?"These patterns cover the full run. See Tune for adjustments.":"Select a driving event to see it on the track.",171,591,15,muted);
            Box(837,582,112,37,card);Txt("‹  Newer",854,590,15,white);
            Box(960,582,116,37,card);Txt("Older  ›",978,590,15,white);
        }
        void Footer(){
            Box(24,636,1052,75,card);
            Box(24,636,5,75,a.current.Count>0?amber:cyan);
            Txt("Driving events",41,645,15,cyan);Txt(a.current.Count+" active",41,675,15,white);
            var e=a.events.LastOrDefault();
            string title=e==null?"Watching for grip loss":e.Summary();
            string hint=e==null?"Click here to review driving events and recurring problems.":e.detail;
            if(!a.paused&&!a.finished&&a.active!=""&&a.grip==a.activeLabel){
                title=Plain(a.grip);hint=Tip(a.grip);
            }
            if(page==5){title="An event is one moment. A pattern is based on the whole run.";hint="Easing means the warning fell below its threshold. It does not confirm a fix.";}
            LogLine(title,180,642,875,18,white);LogLine(hint,180,675,875,15,muted);
        }
    }
}
partial class Apex {
    void TestLogbook(){
        string path=Path.Combine(root,"Log legacy.txt");
        string legacy="23:31:53   Rear wheelspin · straight   45 km/h   Abrupt input nearby\r\n23:32:00   CLEARED   RL high combined slip   19.5%  (217/1110)   Below run threshold";
        File.WriteAllText(path,legacy);
        string rendered=ReadGarageFile(path);
        if(!rendered.Contains("rear-left")||!rendered.Contains("rear tires spun")||!rendered.Contains("LESS FREQUENT")||File.ReadAllText(path)!=legacy)throw new Exception("Legacy log");
        if(!Plain("Power oversteer · exit").Contains("leaving a turn"))throw new Exception("Corner terminology");
    }
}

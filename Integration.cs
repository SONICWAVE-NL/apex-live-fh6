using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

partial class Apex {
    static string Resource(string key){
        using(var reader=new StreamReader(typeof(Apex).Assembly.GetManifestResourceStream(key)))return reader.ReadToEnd();
    }
    static readonly Dictionary<string,string> models=ReadModels();
    static Dictionary<string,string> ReadModels(){
        var data=new Dictionary<string,string>();
        foreach(string row in Resource("Cars.tsv").Split('\n')){
            string[] parts=row.Trim().Split('\t');
            if(parts.Length==2)data[parts[0]]=parts[1];
        }
        return data;
    }
    static string Model(string identifier){
        string name;
        string key=identifier.Split(' ')[0]=="CAR" ? identifier.Split(' ')[1].TrimStart('#'):"";
        return models.TryGetValue(key,out name)?name:"Car #"+key;
    }
    string model="",linkedBuild="";
    static void WriteSafe(string file,string body){
        string tmp=file+".tmp";
        File.WriteAllText(tmp,body);
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
    static string ReadBuild(string dir){
        string path=Path.Combine(dir,"Calculator draft.txt");
        return File.Exists(path)?File.ReadAllText(path):"";
    }
    static void StoreBuild(string dir,string details,string inputs,bool version){
        if(details.Length>24000||inputs.Length>4096)throw new InvalidDataException("Calculator response too long");
        WriteSafe(Path.Combine(dir,"Calculator.json"),inputs);
        WriteSafe(Path.Combine(dir,"Calculator draft.txt"),details);
        if(version)WriteSafe(Path.Combine(dir,"Build "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff")+".txt"),details);
    }
    void TestLink(){
        if(Model("CAR #4270 - PI 781 - RWD")!="2025 Ford Mustang GTD")throw new Exception("Car lookup failed");
        StoreBuild(folder,"Synthetic build","{}",true);
        if(ReadBuild(folder)!="Synthetic build"||!Directory.GetFiles(folder,"Build *.txt").Any())throw new Exception("Build storage failed");
        Reset();SaveRun();if(!File.ReadAllText(run).Contains("Synthetic build"))throw new Exception("Run link failed");
    }
    partial class Scope {
        WebView2 calc;
        bool loading;
        string activeDir="";
        public void CloseCalc(){
            if(calc!=null){calc.Dispose();calc=null;}
            activeDir="";tuning=ready=false;Invalidate();
        }
        void SwitchPage(int index){
            if(loading)return;
            if(index==4&&tuning)return;
            CloseCalc();page=index;
            if(index==4&&a.folder!="")Calculator(true);
            Invalidate();
        }
        public void UpdateEditor(){
            if(!tuning){if(page==4&&a.folder!=""&&calc==null&&!loading)SwitchPage(4);return;}
            if(activeDir!=a.folder){CloseCalc();page=0;return;}
            try{TuneUpdate(false);}catch(Exception ex){CloseCalc();page=0;MessageBox.Show(this,ex.Message);}
        }
        async void Calculator(bool editor=false){
            if(loading)return;
            if(calc!=null){CloseCalc();return;}
            if(a.folder==""){MessageBox.Show(this,"Enter Free Roam first so the calculator can identify the car.");return;}
            string dir=a.folder,identity=a.id,display=a.model;
            activeDir=dir;tuning=editor;
            loading=true;
            try{
                var view=new WebView2();
                calc=view;
                view.CreationProperties=new CoreWebView2CreationProperties{
                    UserDataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ApexLive","CalculatorProfile")
                };
                Controls.Add(view);PositionCalculator();
                await view.EnsureCoreWebView2Async(null);
                if(view!=calc||view.IsDisposed)return;
                var web=view.CoreWebView2;
                web.Settings.AreHostObjectsAllowed=false;
                web.Settings.AreDevToolsEnabled=false;
                web.NewWindowRequested+=delegate(object o,CoreWebView2NewWindowRequestedEventArgs e){e.Handled=true;};
                web.NavigationStarting+=delegate(object o,CoreWebView2NavigationStartingEventArgs e){if(e.Uri!="about:blank"&&!e.Uri.StartsWith("data:text/html"))e.Cancel=true;};
                var json=new JavaScriptSerializer();
                string path=Path.Combine(dir,"Calculator.json");
                string initial=File.Exists(path)?File.ReadAllText(path):"{}";
                string payload=json.Serialize(new{model=display,drive=identity.Split(' ').Last(),identity=identity,draft=initial});
                web.WebMessageReceived+=delegate(object o,CoreWebView2WebMessageReceivedEventArgs e){
                    if(view!=calc||dir!=activeDir)return;
                    try{
                        string msg=e.TryGetWebMessageAsString();
                        if(editor){EditorMessage(msg);return;}if(msg=="ready"){web.PostWebMessageAsJson(payload);return;}
                        var obj=json.Deserialize<Dictionary<string,string>>(msg);
                        bool version=obj["save"]=="version";
                        string details=display+"\r\n"+identity+"\r\nCalculator proposal, not measured settings\r\n"+obj["summary"];
                        StoreBuild(dir,details,obj["inputs"],version);
                        if(a.folder==dir&&a.frames==0){a.linkedBuild=details;a.SaveRun();}
                        web.PostWebMessageAsString(version?"Build version saved to Garage":"Draft saved to Garage");
                    }catch(Exception ex){web.PostWebMessageAsString("Save failed: "+ex.Message);}
                };
                web.NavigateToString(Resource(editor?"Tune.html":"FH6-Tuner.html"));
            }catch(Exception ex){
                CloseCalc();page=0;MessageBox.Show(this,"Could not open the embedded page. "+ex.Message);
            }finally{loading=false;}
        }
        void PositionCalculator(){
            if(calc==null)return;
            float scale=Math.Min(ClientSize.Width/1100f,ClientSize.Height/780f);
            int top=(int)((ClientSize.Height-780*scale)/2+120*scale);
            calc.Bounds=new Rectangle(0,top,ClientSize.Width,Math.Max(1,ClientSize.Height-top));
        }
        void ToolsBar(){
            Box(24,724,1052,46,card);
            Txt(a.udp==null?"OFFLINE":a.paused?"STANDBY":"LIVE",36,736,15,a.paused?amber:lime);
            Txt("127.0.0.1    /    UDP 5300",145,736,15,muted);
            Txt(a.frames+" samples",368,736,15,white);
            string[] commands={"Reset run","Garage"};
            for(int i=0;i<commands.Length;i++){Box(724+i*176,729,170,36,Color.FromArgb(43,56,71));Txt(commands[i],746+i*176,735,16,white);}
        }
    }
}




using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

// The running session: which car is being driven, its saved settings and the current test run.
// Each folder adds one part of it:
//   Telemetry  reads Car Dash packets and detects grip, suspension and braking problems
//   Tuning     turns those findings into settings to try
//   Garage     stores runs, settings and logs for each car
//   Menu       the window: Menu.html and the messages it exchanges with this class
partial class Apex
{
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    // Connection
    string status = "Waiting for Car Dash  ·  127.0.0.1  /  UDP 5300";
    string problem = "";
    byte[] live;
    bool paused = true;
    DateTime lastPacket;

    // Current car
    string carId = "",
        carName = "",
        carFolder = "";

    // Current run
    string runFile = "",
        baseline = "",
        linkedBuild = "";
    int frames;
    bool finished;

    Apex(string garage)
    {
        garageRoot = garage;
        try
        {
            Directory.CreateDirectory(garageRoot);
        }
        catch (Exception e)
        {
            ReportProblem(e);
        }
        Reset();
    }

    void SelectCar(string name)
    {
        SaveRun();
        runFile = "";
        carFolder = "";
        Reset();
        carId = name;
        carName = LookUpCar(carId);
        carFolder = Path.Combine(garageRoot, name.Replace("     /     ", " - "));
        targets = LoadTargets();
        LoadReports();
        ResumeReview();
        try
        {
            Directory.CreateDirectory(carFolder);
            if (!Directory.EnumerateFiles(carFolder, "Tune *.txt").Any())
                File.WriteAllText(Path.Combine(carFolder, "Tune " + Stamp() + " baseline.txt"), DefaultSheet());
        }
        catch (Exception e)
        {
            ReportProblem(e);
        }
        StartRun();
    }

    void Reset()
    {
        SaveRun();
        finished = false;
        evidence = new Evidence();
        EndGrip();
        incidents.Clear();
        ClearPatterns();
        frames = 0;
        problem = "";
        Recommend();
        StartRun();
    }

    void StartRun()
    {
        route = new Route { label = carName + "  /  " + carId + "  /  " + DateTime.Now.ToString("HH:mm") };
        linkedBuild = carFolder == "" ? "" : ReadBuild(carFolder);
        baseline = targets == null ? "" : String.Join("\r\n", settingNames.Select((key, i) => key + "=" + targets[i]));
        runFile =
            carFolder == ""
                ? ""
                : Path.Combine(
                    carFolder,
                    "Test " + Stamp() + "-" + Guid.NewGuid().ToString("N").Substring(0, 4) + ".txt"
                );
        savedAdvice = "";
        SaveRun();
    }

    void ReportProblem(Exception e)
    {
        problem = "Garage error: " + e.Message;
    }
}

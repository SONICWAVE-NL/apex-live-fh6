using System;
using System.IO;
using System.Linq;

partial class Apex
{
    void TestAuto()
    {
        var vals = new string[settingNames.Length];
        vals[18] = "28";
        vals[22] = "10";
        vals[34] = "65";
        vals[0] = "29";
        BeginSetup(vals, "0.1");
        incidents["Power oversteer · exit"] = new Episode
        {
            field = 34,
            count = 3,
            seconds = 1,
            title = "Power oversteer · exit",
        };
        frames = 600;
        frontBottomed = 50;
        powerSamples = 200;
        rearSpinSamples = 70;
        cornerSamples = 210;
        understeerSamples = 100;
        EvaluatePatterns();
        var r = BuildProposal();
        if (
            r.changes != 3
            || r.values[22] != "10.2"
            || r.values[18] != "27.5"
            || r.values[34] != "62"
            || r.values[0] != "29"
            || targets[34] != "65"
        )
            throw new Exception("Bad proposal");
        SaveRun();
        if (!Directory.GetFiles(carFolder, "AutoTune *.txt").Any())
            throw new Exception("Missing tune");
        incidents.Clear();
        rearSpinSamples = 0;
        EvaluatePatterns();
        if (BuildProposal().values[34] != "65")
            throw new Exception("Stale change");
        BeginSetup(r.values, "0.1");
        if (frames != 0 || LoadTargets()[34] != "62" || BuildProposal().changes != 0)
            throw new Exception("Retest failed");
    }

    void TestChecks()
    {
        Reset();
        var v = new string[37];
        v[18] = "20";
        v[19] = "30";
        v[34] = "65";
        BeginSetup(v, "");
        incidents["Power oversteer · exit"] = new Episode
        {
            field = 34,
            count = 3,
            seconds = 1,
            title = "Power oversteer · exit",
        };
        frames = 610;
        powerSamples = 200;
        rearSpinSamples = 70;
        cornerSamples = 210;
        understeerSamples = 100;
        EvaluatePatterns();
        finished = true;
        CreateChecklist();
        SelectChecks(new[] { 34 });
        ResumeReview();
        if (review == null || review.chosen.Count != 1)
            throw new Exception("Lost selection");
        SaveChecks();
        ResumeReview();
        if (
            targets[18] != "20"
            || targets[34] != "62"
            || LoadTargets()[19] != "30"
            || review != null
            || comparison == null
        )
            throw new Exception("Partial save");
        frames = 650;
        powerSamples = 200;
        rearSpinSamples = 15;
        if (!Compare().First().Contains("Less frequent"))
            throw new Exception("Comparison missing");
    }

    void TestEvidence()
    {
        string oldID = carId;
        carId = "CAR #1 - PI 900 - RWD";
        var v = new string[37];
        v[6] = "1.25";
        v[7] = "1.00";
        v[8] = "0.78";
        BeginSetup(v, "");
        frames = 650;
        for (uint k = 0; k < 8; k++)
            evidence.Add(k * 200, 5, 120, 255, 0, 110, 8, 1, 2, 2, 90, 90);
        if (GearTrial(evidence) != null)
            throw new Exception("Corner leaked into straight samples");
        for (uint k = 0; k < 4; k++)
            evidence.Add(k * 200, 5, 120, 255, 0, 0, 0, 0, 2, 2, 90, 90);
        if (GearTrial(evidence) != null)
            throw new Exception("One burst was sufficient");
        for (uint k = 0; k < 4; k++)
            evidence.Add(4000 + k * 200, 5, 120, 255, 0, 0, 0, 0, 2, 2, 90, 90);
        if (BuildProposal().values[7] != "0.97")
            throw new Exception("Gear trial");
        locks[7] = true;
        if (GearTrial(evidence) != null)
            throw new Exception("Locked gear");
        carId = oldID;
        Reset();
    }
}

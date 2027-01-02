using System;
using System.Globalization;
using System.IO;
using System.Linq;

partial class Apex
{
    // Positions in settingNames. Tune.html, FH6 settings files and lock masks use the same order.
    static class Setting
    {
        public const int FinalDrive = 2,
            FirstGear = 3,
            LastGear = 12;
        public const int FrontAntiRoll = 18,
            RearAntiRoll = 19;
        public const int FrontHeight = 22,
            RearHeight = 23;
        public const int RearDownforce = 29;
        public const int BrakeBalance = 30,
            BrakePressure = 31;
        public const int FrontAccel = 32,
            RearAccel = 34,
            RearSplit = 36;
        public const int Count = 37;
        public const int HeightStep = 37; // entered with the settings, but not a slider
    }

    static readonly string[] settingNames =
    {
        "Front PSI",
        "Rear PSI",
        "Final drive",
        "Gear 1",
        "Gear 2",
        "Gear 3",
        "Gear 4",
        "Gear 5",
        "Gear 6",
        "Gear 7",
        "Gear 8",
        "Gear 9",
        "Gear 10",
        "Front camber °",
        "Rear camber °",
        "Front toe °",
        "Rear toe °",
        "Caster °",
        "Front anti-roll",
        "Rear anti-roll",
        "Front spring",
        "Rear spring",
        "Front height",
        "Rear height",
        "Front rebound",
        "Rear rebound",
        "Front bump",
        "Rear bump",
        "Front downforce",
        "Rear downforce",
        "Brake balance %",
        "Brake pressure %",
        "Front accel %",
        "Front decel %",
        "Rear accel %",
        "Rear decel %",
        "Rear split %",
    };

    string[] targets; // the saved settings being tested, null where unknown
    string heightStep = "";
    bool driftMode;
    bool[] locks = new bool[Setting.Count]; // settings the driver does not want changed

    static bool IsGear(int i)
    {
        return i >= Setting.FirstGear && i <= Setting.LastGear;
    }

    // Saves the settings the driver entered and starts a new test with them.
    void BeginSetup(string[] values, string stepSize, bool[] options = null, bool drift = false)
    {
        if (values.Length != settingNames.Length)
            throw new Exception("Incomplete settings");
        var clean = values.Select((x, i) => ParseSetting(x, i)).ToArray();
        if (!clean.Any(x => x != null))
            throw new Exception("Enter at least one current setting.");
        var inc = ParseSetting(stepSize, Setting.HeightStep);
        SaveRun();
        var oldHeightStep = heightStep;
        var oldLocks = locks;
        bool oldDrift = driftMode;
        if (options != null && options.Length == Setting.Count)
            locks = options;
        driftMode = drift;
        heightStep = inc;
        try
        {
            WriteSafe(Path.Combine(carFolder, "Settings " + Stamp() + ".txt"), SettingsText(clean));
        }
        catch
        {
            heightStep = oldHeightStep;
            locks = oldLocks;
            driftMode = oldDrift;
            throw;
        }
        runFile = "";
        targets = clean;
        review = comparison = null;
        Reset();
    }

    static string ParseSetting(string raw, int i)
    {
        if (String.IsNullOrWhiteSpace(raw))
            return null;
        double n;
        bool valid =
            double.TryParse(raw.Replace(',', '.'), NumberStyles.Float, Invariant, out n)
            && !double.IsNaN(n)
            && Math.Abs(n) <= 1000000;
        if (i <= Setting.LastGear || i == Setting.HeightStep)
            valid &= n > 0;
        if (i >= Setting.FrontAntiRoll && i <= Setting.RearDownforce)
            valid &= n >= 0;
        if (i >= Setting.BrakeBalance && i <= Setting.RearSplit)
            valid &= n >= 0 && n <= (i == Setting.BrakePressure ? 200 : 100);
        if (!valid)
            throw new Exception("Check " + (i == Setting.HeightStep ? "height step" : settingNames[i]));
        return n.ToString("0.######", Invariant);
    }

    string SettingsText(string[] vals)
    {
        return String.Join("\r\n", settingNames.Select((key, i) => key + "=" + vals[i]))
            + "\r\nHeight step="
            + heightStep
            + "\r\nDrift="
            + driftMode
            + "\r\nLock mask="
            + String.Concat(locks.Select(b => b ? "1" : "0"));
    }

    string[] LoadTargets()
    {
        driftMode = false;
        locks = new bool[Setting.Count];
        heightStep = "";
        string[] t = new string[settingNames.Length];
        if (carFolder != "" && Directory.Exists(carFolder))
            try
            {
                string file = Directory
                    .GetFiles(carFolder, "Settings *.txt")
                    .OrderByDescending(x => x)
                    .FirstOrDefault();
                if (file != null)
                    foreach (string row in File.ReadAllLines(file))
                    {
                        string[] s = row.Split('=');
                        if (s.Length == 2 && s[0] == "Lock mask" && s[1].Length == Setting.Count)
                            locks = s[1].Select(x => x == '1').ToArray();
                        if (s.Length == 2 && s[0] == "Drift")
                            driftMode = s[1] == "True";
                        if (s.Length == 2 && s[0] == "Height step")
                            heightStep = s[1];
                        int i = Array.IndexOf(settingNames, s[0]);
                        double parsed;
                        if (
                            i >= 0
                            && s.Length == 2
                            && double.TryParse(s[1], NumberStyles.Float, Invariant, out parsed)
                            && !double.IsNaN(parsed)
                            && !double.IsInfinity(parsed)
                        )
                            t[i] = s[1];
                    }
            }
            catch (Exception e)
            {
                ReportProblem(e);
            }
        return t;
    }

    static string FormatPressure(string val)
    {
        double d;
        return double.TryParse(val, NumberStyles.Float, Invariant, out d)
            ? String.Format("{0:0.0} psi  /  {1:0.00} bar", d, d / 14.503774)
            : "Not set";
    }
}

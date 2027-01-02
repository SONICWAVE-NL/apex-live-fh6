using System;
using System.IO;

partial class Apex
{
    readonly string garageRoot;

    static string Stamp()
    {
        return DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff");
    }

    // Replaces a file in one step, so a crash cannot leave it half written.
    static void WriteSafe(string file, string body)
    {
        string tmp = file + ".tmp";
        File.WriteAllText(tmp, body);
        if (File.Exists(file))
            File.Replace(tmp, file, null);
        else
            File.Move(tmp, file);
    }

    string DefaultSheet()
    {
        return "ROAD GRIP  /  suggested baseline only. Replace with actual values.\r\n"
            + carId
            + "\r\nName / build: \r\nTires (psi) F/R: 28 / 28\r\nFinal drive: \r\nGear ratios: \r\nCamber: -1.7 / -1.2\r\nToe: 0 / 0\r\nCaster: 6\r\nAnti-roll bars: 24 / 28\r\nSprings: \r\nHeight: 20% / 20% of range\r\nRebound: 10 / 10\r\nBump: 6 / 6\r\nAero: 75% / 60% of range\r\nBrakes: 50% / 100%\r\nDiff front accel / decel if fitted: 25 / 10\r\nDiff rear accel / decel if fitted: 60 / 20\r\nAWD rear split: 68%\r\nNotes: ";
    }

    static string ReadBuild(string dir)
    {
        string path = Path.Combine(dir, "Calculator draft.txt");
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }

    static void SaveBuild(string dir, string details, string inputs, bool version)
    {
        if (details.Length > 24000 || inputs.Length > 4096)
            throw new InvalidDataException("Calculator response too long");
        WriteSafe(Path.Combine(dir, "Calculator.json"), inputs);
        WriteSafe(Path.Combine(dir, "Calculator draft.txt"), details);
        if (version)
            WriteSafe(Path.Combine(dir, "Build " + Stamp() + ".txt"), details);
    }
}

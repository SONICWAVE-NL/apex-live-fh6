using System;
using System.IO;
using System.Linq;
using System.Text;

partial class Apex
{
    void SaveRun()
    {
        if (runFile == "")
            return;
        try
        {
            SaveTrack();
            FlushCsv();
            RecordProposal();
            string body = RunReport();
            WriteSafe(runFile, body);
            if (frames >= 600 && step != 0 && savedAdvice != advice)
            {
                File.WriteAllText(
                    Path.Combine(carFolder, Path.GetFileName(runFile).Replace("Test ", "Plan ")),
                    body + "\r\nSuggested change only. Check against the current in-game setup."
                );
                savedAdvice = advice;
            }
        }
        catch (Exception e)
        {
            ReportProblem(e);
        }
    }

    string RunReport()
    {
        return carName
            + "\r\n"
            + carId
            + "\r\nSaved targets: "
            + LatestFile("Settings *.txt")
            + "\r\nLatest sheet at save: "
            + LatestFile("Tune *.txt")
            + "\r\n\r\n"
            + DateTime.Now.ToString("s")
            + "   /   "
            + (frames >= 600 ? "TESTED" : "Collecting")
            + "\r\n"
            + StatisticsSummary().Replace("\n", "\r\n")
            + "\r\n"
            + RunSummary()
            + ReportText()
            + PatternReport()
            + "\r\n"
            + String.Join("\r\n", Compare())
            + "\r\n\r\nCalculator draft at start (unverified)\r\n"
            + linkedBuild;
    }

    string LatestFile(string pattern)
    {
        return Path.GetFileName(Directory.GetFiles(carFolder, pattern).OrderByDescending(x => x).FirstOrDefault());
    }

    string RunSummary()
    {
        if (frames < 600)
            return "Still collecting data. Drive above 35 km/h for " + (600 - frames) + " more readings.";
        var plan = BuildProposal().cards.Where(c => !String.IsNullOrEmpty(c.to)).ToList();
        if (plan.Count == 0)
            return "Cause unresolved. Report where grip breaks, then repeat the same turn or acceleration test.";
        return "Settings to test one at a time in FH6\r\n"
            + String.Join("\r\n", plan.Select(c => c.setting + "   " + c.from + " → " + c.to + "   " + c.reason));
    }

    string PatternReport()
    {
        string text = "\r\n\r\nWhat happened during the run\r\n";
        if (activePatterns.Count == 0)
            text += frames < 600 ? "Collecting samples\r\n" : "No recurring issues above the warning thresholds\r\n";
        foreach (var f in activePatterns.Values)
        {
            text +=
                Describe(f.Name) + "   " + DescribeFrequency(f.Name, f.Evidence) + "\r\n" + Tip(f.Name) + "\r\n\r\n";
        }
        for (int i = 0; i < 4; i++)
            text +=
                wheelNames[i]
                + "   High travel "
                + Percent(bottomedSamples[i], frames)
                + "   Hot "
                + Percent(hotSamples[i], frames)
                + "   High slip "
                + Percent(slidingSamples[i], frames)
                + "\r\n";
        return text + "\r\nGrip events\r\n" + EpisodeReport() + "\r\nSettings entered at run start\r\n" + baseline;
    }

    // Sampled telemetry, written next to the run report
    readonly StringBuilder csvBuffer = new StringBuilder();

    void BufferCsvRow(byte[] p)
    {
        csvBuffer.AppendFormat(
            Invariant,
            "{0},{1:F1},{2:F0},{3},{4},{5},{6},{7:F2}",
            BitConverter.ToUInt32(p, Packet.Timestamp),
            ReadFloat(p, Packet.Speed) * 3.6,
            ReadFloat(p, Packet.Rpm),
            p[Packet.Gear],
            p[Packet.Throttle],
            p[Packet.Brake],
            (sbyte)p[Packet.Steer],
            ReadFloat(p, Packet.LateralAccel)
        );
        foreach (
            int channel in new[]
            {
                Packet.SuspensionTravel,
                Packet.CombinedSlip,
                Packet.TireTemp,
                Packet.SlipAngle,
                Packet.SlipRatio,
            }
        )
            for (int i = 0; i < 4; i++)
            {
                double value = ReadFloat(p, channel + i * 4);
                csvBuffer.AppendFormat(Invariant, ",{0:F3}", channel == Packet.TireTemp ? (value - 32) / 1.8 : value);
            }
        csvBuffer.AppendFormat(Invariant, ",{0:F3}", ReadFloat(p, Packet.YawRate));
        csvBuffer.Append(",").AppendLine(grip);
    }

    void FlushCsv()
    {
        if (csvBuffer.Length == 0 || runFile == "")
            return;
        string path = Path.ChangeExtension(runFile, "csv");
        if (!File.Exists(path))
            File.WriteAllText(
                path,
                "packet_ms,kmh,rpm,gear,throttle,brake,steer,lateral_ms2,travel_fl,travel_fr,travel_rl,travel_rr,slip_fl,slip_fr,slip_rl,slip_rr,tempC_fl,tempC_fr,tempC_rl,tempC_rr,slipAngleFL,slipAngleFR,slipAngleRL,slipAngleRR,ratioFL,ratioFR,ratioRL,ratioRR,yawRate,grip\r\n"
            );
        File.AppendAllText(path, csvBuffer.ToString());
        csvBuffer.Clear();
    }
}

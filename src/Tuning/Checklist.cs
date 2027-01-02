using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

partial class Apex
{
    // The recommendations of a finished test, which ones the driver applied, and the rates measured before.
    class Review
    {
        public string source,
            signature;
        public List<Card> cards;
        public List<int> chosen;
        public Dictionary<string, double> before;

        public Review() { }
    }

    Review review; // finished test waiting for the driver
    Review comparison; // previous test to compare the current run with

    string reviewPath
    {
        get { return Path.Combine(carFolder, "Checklist.json"); }
    }

    string comparePath
    {
        get { return Path.Combine(carFolder, "Comparison.json"); }
    }

    string SettingsSignature()
    {
        return SettingsText(targets);
    }

    Review LoadReview(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            var data = Json.Deserialize<Review>(File.ReadAllText(path));
            return data != null && data.signature == SettingsSignature() ? data : null;
        }
        catch (Exception e)
        {
            ReportProblem(e);
            return null;
        }
    }

    void ResumeReview()
    {
        review = LoadReview(reviewPath);
        comparison = LoadReview(comparePath);
        RefreshOldReview();
    }

    void CreateChecklist()
    {
        var p = BuildProposal();
        review = new Review
        {
            source = Path.GetFileName(runFile),
            signature = SettingsSignature(),
            cards = p.cards,
            chosen = new List<int>(),
            before = p.cards.ToDictionary(c => c.field.ToString(), c => MeasuredRate(c.field)),
        };
        WriteSafe(reviewPath, Json.Serialize(review));
    }

    void SelectChecks(int[] ids)
    {
        if (review == null || review.signature != SettingsSignature())
            throw new Exception("Finish the current test first.");
        var allowed = review.cards.Where(c => c.to != "" && !locks[c.field]).Select(c => c.field).ToList();
        if (ids.Any(i => !allowed.Contains(i)))
            throw new Exception("This change is no longer available.");
        review.chosen = ids.Distinct().ToList();
        WriteSafe(reviewPath, Json.Serialize(review));
    }

    void SaveChecks()
    {
        if (review == null || review.chosen.Count == 0)
            throw new Exception("Check at least one setting.");
        var rec = review;
        var copy = (string[])targets.Clone();
        var report = new List<string> { carName, carId, "Based on " + rec.source, "Checked by driver. Verify in FH6." };
        foreach (var c in rec.cards)
        {
            bool yes = rec.chosen.Contains(c.field);
            if (yes)
                copy[c.field] = c.to;
            report.Add(
                (yes ? "[x] " : "[ ] ")
                    + c.setting
                    + "  "
                    + c.from
                    + " → "
                    + (c.to == "" ? c.change : c.to)
                    + "   "
                    + c.title
            );
        }
        BeginSetup(copy, heightStep, locks, driftMode);
        rec.signature = SettingsSignature();
        comparison = rec;
        review = null;
        WriteSafe(comparePath, Json.Serialize(comparison));
        WriteSafe(
            Path.Combine(carFolder, "Checklist " + Stamp() + ".txt"),
            String.Join("\r\n", report) + "\r\n\r\n" + SettingsSignature()
        );
        WriteSafe(reviewPath, "null");
    }

    List<string> Compare()
    {
        var lines = new List<string>();
        if (comparison == null)
            return lines;
        foreach (int i in comparison.chosen)
        {
            double old = comparison.before[i.ToString()],
                now = MeasuredRate(i);
            string label = MetricName(i);
            if (old < 0 || now < 0)
            {
                lines.Add(label + " · Not enough comparable driving yet.");
                continue;
            }
            string trend =
                Math.Abs(now - old) < 2 ? "Similar"
                : now < old ? "Less frequent"
                : "More frequent";
            lines.Add(label + "  " + old.ToString("0.#") + "% → " + now.ToString("0.#") + "%  ·  " + trend);
        }
        return lines;
    }

    // How often the problem behind this setting occurred, in percent. -1 without enough samples.
    double MeasuredRate(int i)
    {
        if (IsGear(i))
        {
            var p = evidence.gears[i - 2];
            return p.samples >= 5 && p.attempts >= 2 ? 100.0 * p.hits / p.samples : -1;
        }
        int n = 0,
            total = 0,
            min = 0;
        switch (i)
        {
            case Setting.FrontAntiRoll:
            case Setting.RearAntiRoll:
                n = i == Setting.FrontAntiRoll ? understeerSamples : oversteerSamples;
                total = cornerSamples;
                min = 180;
                break;
            case Setting.FrontHeight:
            case Setting.RearHeight:
                n = i == Setting.FrontHeight ? frontBottomed : rearBottomed;
                total = frames;
                min = 600;
                break;
            case Setting.BrakePressure:
                n = lockupSamples;
                total = brakeSamples;
                min = 90;
                break;
            case Setting.FrontAccel:
                n = frontSpinSamples;
                total = frontPowerSamples;
                min = 150;
                break;
            case Setting.RearAccel:
                n = rearSpinSamples;
                total = powerSamples;
                min = 150;
                break;
        }
        return total > 0 && total >= min ? 100.0 * n / total : -1;
    }

    string MetricName(int i)
    {
        if (IsGear(i))
            return "Straight wheelspin in " + settingNames[i];
        if (i == Setting.FrontAntiRoll || i == Setting.RearAntiRoll)
            return i == Setting.FrontAntiRoll ? "Front push in turns" : "Rear slip in turns";
        if (i == Setting.FrontHeight || i == Setting.RearHeight)
            return i == Setting.FrontHeight ? "Front suspension at limit" : "Rear suspension at limit";
        if (i == Setting.BrakePressure)
            return "Possible lock while braking";
        return i == Setting.FrontAccel ? "Front wheelspin under power" : "Rear wheelspin under power";
    }

    // Checklists from older versions lack gear trials. Rebuild one from the saved CSV.
    void RefreshOldReview()
    {
        if (
            review == null
            || review.source == null
            || Path.GetFileName(review.source) != review.source
            || review.cards.Any(c => !String.IsNullOrEmpty(c.to))
        )
            return;
        try
        {
            var old = new Evidence();
            old.ReadCsv(Path.Combine(carFolder, Path.ChangeExtension(review.source, ".csv")));
            var card = GearTrial(old);
            if (card == null)
                return;
            review.cards.Insert(0, card);
            Pull p = old.gears[card.field - 2];
            review.before[card.field.ToString()] = 100.0 * p.hits / p.samples;
        }
        catch (IOException ex)
        {
            ReportProblem(ex);
        }
    }
}

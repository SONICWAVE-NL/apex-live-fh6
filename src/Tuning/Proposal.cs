using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

partial class Apex
{
    // One recommendation as shown in Tune. "to" is empty when no value can be proposed.
    class Card
    {
        public Card() { }

        public string title,
            why,
            setting,
            from,
            to,
            change,
            reason;
        public int field,
            priority;
    }

    class Proposal
    {
        public string[] values;
        public List<string> notes = new List<string>();
        public int changes;
        public List<Card> cards = new List<Card>();
    }

    Proposal BuildProposal()
    {
        var result = new Proposal { values = (string[])targets.Clone() };
        Card gear = GearTrial(evidence);
        if (frames < 600 && !incidents.Values.Any(IsRepeated) && gear == null)
            return result;

        foreach (var finding in FindingsBySetting())
        {
            if (!CanAdjust(finding.Field))
                continue;
            Card card = SettingCard(finding);
            result.cards.Add(card);
            if (card.to != "")
                Propose(result, card);
        }
        if (gear != null)
        {
            result.cards.Add(gear);
            Propose(result, gear);
        }
        result.cards = result.cards.OrderBy(c => c.priority).ToList();
        AddNotes(result);
        return result;
    }

    static void Propose(Proposal result, Card card)
    {
        result.values[card.field] = card.to;
        result.changes++;
    }

    // At least two slides that did not follow an abrupt input.
    static bool IsRepeated(Episode e)
    {
        return e.count - e.abrupt >= 2 && e.seconds >= .45;
    }

    // At most one finding per setting. Detected slides replace whole-run patterns.
    IEnumerable<Finding> FindingsBySetting()
    {
        var choices = new Dictionary<int, Finding>();
        if (frames >= 600)
            foreach (var pattern in activePatterns.Values)
                if (!choices.ContainsKey(pattern.Field))
                    choices.Add(pattern.Field, pattern);
        if (driftMode)
            return choices.Values;
        foreach (var item in incidents.Values.OrderByDescending(x => x.seconds))
        {
            if (item.field < 0 || !IsRepeated(item) || item.abrupt * 2 > item.count || item.title.Contains("wheelspin"))
                continue;
            bool antiRoll = item.field == Setting.FrontAntiRoll || item.field == Setting.RearAntiRoll;
            choices[item.field] = new Finding
            {
                Name = item.title,
                Field = item.field,
                Action = antiRoll ? "-0.5" : "-3 points",
                Evidence = item.count + " events, " + item.seconds.ToString("0.0") + " s",
            };
        }
        return choices.Values;
    }

    bool CanAdjust(int field)
    {
        if (locks[field])
            return false;
        if (driftMode && field != Setting.FrontHeight && field != Setting.RearHeight && field != Setting.BrakePressure)
            return false;
        // Wheelspin alone does not justify a differential change. Require slides under power.
        if (field == Setting.FrontAccel || field == Setting.RearAccel)
            return incidents.Values.Any(e =>
                e.field == field && e.title.StartsWith("Power ") && IsRepeated(e) && e.abrupt * 2 <= e.count
            );
        return true;
    }

    Card SettingCard(Finding finding)
    {
        int i = finding.Field;
        string next = NextValue(i, finding.Action);
        int order =
            i == Setting.BrakePressure ? 0
            : i == Setting.FrontHeight || i == Setting.RearHeight ? 1
            : i >= Setting.FrontAccel ? 2
            : i >= Setting.FrontAntiRoll ? 3
            : 5;
        return new Card
        {
            field = i,
            title = finding.Name,
            setting = settingNames[i],
            why = finding.Evidence,
            from = targets[i] ?? "—",
            to = next,
            change = finding.Action,
            reason = ExplainSetting(i),
            priority = order + (next == "" ? 20 : 0),
        };
    }

    // The value to try next, or "" when the current value is unknown or already at its limit.
    string NextValue(int i, string action)
    {
        string old = targets[i],
            next = ProposedValue(old, action);
        double height,
            step;
        if (
            (i == Setting.FrontHeight || i == Setting.RearHeight)
            && double.TryParse(old, NumberStyles.Float, Invariant, out height)
            && double.TryParse(heightStep, NumberStyles.Float, Invariant, out step)
            && step > 0
        )
            next = (height + 2 * step).ToString("0.####", Invariant);
        if ((i == Setting.FrontAntiRoll || i == Setting.RearAntiRoll) && next != "" && double.Parse(old, Invariant) < 1)
            next = "";
        return next == old ? "" : next;
    }

    static string ProposedValue(string value, string change)
    {
        double n;
        if (!double.TryParse(value, NumberStyles.Float, Invariant, out n))
            return "";
        if (change == "-0.5")
            n = Math.Max(1, n - .5);
        else if (change == "-3 points")
            n = Math.Max(0, n - 3);
        else
            return "";
        return n.ToString("0.##", Invariant);
    }

    static string ExplainSetting(int i)
    {
        switch (i)
        {
            case Setting.FrontAntiRoll:
                return "Soften the front bar slightly. Check whether the car holds a tighter line at the same entry speed.";
            case Setting.RearAntiRoll:
                return "Soften the rear bar slightly. Check whether the rear stays settled as you turn.";
            case Setting.FrontAccel:
            case Setting.RearAccel:
                return "Lower this value and accelerate smoothly through the same turn. Check whether the car stays on your line.";
            case Setting.BrakePressure:
                return "Try less brake pressure. Retest the same braking zone with the same assists.";
            case Setting.FrontHeight:
            case Setting.RearHeight:
                return "Allow more suspension travel. Check for full compression on the same bumps.";
            default:
                return "Check the tire temperature and driving line. Slip alone cannot establish a pressure change.";
        }
    }

    void AddNotes(Proposal result)
    {
        if (result.cards.Count == 0)
            result.notes.Add(
                "Cause unresolved. Repeat the same corner twice and report when grip breaks. For straight-line wheelspin, enter your ratios and repeat two pulls in the affected gear."
            );
        foreach (var item in incidents.Values.OrderByDescending(x => x.seconds).Take(5))
        {
            if (item.abrupt > 0)
                result.notes.Add(
                    item.title
                        + " followed a sharp input "
                        + item.abrupt
                        + " time(s). Repeat with smoother inputs before adjusting."
                );
            if (item.field < 0)
                result.notes.Add(
                    item.title
                        + " for "
                        + item.seconds.ToString("0.0")
                        + " s. "
                        + (
                            item.title.StartsWith("Four")
                                ? "Try less entry speed before changing balance."
                                : "Compare a clean run on dry pavement."
                        )
                );
        }
        if (driftMode)
            result.notes.Add("Drift practice. Lateral slip and wheelspin are logged without grip corrections.");
        if (cornerSamples < 180)
            result.notes.Add("Collect more loaded corners to assess handling balance.");
        if (powerSamples < 150 && frontPowerSamples < 150)
            result.notes.Add("More high-throttle exits needed to assess traction.");
        if (brakeSamples < 90)
            result.notes.Add("Braking coverage is limited.");
    }

    void RecordProposal()
    {
        if (frames < 600 || targets == null || !targets.Any(x => !String.IsNullOrEmpty(x)))
            return;
        var r = BuildProposal();
        string file = Path.Combine(carFolder, Path.GetFileName(runFile).Replace("Test ", "AutoTune "));
        WriteSafe(
            file,
            carName
                + "\r\n"
                + carId
                + "\r\n"
                + Path.GetFileName(runFile)
                + "   /   "
                + frames
                + " samples\r\n"
                + (finished ? "Finished" : "Run snapshot")
                + "   /   Road grip   /   Manual transfer to FH6\r\n"
                + String.Join(
                    "\r\n",
                    r.cards.Select(c =>
                        c.title
                        + " | "
                        + c.why
                        + " | "
                        + c.setting
                        + " "
                        + c.from
                        + " → "
                        + (c.to == "" ? c.change : c.to)
                        + " | "
                        + c.reason
                    )
                )
                + "\r\n"
                + String.Join("\r\n", r.notes)
                + "\r\n\r\nProposed settings\r\n"
                + SettingsText(r.values)
                + "\r\n\r\nOriginal settings\r\n"
                + baseline
        );
    }
}

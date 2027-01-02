using System;
using System.Globalization;

partial class Apex
{
    // Suggests a slightly taller gear when both rear tires repeatedly spin on a straight.
    Card GearTrial(Evidence e)
    {
        if (!carId.EndsWith("RWD") || driftMode)
            return null;
        for (int gear = 1; gear <= 10; gear++)
        {
            Pull p = e.gears[gear];
            int i = gear + Setting.FinalDrive;
            if (locks[i] || p.passes < 2 || p.hits < 3 || p.samples < 5 || p.hits < .35 * p.samples)
                continue;
            double old,
                lower;
            if (!double.TryParse(targets[i], NumberStyles.Float, Invariant, out old) || old <= .1)
                continue;
            double fractionSpinning = (double)p.hits / p.samples;
            double trial = Math.Round(old * (1 - .03 * fractionSpinning), 2);
            if (trial >= old || trial < .1)
                continue;
            if (
                i < Setting.LastGear
                && double.TryParse(targets[i + 1], NumberStyles.Float, Invariant, out lower)
                && trial <= lower
            )
                continue;
            if (comparison != null && comparison.chosen.Contains(i))
                continue;
            return new Card
            {
                field = i,
                setting = settingNames[i],
                from = targets[i],
                to = trial.ToString("0.00", Invariant),
                title = "Both rear tires spun in gear " + gear,
                change = "trial",
                priority = 9,
                why =
                    p.hits
                    + " of "
                    + p.samples
                    + " sampled readings across "
                    + p.passes
                    + " separate bursts, "
                    + p.low.ToString("0")
                    + "–"
                    + p.high.ToString("0")
                    + " km/h.",
                reason =
                    "A taller gear reduces wheel torque at the same engine torque. Repeat three straight pulls in gear "
                    + gear
                    + ". Keep it only if spin drops without hurting acceleration.",
            };
        }
        return null;
    }
}

using System.Collections.Generic;

partial class Apex
{
    // A problem that stays above its warning threshold across the whole run.
    class Finding
    {
        public string Name,
            Evidence,
            Action;
        public int Field;
    }

    readonly Dictionary<string, Finding> activePatterns = new Dictionary<string, Finding>();

    void ClearPatterns()
    {
        csvBuffer.Clear();
        activePatterns.Clear();
        events.Clear();
        logVersion++;
        ClearStatistics();
    }

    void EvaluatePatterns()
    {
        if (frames < 600)
            return;
        UpdatePattern(
            "Front compression",
            frontBottomed > .03 * frames,
            Setting.FrontHeight,
            "+2 clicks",
            frontBottomed,
            frames
        );
        UpdatePattern(
            "Rear compression",
            rearBottomed > .03 * frames,
            Setting.RearHeight,
            "+2 clicks",
            rearBottomed,
            frames
        );
        UpdatePattern(
            "Possible understeer",
            cornerSamples >= 180 && understeerSamples - oversteerSamples > .15 * cornerSamples,
            Setting.FrontAntiRoll,
            "-0.5",
            understeerSamples,
            cornerSamples
        );
        UpdatePattern(
            "Possible oversteer",
            cornerSamples >= 180 && oversteerSamples - understeerSamples > .15 * cornerSamples,
            Setting.RearAntiRoll,
            "-0.5",
            oversteerSamples,
            cornerSamples
        );
        UpdatePattern(
            "Rear slip on power",
            powerSamples >= 150 && rearSpinSamples > .2 * powerSamples,
            Setting.RearAccel,
            "-3 points",
            rearSpinSamples,
            powerSamples
        );
        UpdatePattern(
            "Front slip on power",
            frontPowerSamples >= 150 && frontSpinSamples > .2 * frontPowerSamples,
            Setting.FrontAccel,
            "-3 points",
            frontSpinSamples,
            frontPowerSamples
        );
        UpdatePattern(
            "Possible wheel lock",
            brakeSamples >= 90 && lockupSamples > .10 * brakeSamples,
            Setting.BrakePressure,
            "-3 points",
            lockupSamples,
            brakeSamples
        );
        for (int i = 0; i < 4; i++)
        {
            string wheel = new[] { "FL", "FR", "RL", "RR" }[i];
            UpdatePattern(
                wheel + " hot (115°C+)",
                hotSamples[i] > .15 * frames,
                i / 2,
                "Check heat",
                hotSamples[i],
                frames
            );
            UpdatePattern(
                wheel + " high combined slip",
                slidingSamples[i] > .2 * frames,
                i / 2,
                "Check grip",
                slidingSamples[i],
                frames
            );
        }
    }

    void UpdatePattern(string name, bool active, int field, string change, int hits, int samples)
    {
        string proof = Percent(hits, samples) + "  (" + hits + "/" + samples + ")";
        Finding item;
        if (activePatterns.TryGetValue(name, out item))
        {
            item.Evidence = proof;
            if (active)
                return;
            activePatterns.Remove(name);
        }
        else
        {
            if (!active)
                return;
            activePatterns[name] = new Finding
            {
                Name = name,
                Field = field,
                Action = change,
                Evidence = proof,
            };
        }
        AddEntry(PatternEntry(name, proof, !active));
    }
}

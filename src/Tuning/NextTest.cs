using System;

partial class Apex
{
    // The single change described in a run's Plan file. "step" is in slider clicks, 0 for no change.
    int step;
    string advice = "",
        savedAdvice = "";

    void Recommend()
    {
        step = 0;
        advice = "Drive above 35 km/h for 600 samples. Include several corners and hard exits.";
        if (frames >= 600)
        {
            if (Math.Max(frontBottomed, rearBottomed) > .03 * frames)
            {
                step = 2;
                advice =
                    "Frequent full compression. Springs > "
                    + (frontBottomed >= rearBottomed ? "front" : "rear")
                    + " ride height";
            }
            else if (powerSamples >= 150 && rearSpinSamples > .2 * powerSamples)
            {
                step = -3;
                advice =
                    "High rear slip under power ("
                    + Percent(rearSpinSamples, powerSamples)
                    + "). Differential > rear acceleration";
            }
            else if (cornerSamples >= 180 && Math.Abs(understeerSamples - oversteerSamples) > .15 * cornerSamples)
            {
                step = -5;
                advice = (
                    understeerSamples > oversteerSamples
                        ? "Possible understeer. Anti-roll bars > front"
                        : "Possible oversteer. Anti-roll bars > rear"
                );
            }
            else
                advice =
                    cornerSamples < 180
                        ? "Collect more loaded corners. Avoid heavy braking through the turn."
                        : "No consistent imbalance detected. Keep this setup and compare lap times.";
        }
    }
}

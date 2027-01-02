using System;

partial class Apex
{
    // Plain-language text for the grip detector's and run patterns' internal names.
    static readonly string[] wheelNames = { "front-left", "front-right", "rear-left", "rear-right" };

    static string Describe(string key)
    {
        string[] pair = key.Split(new[] { " · " }, StringSplitOptions.None);
        string name = pair[0],
            phase = pair.Length > 1 ? pair[1] : "";
        string when =
            phase == "entry" ? " entering a turn"
            : phase == "exit" ? " leaving a turn"
            : phase == "mid-corner" ? " mid-turn"
            : phase == "straight" ? " on a straight"
            : "";
        for (int i = 0; i < 4; i++)
        {
            string wheel = new[] { "FL ", "FR ", "RL ", "RR " }[i];
            if (name.StartsWith(wheel))
                return "The "
                    + wheelNames[i]
                    + " tire "
                    + (name.Contains("hot") ? "reached 115°C or more" : "showed high slip");
        }
        if (name.Contains("understeer"))
            return "The front tires pushed wide" + when;
        if (name.Contains("oversteer"))
            return "The rear slid sideways" + when;
        if (name == "Rear wheelspin" || name == "Rear slip on power")
            return "The rear tires spun under power" + when;
        if (name == "Front wheelspin" || name == "Front slip on power")
            return "The front tires spun under power" + when;
        if (name == "Four-wheel slide")
            return "All four tires slid" + when;
        if (name == "Front compression" || name == "Rear compression")
            return (name.StartsWith("Front") ? "Front" : "Rear") + " suspension nearly bottomed out";
        if (name == "Possible wheel lock" || name == "Brake lock")
            return "A wheel may have locked while braking" + when;
        if (name == "Grip loss")
            return "The tires lost grip" + when;
        if (name == "Sustained drift")
            return "The car held a drift" + when;
        if (name == "Stable")
            return "Grip looks steady";
        if (name.StartsWith("Near limit"))
            return "Approaching the grip limit";
        return name;
    }

    static string Tip(string key, bool abrupt = false)
    {
        if (key.Contains("hot"))
            return "Let the tires cool. Repeat the run before changing pressure.";
        if (key.Contains("combined slip"))
            return "Check the track for slides or wheelspin. Slip alone cannot tell you which pressure to use.";
        if (key.Contains("compression"))
            return "Check for bumps or curbs. If it repeats on smooth pavement, review ride height in Tune.";
        if (key.Contains("lock"))
            return "Brake more gradually and compare the same braking zone.";
        if (key.Contains("Lift oversteer"))
            return "Ease off the accelerator more gradually before turning.";
        if (key.Contains("understeer"))
            return "Slow down before the turn and steer smoothly. Check whether the car holds its line.";
        if (key.Contains("Power oversteer") || key.Contains("wheelspin") || key.Contains("slip on power"))
            return "Add throttle more gradually. Check whether the tires still spin.";
        if (key.Contains("oversteer"))
            return "Make one smooth steering input and hold steady throttle through the turn.";
        if (key.Contains("Four-wheel"))
            return "Try a lower entry speed on the same line. Check for water or curbs.";
        if (key.Contains("drift"))
            return "If you intended to drift, no adjustment is needed.";
        return abrupt
            ? "Repeat with smoother steering and pedals."
            : "Repeat this section on a dry road to see whether it happens again.";
    }

    static string DescribeFrequency(string key, string proof)
    {
        string pct = proof.Split(' ')[0];
        string group =
            key.Contains("on power") ? "high-throttle"
            : key.Contains("lock") ? "braking"
            : key.Contains("steer") ? "cornering"
            : "driving";
        return pct + " of " + group + " readings";
    }
}

using System;
using System.Linq;

partial class Apex
{
    // Counters for the current run. Each problem count is compared with the samples in which it could occur.
    int cornerSamples,
        understeerSamples,
        oversteerSamples;
    int frontBottomed,
        rearBottomed;
    int powerSamples,
        rearSpinSamples;
    int frontPowerSamples,
        frontSpinSamples;
    int brakeSamples,
        lockupSamples;

    // Per wheel: front left, front right, rear left, rear right
    int[] hotSamples = new int[4],
        slidingSamples = new int[4],
        bottomedSamples = new int[4];

    void ClearStatistics()
    {
        cornerSamples = understeerSamples = oversteerSamples = 0;
        frontBottomed = rearBottomed = 0;
        powerSamples = rearSpinSamples = 0;
        frontPowerSamples = frontSpinSamples = 0;
        brakeSamples = lockupSamples = 0;
        hotSamples = new int[4];
        slidingSamples = new int[4];
        bottomedSamples = new int[4];
    }

    // "clean" is false while the grip detector sees a disturbance such as a kerb, a jump or an abrupt input.
    void CountSamples(byte[] p, int drive, bool clean)
    {
        CountWheels(p);
        if (!clean)
            return;

        double frontTravel = Math.Max(
            ReadFloat(p, Packet.SuspensionTravel),
            ReadFloat(p, Packet.SuspensionTravel + Packet.FrontRight)
        );
        double rearTravel = Math.Max(
            ReadFloat(p, Packet.SuspensionTravel + Packet.RearLeft),
            ReadFloat(p, Packet.SuspensionTravel + Packet.RearRight)
        );
        if (frontTravel > .985)
            frontBottomed++;
        if (rearTravel > .985)
            rearBottomed++;

        if (Math.Abs(ReadFloat(p, Packet.LateralAccel)) > 4 && p[Packet.Brake] < 30)
        {
            double front = AxleMean(p, Packet.SlipAngle),
                rear = AxleMean(p, Packet.SlipAngle + Packet.RearLeft);
            cornerSamples++;
            if (front > .8 && front > 1.3 * rear)
                understeerSamples++;
            if (rear > .8 && rear > 1.3 * front)
                oversteerSamples++;
        }

        bool fullPower = p[Packet.Throttle] > 190 && p[Packet.Brake] < 10;
        if (fullPower && drive != FrontWheelDrive)
        {
            powerSamples++;
            if (AxleMean(p, Packet.SlipRatio + Packet.RearLeft) > 1.1)
                rearSpinSamples++;
        }
        if (fullPower && drive != RearWheelDrive)
        {
            frontPowerSamples++;
            if (AxleMean(p, Packet.SlipRatio) > 1.1)
                frontSpinSamples++;
        }

        if (p[Packet.Brake] > 150 && p[Packet.Handbrake] == 0)
        {
            brakeSamples++;
            if (Enumerable.Range(0, 4).Any(i => Math.Abs(ReadFloat(p, Packet.WheelSpeed + 4 * i)) < 2))
                lockupSamples++;
        }
    }

    void CountWheels(byte[] p)
    {
        for (int i = 0; i < 4; i++)
        {
            int wheel = i * 4;
            if (ReadFloat(p, Packet.TireTemp + wheel) >= 239)
                hotSamples[i]++; // 115 °C in Fahrenheit
            if (Math.Abs(ReadFloat(p, Packet.CombinedSlip + wheel)) >= 1.1)
                slidingSamples[i]++;
            if (ReadFloat(p, Packet.SuspensionTravel + wheel) > .985)
                bottomedSamples[i]++;
        }
    }

    static string Percent(int n, int total)
    {
        return total == 0 ? "—" : (100.0 * n / total).ToString("0.0") + "%";
    }

    string StatisticsSummary()
    {
        return String.Format(
            "{0} moving samples   /   {1} corner samples   /   {2} high-power samples\nFront slip bias {3}    Rear {4}    Near full travel F/R {5} / {6}",
            frames,
            cornerSamples,
            powerSamples,
            Percent(understeerSamples, cornerSamples),
            Percent(oversteerSamples, cornerSamples),
            Percent(frontBottomed, frames),
            Percent(rearBottomed, frames)
        );
    }
}

using System;
using System.IO;

partial class Apex
{
    Route route = new Route();

    string RouteFile()
    {
        return Path.ChangeExtension(runFile, "track");
    }

    void SaveTrack()
    {
        if (runFile == "" || route.pts.Count == 0)
            return;
        try
        {
            route.Save(RouteFile());
        }
        catch (Exception e)
        {
            ReportProblem(e);
        }
    }

    void SampleTrack(byte[] p, double v)
    {
        double x = ReadFloat(p, Packet.PositionX),
            y = ReadFloat(p, Packet.PositionY),
            z = ReadFloat(p, Packet.PositionZ);
        if (!(Math.Abs(x) < 1000000 && Math.Abs(y) < 1000000 && Math.Abs(z) < 1000000))
            return;
        int n = route.pts.Count;
        if (n == 0 && v < 2)
            return;
        var q = new Sample
        {
            ms = BitConverter.ToUInt32(p, Packet.Timestamp),
            x = x,
            y = y,
            z = z,
            speed = v,
            gas = p[Packet.Throttle] * 100 / 255,
            brake = p[Packet.Brake] * 100 / 255,
            gear = p[Packet.Gear],
        };
        if (v >= 35)
        {
            if (grip == activeLabel && active != "")
                q.issue = grip;
            if (grip == "Unloaded suspension")
                q.issue = grip;
        }
        for (int i = 0; i < 4; i++)
        {
            int j = i * 4;
            q.wheels[i] = Math.Abs(ReadFloat(p, Packet.CombinedSlip + j));
            q.wheels[4 + i] = ReadFloat(p, Packet.SuspensionTravel + j) * 100;
            q.wheels[8 + i] = (ReadFloat(p, Packet.TireTemp + j) - 32) / 1.8;
            if (v >= 35 && q.wheels[4 + i] > 98.5)
                q.flags |= 1;
            if (v >= 35 && q.wheels[8 + i] >= 115)
                q.flags |= 2;
        }
        if (q.issue == "")
            q.issue =
                (q.flags & 1) != 0 ? "Full compression"
                : (q.flags & 2) != 0 ? "Hot tire"
                : "";
        if (n > 0)
        {
            var lastPoint = route.pts[n - 1];
            double d = q.Distance(lastPoint);
            uint elapsed = unchecked(q.ms - lastPoint.ms);
            if (d < .4 && lastPoint.issue == q.issue && lastPoint.flags == q.flags)
                return;
            q.gap =
                route.split
                || elapsed > 1800
                || d > Math.Max(12, 5 + Math.Max(v, lastPoint.speed) / 3.6 * elapsed * .0015);
            if (!q.gap && d < 3 && elapsed < 170 && lastPoint.issue == q.issue && lastPoint.flags == q.flags)
                return;
        }
        route.split = false;
        route.Add(q);
        if (route.pts.Count - route.saved >= 80)
            SaveTrack();
    }
}

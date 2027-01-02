using System;
using System.Linq;

partial class Apex
{
    void TestGrip()
    {
        Reset();
        byte[] p = new byte[324];
        p[Packet.IsDriving] = 1;
        p[Packet.Drivetrain] = 1;
        WriteFloat(p, Packet.Speed, 30);
        WriteFloat(p, Packet.LateralAccel, 6);
        WriteFloat(p, Packet.SlipAngle + Packet.RearLeft, 1.3f);
        WriteFloat(p, Packet.SlipAngle + Packet.RearRight, 1.3f);
        p[Packet.Throttle] = 204;
        for (int i = 0; i < 100; i++)
        {
            BitConverter.GetBytes(i * 20).CopyTo(p, Packet.Timestamp);
            bool slide = i < 16 || i >= 60 && i < 80;
            WriteFloat(p, Packet.SlipAngle + Packet.RearLeft, slide ? 1.3f : 0);
            WriteFloat(p, Packet.SlipAngle + Packet.RearRight, slide ? 1.3f : 0);
            ReadPacket(p);
        }
        if (incidents.Count != 1 || incidents.Values.First().count != 2 || incidents.Values.First().field != 34)
            throw new Exception("Slide detection");
        frames = 600;
        var plan = BuildProposal();
        if (plan.changes != 1 || plan.cards[0].field != 34)
            throw new Exception("Repeat slide");
        locks[34] = true;
        if (BuildProposal().changes != 0)
            throw new Exception("Locked field");
        locks[34] = false;
        Reset();
        WriteFloat(p, Packet.LateralAccel, 0);
        WriteFloat(p, Packet.SlipRatio + Packet.RearLeft, 1.2f);
        WriteFloat(p, Packet.SlipRatio + Packet.RearRight, 1.2f);
        for (int i = 0; i < 30; i++)
        {
            BitConverter.GetBytes(i * 20).CopyTo(p, Packet.Timestamp);
            ReadPacket(p);
        }
        if (!grip.StartsWith("Rear wheelspin"))
            throw new Exception("Wheelspin detection");
        Reset();
        for (int i = 0; i < 40; i++)
        {
            BitConverter.GetBytes(i * 20).CopyTo(p, Packet.Timestamp);
            p[Packet.RumbleStrip] = (byte)(i < 35 ? 1 : 0);
            ReadPacket(p);
        }
        if (incidents.Count != 0)
            throw new Exception("Kerb filter");
        Reset();
        p[Packet.RumbleStrip] = 0;
        WriteFloat(p, Packet.SlipAngle, 1.1f);
        WriteFloat(p, Packet.SlipAngle + Packet.FrontRight, 1.1f);
        WriteFloat(p, Packet.SlipAngle + Packet.RearLeft, 1.1f);
        WriteFloat(p, Packet.SlipAngle + Packet.RearRight, 1.1f);
        for (int i = 0; i < 30; i++)
        {
            BitConverter.GetBytes(i * 20).CopyTo(p, Packet.Timestamp);
            ReadPacket(p);
        }
        if (!grip.StartsWith("Four-wheel"))
            throw new Exception("Four wheel slide");
    }

    void TestTrack()
    {
        Reset();
        var p = new byte[324];
        p[Packet.IsDriving] = 1;
        p[Packet.Drivetrain] = 1;
        p[Packet.Throttle] = 168;
        p[Packet.Gear] = 4;
        WriteFloat(p, Packet.Speed, 33);
        WriteFloat(p, Packet.LateralAccel, 7);
        for (int i = 0; i < 800; i++)
        {
            double t = i * Math.PI / 400;
            BitConverter.GetBytes(50 * i).CopyTo(p, Packet.Timestamp);
            WriteFloat(p, Packet.PositionX, (float)(220 * Math.Sin(t) + 38 * Math.Cos(4 * t)));
            WriteFloat(p, Packet.PositionZ, (float)(139 * Math.Cos(t) + 19 * Math.Sin(3 * t)));
            WriteFloat(p, Packet.PositionY, (float)(25 * Math.Cos(t) + 6 * Math.Sin(t * 5)));
            for (int j = 0; j < 4; j++)
            {
                float value = (i >= 60 && i < 99 && j < 2 || i >= 298 && i < 339 && j >= 2) ? 1.24f : .31f;
                WriteFloat(p, Packet.SlipAngle + j * 4, value);
                WriteFloat(p, Packet.CombinedSlip + j * 4, i >= 520 && i < 554 && j >= 2 ? 1.6f : value);
                WriteFloat(p, Packet.SlipRatio + j * 4, i >= 520 && i < 554 && j >= 2 ? 1.4f : 0);
                WriteFloat(p, Packet.SuspensionTravel + j * 4, i >= 670 && i < 679 && j == 0 ? .999f : .55f);
                WriteFloat(p, Packet.TireTemp + j * 4, 182 + j * 4);
            }
            ReadPacket(p);
        }
        SaveTrack();
        var test = Route.Open(RouteFile());
        if (
            test.pts.Count != route.pts.Count
            || test.bends.Count < 3
            || test.markers.Count < 4
            || !test.pts.Any(m => m.issue.Contains("wheelspin"))
            || !test.pts.Any(m => m.issue.Contains("understeer"))
            || !test.pts.Any(m => m.issue.Contains("oversteer"))
        )
            throw new Exception("Track replay failed");
        using (var view = new Dashboard(this))
            view.PreviewTrack();
        double length = route.pts.Last().dist;
        WriteFloat(p, Packet.PositionX, 8500);
        ReadPacket(p);
        if (!route.pts.Last().gap || route.pts.Last().dist != length)
            throw new Exception("Teleport bridge");
        Reset();
        if (route.pts.Count > 0)
            throw new Exception("Track reset");
    }
}

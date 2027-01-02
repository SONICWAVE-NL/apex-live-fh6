using System;

partial class Apex
{
    void ReadPacket(byte[] p)
    {
        paused = true;
        lastPacket = DateTime.UtcNow;
        if (p.Length != Packet.Length)
        {
            status = "Unexpected packet size " + p.Length + "  /  select Car Dash";
            return;
        }
        if (BitConverter.ToInt32(p, Packet.IsDriving) != 1)
        {
            if (!route.split)
                SaveTrack();
            route.split = true;
            EndGrip();
            status = "Connected   /   menu or paused";
            return;
        }
        int drive = BitConverter.ToInt32(p, Packet.Drivetrain);
        double speed = ReadFloat(p, Packet.Speed) * 3.6;
        if (drive < FrontWheelDrive || drive > AllWheelDrive || !(speed >= 0 && speed < 1500))
            return;

        string car = CarIdentity(p, drive);
        if (carId != car)
            SelectCar(car);
        live = p;
        paused = false;
        status = "LIVE    /    Car Dash   ·   UDP 5300";

        if (finished)
        {
            EndGrip();
            return;
        }
        if (speed < 35)
        {
            EndGrip();
            SampleTrack(p, speed);
            return;
        }

        bool clean = DetectGrip(p, drive);
        SampleTrack(p, speed);
        frames++;
        CountSamples(p, drive, clean);
        if (frames % 6 == 0)
        {
            evidence.AddPacket(p);
            BufferCsvRow(p);
        }
        if (frames % 30 == 0)
            EvaluatePatterns();
        Recommend();
        if (frames % 300 == 0)
            SaveRun();
    }

    static string CarIdentity(byte[] p, int drive)
    {
        return "CAR #"
            + BitConverter.ToInt32(p, Packet.CarId)
            + "     /     PI "
            + BitConverter.ToInt32(p, Packet.PerformanceIndex)
            + "     /     "
            + new[] { "FWD", "RWD", "AWD" }[drive];
    }
}

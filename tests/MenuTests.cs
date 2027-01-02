using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Drives two simulated laps and uses the menu link the way Menu.html does.
// The messages are saved in menu-session.js, which menu-check.html and the demo play back.
partial class Apex
{
    static void TestMenu()
    {
        string garage = Path.Combine(Application.StartupPath, "test-" + Guid.NewGuid().ToString("N"));
        var apex = new Apex(garage);
        var link = new MenuLink(apex, null);
        var sent = new List<string>();
        link.Post = sent.Add;
        Action<string, bool> check = (name, ok) =>
        {
            if (!ok)
                throw new Exception("Menu: " + name + "\n" + String.Join("\n", sent.Skip(sent.Count - 3)));
        };
        Func<string, bool> got = text => sent.Any(m => m.Contains(text));
        Func<object, string> json = o => Json.Serialize(o);

        link.Update();
        check("nothing is sent before the page is ready", sent.Count == 0);
        link.Handle(json(new { cmd = "ready" }));
        check("first messages", got("\"t\":\"prefs\"") && got("Waiting for FH6") && got("\"id\":\"\""));
        link.Handle(json(new { cmd = "save", car = "" }));
        check("no car", got("The car changed"));

        byte[] p = new byte[Packet.Length];
        SimulateLap(p, 0);
        apex.ReadPacket(p);
        sent.Clear();
        link.Update();
        string car = Path.GetFileName(apex.carFolder);
        check("car opened", got("2025 Ford Mustang GTD") && got("\"drive\":\"RWD\""));

        string[] setup = new string[Setting.Count];
        string[] numbers = (
            "28,28.5,3.42,3.1,2.18,1.64,1.28,1.02,0.84,,,,,-1.8,-1.3,0,0,6,26.5,29,92.4,98.1,12.4,12.9,"
            + "10.2,9.8,6.1,5.9,180,260,52,100,,,65,20,"
        ).Split(',');
        for (int i = 0; i < setup.Length; i++)
            setup[i] = numbers[i] == "" ? null : numbers[i];
        string locks = json(new bool[Setting.Count]);
        link.Handle(
            json(
                new
                {
                    cmd = "draft",
                    car = car,
                    values = json(setup),
                    inc = "0.2",
                    locks = locks,
                    drift = "false",
                }
            )
        );
        sent.Clear();
        link.Handle(json(new { cmd = "ready" }));
        check("draft restored", got("-1.8"));
        link.Handle(
            json(
                new
                {
                    cmd = "save",
                    car = "CAR #1",
                    values = json(setup),
                    inc = "",
                    locks = locks,
                    drift = "false",
                }
            )
        );
        check("setup for another car is refused", apex.targets.All(v => v == null));
        link.Handle(
            json(
                new
                {
                    cmd = "save",
                    car = car,
                    values = json(setup),
                    inc = "0.2",
                    locks = locks,
                    drift = "false",
                }
            )
        );
        check("setup saved", apex.targets[34] == "65" && apex.heightStep == "0.2");
        link.Handle(json(new { cmd = "finish", car = car }));
        check("finish too early", got("Collect 600 readings") && !apex.finished);

        // Laps at 60 packets a second. Every fifth update is recorded, which is enough to play back.
        sent.Clear();
        link.Handle(json(new { cmd = "ready" }));
        var drive = new List<string>(sent);
        int lapPackets = 60 * LapSeconds;
        for (int i = 0; i < 2 * lapPackets; i++)
        {
            p = new byte[Packet.Length];
            SimulateLap(p, i);
            apex.ReadPacket(p);
            if (i % 5 != 0 && i != 2 * lapPackets - 1)
                continue;
            sent.Clear();
            link.Update();
            drive.AddRange(sent);
        }
        check("driving is recorded", apex.frames > 3000 && apex.route.pts.Count > 500 && apex.route.bends.Count > 6);
        check("live data", drive.Count(m => m.StartsWith("{\"t\":\"live\"")) > 1000);
        check("invalid numbers stay out", !drive.Any(m => m.Contains("NaN") || m.Contains("Infinity")));
        check("events", apex.events.Any(e => !e.pattern) && drive.Any(m => m.Contains("The rear slid sideways")));
        int points = drive.Where(m => m.StartsWith("{\"t\":\"route\"")).Sum(m => PointCount(m));
        check("every route point is sent once", points == apex.route.pts.Count);

        sent.Clear();
        link.Handle(json(new { cmd = "finish", car = car }));
        var finish = new List<string>(sent);
        check("finish", apex.finished && got("\"review\":{"));
        int field = apex.review.cards.First(c => c.to != "").field;
        link.Handle(json(new { cmd = "check", car = car, ids = json(new[] { field }) }));
        check("tick", apex.review.chosen.Single() == field);
        sent.Clear();
        string before = apex.targets[field];
        link.Handle(json(new { cmd = "apply", car = car, ids = json(new[] { field }) }));
        var apply = new List<string>(sent);
        check("apply", apex.targets[field] != before && apex.frames == 0 && apex.review == null && !apex.finished);

        // Garage
        sent.Clear();
        link.Handle(json(new { cmd = "garage" }));
        link.Handle(json(new { cmd = "files", folder = car }));
        check("garage lists", got("\"kind\":\"Settings\"") && got("\"kind\":\"Route\""));
        var garageMessages = new List<string>(sent);
        string file = Path.GetFileName(Directory.GetFiles(apex.carFolder, "Settings *.txt").Last());
        link.Handle(json(new { cmd = "read", folder = car, file = file }));
        check("garage opens a setup", got("Front PSI=28"));
        foreach (string f in Directory.GetFiles(apex.carFolder, "*.txt"))
        {
            sent.Clear();
            link.Handle(json(new { cmd = "read", folder = car, file = Path.GetFileName(f) }));
            garageMessages.AddRange(sent.Where(m => m.StartsWith("{\"t\":\"file\"")));
        }
        sent.Clear();
        link.Handle(json(new { cmd = "read", folder = "..", file = "Cars.tsv" }));
        link.Handle(json(new { cmd = "read", folder = car, file = "..\\Menu.json" }));
        check("paths outside the garage are refused", sent.Count == 2 && sent.All(m => m.Contains("\"bad\":true")));
        link.Handle(json(new { cmd = "write", folder = car, text = "My notes" }));
        check(
            "notes saved",
            Directory.GetFiles(apex.carFolder, "Tune *.txt").Any(f => File.ReadAllText(f) == "My notes")
        );
        sent.Clear();
        string track = Directory
            .GetFiles(apex.carFolder, "*.track")
            .OrderByDescending(f => new FileInfo(f).Length)
            .First();
        link.Handle(json(new { cmd = "track", folder = car, file = Path.GetFileName(track) }));
        check("saved route", got("\"saved\":true") && got("\"reset\":true"));
        var routeMessages = new List<string>(sent);
        sent.Clear();
        link.Handle(json(new { cmd = "currentTrack" }));
        check("back to the current run", got("\"saved\":false"));

        link.Handle(json(new { cmd = "load", folder = car }));
        check("car in use is not replaced", got("Pause the game first"));
        apex.ReadPacket(new byte[Packet.Length]);
        link.Handle(json(new { cmd = "load", folder = car }));
        check("car opened from the garage", got("\"page\":\"tune\"") && apex.targets[field] != before);

        link.Handle(json(new { cmd = "prefs", prefs = "{\"page\":\"track\"}" }));
        sent.Clear();
        link.Handle(json(new { cmd = "ready" }));
        check("view remembered", got("track"));
        link.Handle("not json");
        link.Handle(json(new { cmd = "nonsense", folder = car }));
        check("bad messages are reported", sent.Count(m => m.Contains("\"bad\":true")) == 2);

        Func<List<string>, string> list = m => "[" + String.Join(",\n", m) + "]";
        File.WriteAllText(
            "menu-session.js",
            "window.SESSION = {\ndrive: "
                + list(drive)
                + ",\nfinish: "
                + list(finish)
                + ",\napply: "
                + list(apply)
                + ",\ngarage: "
                + list(garageMessages)
                + ",\nroute: "
                + list(routeMessages)
                + "\n}\n"
        );
    }

    static int PointCount(string message)
    {
        return ((System.Collections.ICollection)Json.Deserialize<Dictionary<string, object>>(message)["pts"]).Count;
    }

    // ---------- A simulated lap ----------

    const int LapSeconds = 54;

    static double[] TrackPoint(double t)
    {
        double a = t * 2 * Math.PI;
        return new[]
        {
            330 * Math.Sin(a) + 105 * Math.Sin(2 * a + .6) + 40 * Math.Cos(5 * a),
            240 * Math.Cos(a) + 70 * Math.Sin(3 * a) + 24 * Math.Sin(6 * a + 1),
            22 * Math.Sin(a + .5) + 9 * Math.Sin(3 * a),
        };
    }

    static double[] lapSpeed,
        lapAngle; // for every packet: m/s and signed curvature
    static double[] lapPosition;

    static void PlanLap()
    {
        const int n = 2400;
        var bend = new double[n];
        var limit = new double[n];
        var length = new double[n];
        for (int i = 0; i < n; i++)
        {
            double[] a = TrackPoint((i - 6.0) / n),
                b = TrackPoint((double)i / n),
                c = TrackPoint((i + 6.0) / n);
            double h1 = Math.Atan2(b[1] - a[1], b[0] - a[0]),
                h2 = Math.Atan2(c[1] - b[1], c[0] - b[0]);
            double d = Math.Sqrt(Math.Pow(c[0] - b[0], 2) + Math.Pow(c[1] - b[1], 2));
            bend[i] = Math.Atan2(Math.Sin(h2 - h1), Math.Cos(h2 - h1)) / d;
            length[i] = d / 6;
            limit[i] = Math.Min(66, Math.Sqrt(11 / Math.Max(.0006, Math.Abs(bend[i]))));
        }
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 1; i <= 2 * n; i++) // acceleration
                limit[i % n] = Math.Min(
                    limit[i % n],
                    Math.Sqrt(Math.Pow(limit[(i - 1) % n], 2) + 2 * 6.5 * length[i % n])
                );
            for (int i = 2 * n; i > 0; i--) // braking
                limit[(i - 1) % n] = Math.Min(
                    limit[(i - 1) % n],
                    Math.Sqrt(Math.Pow(limit[i % n], 2) + 2 * 10 * length[i % n])
                );
        }
        double total = Enumerable.Range(0, n).Sum(i => length[i] / limit[i]);
        int packets = 60 * LapSeconds;
        double rate = total / LapSeconds; // makes the lap last exactly LapSeconds
        lapSpeed = new double[packets];
        lapAngle = new double[packets];
        lapPosition = new double[packets];
        double at = 0;
        for (int i = 0; i < packets; i++)
        {
            int k = (int)at % n;
            lapPosition[i] = at / n;
            lapSpeed[i] = limit[k] * rate;
            lapAngle[i] = bend[k];
            at += limit[k] * rate / 60 / length[k];
        }
    }

    static void SimulateLap(byte[] p, int i)
    {
        if (lapSpeed == null)
            PlanLap();
        int n = lapSpeed.Length,
            k = i % n;
        double v = lapSpeed[k],
            accel = (lapSpeed[(k + 8) % n] - lapSpeed[(k + n - 8) % n]) * 60 / 16,
            lateral = v * v * lapAngle[k],
            load = Math.Abs(lateral) / 11;
        double[] here = TrackPoint(lapPosition[k]);
        double shake = Math.Sin(i * .9) * .5 + Math.Sin(i * .37) * .5;
        double gas = accel > .4 ? Math.Min(1, .45 + accel / 6.5)
            : accel > -1.2 ? .3
            : 0,
            brake = accel < -1.2 ? Math.Min(.95, -accel / 11) : 0;

        // Moments the test should find: sliding on corner exits, one wide corner, one bumpy straight.
        int exits = k % 540;
        bool slide = load > .45 && accel > 1 && exits > 200 && exits < 330;
        bool wide = load > .7 && k > n / 2 && k < n / 2 + 260;
        bool bump = k % 800 < 26;

        p[Packet.IsDriving] = 1;
        BitConverter.GetBytes(5000 + i * 1000 / 60).CopyTo(p, Packet.Timestamp);
        BitConverter.GetBytes(4270).CopyTo(p, Packet.CarId);
        BitConverter.GetBytes(5).CopyTo(p, Packet.CarClass);
        BitConverter.GetBytes(894).CopyTo(p, Packet.PerformanceIndex);
        BitConverter.GetBytes(RearWheelDrive).CopyTo(p, Packet.Drivetrain);
        BitConverter.GetBytes(8).CopyTo(p, Packet.Cylinders);
        double[] top = { 19, 29, 39, 50, 62, 78 };
        int gear = 1;
        while (gear < 6 && v > top[gear - 1] * .95)
            gear++;
        double rpm = Math.Max(1100, 7600 * v / top[gear - 1]);
        WriteFloat(p, Packet.MaxRpm, 7800);
        WriteFloat(p, Packet.IdleRpm, 850);
        WriteFloat(p, Packet.Rpm, (float)rpm);
        WriteFloat(p, Packet.LateralAccel, (float)lateral);
        WriteFloat(p, Packet.VerticalAccel, (float)(shake * .8));
        WriteFloat(p, Packet.LateralAccel + 8, (float)accel);
        WriteFloat(p, Packet.VelocityX + 8, (float)v);
        WriteFloat(p, Packet.YawRate, (float)(v * lapAngle[k]));
        WriteFloat(p, Packet.Yaw, (float)(Math.Sin(lapPosition[k] * 2 * Math.PI) * 3));
        WriteFloat(p, Packet.PositionX, (float)here[0]);
        WriteFloat(p, Packet.PositionY, (float)(160 + here[2]));
        WriteFloat(p, Packet.PositionZ, (float)here[1]);
        WriteFloat(p, Packet.Speed, (float)v);
        WriteFloat(p, Packet.Torque, (float)(820 * gas));
        WriteFloat(p, Packet.Power, (float)(820 * gas * rpm / 9.5493));
        WriteFloat(p, Packet.Boost, (float)(11 * gas));
        WriteFloat(p, Packet.Fuel, 1);
        WriteFloat(p, Packet.Distance, i * 32f / 60);
        WriteFloat(p, Packet.BestLap, 53.412f);
        WriteFloat(p, Packet.LastLap, i >= n ? 54 : 0);
        WriteFloat(p, Packet.CurrentLap, k / 60f);
        WriteFloat(p, Packet.RaceTime, i / 60f);
        p[Packet.LapNumber] = (byte)(i / n);
        p[Packet.Throttle] = (byte)(gas * 255);
        p[Packet.Brake] = (byte)(brake * 255);
        p[Packet.Gear] = (byte)gear;
        p[Packet.Steer] = (byte)(sbyte)Math.Max(-110, Math.Min(110, lapAngle[k] * 3800));
        for (int w = 0; w < 4; w++)
        {
            bool front = w < 2,
                left = w % 2 == 0;
            int j = w * 4;
            double outside = (left ? 1 : -1) * Math.Sign(lateral) * load;
            double travel = .48 + outside * .2 + (front ? -accel : accel) * .012 + shake * .03;
            if (bump && front)
                travel = .995;
            double angle = load * (front ? .55 : .5) + Math.Abs(shake) * .04,
                ratio = (front ? 0 : gas * .22) - brake * .18;
            if (slide && !front)
            {
                angle = 1.25 + shake * .08;
                ratio = .9;
            }
            if (wide && front)
                angle = 1.15 + shake * .05;
            WriteFloat(p, Packet.SuspensionTravel + j, (float)travel);
            WriteFloat(p, Packet.TravelMeters + j, (float)(travel * .11));
            WriteFloat(p, Packet.SlipAngle + j, (float)angle);
            WriteFloat(p, Packet.SlipRatio + j, (float)ratio);
            WriteFloat(p, Packet.CombinedSlip + j, (float)Math.Sqrt(angle * angle + ratio * ratio));
            WriteFloat(p, Packet.WheelSpeed + j, (float)(v / .34 * (1 + ratio * .1)));
            WriteFloat(p, Packet.SurfaceRumble + j, (float)Math.Abs(shake * .04));
            double warm = (front ? 84 : 91) + 15 * (1 - Math.Exp(-i / 1500.0)) + outside * 5;
            WriteFloat(p, Packet.TireTemp + j, (float)(warm * 1.8 + 32));
        }
    }
}

using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Apex
{
    void TestScope()
    {
        byte[] p = new byte[324];
        p[Packet.IsDriving] = 1;
        p[Packet.Drivetrain] = 1;
        p[Packet.Throttle] = 216;
        p[Packet.Gear] = 4;
        WriteFloat(p, Packet.Speed, 42);
        WriteFloat(p, Packet.MaxRpm, 8300);
        WriteFloat(p, Packet.Rpm, 6450);
        WriteFloat(p, Packet.LateralAccel, 7);
        for (int i = 0; i < 4; i++)
        {
            WriteFloat(p, Packet.SuspensionTravel + 4 * i, new[] { .99f, .53f, .78f, .36f }[i]);
            WriteFloat(p, Packet.TravelMeters + 4 * i, ReadFloat(p, Packet.SuspensionTravel + 4 * i) * .12f);
            WriteFloat(p, Packet.TireTemp + 4 * i, 205 - i * 8);
            WriteFloat(p, Packet.WheelSpeed + 4 * i, 122 + i);
            WriteFloat(p, Packet.CombinedSlip + 4 * i, 1.22f - i * .24f);
            WriteFloat(p, Packet.SlipAngle + 4 * i, .91f - i * .19f);
        }
        Reset();
        for (int i = 0; i < 610; i++)
        {
            BitConverter.GetBytes(i * 16).CopyTo(p, Packet.Timestamp);
            ReadPacket(p);
        }
        File.WriteAllText(Path.Combine(carFolder, "Settings 1.txt"), "Front PSI=28\r\nRear PSI=29\r\nGear 1=");
        targets = LoadTargets();
        if (targets[0] != "28" || targets[1] != "29" || targets[3] != null || step != 2)
            throw new Exception("Test failed");
        if (
            !activePatterns.ContainsKey("Front compression")
            || !activePatterns.ContainsKey("FL high combined slip")
            || events.Count < 2
            || ProposedValue("24", "-0.5") != "23.5"
        )
            throw new Exception("Findings test failed");
        SaveRun();
        if (
            !File.Exists(Path.ChangeExtension(runFile, "csv"))
            || !File.ReadAllText(runFile).Contains("Front suspension nearly bottomed out")
        )
            throw new Exception("Run persistence failed");
        using (var view = new Dashboard(this))
            view.Preview();
        Reset();
        if (events.Count != 0 || activePatterns.Count != 0)
            throw new Exception("Reset failed");
        ReadPacket(new byte[324]);
        if (!paused)
            throw new Exception("Pause failed");
        live = null;
        using (var view = new Dashboard(this))
        using (var img = new Bitmap(1100, 780))
        {
            view.DrawToBitmap(img, new Rectangle(0, 0, 1100, 780));
            img.Save("preview-waiting.png");
        }
    }

    partial class Dashboard
    {
        public void Preview()
        {
            simulated = true;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(1100, 780);
            using (Bitmap img = new Bitmap(1100, 780))
            {
                for (page = Page.Car; page < 6; page++)
                {
                    using (Graphics gr = Graphics.FromImage(img))
                        OnPaint(new PaintEventArgs(gr, new Rectangle(0, 0, 1100, 780)));
                    img.Save("preview" + page + ".png");
                }
            }
        }

        public void PreviewTrack()
        {
            page = Page.Track;
            simulated = true;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(1100, 780);
            shown = app.route;
            focus = shown.markers[1];
            using (var image = new Bitmap(1100, 780))
            {
                using (var graphics = Graphics.FromImage(image))
                    OnPaint(new PaintEventArgs(graphics, new Rectangle(0, 0, 1100, 780)));
                image.Save("preview-track.png");
            }
        }
    }
}

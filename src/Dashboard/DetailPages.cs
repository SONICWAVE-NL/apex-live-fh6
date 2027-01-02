using System;
using System.Drawing;

partial class Apex
{
    // The pages under More: engine and inputs, run statistics and road surface.
    partial class Dashboard
    {
        void DrawEngine()
        {
            byte[] p = app.live;
            DrawColumn(
                0,
                "POWER & INPUTS",
                new[]
                {
                    "Power|" + (Live(Packet.Power) / 1000).ToString("0.0") + " kW",
                    "Torque|" + Live(Packet.Torque).ToString("0") + " Nm",
                    "Boost|" + Live(Packet.Boost).ToString("0.0") + " psi",
                    "Fuel|" + Live(Packet.Fuel).ToString("P0"),
                    "Idle RPM|" + Live(Packet.IdleRpm).ToString("0"),
                    "Max RPM|" + Live(Packet.MaxRpm).ToString("0"),
                    "Throttle|" + (p[Packet.Throttle] / 255f).ToString("P0"),
                    "Brake|" + (p[Packet.Brake] / 255f).ToString("P0"),
                    "Clutch|" + (p[Packet.Clutch] / 255f).ToString("P0"),
                    "Handbrake|" + (p[Packet.Handbrake] / 255f).ToString("P0"),
                    "Steering|" + ((sbyte)p[Packet.Steer] / 127f).ToString("P0"),
                    "Cylinders|" + BitConverter.ToInt32(p, Packet.Cylinders),
                }
            );
            string[] rows = new string[12];
            for (int i = 0; i < 3; i++)
            {
                rows[i] =
                    "Acceleration "
                    + "XYZ"[i]
                    + "|"
                    + (Live(Packet.LateralAccel + i * 4) / 9.80665).ToString("0.00")
                    + " g";
                rows[i + 3] = "Velocity " + "XYZ"[i] + "|" + Live(Packet.VelocityX + i * 4).ToString("0.00") + " m/s";
                rows[i + 6] =
                    "Rotation " + "XYZ"[i] + "|" + Live(Packet.AngularVelocityX + i * 4).ToString("0.00") + " rad/s";
                rows[i + 9] =
                    new[] { "Yaw", "Pitch", "Roll" }[i]
                    + "|"
                    + (Live(Packet.Yaw + i * 4) * 180 / Math.PI).ToString("0.0")
                    + "°";
            }
            DrawColumn(1, "CHASSIS", rows);
            DrawColumn(
                2,
                "SESSION",
                new[]
                {
                    "Lap number|" + BitConverter.ToUInt16(p, Packet.LapNumber),
                    "Position|" + p[Packet.RacePosition],
                    "Best lap|" + Live(Packet.BestLap).ToString("0.000") + " s",
                    "Last lap|" + Live(Packet.LastLap).ToString("0.000") + " s",
                    "Current lap|" + Live(Packet.CurrentLap).ToString("0.000") + " s",
                    "Race time|" + Live(Packet.RaceTime).ToString("0.0") + " s",
                    "Distance|" + Live(Packet.Distance).ToString("0") + " m",
                    "World X|" + Live(Packet.PositionX).ToString("0.0"),
                    "World Y|" + Live(Packet.PositionY).ToString("0.0"),
                    "World Z|" + Live(Packet.PositionZ).ToString("0.0"),
                    "Class ID|" + BitConverter.ToInt32(p, Packet.CarClass),
                    "Packet time|" + BitConverter.ToUInt32(p, Packet.Timestamp) + " ms",
                }
            );
        }

        void DrawColumn(int col, string title, string[] lines)
        {
            int x = 24 + col * 355;
            FillBox(x, 147, 342, 440, card);
            DrawLabel(title, x + 14, 162, 17, cyan);
            for (int i = 0; i < lines.Length; i++)
            {
                string[] r = lines[i].Split('|');
                DrawLabel(r[0], x + 13, 201 + i * 31, 16, muted);
                DrawLabel(r[1], x + 176, 201 + i * 31, 16, white);
            }
        }

        void DrawStatistics()
        {
            int[] n =
            {
                app.frontBottomed,
                app.rearBottomed,
                app.understeerSamples,
                app.oversteerSamples,
                app.rearSpinSamples,
            };
            int[] total = { app.frames, app.frames, app.cornerSamples, app.cornerSamples, app.powerSamples };
            string[] title =
            {
                "Front near full travel",
                "Rear near full travel",
                "Front slip bias",
                "Rear slip bias",
                "High rear slip under power",
            };
            for (int i = 0; i < 5; i++)
            {
                int y = 150 + i * 69;
                FillBox(24, y, 1052, 62, card);
                double ratio = n[i] / (double)Math.Max(1, total[i]);
                bool enough =
                    app.frames >= 600
                    && total[i]
                        >= (
                            i < 2 ? 600
                            : i == 4 ? 150
                            : 180
                        );
                double threshold =
                    i < 2 ? .03
                    : i == 4 ? .2
                    : .15;
                double risk = i == 2 || i == 3 ? ratio - n[5 - i] / (double)Math.Max(1, total[i]) : ratio;
                Color c =
                    !enough ? muted
                    : risk > threshold ? red
                    : risk > threshold * .7 ? amber
                    : lime;
                DrawLabel(title[i], 39, y + 16, 19, white);
                DrawLabel(Percent(n[i], total[i]), 357, y + 12, 24, c);
                DrawLabel(n[i] + " / " + total[i] + " samples", 545, y + 17, 17, muted);
                DrawLabel(
                    !enough ? "COLLECTING"
                        : risk > threshold ? "CHECK"
                        : risk > threshold * .7 ? "WATCH"
                        : "NORMAL",
                    860,
                    y + 16,
                    17,
                    c
                );
            }
            DrawLabel(
                "Check above 3% near full travel, 15 points of corner slip imbalance or 20% high rear slip.",
                30,
                515,
                17,
                white
            );
            DrawLabel(
                "Compare repeat runs on pavement. Curbs, weather, driving inputs and drifting can trigger alerts.",
                30,
                549,
                16,
                muted
            );
        }

        void DrawSurface()
        {
            for (int i = 0; i < 4; i++)
            {
                int x = 24 + i * 266,
                    j = i * 4;
                FillBox(x, 147, 254, 295, card);
                DrawLabel(WheelTitles[i], x + 13, 164, 18, cyan);
                DrawLabel("Rumble strip", x + 13, 211, 15, muted);
                bool kerb = BitConverter.ToInt32(app.live, Packet.RumbleStrip + j) != 0;
                DrawLabel(kerb ? "CONTACT" : "CLEAR", x + 13, 234, 19, kerb ? amber : white);
                DrawLabel("Puddle depth (raw)", x + 13, 278, 15, muted);
                DrawLabel(Live(Packet.PuddleDepth + j).ToString("0.000"), x + 13, 301, 19, white);
                DrawLabel("Surface rumble (raw)", x + 13, 344, 15, muted);
                DrawLabel(Live(Packet.SurfaceRumble + j).ToString("0.000"), x + 13, 367, 19, white);
            }
            DrawLabel(
                "Driving line signal   "
                    + (sbyte)app.live[Packet.DrivingLine]
                    + "      /      AI brake difference   "
                    + (sbyte)app.live[Packet.AiBrakeDifference],
                24,
                468,
                18,
                white
            );
            DrawLabel(
                "Raw assist channels may stay at zero. Surface contact can explain short spikes in wheel slip.",
                24,
                515,
                17,
                muted
            );
        }
    }
}

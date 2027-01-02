using System;
using System.Drawing;

partial class Apex
{
    partial class Dashboard
    {
        void DrawCarBody()
        {
            Color steel = Color.FromArgb(104, 135, 157),
                glass = Color.FromArgb(28, 48, 66);
            FillPolygon(
                steel,
                460,
                208,
                485,
                180,
                520,
                173,
                580,
                173,
                615,
                180,
                640,
                208,
                653,
                272,
                642,
                335,
                642,
                432,
                654,
                491,
                646,
                547,
                610,
                567,
                490,
                567,
                454,
                547,
                446,
                491,
                458,
                432,
                458,
                335,
                446,
                272
            );
            FillPolygon(Color.FromArgb(169, 192, 209), 465, 214, 508, 188, 592, 188, 635, 214, 618, 294, 482, 294);
            FillPolygon(glass, 477, 295, 515, 280, 585, 280, 623, 295, 601, 354, 499, 354);
            FillPolygon(glass, 472, 310, 491, 356, 491, 431, 475, 463);
            FillPolygon(glass, 628, 310, 609, 356, 609, 431, 625, 463);
            FillPolygon(glass, 499, 443, 601, 443, 619, 497, 481, 497);
            FillBox(499, 363, 102, 71, Color.LightSteelBlue);
            FillBox(477, 202, 39, 7, cyan);
            FillBox(584, 202, 39, 7, cyan);
            FillBox(468, 532, 54, 8, red);
            FillBox(578, 532, 54, 8, red);
            FillBox(542, 224, 16, 43, glass);
            FillPolygon(glass, 550, 205, 529, 231, 571, 231);
            for (int i = 0; i < 4; i++)
            {
                int x = i % 2 == 0 ? 410 : 654,
                    y = i < 2 ? 222 : 452;
                float t = app.live == null ? 0 : Clamp(Live(Packet.SuspensionTravel + i * 4));
                Color c = app.live == null ? muted : LevelColor(t, .9, .985);
                FillBox(x - 3, y - 3, 42, 96, Color.Black);
                FillBox(x, y, 36, 90, card);
                FillBox(x, y + 90 - 90 * t, 36, 90 * t, c);
                for (int j = 1; j < 9; j++)
                    FillBox(x, y + 10 * j, 36, 2, BackColor);
                int sx = x + (i % 2 == 0 ? -23 : 59);
                using (var pen = new Pen(c, 3))
                {
                    float h = 81 - 54 * t;
                    for (int j = 0; j < 8; j++)
                        g.DrawLine(
                            pen,
                            sx + (j % 2 == 0 ? -7 : 7),
                            y + j * h / 8,
                            sx + (j % 2 == 0 ? 7 : -7),
                            y + (j + 1) * h / 8
                        );
                    g.DrawLine(pen, sx - 12, y + h, sx + 12, y + h);
                }
            }
        }

        void DrawWheelCard(int i)
        {
            int x = i % 2 == 0 ? 24 : 748,
                y = i < 2 ? 147 : 375,
                j = i * 4;
            double temp = (Live(Packet.TireTemp + j) - 32) / 1.8;
            float t = Live(Packet.SuspensionTravel + j),
                s = Math.Abs(Live(Packet.CombinedSlip + j));
            FillBox(x, y, 328, 215, card);
            DrawLabel(WheelTitles[i], x + 13, y + 10, 15, muted);
            DrawLabel((t * 100).ToString("0.0") + "%", x + 209, y + 4, 25, LevelColor(t, .9, .985));
            FillBox(x + 15, y + 42, 298, 6, BackColor);
            FillBox(x + 15, y + 42, 298 * Clamp(t), 6, LevelColor(t, .9, .985));
            DrawLabel(
                "Travel   " + (Live(Packet.TravelMeters + j) * 1000).ToString("0.0") + " mm",
                x + 12,
                y + 56,
                16,
                white
            );
            DrawLabel(temp.ToString("0") + " °C", x + 227, y + 56, 16, temp < 60 ? cyan : LevelColor(temp, 100, 115));
            DrawLabel("Combined slip", x + 12, y + 84, 16, muted);
            DrawLabel(s.ToString("0.00"), x + 224, y + 80, 21, LevelColor(s, .8, 1.1));
            DrawLabel(
                "Ratio  " + Live(Packet.SlipRatio + j).ToString("0.00"),
                x + 12,
                y + 114,
                15,
                LevelColor(Math.Abs(Live(Packet.SlipRatio + j)), .8, 1.1)
            );
            DrawLabel(
                "Lateral  " + Live(Packet.SlipAngle + j).ToString("0.00"),
                x + 165,
                y + 114,
                15,
                LevelColor(Math.Abs(Live(Packet.SlipAngle + j)), .8, 1.1)
            );
            DrawLabel((Live(Packet.WheelSpeed + j) * 9.5493).ToString("0") + " wheel rpm", x + 12, y + 144, 15, white);
            DrawLabel(
                BitConverter.ToInt32(app.live, Packet.RumbleStrip + j) != 0 ? "KERB"
                    : Live(Packet.PuddleDepth + j) > .01 ? "WATER"
                    : "",
                x + 224,
                y + 144,
                14,
                amber
            );
            DrawLabel("Target  " + FormatPressure(app.targets[i / 2]), x + 12, y + 177, 15, cyan);
        }
    }
}

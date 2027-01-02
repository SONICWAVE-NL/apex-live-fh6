using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

partial class Apex
{
    partial class Dashboard
    {
        Route archive; // opened from a file, null for the current run
        Route shown;
        int focus = -1; // selected point, -1 for the latest

        void DrawTrack()
        {
            Route r = archive ?? app.route;
            if (r != shown)
            {
                FitMap();
                shown = r;
                focus = -1;
            }
            DrawTrackHeader();
            DrawMapBackground();
            if (shown.pts.Count == 0)
            {
                DrawEmptyTrack();
                return;
            }

            int selected = focus >= 0 && focus < shown.pts.Count ? focus : shown.pts.Count - 1;
            ScaleMap();
            GraphicsState state = g.Save();
            g.SetClip(new Rectangle(24, 123, 684, 463));
            DrawRoute();
            DrawMarkers();
            DrawTurnNumbers();
            DrawPositions(selected);
            g.Restore(state);
            DrawElevation(selected);
            DrawPointDetails(selected);
        }

        void DrawTrackHeader()
        {
            Route r = shown;
            string name = simulated ? "SIMULATED  /  TEST CIRCUIT" : r.label;
            if (name == "")
                name = "Track recorder";
            DrawLabel(name.Length > 54 ? name.Substring(0, 54) : name, 24, 61, 16, white);
            DrawLabel(
                (
                    archive != null ? "SAVED ROUTE"
                    : app.finished ? "FINISHED"
                    : app.paused ? "STANDBY"
                    : "RECORDING"
                )
                    + "   /   "
                    + r.bends.Count
                    + " turns   /   "
                    + r.markers.Count
                    + " alerts",
                24,
                88,
                14,
                cyan
            );
            FillBox(548, 65, 123, 41, card);
            DrawLabel("Events", 570, 75, 15, white);
            FillBox(680, 65, 84, 41, card);
            DrawLabel("Fit", 707, 75, 15, white);
            FillBox(775, 65, 149, 41, card);
            DrawLabel("Open track", 797, 75, 15, white);
            FillBox(935, 65, 141, 41, archive == null ? lime : card);
            DrawLabel("Current run", 948, 75, 15, archive == null ? BackColor : white);
        }

        void DrawMapBackground()
        {
            FillBox(24, 123, 684, 463, card);
            FillBox(724, 123, 352, 588, card);
            for (int x = 44; x < 708; x += 38)
                FillBox(x, 124, 1, 461, Color.FromArgb(37, 49, 65));
            for (int y = 141; y < 586; y += 38)
                FillBox(25, y, 682, 1, Color.FromArgb(37, 49, 65));
            DrawLabel("Understeer", 24, 595, 14, amber);
            DrawLabel("Oversteer", 145, 595, 14, red);
            DrawLabel("Slide / spin", 263, 595, 14, cyan);
            DrawLabel("Brake / heat / travel", 389, 595, 14, IssueColor("Hot tire"));
            DrawLabel("Car", 644, 595, 14, lime);
        }

        void DrawEmptyTrack()
        {
            DrawLabel("Drive to start drawing your route.", 114, 307, 23, white);
            DrawLabel("Select Open track to review a previous test.", 118, 352, 17, muted);
            DrawLabel("YOUR NEXT DRIVE", 746, 155, 17, lime);
            DrawLabel(
                "Turn numbers follow your path.\n\nGrip alerts start at 35 km/h.\n\nClick a colored point for details.\n\nUse the mouse wheel to zoom\nand drag to move the map.\n\nReset run starts a new track.",
                746,
                205,
                16,
                white
            );
        }

        void DrawRoute()
        {
            Route r = shown;
            int n = r.pts.Count;
            using (var under = new Pen(BackColor, 9))
            using (var line = new Pen(white, 4))
            {
                under.StartCap = under.EndCap = line.StartCap = line.EndCap = LineCap.Round;
                for (int pass = 0; pass < 2; pass++)
                {
                    var p = ScreenPoint(r.pts[0]);
                    for (int i = 1; i < n; i++)
                    {
                        var pt = r.pts[i];
                        var q = ScreenPoint(pt);
                        if (
                            !pt.gap
                            && Math.Max(p.X, q.X) > 15
                            && Math.Min(p.X, q.X) < 720
                            && Math.Max(p.Y, q.Y) > 115
                            && Math.Min(p.Y, q.Y) < 600
                        )
                        {
                            if (pass == 1)
                                line.Color = IssueColor(pt.issue);
                            g.DrawLine(pass == 0 ? under : line, p, q);
                        }
                        p = q;
                    }
                }
            }
        }

        void DrawMarkers()
        {
            Route r = shown;
            foreach (int i in r.markers)
            {
                Sample m = r.pts[i];
                var p = ScreenPoint(m);
                if (p.X < 18 || p.X > 715 || p.Y < 115 || p.Y > 595)
                    continue;
                DrawDot(p.X, p.Y, 7, BackColor);
                DrawDot(p.X, p.Y, 5, IssueColor(m.issue));
            }
        }

        void DrawTurnNumbers()
        {
            Route r = shown;
            var used = new List<RectangleF>();
            for (int i = 0; i < r.bends.Count; i++)
            {
                var p = ScreenPoint(r.pts[r.bends[i].center]);
                var rect = new RectangleF(p.X - 17, p.Y - 32, 39, 20);
                if (
                    rect.X < 24
                    || rect.Right > 708
                    || rect.Y < 125
                    || rect.Bottom > 586
                    || used.Any(b => b.IntersectsWith(rect))
                )
                    continue;
                used.Add(rect);
                FillBox(rect.X, rect.Y, 39, 20, BackColor);
                DrawLabel("T" + (i + 1), rect.X + 3, rect.Y + 1, 13, white);
            }
        }

        void DrawPositions(int selected)
        {
            Route r = shown;
            Sample chosen = r.pts[selected],
                last = r.pts.Last();
            PointF start = ScreenPoint(r.pts[0]),
                end = ScreenPoint(last),
                sel = ScreenPoint(chosen);
            DrawDot(start.X, start.Y, 6, white);
            DrawLabel("START", start.X + 9, start.Y + 4, 12, white);
            DrawDot(end.X, end.Y, 10, BackColor);
            DrawDot(end.X, end.Y, 7, lime);
            if (focus >= 0)
                using (var pen = new Pen(white, 2))
                    g.DrawEllipse(pen, sel.X - 12, sel.Y - 12, 24, 24);
        }

        void DrawElevation(int selected)
        {
            Route r = shown;
            Sample chosen = r.pts[selected],
                last = r.pts.Last();
            FillBox(24, 627, 684, 84, card);
            double distance = Math.Max(1, last.dist);
            using (var pen = new Pen(cyan, 1.6f))
            {
                PointF old = new PointF();
                foreach (var m in r.pts)
                {
                    var point = new PointF(
                        24 + (float)(684 * m.dist / distance),
                        700 - (float)(43 * (m.y - r.minH) / Math.Max(1, r.maxH - r.minH))
                    );
                    if (!m.gap)
                        g.DrawLine(pen, old, point);
                    old = point;
                }
            }
            FillBox(24 + (float)(684 * chosen.dist / distance), 655, 2, 48, lime);
            DrawLabel("ELEVATION   /   " + (r.maxH - r.minH).ToString("0") + " m range", 36, 633, 13, muted);
            DrawLabel((last.dist / 1000).ToString("0.00") + " km driven", 536, 633, 13, white);
        }

        void DrawPointDetails(int selected)
        {
            Route r = shown;
            Sample chosen = r.pts[selected];
            DrawLabel(
                r.Location(selected) + "    /    " + (chosen.dist / 1000).ToString("0.00") + " km",
                742,
                139,
                17,
                white
            );
            string issue = chosen.issue;
            DrawLabel(
                issue == "" ? (chosen.speed < 35 ? "Below grip test speed" : "No marked issue") : issue,
                742,
                174,
                16,
                issue == "" ? muted : IssueColor(issue)
            );
            DrawLabel(chosen.speed.ToString("0") + " km/h     G " + chosen.gear, 742, 213, 25, white);
            DrawLabel("Throttle " + chosen.gas + "%     Brake " + chosen.brake + "%", 742, 259, 16, muted);
            DrawLabel("Wheel", 742, 309, 14, muted);
            DrawLabel("Slip", 818, 309, 14, muted);
            DrawLabel("Travel", 898, 309, 14, muted);
            DrawLabel("Temp", 993, 309, 14, muted);
            for (int i = 0; i < 4; i++)
            {
                int y = 343 + i * 35;
                DrawLabel(new[] { "FL", "FR", "RL", "RR" }[i], 742, y, 16, white);
                double slip = chosen.wheels[i],
                    travel = chosen.wheels[i + 4],
                    temp = chosen.wheels[i + 8];
                DrawLabel(slip.ToString("0.00"), 818, y, 16, LevelColor(slip, .8, 1.1));
                DrawLabel(travel.ToString("0") + "%", 898, y, 16, LevelColor(travel, 90, 98.5));
                DrawLabel(temp.ToString("0") + "°C", 993, y, 16, LevelColor(temp, 100, 115));
            }
            DrawLabel("Click the route or elevation chart.\nScroll to zoom. Drag to pan.", 742, 503, 15, muted);
            DrawLabel("Turn numbers are estimates.", 742, 571, 14, muted);
            FillBox(740, 632, 152, 38, BackColor);
            FillBox(903, 632, 155, 38, BackColor);
            DrawLabel("‹  Prev alert", 759, 641, 15, white);
            DrawLabel("Next alert  ›", 926, 641, 15, white);
            DrawLabel(focus < 0 ? "Showing latest point" : "Return to latest point", 743, 678, 15, lime);
        }

        Color IssueColor(string issue)
        {
            if (issue.Contains("understeer"))
                return amber;
            if (issue.Contains("oversteer"))
                return red;
            if (
                issue == "Hot tire"
                || issue == "Full compression"
                || issue == "Unloaded suspension"
                || issue == "Brake lock"
            )
                return Color.FromArgb(240, 148, 255);
            return issue == "" ? Color.FromArgb(139, 172, 198) : cyan;
        }
    }
}

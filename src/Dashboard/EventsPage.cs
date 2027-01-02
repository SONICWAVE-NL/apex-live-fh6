using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

partial class Apex
{
    partial class Dashboard
    {
        int logMode; // 0 latest first, 1 active patterns, 2 driving events
        int logOffset,
            seenLogVersion = -1;

        List<Entry> LogRows()
        {
            if (logMode == 1)
                return app.activePatterns.Values.Select(f => PatternEntry(f.Name, f.Evidence, false)).ToList();
            return app.events.AsEnumerable().Reverse().Where(e => logMode != 2 || !e.pattern).ToList();
        }

        void ScrollLog(int amount)
        {
            logOffset = Math.Max(0, Math.Min(Math.Max(0, LogRows().Count - 5), logOffset + amount));
            Invalidate();
        }

        void LogClick(float x, float y)
        {
            if (y >= 131 && y < 169 && x >= 896 && x <= 1076)
            {
                app.OpenGarage();
                return;
            }
            if (y >= 131 && y < 170 && x >= 24 && x < 594)
            {
                logMode = (int)((x - 24) / 190);
                logOffset = 0;
                Invalidate();
                return;
            }
            if (y >= 581 && y <= 622)
            {
                if (x >= 960)
                    ScrollLog(5);
                else if (x >= 837)
                    ScrollLog(-5);
                return;
            }
            if (y < 182 || y >= 577)
                return;
            var rows = LogRows();
            int idx = logOffset + (int)((y - 182) / 79);
            if (idx >= rows.Count)
                return;
            int pt = rows[idx].point;
            if (pt < 0 || pt >= app.route.pts.Count)
                return;
            archive = null;
            shown = app.route;
            FitMap();
            focus = pt;
            SwitchPage(Page.Track);
        }

        void DrawLog()
        {
            if (seenLogVersion != app.logVersion)
            {
                logOffset = 0;
                seenLogVersion = app.logVersion;
            }
            var rows = LogRows();
            logOffset = Math.Min(logOffset, Math.Max(0, rows.Count - 5));
            string[] filters = { "Latest first", "Active issues (" + app.activePatterns.Count + ")", "Driving events" };
            for (int i = 0; i < 3; i++)
            {
                FillBox(24 + i * 190, 131, 184, 38, i == logMode ? lime : card);
                DrawLabel(filters[i], 39 + i * 190, 139, 15, i == logMode ? BackColor : white);
            }
            FillBox(896, 131, 180, 38, card);
            DrawLabel("Open saved runs", 912, 139, 15, white);
            if (rows.Count == 0)
            {
                DrawLabel(logMode == 1 ? "No active patterns" : "No events recorded yet", 44, 229, 22, white);
                DrawLabel(
                    app.frames < 600
                        ? "Drive above 35 km/h. Patterns appear after 600 readings."
                        : "Nothing has crossed the warning threshold in this view.",
                    44,
                    271,
                    17,
                    muted
                );
            }
            for (int i = 0; i < 5 && i + logOffset < rows.Count; i++)
            {
                var e = rows[i + logOffset];
                int y = 182 + i * 79;
                Color tone =
                    e.cleared ? lime
                    : e.pattern ? amber
                    : cyan;
                FillBox(24, y, 1052, 74, card);
                FillBox(24, y, 4, 74, tone);
                DrawLabel(
                    logMode == 1 ? "ACTIVE"
                        : e.cleared ? "EASING"
                        : e.pattern ? "PATTERN"
                        : "EVENT",
                    40,
                    y + 11,
                    14,
                    tone
                );
                DrawLabel(logMode == 1 ? "This run" : e.hour, 40, y + 38, 14, muted);
                DrawClipped(e.title, 138, y + 8, 546, 18, white);
                DrawClipped(e.detail, 138, y + 40, 792, 15, muted);
                DrawClipped(e.context, 695, y + 10, 369, 13, tone);
                if (e.point >= 0 && e.point < app.route.pts.Count)
                {
                    string loc = app.route.Location(e.point);
                    DrawLabel(loc + "  ›", 944, y + 38, 15, cyan);
                }
            }
            DrawLabel(
                rows.Count == 0
                    ? "No entries"
                    : (logOffset + 1) + "–" + Math.Min(logOffset + 5, rows.Count) + " of " + rows.Count,
                25,
                591,
                15,
                white
            );
            DrawLabel(
                logMode == 1
                    ? "These patterns cover the full run. See Tune for adjustments."
                    : "Select a driving event to see it on the track.",
                171,
                591,
                15,
                muted
            );
            FillBox(837, 582, 112, 37, card);
            DrawLabel("‹  Newer", 854, 590, 15, white);
            FillBox(960, 582, 116, 37, card);
            DrawLabel("Older  ›", 978, 590, 15, white);
        }
    }
}

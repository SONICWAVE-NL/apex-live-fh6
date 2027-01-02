using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

partial class Apex
{
    class Entry
    {
        public string hour,
            title,
            detail,
            context,
            key;
        public bool cleared,
            pattern;
        public int point = -1;

        public string Summary()
        {
            return hour + "    " + (cleared ? "Less frequent now: " : "") + title;
        }

        public string Report()
        {
            return hour
                + "    "
                + (pattern ? (cleared ? "LESS FREQUENT" : "RUN PATTERN") : "DRIVING EVENT")
                + "\r\n"
                + title
                + "\r\n"
                + context
                + "\r\n"
                + detail
                + "\r\n\r\n";
        }
    }

    readonly List<Entry> events = new List<Entry>();
    int logVersion;

    void AddEntry(Entry entry)
    {
        events.Add(entry);
        if (events.Count > 500)
            events.RemoveAt(0);
        if (runFile != "")
            try
            {
                File.AppendAllText(
                    Path.Combine(carFolder, Path.GetFileName(runFile).Replace("Test ", "Log ")),
                    entry.Report()
                );
            }
            catch (Exception ex)
            {
                ReportProblem(ex);
            }
    }

    void LogEvent(string name, double speed, bool rough)
    {
        var e = new Entry
        {
            key = name,
            hour = DateTime.Now.ToString("HH:mm:ss"),
            title = Describe(name),
            point = route.pts.Count,
            context = speed.ToString("0") + " km/h" + (rough ? "  •  Sudden steering or pedal input nearby" : ""),
            detail = Tip(name, rough),
        };
        AddEntry(e);
    }

    static Entry PatternEntry(string name, string proof, bool clear)
    {
        return new Entry
        {
            hour = DateTime.Now.ToString("HH:mm:ss"),
            key = name,
            title = Describe(name),
            pattern = true,
            cleared = clear,
            context = DescribeFrequency(name, proof),
            detail = clear ? "This is below the warning threshold now. The car settings have not changed." : Tip(name),
        };
    }

    // Translates log files from older versions for display. The file itself is not changed.
    static string ReadGarageFile(string path)
    {
        string text = File.ReadAllText(path);
        if (
            !Path.GetFileName(path).StartsWith("Log ")
            || text.Contains("DRIVING EVENT")
            || text.Contains("RUN PATTERN")
            || text.Contains("LESS FREQUENT")
        )
            return text;
        var result = new StringBuilder();
        foreach (string row in File.ReadLines(path))
        {
            var match = Regex.Match(row, @"^(\d\d:\d\d:\d\d)\s+(CHECK|CLEARED)\s+(.+?)\s+([\d.,]+%)");
            if (match.Success)
            {
                var item = PatternEntry(
                    match.Groups[3].Value,
                    match.Groups[4].Value,
                    match.Groups[2].Value == "CLEARED"
                );
                item.hour = match.Groups[1].Value;
                result.Append(item.Report());
                continue;
            }
            var parts = Regex.Split(row, @"\s{3,}");
            if (parts.Length == 4 && parts[2].Contains("km/h"))
            {
                bool rough = parts[3].Contains("Abrupt");
                var item = new Entry
                {
                    hour = parts[0],
                    title = Describe(parts[1]),
                    context = parts[2] + (rough ? " • Sudden input nearby" : ""),
                    detail = Tip(parts[1], rough),
                };
                result.Append(item.Report());
            }
            else
                result.AppendLine(row);
        }
        return result.ToString();
    }
}

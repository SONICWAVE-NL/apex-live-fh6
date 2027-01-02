using System;
using System.IO;
using System.Linq;

partial class Apex
{
    class DriverReport
    {
        public DriverReport() { }

        public int problem,
            phase;
        public string text,
            note;
    }

    DriverReport[] reports = new DriverReport[0];

    string ReportsFile()
    {
        return Path.Combine(carFolder, "Handling.json");
    }

    void LoadReports()
    {
        reports = new DriverReport[0];
        try
        {
            if (File.Exists(ReportsFile()))
                reports = Json.Deserialize<DriverReport[]>(File.ReadAllText(ReportsFile())) ?? new DriverReport[0];
        }
        catch (Exception ex)
        {
            ReportProblem(ex);
        }
    }

    void StoreReports(string payload)
    {
        var items = Json.Deserialize<DriverReport[]>(payload);
        int[] counts = { 4, 3, 2, 1, 2, 2, 2 };
        if (
            items == null
            || items.Length > 16
            || items.Any(x =>
                x == null
                || x.problem < 0
                || x.problem >= counts.Length
                || x.phase < 0
                || x.phase >= counts[x.problem]
                || x.text == null
                || x.text.Length > 200
                || x.note == null
                || x.note.Length > 160
            )
        )
            throw new Exception("Invalid driver report");
        WriteSafe(ReportsFile(), Json.Serialize(items));
        reports = items;
        WriteSafe(
            Path.Combine(carFolder, "Handling reports.txt"),
            items.Length == 0 ? "No current driver reports" : ReportText()
        );
        SaveRun();
    }

    string ReportText()
    {
        if (reports.Length == 0)
            return "";
        return "\r\nDriver reports for this build\r\n"
            + String.Join(
                "\r\n",
                reports.Select(x => x.text + (String.IsNullOrWhiteSpace(x.note) ? "" : " — " + x.note))
            )
            + "\r\n";
    }
}

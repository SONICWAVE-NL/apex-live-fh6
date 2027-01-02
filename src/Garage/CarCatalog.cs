using System.Collections.Generic;
using System.IO;

partial class Apex
{
    static readonly Dictionary<string, string> CarNames = LoadCarNames();

    static Dictionary<string, string> LoadCarNames()
    {
        var data = new Dictionary<string, string>();
        foreach (string row in ReadResource("Cars.tsv").Split('\n'))
        {
            string[] parts = row.Trim().Split('\t');
            if (parts.Length == 2)
                data[parts[0]] = parts[1];
        }
        return data;
    }

    static string LookUpCar(string identifier)
    {
        string name;
        string key = identifier.Split(' ')[0] == "CAR" ? identifier.Split(' ')[1].TrimStart('#') : "";
        return CarNames.TryGetValue(key, out name) ? name : "Car #" + key;
    }

    static string ReadResource(string key)
    {
        using (var reader = new StreamReader(typeof(Apex).Assembly.GetManifestResourceStream(key)))
            return reader.ReadToEnd();
    }
}

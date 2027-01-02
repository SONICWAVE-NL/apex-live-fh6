using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Apex
{
    // Handles the buttons of Menu.html. Every message is an object of strings with the button's command in "cmd".
    partial class MenuLink
    {
        static readonly string[] FileKinds =
        {
            "Settings",
            "Tune",
            "Test",
            "Log",
            "Plan",
            "AutoTune",
            "Checklist",
            "Build",
            "Calculator",
            "Handling",
            "Screen",
        };

        string PreferencesFile
        {
            get { return Path.Combine(app.garageRoot, "Menu.json"); }
        }

        void SendPreferences()
        {
            string saved = "{}";
            try
            {
                if (File.Exists(PreferencesFile))
                    saved = File.ReadAllText(PreferencesFile);
                Json.Deserialize<Dictionary<string, string>>(saved);
            }
            catch (Exception)
            {
                saved = "{}"; // start with the default view
            }
            Send(new { t = "prefs", prefs = saved });
        }

        public void Handle(string message)
        {
            try
            {
                Run(Json.Deserialize<Dictionary<string, string>>(message));
            }
            catch (Exception ex)
            {
                Say(ex.Message, true);
            }
        }

        void Run(Dictionary<string, string> input)
        {
            switch (input["cmd"])
            {
                case "ready":
                    SendEverything();
                    break;
                case "prefs":
                    WriteSafe(PreferencesFile, input["prefs"]);
                    break;
                case "top":
                    if (window != null)
                        window.TopMost = !window.TopMost;
                    SendStatus();
                    break;
                case "reset":
                    bool kept = app.frames > 0;
                    app.Reset();
                    Update();
                    Say(kept ? "Run saved. A new one has started." : "A new run has started.");
                    break;
                case "currentTrack":
                    archive = null;
                    SendRoute();
                    break;
                default:
                    if (!RunTuneCommand(input))
                        RunGarageCommand(input);
                    break;
            }
        }

        // ---------- Tune ----------

        bool RunTuneCommand(Dictionary<string, string> input)
        {
            string command = input["cmd"];
            if (!new[] { "draft", "discard", "save", "reports", "finish", "skip", "check", "apply", "build" }.Contains(command))
                return false;
            // You can switch cars in the game while a message is on its way.
            if (app.carFolder == "" || input["car"] != CarKey())
                throw new Exception("The car changed. Check the sheet and try again.");
            string draft = Path.Combine(app.carFolder, "Editor.json");
            switch (command)
            {
                case "draft":
                    WriteSafe(draft, Json.Serialize(input));
                    break;
                case "discard":
                    WriteSafe(draft, "");
                    SendCar();
                    SendRun();
                    Say("The saved setup is back.");
                    break;
                case "save":
                    app.BeginSetup(
                        Json.Deserialize<string[]>(input["values"]),
                        input["inc"],
                        Json.Deserialize<bool[]>(input["locks"]),
                        input["drift"] == "true"
                    );
                    WriteSafe(draft, "");
                    Update();
                    Say("Setup saved. Drive above 35 km/h to test it.");
                    break;
                case "reports":
                    app.StoreReports(input["items"]);
                    break;
                case "finish":
                    Finish();
                    break;
                case "skip":
                    app.review = null;
                    WriteSafe(app.reviewPath, "null");
                    app.Reset();
                    Update();
                    Say("New test started with the same setup.");
                    break;
                case "check":
                    app.SelectChecks(Json.Deserialize<int[]>(input["ids"]));
                    break;
                case "apply":
                    app.SelectChecks(Json.Deserialize<int[]>(input["ids"]));
                    app.SaveChecks();
                    WriteSafe(draft, "");
                    Update();
                    Say("Changes saved. Drive the same route to compare.");
                    break;
                case "build":
                    SaveStarterTune(input);
                    break;
            }
            return true;
        }

        void Finish()
        {
            if (app.frames < 600)
                throw new Exception("Collect 600 readings above 35 km/h first.");
            if (app.finished)
                return;
            app.EvaluatePatterns();
            app.finished = true;
            app.CreateChecklist();
            app.SaveRun();
            SendRun();
        }

        void SaveStarterTune(Dictionary<string, string> input)
        {
            bool version = input["save"] == "version";
            string details =
                app.carName
                + "\r\n"
                + app.carId
                + "\r\nCalculator proposal, not measured settings\r\n"
                + input["summary"];
            SaveBuild(app.carFolder, details, input["inputs"], version);
            if (app.frames == 0)
            {
                app.linkedBuild = details;
                app.SaveRun();
            }
            if (version)
                Say("Starter tune saved to the garage.");
        }

        // ---------- Garage ----------

        void RunGarageCommand(Dictionary<string, string> input)
        {
            if (input["cmd"] == "garage")
            {
                app.SaveRun();
                SendCars();
                return;
            }
            string folder = FindFolder(input["folder"]);
            switch (input["cmd"])
            {
                case "files":
                    SendFiles(folder, "");
                    break;
                case "read":
                    Send(
                        new
                        {
                            t = "file",
                            folder = input["folder"],
                            file = input["file"],
                            text = ReadGarageFile(FindFile(folder, input["file"], ".txt")),
                        }
                    );
                    break;
                case "write":
                    string name = "Tune " + Stamp() + ".txt";
                    File.WriteAllText(Path.Combine(folder, name), input["text"]);
                    SendFiles(folder, name);
                    Say("Saved as a new version. The earlier one is still there.");
                    break;
                case "track":
                    app.SaveTrack();
                    try
                    {
                        archive = Route.Open(FindFile(folder, input["file"], ".track"));
                    }
                    catch (FormatException)
                    {
                        throw new Exception("This route file is incomplete or unreadable.");
                    }
                    SendRoute();
                    break;
                case "load":
                    LoadCar(input["folder"]);
                    break;
                case "attach":
                    AttachScreens(folder);
                    break;
                case "openFolder":
                    Process.Start(folder);
                    break;
                case "openFile":
                    Process.Start(FindFile(folder, input["file"], ".png"));
                    break;
                default:
                    throw new Exception("Unknown command " + input["cmd"]);
            }
        }

        // Accepts only names that exist in the garage, so a message can never point outside it.
        string FindFolder(string name)
        {
            string found = Directory.GetDirectories(app.garageRoot).FirstOrDefault(d => Path.GetFileName(d) == name);
            if (found == null)
                throw new Exception("This car is no longer in the garage.");
            return found;
        }

        static string FindFile(string folder, string name, string extension)
        {
            string found = Directory
                .GetFiles(folder)
                .FirstOrDefault(f => Path.GetFileName(f) == name && f.EndsWith(extension));
            if (found == null)
                throw new Exception("This file no longer exists.");
            return found;
        }

        void SendCars()
        {
            var cars = Directory
                .GetDirectories(app.garageRoot)
                .Where(d => Path.GetFileName(d).StartsWith("CAR #"))
                .OrderByDescending(d => Directory.GetLastWriteTime(d))
                .Select(d => Path.GetFileName(d))
                .Select(id => new
                {
                    id = id,
                    name = LookUpCar(id),
                    detail = String.Join(", ", id.Split(new[] { " - " }, StringSplitOptions.None).Skip(1)),
                })
                .ToArray();
            Send(new { t = "garage", cars = cars });
        }

        void SendFiles(string folder, string open)
        {
            var files = Directory
                .GetFiles(folder)
                .Where(f => f.EndsWith(".txt") || f.EndsWith(".png") || f.EndsWith(".track"))
                .Select(f => new
                {
                    name = Path.GetFileName(f),
                    kind = f.EndsWith(".track") ? "Route" : Path.GetFileName(f).Split(' ', '.')[0],
                    time = File.GetLastWriteTime(f),
                })
                .Where(f => f.kind == "Route" || FileKinds.Contains(f.kind))
                .OrderByDescending(f => f.time)
                .Take(400)
                .Select(f => new
                {
                    f.name,
                    f.kind,
                    when = f.time.ToString("d MMM yyyy, HH:mm", Invariant),
                })
                .ToArray();
            Send(
                new
                {
                    t = "files",
                    folder = Path.GetFileName(folder),
                    files = files,
                    open = open,
                }
            );
        }

        // Opens the setup of a car without driving it. The game stays in charge while it sends data.
        void LoadCar(string name)
        {
            if (!app.paused)
                throw new Exception("Pause the game first. While you drive, Apex follows the car in the game.");
            app.SelectCar(name.Replace(" - ", "     /     "));
            app.live = null;
            Update();
            Send(new { t = "page", page = "tune" });
        }

        void AttachScreens(string folder)
        {
            using (var dialog = new OpenFileDialog { Filter = "Screenshots|*.png;*.jpg;*.jpeg", Multiselect = true })
            {
                if (dialog.ShowDialog(window) != DialogResult.OK)
                    return;
                foreach (string path in dialog.FileNames)
                    using (Image image = Image.FromFile(path))
                        image.Save(
                            Path.Combine(
                                folder,
                                "Screen " + Stamp() + "-" + Guid.NewGuid().ToString("N").Substring(0, 4) + ".png"
                            ),
                            ImageFormat.Png
                        );
            }
            SendFiles(folder, "");
            Say("Screenshot added.");
        }
    }
}

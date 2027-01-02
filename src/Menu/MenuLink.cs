using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Apex
{
    // Sends the state of the session to Menu.html. MenuCommands.cs handles what comes back.
    // Every message has a type in "t". Menu.html has a function with the same name in "receive".
    partial class MenuLink
    {
        const int PointsPerMessage = 4000;

        // Long routes exceed the default limit.
        static readonly JavaScriptSerializer Writer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public Action<string> Post; // null until the page is loaded
        readonly Apex app;
        readonly Form window; // null in tests
        bool ready;

        // What the page already has
        byte[] sentPacket;
        string sentStatus,
            sentRun,
            sentRunState;
        Entry sentEvent;
        int sentEvents;
        Route archive; // a saved route opened from the garage, null for the current run
        Route sentRoute;
        int sentPoints;

        public MenuLink(Apex owner, Form form)
        {
            app = owner;
            window = form;
        }

        public void Disconnect()
        {
            Post = null;
            ready = false;
        }

        void Send(object message)
        {
            if (Post != null)
                Post(Writer.Serialize(message));
        }

        void Say(string text, bool bad = false)
        {
            Send(
                new
                {
                    t = "say",
                    text = text,
                    bad = bad,
                }
            );
        }

        // Called for every timer tick. Sends only what changed.
        public void Update()
        {
            if (!ready || Post == null)
                return;
            SendStatus();
            if (sentRun != app.runFile)
                SendCar();
            if (app.live != null && app.live != sentPacket)
                SendLive();
            SendRun();
            SendEvents();
            SendRoute();
        }

        void SendEverything()
        {
            ready = true;
            sentPacket = null;
            sentStatus = sentRun = sentRunState = null;
            sentEvent = null;
            sentEvents = -1;
            sentRoute = null;
            SendPreferences();
            Update();
        }

        void SendStatus()
        {
            string text =
                app.udp == null && app.pollTimer.Enabled == false && window != null ? app.status
                : app.lastPacket == default(DateTime) ? "Waiting for FH6. Turn on Data Out: 127.0.0.1, port 5300, Car Dash."
                : app.live != null && !app.paused ? "Live, " + app.carId.Replace("     /     ", ", ")
                : app.status.StartsWith("Connected") ? "Game paused or in a menu"
                : app.status.StartsWith("Feed paused") ? "No data from the game. Last readings are kept."
                : app.status;
            bool top = window != null && window.TopMost;
            string state = text + app.problem + top;
            if (state == sentStatus)
                return;
            sentStatus = state;
            Send(
                new
                {
                    t = "status",
                    text = text,
                    problem = app.problem,
                    top = top,
                }
            );
        }

        string CarKey()
        {
            return app.carFolder == "" ? "" : Path.GetFileName(app.carFolder);
        }

        void SendCar()
        {
            sentRun = app.runFile;
            sentRunState = null;
            if (app.carFolder == "")
            {
                Send(new { t = "car", id = "" });
                return;
            }
            Send(
                new
                {
                    t = "car",
                    id = CarKey(),
                    name = app.carName,
                    drive = app.carId.Split(' ').Last(),
                    keys = settingNames,
                    values = app.targets,
                    increment = app.heightStep,
                    locks = app.locks,
                    drift = app.driftMode,
                    reports = app.reports,
                    draft = ReadIfPresent("Editor.json"),
                    build = ReadIfPresent("Calculator.json"),
                }
            );
        }

        string ReadIfPresent(string name)
        {
            string path = Path.Combine(app.carFolder, name);
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }

        // Garbage in a packet must not end up as NaN in the message.
        static double Clean(double v, int digits = 3)
        {
            return double.IsNaN(v) || double.IsInfinity(v) ? 0 : Math.Round(v, digits);
        }

        static double[] Floats(byte[] p, int offset, int count, double scale = 1)
        {
            return Enumerable.Range(0, count).Select(i => Clean(ReadFloat(p, offset + i * 4) * scale)).ToArray();
        }

        void SendLive()
        {
            byte[] p = sentPacket = app.live;
            bool sliding = app.active != "" && app.grip == app.activeLabel;
            double speed = Clean(ReadFloat(p, Packet.Speed) * 3.6, 1);
            string grip =
                app.finished ? "Test finished"
                : app.paused ? "Game paused"
                : speed < 35 ? "Too slow to judge grip"
                : Describe(app.grip);
            Send(
                new
                {
                    t = "live",
                    ms = BitConverter.ToUInt32(p, Packet.Timestamp),
                    speed = speed,
                    gear = (int)p[Packet.Gear],
                    rpm = Clean(ReadFloat(p, Packet.Rpm), 0),
                    idle = Clean(ReadFloat(p, Packet.IdleRpm), 0),
                    max = Clean(ReadFloat(p, Packet.MaxRpm), 0),
                    gas = Clean(p[Packet.Throttle] / 255.0),
                    brake = Clean(p[Packet.Brake] / 255.0),
                    clutch = Clean(p[Packet.Clutch] / 255.0),
                    hand = Clean(p[Packet.Handbrake] / 255.0),
                    steer = Clean((sbyte)p[Packet.Steer] / 127.0),
                    power = Clean(ReadFloat(p, Packet.Power), 0),
                    torque = Clean(ReadFloat(p, Packet.Torque), 0),
                    boost = Clean(ReadFloat(p, Packet.Boost), 1),
                    fuel = Clean(ReadFloat(p, Packet.Fuel)),
                    cyl = BitConverter.ToInt32(p, Packet.Cylinders),
                    g = Floats(p, Packet.LateralAccel, 3, 1 / 9.80665),
                    vel = Floats(p, Packet.VelocityX, 3),
                    rot = Floats(p, Packet.AngularVelocityX, 3),
                    att = Floats(p, Packet.Yaw, 3, 180 / Math.PI),
                    pos = Floats(p, Packet.PositionX, 3),
                    laps = Floats(p, Packet.BestLap, 4),
                    lap = (int)BitConverter.ToUInt16(p, Packet.LapNumber),
                    place = (int)p[Packet.RacePosition],
                    dist = Clean(ReadFloat(p, Packet.Distance), 0),
                    cls = BitConverter.ToInt32(p, Packet.CarClass),
                    line = (int)(sbyte)p[Packet.DrivingLine],
                    aiBrake = (int)(sbyte)p[Packet.AiBrakeDifference],
                    travel = Floats(p, Packet.SuspensionTravel, 4),
                    mm = Floats(p, Packet.TravelMeters, 4, 1000),
                    temp = Floats(p, Packet.TireTemp, 4).Select(f => Clean((f - 32) / 1.8, 1)).ToArray(),
                    slip = Floats(p, Packet.CombinedSlip, 4).Select(Math.Abs).ToArray(),
                    ratio = Floats(p, Packet.SlipRatio, 4),
                    angle = Floats(p, Packet.SlipAngle, 4),
                    wrpm = Floats(p, Packet.WheelSpeed, 4, 9.5493),
                    kerb = Enumerable
                        .Range(0, 4)
                        .Select(i => BitConverter.ToInt32(p, Packet.RumbleStrip + i * 4) != 0)
                        .ToArray(),
                    water = Floats(p, Packet.PuddleDepth, 4),
                    rumble = Floats(p, Packet.SurfaceRumble, 4),
                    grip = grip,
                    tip = sliding && !app.paused ? Tip(app.grip) : "",
                }
            );
        }

        static object Rate(string name, int hits, int total, int min, double limit, int rival = 0)
        {
            return new
            {
                name = name,
                hits = hits,
                total = total,
                min = min,
                limit = limit,
                rival = rival,
            };
        }

        void SendRun()
        {
            string state = String.Join(
                "|",
                app.runFile,
                app.frames / 15,
                app.frames >= 600,
                app.finished,
                app.activePatterns.Count,
                app.review == null ? "" : app.review.source
            );
            if (state == sentRunState)
                return;
            sentRunState = state;
            Proposal proposal =
                app.targets == null ? new Proposal { values = new string[Setting.Count] } : app.BuildProposal();
            Send(
                new
                {
                    t = "run",
                    frames = app.frames,
                    finished = app.finished,
                    proposal = proposal,
                    review = app.review,
                    comparison = app.Compare(),
                    patterns = app
                        .activePatterns.Values.Select(f => EntryForPage(PatternEntry(f.Name, f.Evidence, false)))
                        .ToArray(),
                    // The limits match EvaluatePatterns.
                    stats = new[]
                    {
                        Rate("Front suspension at its limit", app.frontBottomed, app.frames, 600, 3),
                        Rate("Rear suspension at its limit", app.rearBottomed, app.frames, 600, 3),
                        Rate(
                            "Front runs wide in corners",
                            app.understeerSamples,
                            app.cornerSamples,
                            180,
                            15,
                            app.oversteerSamples
                        ),
                        Rate(
                            "Rear slides in corners",
                            app.oversteerSamples,
                            app.cornerSamples,
                            180,
                            15,
                            app.understeerSamples
                        ),
                        Rate("Rear wheelspin at high throttle", app.rearSpinSamples, app.powerSamples, 150, 20),
                        Rate("Front wheelspin at high throttle", app.frontSpinSamples, app.frontPowerSamples, 150, 20),
                        Rate("Wheel lock under braking", app.lockupSamples, app.brakeSamples, 90, 10),
                    },
                }
            );
        }

        static object EntryForPage(Entry e)
        {
            return new
            {
                key = e.key,
                hour = e.hour,
                title = e.title,
                detail = e.detail,
                context = e.context,
                pattern = e.pattern,
                cleared = e.cleared,
                point = e.point,
            };
        }

        void SendEvents()
        {
            Entry last = app.events.LastOrDefault();
            if (app.events.Count == sentEvents && last == sentEvent)
                return;
            sentEvents = app.events.Count;
            sentEvent = last;
            Send(new { t = "events", list = app.events.AsEnumerable().Reverse().Select(EntryForPage).ToArray() });
        }

        // Sends new points only. A long saved route arrives in several messages.
        void SendRoute()
        {
            Route r = archive ?? app.route;
            bool reset = r != sentRoute;
            if (reset)
                sentPoints = 0;
            if (!reset && sentPoints == r.pts.Count)
                return;
            sentRoute = r;
            int count = Math.Min(PointsPerMessage, r.pts.Count - sentPoints);
            object[][] points = r.pts.GetRange(sentPoints, count).Select(PointForPage).ToArray();
            sentPoints += count;
            Send(
                new
                {
                    t = "route",
                    reset = reset,
                    saved = archive != null,
                    label = r.label.Replace("     /     ", ", ").Replace("  /  ", ", "),
                    pts = points,
                    bends = r.bends.Where(b => b.end < sentPoints)
                        .Select(b => new[] { b.start, b.end, b.center })
                        .ToArray(),
                    markers = r.markers.Where(i => i < sentPoints).ToArray(),
                }
            );
        }

        static object[] PointForPage(Sample s)
        {
            return new object[]
            {
                Clean(s.x, 1),
                Clean(s.y, 1),
                Clean(s.z, 1),
                Clean(s.speed, 1),
                Clean(s.dist, 1),
                s.gas,
                s.brake,
                s.gear,
                s.gap ? 1 : 0,
                s.flags,
                s.issue == "" ? "" : s.issue,
            }
                .Concat(s.wheels.Select((v, i) => (object)Clean(v, i < 4 ? 2 : 0)))
                .ToArray();
        }
    }
}

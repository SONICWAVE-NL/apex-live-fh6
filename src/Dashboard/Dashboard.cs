using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Apex
{
    Dashboard dashboard;

    // The main window. Everything is drawn on a 1100 x 780 canvas that scales with the window.
    // Each page is in its own file. Tune and the calculator are web pages placed on top (see WebPages.cs).
    partial class Dashboard : Form
    {
        static class Page
        {
            public const int Car = 0,
                Engine = 1,
                Statistics = 2,
                Surface = 3,
                Tune = 4,
                Events = 5,
                Track = 6;
        }

        static readonly string[] TabNames = { "Car", "Tune", "Track" };
        static readonly int[] TabPages = { Page.Car, Page.Tune, Page.Track };
        static readonly string[] WheelTitles = { "FRONT LEFT", "FRONT RIGHT", "REAR LEFT", "REAR RIGHT" };

        readonly Apex app;
        readonly ContextMenuStrip moreMenu = new ContextMenuStrip();
        int page;
        bool simulated; // rendering test previews

        public Dashboard(Apex owner)
        {
            app = owner;
            Text = "Apex Live";
            DoubleBuffered = true;
            BackColor = Color.FromArgb(12, 18, 27);
            ClientSize = new Size(1100, 780);
            MinimumSize = new Size(630, 450);
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(1100, area.Width - 40), Math.Min(780, area.Height - 60));
            BuildMoreMenu();
            FormClosed += delegate
            {
                moreMenu.Dispose();
            };
            Resize += delegate
            {
                PositionWebPage();
            };
            KeyDown += HandleKey;
            MouseDown += HandleClick;
            MouseWheel += delegate(object sender, MouseEventArgs e)
            {
                if (page == Page.Events)
                    ScrollLog(Math.Sign(e.Delta) * 3);
            };
            AttachTrackMouse();
        }

        void BuildMoreMenu()
        {
            moreMenu.Items.Add(
                "Driving events",
                null,
                delegate
                {
                    SwitchPage(Page.Events);
                }
            );
            moreMenu.Items.Add(
                "Run statistics",
                null,
                delegate
                {
                    SwitchPage(Page.Statistics);
                }
            );
            moreMenu.Items.Add(
                "Engine and inputs",
                null,
                delegate
                {
                    SwitchPage(Page.Engine);
                }
            );
            moreMenu.Items.Add(
                "Road surface readings",
                null,
                delegate
                {
                    SwitchPage(Page.Surface);
                }
            );
            moreMenu.Items.Add(new ToolStripSeparator());
            moreMenu.Items.Add(
                "Base tune calculator",
                null,
                delegate
                {
                    SwitchPage(Page.Car);
                    OpenWebPage();
                }
            );
            var onTop = new ToolStripMenuItem(
                "Always on top",
                null,
                delegate
                {
                    TopMost = !TopMost;
                }
            );
            moreMenu.Items.Add(onTop);
            moreMenu.Opening += delegate
            {
                onTop.Checked = TopMost;
            };
        }

        void SwitchPage(int index)
        {
            if (webPageLoading)
                return;
            if (index == Page.Tune && editorOpen)
                return;
            CloseWebPage();
            page = index;
            if (index == Page.Tune && app.carFolder != "")
                OpenWebPage(true);
            Invalidate();
        }

        void HandleKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D3)
                SwitchPage(TabPages[e.KeyCode - Keys.D1]);
            if (e.KeyCode == Keys.S)
                SwitchPage(Page.Tune);
            if (e.KeyCode == Keys.T)
                TopMost = !TopMost;
            if (e.KeyCode == Keys.Escape)
                Close();
            Invalidate();
        }

        void HandleClick(object sender, MouseEventArgs e)
        {
            PointF point = ToCanvas(e);
            float x = point.X,
                y = point.Y;
            if (y >= 10 && y < 50)
            {
                for (int i = 0; i < TabNames.Length; i++)
                    if (x >= 350 + i * 165 && x < 507 + i * 165)
                    {
                        SwitchPage(TabPages[i]);
                        return;
                    }
                if (x >= 932 && x < 1076)
                {
                    moreMenu.Show(this, e.Location);
                    return;
                }
            }
            if (y >= 729 && y < 765 && x >= 724 && x < 1076)
            {
                if (x < 900)
                    app.Reset();
                else
                    app.OpenGarage();
            }
            else if (page == Page.Track && y > 58)
                TrackClick(x, y);
            else if (page == Page.Events)
                LogClick(x, y);
            else if (app.live != null && y >= 636 && y <= 711 && x >= 24 && x < 1076)
            {
                logOffset = 0;
                SwitchPage(Page.Events);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            g = e.Graphics;
            g.Clear(BackColor);
            float scale = CanvasScale();
            g.TranslateTransform((ClientSize.Width - 1100 * scale) / 2, (ClientSize.Height - 780 * scale) / 2);
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawTabs();
            DrawBottomBar();
            if (page == Page.Track)
                DrawTrack();
            else if (page == Page.Events && app.live == null)
                DrawLog();
            else if (app.live == null)
                DrawWaiting();
            else
                DrawLivePage();
        }

        void DrawLivePage()
        {
            DrawLiveHeader();
            if (page == Page.Events)
            {
                DrawLog();
                DrawEventBar();
                return;
            }
            if (page == Page.Car)
            {
                DrawCarBody();
                for (int i = 0; i < 4; i++)
                    DrawWheelCard(i);
            }
            if (page == Page.Engine)
                DrawEngine();
            if (page == Page.Statistics)
                DrawStatistics();
            if (page == Page.Surface)
                DrawSurface();
            if (page == Page.Tune)
                DrawLabel("Opening Tune…", 24, 147, 22, white);
            else
                DrawLegend();
            DrawEventBar();
        }

        void DrawTabs()
        {
            DrawLabel("APEX LIVE", 24, 12, 24, white);
            string detail =
                page == Page.Engine ? "Engine and inputs"
                : page == Page.Statistics ? "Run statistics"
                : page == Page.Surface ? "Road surface"
                : page == Page.Events ? "Driving events"
                : "";
            if (detail != "")
                DrawLabel(detail, 173, 21, 15, muted);
            FillBox(24, 52, 1052, 1, card);
            for (int i = 0; i < TabNames.Length; i++)
            {
                int x = 350 + i * 165;
                bool selected = page == TabPages[i];
                FillBox(x, 10, 157, 40, selected ? lime : card);
                DrawLabel(TabNames[i], x + 16, 18, 18, selected ? BackColor : white);
            }
            FillBox(932, 10, 144, 40, card);
            DrawLabel("More  ▾", 949, 19, 16, white);
        }

        void DrawWaiting()
        {
            DrawLabel(app.status, 25, 75, 21, white);
            if (page == Page.Tune)
            {
                FillBox(24, 147, 1052, 170, card);
                DrawLabel("Drive your car to open its tune", 45, 174, 24, white);
                DrawLabel(
                    "Enable Car Dash in Forza and enter Free Roam. Apex will load the tune for the detected car.",
                    45,
                    224,
                    17,
                    muted
                );
                return;
            }
            DrawCarBody();
            for (int i = 0; i < 4; i++)
            {
                int x = i % 2 == 0 ? 24 : 748,
                    y = i < 2 ? 147 : 375;
                FillBox(x, y, 328, 215, card);
                DrawLabel(WheelTitles[i], x + 16, y + 18, 16, cyan);
                DrawLabel("Travel       — %", x + 16, y + 60, 20, muted);
                DrawLabel("Tire temp   — °C", x + 16, y + 103, 20, muted);
                DrawLabel("Slip            —", x + 16, y + 146, 20, muted);
            }
            DrawLabel(
                "Waiting for the first driving sample. Leave the game menu and enter Free Roam.",
                25,
                612,
                20,
                white
            );
            DrawLabel("Car Dash   /   127.0.0.1   /   UDP 5300", 25, 655, 17, cyan);
        }

        void DrawLiveHeader()
        {
            string caption = simulated ? "SIMULATED   /   ROAD TEST" : app.carName;
            DrawLabel(
                caption.Length > 48 ? caption.Substring(0, 46) + "…" : caption,
                24,
                57,
                caption.Length > 36 ? 14 : 18,
                white
            );
            DrawLabel((app.paused ? "PAUSED" : "LIVE") + "   /   " + app.carId, 24, 86, 14, app.paused ? amber : cyan);
            DrawLabel((Live(Packet.Speed) * 3.6).ToString("0") + " km/h", 449, 66, 29, white);
            DrawLabel("G " + app.live[Packet.Gear], 635, 66, 29, white);
            DrawLabel(Live(Packet.Rpm).ToString("0") + " rpm", 758, 66, 29, white);
            DrawLabel((app.live[Packet.Throttle] / 255f).ToString("P0") + " gas", 963, 80, 15, muted);
            FillBox(24, 118, 1052, 5, card);
            FillBox(
                24,
                118,
                1052 * Clamp(Live(Packet.Rpm) / Math.Max(1, Live(Packet.MaxRpm))),
                5,
                LevelColor(Live(Packet.Rpm) / Math.Max(1, Live(Packet.MaxRpm)), .88, .97)
            );
        }

        void DrawLegend()
        {
            DrawLabel("NORMAL", 24, 604, 14, lime);
            DrawLabel("WATCH", 111, 604, 14, amber);
            DrawLabel("CHECK", 186, 604, 14, red);
            DrawLabel(
                page == Page.Car
                    ? "Travel 90 / 98.5%    •    Slip 0.8 / 1.1    •    Temp 100 / 115°C    •    Blue below 60°C"
                    : "Road-grip estimates only. Zero values may indicate unavailable session data.",
                275,
                602,
                16,
                muted
            );
        }

        void DrawBottomBar()
        {
            FillBox(24, 724, 1052, 46, card);
            DrawLabel(
                app.udp == null ? "OFFLINE"
                    : app.paused ? "STANDBY"
                    : "LIVE",
                36,
                736,
                15,
                app.paused ? amber : lime
            );
            DrawLabel("127.0.0.1    /    UDP 5300", 145, 736, 15, muted);
            DrawLabel(app.frames + " samples", 368, 736, 15, white);
            if (app.problem != "")
                DrawClipped(app.problem, 520, 736, 195, 15, amber);
            string[] commands = { "Reset run", "Garage" };
            for (int i = 0; i < commands.Length; i++)
            {
                FillBox(724 + i * 176, 729, 170, 36, Color.FromArgb(43, 56, 71));
                DrawLabel(commands[i], 746 + i * 176, 735, 16, white);
            }
        }

        void DrawEventBar()
        {
            FillBox(24, 636, 1052, 75, card);
            FillBox(24, 636, 5, 75, app.activePatterns.Count > 0 ? amber : cyan);
            DrawLabel("Driving events", 41, 645, 15, cyan);
            DrawLabel(app.activePatterns.Count + " active", 41, 675, 15, white);
            var e = app.events.LastOrDefault();
            string title = e == null ? "Watching for grip loss" : e.Summary();
            string hint = e == null ? "Click here to review driving events and recurring problems." : e.detail;
            if (!app.paused && !app.finished && app.active != "" && app.grip == app.activeLabel)
            {
                title = Describe(app.grip);
                hint = Tip(app.grip);
            }
            if (page == Page.Events)
            {
                title = "An event is one moment. A pattern is based on the whole run.";
                hint = "Easing means the warning fell below its threshold. It does not confirm a fix.";
            }
            DrawClipped(title, 180, 642, 875, 18, white);
            DrawClipped(hint, 180, 675, 875, 15, muted);
        }
    }
}

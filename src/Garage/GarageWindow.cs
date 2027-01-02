using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Apex
{
    void OpenGarage()
    {
        SaveRun();
        try
        {
            using (var window = new GarageWindow(garageRoot, carFolder))
                window.ShowDialog(dashboard);
        }
        catch (Exception ex)
        {
            ReportProblem(ex);
        }
    }

    // Browses saved cars, edits tune sheets and attaches screenshots.
    class GarageWindow : Form
    {
        readonly string root;
        string folder = "";
        bool unsaved; // the open tune sheet was edited
        bool restoring; // a selection is being put back after the driver kept their edits
        int selectedFile = -1;

        readonly ComboBox cars = new ComboBox
        {
            Left = 18,
            Top = 18,
            Width = 540,
            DropDownStyle = ComboBoxStyle.DropDownList,
        };
        readonly ListBox files = new ListBox
        {
            Left = 18,
            Top = 103,
            Width = 310,
            Height = 416,
            HorizontalScrollbar = true,
        };
        readonly TextBox sheet = new TextBox
        {
            Left = 344,
            Top = 103,
            Width = 485,
            Height = 416,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(32, 38, 49),
            ForeColor = Color.White,
        };
        readonly Label help = new Label
        {
            Left = 18,
            Top = 60,
            Width = 805,
            Height = 42,
            Text =
                "Calculator draft updates automatically. Build files are snapshots. Select a Tune file to edit.\nTest files show samples and advice. Plans are suggestions.",
        };
        readonly Button save = new Button
        {
            Text = "Save tune version",
            Left = 344,
            Top = 532,
            Width = 195,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.FromArgb(195, 253, 83),
        };
        readonly Button open = new Button
        {
            Text = "Open files",
            Left = 600,
            Top = 14,
            Width = 215,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
        };
        readonly Button refresh = new Button
        {
            Text = "Refresh list",
            Left = 18,
            Top = 532,
            Width = 160,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
        };
        readonly Button attach = new Button
        {
            Text = "Attach screen",
            Left = 565,
            Top = 532,
            Width = 210,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
        };

        public GarageWindow(string garageRoot, string currentCar)
        {
            root = garageRoot;
            Text = "Apex  /  Garage and tune history";
            ClientSize = new Size(850, 590);
            BackColor = Color.FromArgb(19, 22, 30);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 10);
            StartPosition = FormStartPosition.CenterParent;
            AutoScroll = true;
            Controls.AddRange(new Control[] { attach, cars, files, sheet, help, save, open, refresh });

            sheet.TextChanged += delegate
            {
                if (!sheet.ReadOnly)
                    unsaved = true;
            };
            files.SelectedIndexChanged += delegate
            {
                ShowFile();
            };
            files.DoubleClick += delegate
            {
                if (files.Text.EndsWith(".png"))
                    Process.Start(Path.Combine(folder, files.Text));
            };
            cars.SelectedIndexChanged += delegate
            {
                ShowCar();
            };
            attach.Click += delegate
            {
                AttachScreens();
            };
            refresh.Click += delegate
            {
                if (ConfirmDiscard())
                    Reload();
            };
            open.Click += delegate
            {
                Process.Start(folder == "" ? root : folder);
            };
            save.Click += delegate
            {
                SaveSheet();
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                e.Cancel = !ConfirmDiscard();
            };
            ListCars(currentCar);
        }

        void ListCars(string currentCar)
        {
            cars.FormattingEnabled = true;
            cars.Format += delegate(object sender, ListControlConvertEventArgs e)
            {
                string key = Convert.ToString(e.ListItem);
                e.Value = LookUpCar(key) + "   /   " + key;
            };
            foreach (string car in Directory.GetDirectories(root).OrderByDescending(x => Directory.GetLastWriteTime(x)))
                cars.Items.Add(Path.GetFileName(car));
            if (cars.Items.Count > 0)
                cars.SelectedIndex = Math.Max(0, cars.Items.IndexOf(Path.GetFileName(currentCar)));
            else
                help.Text = "No cars recorded yet. Enable Data Out, drive in FH6, then reopen Garage.";
        }

        bool ConfirmDiscard()
        {
            return !unsaved
                || MessageBox.Show(this, "Discard unsaved edits?", "Garage", MessageBoxButtons.YesNo)
                    == DialogResult.Yes;
        }

        void ShowCar()
        {
            if (restoring)
                return;
            if (!ConfirmDiscard())
            {
                restoring = true;
                cars.SelectedItem = Path.GetFileName(folder);
                restoring = false;
                return;
            }
            folder = Path.Combine(root, (string)cars.SelectedItem);
            Reload();
        }

        void Reload()
        {
            unsaved = false;
            files.Items.Clear();
            selectedFile = -1;
            save.Enabled = false;
            sheet.ReadOnly = true;
            sheet.Clear();
            if (folder == "")
                return;
            var names = Directory
                .GetFiles(folder)
                .Where(x => x.EndsWith(".txt") || x.EndsWith(".png"))
                .OrderByDescending(x => Path.GetFileName(x).StartsWith("Tune "))
                .ThenByDescending(x => x);
            foreach (string file in names)
                files.Items.Add(Path.GetFileName(file));
            if (files.Items.Count > 0)
                files.SelectedIndex = 0;
        }

        void ShowFile()
        {
            if (restoring || files.SelectedIndex < 0)
                return;
            if (!ConfirmDiscard())
            {
                restoring = true;
                files.SelectedIndex = selectedFile;
                restoring = false;
                return;
            }
            selectedFile = files.SelectedIndex;
            string file = files.Text;
            try
            {
                sheet.ReadOnly = !file.StartsWith("Tune ");
                save.Enabled = !sheet.ReadOnly;
                sheet.Text = file.EndsWith(".png")
                    ? "Double-click the file to open the saved tuning screen."
                    : ReadGarageFile(Path.Combine(folder, file));
                unsaved = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        void SaveSheet()
        {
            try
            {
                File.WriteAllText(Path.Combine(folder, "Tune " + Stamp() + ".txt"), sheet.Text);
                Reload();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        void AttachScreens()
        {
            if (folder == "" || !ConfirmDiscard())
                return;
            using (var dialog = new OpenFileDialog { Filter = "Screenshots|*.png;*.jpg;*.jpeg", Multiselect = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    foreach (string path in dialog.FileNames)
                        using (Image image = Image.FromFile(path))
                            image.Save(
                                Path.Combine(
                                    folder,
                                    "Screen " + Stamp() + "-" + Guid.NewGuid().ToString("N").Substring(0, 4) + ".png"
                                ),
                                ImageFormat.Png
                            );
                    Reload();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message);
                }
            }
        }
    }
}

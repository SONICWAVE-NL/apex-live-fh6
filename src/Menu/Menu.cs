using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

partial class Apex
{
    Menu menu;

    // The app window. It shows one web page, Menu.html, which stays loaded until the app closes.
    class Menu : Form
    {
        public readonly MenuLink Link;
        readonly Label message = new Label();
        WebView2 view;
        int restarts;

        public Menu(Apex app)
        {
            Link = new MenuLink(app, this);
            Text = "Apex Live";
            BackColor = Color.FromArgb(35, 31, 42);
            MinimumSize = new Size(480, 420);
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(1360, area.Width - 40), Math.Min(880, area.Height - 60));
            message.Dock = DockStyle.Fill;
            message.TextAlign = ContentAlignment.MiddleCenter;
            message.ForeColor = Color.White;
            message.Font = new Font("Segoe UI", 12);
            message.Text = "Opening Apex Live…";
            Controls.Add(message);
            Shown += delegate
            {
                OpenPage();
            };
        }

        async void OpenPage()
        {
            try
            {
                var web = new WebView2();
                view = web;
                web.Dock = DockStyle.Fill;
                web.DefaultBackgroundColor = BackColor;
                web.CreationProperties = new CoreWebView2CreationProperties
                {
                    UserDataFolder = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "ApexLive",
                        "CalculatorProfile"
                    ),
                };
                Controls.Add(web);
                web.BringToFront();
                await web.EnsureCoreWebView2Async(null);
                if (IsDisposed || web != view)
                    return;
                CoreWebView2 core = web.CoreWebView2;
                RestrictToLocalPage(core);
                core.WebMessageReceived += delegate(object sender, CoreWebView2WebMessageReceivedEventArgs e)
                {
                    // Later, because a file dialog must not open inside this event.
                    string text = e.TryGetWebMessageAsString();
                    BeginInvoke(new Action(() => Link.Handle(text)));
                };
                core.ProcessFailed += delegate(object sender, CoreWebView2ProcessFailedEventArgs e)
                {
                    if (
                        e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited
                        || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited
                    )
                        BeginInvoke(new Action(Restart));
                };
                Link.Post = core.PostWebMessageAsJson;
                core.NavigateToString(ReadResource("Menu.html"));
                web.Focus();
            }
            catch (Exception ex)
            {
                ClosePage();
                if (!IsDisposed)
                    message.Text =
                        "Apex Live could not open its menu.\n\nInstall the Microsoft Edge WebView2 Runtime and keep the three WebView2 DLL files next to ApexLive.exe.\n\n"
                        + ex.Message;
            }
        }

        // The run keeps recording while the page is restarted. Unsaved edits are restored from the draft.
        void Restart()
        {
            ClosePage();
            if (IsDisposed)
                return;
            if (++restarts > 3)
                message.Text = "The menu stopped several times. Close Apex Live and open it again.";
            else
                OpenPage();
        }

        void ClosePage()
        {
            Link.Disconnect();
            if (view == null)
                return;
            Controls.Remove(view);
            view.Dispose();
            view = null;
        }

        static void RestrictToLocalPage(CoreWebView2 core)
        {
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false; // F5 would reload the page
            core.Settings.IsStatusBarEnabled = false;
            core.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e)
            {
                e.Handled = true;
            };
            core.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e)
            {
                if (e.Uri != "about:blank" && !e.Uri.StartsWith("data:text/html"))
                    e.Cancel = true;
            };
        }
    }
}

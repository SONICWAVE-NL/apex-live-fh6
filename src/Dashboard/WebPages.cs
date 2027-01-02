using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

partial class Apex
{
    // Hosts Tune.html and the base tune calculator in an embedded Edge control.
    partial class Dashboard
    {
        WebView2 webView;
        bool webPageLoading;
        string webPageFolder = ""; // car the page was opened for

        async void OpenWebPage(bool editor = false)
        {
            if (webPageLoading)
                return;
            if (webView != null)
            {
                CloseWebPage();
                return;
            }
            if (app.carFolder == "")
            {
                MessageBox.Show(this, "Enter Free Roam first so the calculator can identify the car.");
                return;
            }
            string folder = app.carFolder,
                identity = app.carId,
                car = app.carName;
            webPageFolder = folder;
            editorOpen = editor;
            webPageLoading = true;
            try
            {
                var view = new WebView2();
                webView = view;
                view.CreationProperties = new CoreWebView2CreationProperties
                {
                    UserDataFolder = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "ApexLive",
                        "CalculatorProfile"
                    ),
                };
                Controls.Add(view);
                PositionWebPage();
                await view.EnsureCoreWebView2Async(null);
                if (view != webView || view.IsDisposed)
                    return;

                CoreWebView2 web = view.CoreWebView2;
                RestrictToLocalPages(web);
                web.WebMessageReceived += delegate(object sender, CoreWebView2WebMessageReceivedEventArgs e)
                {
                    if (view != webView || folder != webPageFolder)
                        return;
                    try
                    {
                        string message = e.TryGetWebMessageAsString();
                        if (editor)
                            HandleEditorMessage(message);
                        else
                            HandleCalculatorMessage(web, message, folder, identity, car);
                    }
                    catch (Exception ex)
                    {
                        web.PostWebMessageAsString("Save failed: " + ex.Message);
                    }
                };
                web.NavigateToString(ReadResource(editor ? "Tune.html" : "FH6-Tuner.html"));
            }
            catch (Exception ex)
            {
                CloseWebPage();
                page = Page.Car;
                MessageBox.Show(this, "Could not open the embedded page. " + ex.Message);
            }
            finally
            {
                webPageLoading = false;
            }
        }

        static void RestrictToLocalPages(CoreWebView2 web)
        {
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.AreDevToolsEnabled = false;
            web.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e)
            {
                e.Handled = true;
            };
            web.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e)
            {
                if (e.Uri != "about:blank" && !e.Uri.StartsWith("data:text/html"))
                    e.Cancel = true;
            };
        }

        public void CloseWebPage()
        {
            if (webView != null)
            {
                webView.Dispose();
                webView = null;
            }
            webPageFolder = "";
            editorOpen = editorReady = false;
            Invalidate();
        }

        void PositionWebPage()
        {
            if (webView == null)
                return;
            float scale = CanvasScale();
            int top = (int)((ClientSize.Height - 780 * scale) / 2 + 120 * scale);
            webView.Bounds = new Rectangle(0, top, ClientSize.Width, Math.Max(1, ClientSize.Height - top));
        }

        void HandleCalculatorMessage(CoreWebView2 web, string message, string folder, string identity, string car)
        {
            if (message == "ready")
            {
                string path = Path.Combine(folder, "Calculator.json");
                string draft = File.Exists(path) ? File.ReadAllText(path) : "{}";
                web.PostWebMessageAsJson(
                    Json.Serialize(
                        new
                        {
                            model = car,
                            drive = identity.Split(' ').Last(),
                            identity = identity,
                            draft = draft,
                        }
                    )
                );
                return;
            }
            var input = Json.Deserialize<Dictionary<string, string>>(message);
            bool version = input["save"] == "version";
            string details =
                car + "\r\n" + identity + "\r\nCalculator proposal, not measured settings\r\n" + input["summary"];
            SaveBuild(folder, details, input["inputs"], version);
            if (app.carFolder == folder && app.frames == 0)
            {
                app.linkedBuild = details;
                app.SaveRun();
            }
            web.PostWebMessageAsString(version ? "Build version saved to Garage" : "Draft saved to Garage");
        }
    }
}

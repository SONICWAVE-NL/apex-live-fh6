using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

partial class Apex
{
    // Exchanges messages with Tune.html.
    partial class Dashboard
    {
        bool editorOpen,
            editorReady;
        int previousSamples = -1;
        string previousRun = "";

        public void RefreshEditor()
        {
            if (!editorOpen)
            {
                if (page == Page.Tune && app.carFolder != "" && webView == null && !webPageLoading)
                    SwitchPage(Page.Tune);
                return;
            }
            if (webPageFolder != app.carFolder)
            {
                CloseWebPage();
                page = Page.Car;
                return;
            }
            try
            {
                SendEditorState(false);
            }
            catch (Exception ex)
            {
                CloseWebPage();
                page = Page.Car;
                MessageBox.Show(this, ex.Message);
            }
        }

        void SendEditorState(bool init)
        {
            if (
                !editorOpen
                || !editorReady
                || webView == null
                || webView.CoreWebView2 == null
                || webPageFolder != app.carFolder
            )
                return;
            if (previousRun != app.runFile)
                init = true;
            if (!init && app.frames / 30 == previousSamples / 30)
                return;
            previousSamples = app.frames;
            previousRun = app.runFile;
            var proposal = app.BuildProposal();
            string draft = Path.Combine(app.carFolder, "Editor.json");
            webView.CoreWebView2.PostWebMessageAsJson(
                Json.Serialize(
                    new
                    {
                        init = init,
                        reports = init ? app.reports : null,
                        keys = settingNames,
                        values = app.targets,
                        increment = app.heightStep,
                        car = app.carName,
                        drive = app.carId.Split(' ').Last(),
                        frames = app.frames,
                        finished = app.finished,
                        proposal = proposal,
                        locks = app.locks,
                        drift = app.driftMode,
                        grip = app.grip,
                        comparison = app.Compare(),
                        checklist = app.review,
                        draft = init && File.Exists(draft) ? File.ReadAllText(draft) : null,
                    }
                )
            );
        }

        void HandleEditorMessage(string message)
        {
            if (webPageFolder != app.carFolder)
            {
                CloseWebPage();
                return;
            }
            if (message == "ready")
            {
                editorReady = true;
                SendEditorState(true);
                return;
            }
            if (message == "garage")
            {
                app.OpenGarage();
                return;
            }
            if (message == "finish")
            {
                FinishTest();
                return;
            }

            CoreWebView2 web = webView.CoreWebView2;
            string draftFile = Path.Combine(app.carFolder, "Editor.json");
            var input = Json.Deserialize<Dictionary<string, string>>(message);
            switch (input["cmd"])
            {
                case "draft":
                    WriteSafe(draftFile, message);
                    break;
                case "discard":
                    WriteSafe(draftFile, "");
                    SendEditorState(true);
                    break;
                case "save":
                    app.BeginSetup(
                        Json.Deserialize<string[]>(input["values"]),
                        input["inc"],
                        Json.Deserialize<bool[]>(input["locks"]),
                        input["drift"] == "true"
                    );
                    WriteSafe(draftFile, "");
                    SendEditorState(true);
                    web.PostWebMessageAsString("Saved. Drive above 35 km/h to test this setup.");
                    break;
                case "reports":
                    app.StoreReports(input["items"]);
                    web.PostWebMessageAsString("Handling reports saved for this car.");
                    break;
                case "check":
                    app.SelectChecks(Json.Deserialize<int[]>(input["ids"]));
                    break;
                case "apply":
                    app.SelectChecks(Json.Deserialize<int[]>(input["ids"]));
                    app.SaveChecks();
                    WriteSafe(draftFile, "");
                    SendEditorState(true);
                    web.PostWebMessageAsString("Checked settings saved. Drive the same route to compare.");
                    break;
            }
        }

        void FinishTest()
        {
            if (app.frames < 600)
                throw new Exception("Collect 600 moving samples first.");
            app.EvaluatePatterns();
            app.finished = true;
            app.CreateChecklist();
            app.SaveRun();
            previousSamples = -60;
            SendEditorState(false);
        }
    }
}

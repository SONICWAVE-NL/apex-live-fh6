using System;
using System.IO;
using System.Windows.Forms;

partial class Apex
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        string garage = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ApexLive",
            "Garage"
        );
        var apex = new Apex(garage);
        apex.StartListening();
        apex.dashboard = new Dashboard(apex);
        Application.Run(apex.dashboard);
        apex.Shutdown();
    }
}

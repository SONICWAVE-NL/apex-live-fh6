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
        apex.menu = new Menu(apex);
        Application.Run(apex.menu);
        apex.Shutdown();
    }
}

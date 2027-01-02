using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;

// Replaces src/Program.cs in "build.cmd test". Feeds simulated packets through the app in a temporary garage.
partial class Apex
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        var apex = new Apex(Path.Combine(Application.StartupPath, "test-" + Guid.NewGuid().ToString("N")));
        apex.TestRecommendations();
        apex.TestRunFiles();
        apex.TestScope();
        apex.TestLink();
        apex.TestAuto();
        apex.TestGrip();
        apex.TestChecks();
        apex.TestEvidence();
        apex.TestTrack();
        apex.TestLogbook();
        apex.TestReports();
        TestMenu();
        Console.WriteLine("Passed");
    }

    static void WriteFloat(byte[] p, int i, float x)
    {
        BitConverter.GetBytes(x).CopyTo(p, i);
    }

    // Understeer, oversteer, wheelspin, bottoming out and a clean run, each sent once through a real UDP socket.
    void TestRecommendations()
    {
        int[] expectedSteps = { -5, -5, -3, 2, 0 };
        using (var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
        using (var sender = new UdpClient())
        {
            receiver.Client.ReceiveTimeout = 1000;
            udp = receiver; // previews show the connected state
            for (int k = 0; k < 5; k++)
            {
                Reset();
                byte[] p = new byte[Packet.Length];
                p[Packet.IsDriving] = 1;
                p[Packet.Drivetrain] = RearWheelDrive;
                WriteFloat(p, Packet.Speed, 30);
                WriteFloat(p, Packet.LateralAccel, 6);
                if (k < 2)
                {
                    WriteFloat(p, Packet.SlipAngle + k * 8, 1);
                    WriteFloat(p, Packet.SlipAngle + Packet.FrontRight + k * 8, 1);
                }
                if (k == 2)
                {
                    p[Packet.Throttle] = 255;
                    WriteFloat(p, Packet.SlipRatio + Packet.RearLeft, 2);
                    WriteFloat(p, Packet.SlipRatio + Packet.RearRight, 2);
                }
                if (k == 3)
                    WriteFloat(p, Packet.SuspensionTravel, 1);
                sender.Send(p, p.Length, (IPEndPoint)receiver.Client.LocalEndPoint);
                IPEndPoint remote = null;
                byte[] input = receiver.Receive(ref remote);
                for (int i = 0; i < 610; i++)
                {
                    BitConverter.GetBytes(i * 16).CopyTo(input, Packet.Timestamp);
                    ReadPacket(input);
                }
                Console.WriteLine(advice);
                if (step != expectedSteps[k])
                    throw new Exception("Recommendation " + k);
                p[Packet.CarId] = 1;
                ReadPacket(p);
                if (frames != 1)
                    throw new Exception("Car switch");
            }
        }
        SaveRun();
    }

    void TestRunFiles()
    {
        Func<string, string[]> saved = pattern => Directory.GetFiles(garageRoot, pattern, SearchOption.AllDirectories);
        if (
            Directory.GetDirectories(garageRoot).Length != 2
            || saved("Tune *.txt").Length != 2
            || saved("Plan *.txt").Length < 4
            || saved("Test *.txt").Count(f => File.ReadAllText(f).Contains("TESTED")) < 5
        )
            throw new Exception("Run files");
    }

    void TestLogbook()
    {
        string path = Path.Combine(garageRoot, "Log legacy.txt");
        string legacy =
            "23:31:53   Rear wheelspin · straight   45 km/h   Abrupt input nearby\r\n23:32:00   CLEARED   RL high combined slip   19.5%  (217/1110)   Below run threshold";
        File.WriteAllText(path, legacy);
        string rendered = ReadGarageFile(path);
        if (
            !rendered.Contains("rear-left")
            || !rendered.Contains("rear tires spun")
            || !rendered.Contains("LESS FREQUENT")
            || File.ReadAllText(path) != legacy
        )
            throw new Exception("Legacy log");
        if (!Describe("Power oversteer · exit").Contains("leaving a turn"))
            throw new Exception("Corner terminology");
    }

    void TestReports()
    {
        StoreReports(
            Json.Serialize(
                new[]
                {
                    new DriverReport
                    {
                        problem = 0,
                        phase = 0,
                        text = "Rear slides on exit",
                        note = "Turn 4",
                    },
                }
            )
        );
        LoadReports();
        if (reports.Length != 1 || !File.ReadAllText(runFile).Contains("Turn 4"))
            throw new Exception("Report archive failed");
        StoreReports("[]");
        LoadReports();
        if (reports.Length != 0)
            throw new Exception("Report removal failed");
    }

    void TestLink()
    {
        if (LookUpCar("CAR #4270 - PI 781 - RWD") != "2025 Ford Mustang GTD")
            throw new Exception("Car lookup failed");
        SaveBuild(carFolder, "Synthetic build", "{}", true);
        if (ReadBuild(carFolder) != "Synthetic build" || !Directory.GetFiles(carFolder, "Build *.txt").Any())
            throw new Exception("Build storage failed");
        Reset();
        SaveRun();
        if (!File.ReadAllText(runFile).Contains("Synthetic build"))
            throw new Exception("Run link failed");
    }
}

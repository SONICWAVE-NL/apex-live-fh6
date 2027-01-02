using System;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;

partial class Apex
{
    UdpClient udp;
    readonly Timer pollTimer = new Timer();

    void StartListening()
    {
        try
        {
            udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 5300));
        }
        catch (SocketException)
        {
            status = "Port 5300 unavailable. Close other listeners and restart.";
            return;
        }
        pollTimer.Interval = 50;
        pollTimer.Tick += delegate
        {
            PollUdp();
            if (dashboard != null && !dashboard.IsDisposed)
            {
                dashboard.RefreshEditor();
                dashboard.Invalidate();
            }
        };
        pollTimer.Start();
    }

    void Shutdown()
    {
        pollTimer.Stop();
        SaveRun();
        if (udp != null)
            udp.Close();
    }

    void PollUdp()
    {
        try
        {
            IPEndPoint ep = null;
            for (int n = 0; n < 100 && udp.Available > 0; n++)
                ReadPacket(udp.Receive(ref ep));
        }
        catch (SocketException)
        {
            status = "UDP error. Restart Apex Live.";
        }
        if (lastPacket != default(DateTime) && (DateTime.UtcNow - lastPacket).TotalSeconds > 2)
        {
            route.split = true;
            EndGrip();
            paused = true;
            status = "Feed paused   /   last readings retained";
        }
    }
}

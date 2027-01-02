using System;
using System.IO;
using System.Linq;

partial class Apex
{
    Evidence evidence = new Evidence();

    // Full-throttle readings on a straight in one gear, and how often both rear tires were spinning.
    class Pull
    {
        public int samples,
            hits,
            passes,
            attempts;
        public uint last;
        public bool counted;
        public double low = 9999,
            high;

        public void Add(uint ms, double speed, bool spinBoth)
        {
            if (samples == 0 || unchecked(ms - last) > 1200)
            {
                counted = false;
                attempts++;
            }
            last = ms;
            samples++;
            if (!spinBoth)
                return;
            hits++;
            low = Math.Min(low, speed);
            high = Math.Max(high, speed);
            if (!counted)
            {
                passes++;
                counted = true;
            }
        }
    }

    class Evidence
    {
        public Pull[] gears = Enumerable.Range(0, 11).Select(x => new Pull()).ToArray();

        public void Add(
            uint ms,
            int gear,
            double speed,
            double gas,
            double brake,
            double steer,
            double lateral,
            double yaw,
            double rl,
            double rr,
            double tl,
            double tr
        )
        {
            if (
                gear < 1
                || gear > 10
                || gas <= 190
                || brake >= 10
                || Math.Abs(steer) > 15
                || Math.Abs(lateral) > 2
                || Math.Abs(yaw) > .10
                || tl >= 115
                || tr >= 115
            )
                return;
            gears[gear].Add(ms, speed, rl > 1.1 && rr > 1.1);
        }

        public void AddPacket(byte[] p)
        {
            if (
                p[Packet.Handbrake] > 0
                || BitConverter.ToInt32(p, Packet.RumbleStrip + Packet.RearLeft) != 0
                || BitConverter.ToInt32(p, Packet.RumbleStrip + Packet.RearRight) != 0
                || ReadFloat(p, Packet.PuddleDepth + Packet.RearLeft) > .12
                || ReadFloat(p, Packet.PuddleDepth + Packet.RearRight) > .12
            )
                return;
            Add(
                BitConverter.ToUInt32(p, Packet.Timestamp),
                p[Packet.Gear],
                ReadFloat(p, Packet.Speed) * 3.6,
                p[Packet.Throttle],
                p[Packet.Brake],
                (sbyte)p[Packet.Steer],
                ReadFloat(p, Packet.LateralAccel),
                ReadFloat(p, Packet.YawRate),
                ReadFloat(p, Packet.SlipRatio + Packet.RearLeft),
                ReadFloat(p, Packet.SlipRatio + Packet.RearRight),
                (ReadFloat(p, Packet.TireTemp + Packet.RearLeft) - 32) / 1.8,
                (ReadFloat(p, Packet.TireTemp + Packet.RearRight) - 32) / 1.8
            );
        }

        public void ReadCsv(string path)
        {
            if (!File.Exists(path))
                return;
            foreach (string row in File.ReadLines(path).Skip(1))
            {
                string[] c = row.Split(',');
                if (c.Length < 30)
                    continue;
                uint t;
                int gear;
                if (!uint.TryParse(c[0], out t) || !int.TryParse(c[3], out gear))
                    continue;
                try
                {
                    Func<int, double> n = k => double.Parse(c[k], Invariant);
                    Add(t, gear, n(1), n(4), n(5), n(6), n(7), n(28), n(26), n(27), n(18), n(19));
                }
                catch (FormatException) { }
                catch (OverflowException) { }
            }
        }
    }
}

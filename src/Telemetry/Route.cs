using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

partial class Apex
{
    // One point on the driven path. Wheels holds slip, travel % and temperature for each tire.
    class Sample
    {
        public double x,
            y,
            z,
            speed,
            dist;
        public uint ms;
        public int gas,
            brake,
            gear,
            flags;
        public bool gap;
        public string issue = "";
        public double[] wheels = new double[12];

        public double Distance(Sample b)
        {
            return Math.Sqrt((x - b.x) * (x - b.x) + (z - b.z) * (z - b.z));
        }

        public string Line()
        {
            return String.Join(
                "|",
                new[]
                {
                    ms.ToString(),
                    x.ToString("F3", Invariant),
                    y.ToString("F3", Invariant),
                    z.ToString("F3", Invariant),
                    speed.ToString("F1", Invariant),
                    gas.ToString(),
                    brake.ToString(),
                    gear.ToString(),
                    gap ? "1" : "0",
                    flags.ToString(),
                    issue,
                }.Concat(wheels.Select(v => v.ToString("F3", Invariant)))
            );
        }

        public static Sample Parse(string line)
        {
            string[] c = line.Split('|');
            if (c.Length != 23 || c[10].Length > 80)
                throw new FormatException();
            Func<int, double> num = i =>
            {
                double v = double.Parse(c[i], Invariant);
                if (!(Math.Abs(v) < 1000000))
                    throw new FormatException();
                return v;
            };
            var p = new Sample
            {
                ms = uint.Parse(c[0]),
                x = num(1),
                y = num(2),
                z = num(3),
                speed = num(4),
                gas = int.Parse(c[5]),
                brake = int.Parse(c[6]),
                gear = int.Parse(c[7]),
                gap = c[8] == "1",
                flags = int.Parse(c[9]),
                issue = c[10],
            };
            for (int i = 0; i < 12; i++)
                p.wheels[i] = num(11 + i);
            return p;
        }
    }

    class Bend
    {
        public int start,
            end,
            center;
        public double angle;
    }

    class Route
    {
        public List<Sample> pts = new List<Sample>();
        public List<int> markers = new List<int>();
        public List<Bend> bends = new List<Bend>();
        public double minX,
            maxX,
            minZ,
            maxZ,
            minH,
            maxH;
        public string label = "";
        public bool split;
        public int saved;
        int anchor,
            begin,
            tail;
        double bearing = double.NaN,
            angle;
        Bend bend;

        public void Add(Sample p)
        {
            int i = pts.Count;
            if (i == 0)
            {
                minX = maxX = p.x;
                minZ = maxZ = p.z;
                minH = maxH = p.y;
                p.gap = true;
            }
            minX = Math.Min(minX, p.x);
            maxX = Math.Max(maxX, p.x);
            minZ = Math.Min(minZ, p.z);
            maxZ = Math.Max(maxZ, p.z);
            minH = Math.Min(minH, p.y);
            maxH = Math.Max(maxH, p.y);
            Sample prev = i == 0 ? null : pts[i - 1];
            if (prev != null)
                p.dist = prev.dist + (p.gap ? 0 : p.Distance(prev));
            pts.Add(p);
            if (p.issue != "" && (p.gap || prev.issue != p.issue || (p.flags & ~prev.flags) != 0))
                markers.Add(i);
            if (p.gap)
            {
                anchor = begin = tail = i;
                bearing = double.NaN;
                angle = 0;
                bend = null;
                return;
            }
            Sample b = pts[anchor];
            if (p.Distance(b) < 8)
                return;
            double direction = Math.Atan2(p.z - b.z, p.x - b.x);
            if (!double.IsNaN(bearing))
            {
                double delta = Math.Atan2(Math.Sin(direction - bearing), Math.Cos(direction - bearing)) * 180 / Math.PI;
                if (Math.Abs(delta) > 125 || p.dist - pts[tail].dist > 32 || delta * angle < 0 && Math.Abs(delta) > 3)
                {
                    angle = 0;
                    bend = null;
                }
                if (Math.Abs(delta) > 1.65 && Math.Abs(delta) <= 125)
                {
                    if (angle == 0)
                        begin = anchor;
                    angle += delta;
                    tail = i;
                    if (Math.Abs(angle) >= 23 && bend == null)
                    {
                        bend = new Bend { start = begin };
                        bends.Add(bend);
                    }
                    if (bend != null)
                    {
                        bend.end = i;
                        bend.center = (begin + i) / 2;
                        bend.angle = angle;
                    }
                }
            }
            anchor = i;
            bearing = direction;
        }

        public string Location(int i)
        {
            for (int k = bends.Count - 1; k >= 0; k--)
            {
                var b = bends[k];
                if (i >= b.start && i <= b.end)
                    return "Turn " + (k + 1);
                if (i > b.end)
                    break;
            }
            return "Straight";
        }

        public void Save(string path)
        {
            if (saved >= pts.Count)
                return;
            var text = new StringBuilder();
            if (saved == 0)
                text.AppendLine("APEX1|" + label);
            for (int k = saved; k < pts.Count; k++)
                text.AppendLine(pts[k].Line());
            if (saved == 0)
                File.WriteAllText(path, text.ToString());
            else
                File.AppendAllText(path, text.ToString());
            saved = pts.Count;
        }

        public static Route Open(string path)
        {
            var route = new Route();
            using (var sr = File.OpenText(path))
            {
                string h = sr.ReadLine();
                if (h == null || !h.StartsWith("APEX1|"))
                    throw new FormatException();
                route.label = h.Substring(6);
                string row;
                while ((row = sr.ReadLine()) != null)
                {
                    if (route.pts.Count >= 500000)
                        throw new FormatException();
                    if (row.Length > 0)
                        route.Add(Sample.Parse(row));
                }
            }
            if (route.pts.Count == 0)
                throw new FormatException();
            return route;
        }
    }
}

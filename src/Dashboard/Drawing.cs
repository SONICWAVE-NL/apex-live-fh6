using System;
using System.Drawing;
using System.Windows.Forms;

partial class Apex
{
    partial class Dashboard
    {
        static readonly Color lime = Color.FromArgb(190, 249, 83),
            cyan = Color.FromArgb(102, 212, 246);
        static readonly Color amber = Color.FromArgb(255, 195, 79),
            red = Color.FromArgb(255, 100, 107);
        static readonly Color white = Color.White,
            muted = Color.FromArgb(161, 179, 201),
            card = Color.FromArgb(26, 35, 48);

        Graphics g;

        float CanvasScale()
        {
            return Math.Min(ClientSize.Width / 1100f, ClientSize.Height / 780f);
        }

        PointF ToCanvas(MouseEventArgs e)
        {
            float scale = CanvasScale();
            return new PointF(
                (e.X - (ClientSize.Width - 1100 * scale) / 2) / scale,
                (e.Y - (ClientSize.Height - 780 * scale) / 2) / scale
            );
        }

        float Live(int offset)
        {
            return ReadFloat(app.live, offset);
        }

        Color LevelColor(double v, double warn, double high)
        {
            return v >= high ? red
                : v >= warn ? amber
                : lime;
        }

        static float Clamp(float f)
        {
            return Math.Max(0, Math.Min(1, f));
        }

        void FillBox(float x, float y, float w, float h, Color c)
        {
            using (var b = new SolidBrush(c))
                g.FillRectangle(b, x, y, w, h);
        }

        void DrawLabel(string s, float x, float y, float size, Color c)
        {
            using (var f = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var b = new SolidBrush(c))
                g.DrawString(s, f, b, x, y);
        }

        void DrawClipped(string text, int x, int y, int width, int size, Color color)
        {
            using (var font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (
                var fmt = new StringFormat
                {
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap,
                }
            )
                g.DrawString(text, font, brush, new RectangleF(x, y, width, 25), fmt);
        }

        void FillPolygon(Color c, params int[] pts)
        {
            Point[] p = new Point[pts.Length / 2];
            for (int i = 0; i < p.Length; i++)
                p[i] = new Point(pts[i * 2], pts[2 * i + 1]);
            using (var b = new SolidBrush(c))
                g.FillPolygon(b, p);
        }

        void DrawDot(float x, float y, float radius, Color color)
        {
            using (var b = new SolidBrush(color))
                g.FillEllipse(b, x - radius, y - radius, radius * 2, radius * 2);
        }
    }
}

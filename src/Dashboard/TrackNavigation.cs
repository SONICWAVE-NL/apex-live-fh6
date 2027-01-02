using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Apex
{
    // Zooming, panning and selecting points on the Track page.
    partial class Dashboard
    {
        float zoom = 1,
            panX,
            panY;
        double mapScale,
            midX,
            midZ;
        PointF dragStart,
            dragLast;
        bool dragging;

        void ScaleMap()
        {
            Route r = shown;
            mapScale = Math.Min(588 / Math.Max(60, r.maxX - r.minX), 358 / Math.Max(60, r.maxZ - r.minZ)) * zoom;
            midX = (r.maxX + r.minX) * .5;
            midZ = (r.maxZ + r.minZ) * .5;
        }

        PointF ScreenPoint(Sample p)
        {
            return new PointF(
                366 + panX + (float)((p.x - midX) * mapScale),
                372 + panY - (float)((p.z - midZ) * mapScale)
            );
        }

        void FitMap()
        {
            zoom = 1;
            panX = panY = 0;
        }

        void ZoomMap(float x, float y, float factor)
        {
            float next = Math.Max(1, Math.Min(40, zoom * factor));
            panX = x - 366 - (x - 366 - panX) * next / zoom;
            panY = y - 372 - (y - 372 - panY) * next / zoom;
            zoom = next;
            if (zoom == 1)
                FitMap();
            Invalidate();
        }

        void SelectPoint(int index)
        {
            focus = index;
            if (index >= 0 && zoom > 1)
            {
                PointF p = ScreenPoint(shown.pts[index]);
                panX += 366 - p.X;
                panY += 372 - p.Y;
            }
            Invalidate();
        }

        void StepMarker(int step)
        {
            if (shown == null || shown.markers.Count == 0)
                return;
            int k = shown.markers.BinarySearch(focus);
            k = k >= 0 ? k + step : ~k + (step < 0 ? -1 : 0);
            SelectPoint(shown.markers[(k + shown.markers.Count) % shown.markers.Count]);
        }

        void TrackClick(float x, float y)
        {
            if (y >= 65 && y < 111)
            {
                TrackButtonClick(x);
                return;
            }
            if (shown == null || shown.pts.Count == 0)
                return;
            if (y > 123 && y < 586 && x >= 24 && x < 708)
            {
                dragging = true;
                dragStart = dragLast = new PointF(x, y);
                Capture = true;
            }
            else if (y >= 630 && y <= 699 && x >= 24 && x < 708)
            {
                double distance = (x - 24) / 684 * shown.pts.Last().dist;
                int index = shown.pts.FindIndex(p => p.dist >= distance);
                if (index >= 0)
                    SelectPoint(index);
            }
            else if (x >= 728 && y >= 632 && y <= 675)
                StepMarker(x < 902 ? -1 : 1);
            else if (x >= 728 && y > 675 && y < 716)
                SelectPoint(-1);
        }

        void TrackButtonClick(float x)
        {
            if (x >= 935)
            {
                archive = null;
                focus = -1;
                FitMap();
            }
            else if (x >= 775)
                OpenTrackFile();
            else if (x >= 680)
                FitMap();
            else if (x >= 548 && x < 671)
            {
                logOffset = 0;
                SwitchPage(Page.Events);
            }
        }

        void OpenTrackFile()
        {
            app.SaveTrack();
            using (
                var dlg = new OpenFileDialog
                {
                    Title = "Open a saved test route",
                    Filter = "Apex track|*.track",
                    InitialDirectory = app.carFolder == "" ? app.garageRoot : app.carFolder,
                }
            )
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    try
                    {
                        archive = Route.Open(dlg.FileName);
                        focus = -1;
                        FitMap();
                    }
                    catch
                    {
                        MessageBox.Show(this, "This route file is incomplete or unreadable.");
                    }
            }
        }

        void AttachTrackMouse()
        {
            MouseWheel += delegate(object sender, MouseEventArgs e)
            {
                if (page != Page.Track)
                    return;
                PointF mouse = ToCanvas(e);
                if (mouse.X < 708 && mouse.Y > 123 && mouse.Y < 586)
                    ZoomMap(mouse.X, mouse.Y, e.Delta > 0 ? 1.3f : 1 / 1.3f);
                else
                    StepMarker(e.Delta < 0 ? 1 : -1);
            };
            MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (!dragging)
                    return;
                PointF mouse = ToCanvas(e);
                panX += mouse.X - dragLast.X;
                panY += mouse.Y - dragLast.Y;
                dragLast = mouse;
                Invalidate();
            };
            MouseUp += delegate(object sender, MouseEventArgs e)
            {
                if (!dragging)
                    return;
                dragging = false;
                Capture = false;
                PointF mouse = ToCanvas(e);
                bool moved = Math.Abs(mouse.X - dragStart.X) + Math.Abs(mouse.Y - dragStart.Y) > 5;
                if (shown != null && !moved)
                    SelectNearest(mouse);
            };
        }

        // Prefers a marked problem within 12 pixels over the nearest point on the route.
        void SelectNearest(PointF mouse)
        {
            int marker = Nearest(shown.markers, mouse, 145);
            int best = marker >= 0 ? marker : Nearest(Enumerable.Range(0, shown.pts.Count), mouse, 500);
            if (best >= 0)
                SelectPoint(best);
        }

        int Nearest(IEnumerable<int> points, PointF mouse, float limit)
        {
            int best = -1;
            foreach (int i in points)
            {
                PointF p = ScreenPoint(shown.pts[i]);
                float distance = (p.X - mouse.X) * (p.X - mouse.X) + (p.Y - mouse.Y) * (p.Y - mouse.Y);
                if (distance <= limit)
                {
                    best = i;
                    limit = distance;
                }
            }
            return best;
        }
    }
}

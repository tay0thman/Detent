using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Detent.Core;
using Grasshopper.GUI.Canvas;

namespace Detent.GH1.Snapping
{
    /// <summary>Draws snap guides on the canvas while dragging. Line widths stay constant on screen at any zoom.</summary>
    internal static class GuidePainter
    {
        /// <summary>BA Coral, the brand accent.</summary>
        private static readonly Color Accent = Color.FromArgb(0xFF, 0x55, 0x34);

        public static void Draw(GH_Canvas canvas, SnapResult result)
        {
            var g = canvas.Graphics;
            if (g == null || result.Guides.Count == 0)
                return;

            var pixel = 1f / Math.Max(canvas.Viewport.Zoom, 0.01f);
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var line = new Pen(Color.FromArgb(230, Accent), 1.25f * pixel);
                using var dashed = new Pen(Color.FromArgb(230, Accent), 1.25f * pixel) { DashPattern = new[] { 4f, 3f } };
                using var wire = new Pen(Color.FromArgb(110, Accent), 5f * pixel) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                using var ink = new SolidBrush(Color.White);
                using var pill = new SolidBrush(Color.FromArgb(230, Accent));

                foreach (var guide in result.Guides)
                {
                    switch (guide.Kind)
                    {
                        case SnapKind.Wire:
                            g.DrawLine(wire, guide.X1, guide.Y1, guide.X2, guide.Y2);
                            break;
                        case SnapKind.Gap:
                            DrawGap(g, guide, dashed, line, pixel);
                            if (guide.Label != null && canvas.Viewport.Zoom >= 0.5f)
                                DrawLabel(g, guide, pill, ink, pixel);
                            break;
                        default:
                            g.DrawLine(line, guide.X1, guide.Y1, guide.X2, guide.Y2);
                            break;
                    }
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        /// <summary>A dashed span with short end ticks, like a dimension.</summary>
        private static void DrawGap(Graphics g, Guide guide, Pen dashed, Pen tick, float pixel)
        {
            g.DrawLine(dashed, guide.X1, guide.Y1, guide.X2, guide.Y2);
            var t = 4f * pixel;
            if (guide.IsVertical)
            {
                g.DrawLine(tick, guide.X1 - t, guide.Y1, guide.X1 + t, guide.Y1);
                g.DrawLine(tick, guide.X2 - t, guide.Y2, guide.X2 + t, guide.Y2);
            }
            else
            {
                g.DrawLine(tick, guide.X1, guide.Y1 - t, guide.X1, guide.Y1 + t);
                g.DrawLine(tick, guide.X2, guide.Y2 - t, guide.X2, guide.Y2 + t);
            }
        }

        private static void DrawLabel(Graphics g, Guide guide, Brush pill, Brush ink, float pixel)
        {
            using var font = new Font(FontFamily.GenericSansSerif, 7f * pixel, FontStyle.Bold, GraphicsUnit.Pixel);
            var size = g.MeasureString(guide.Label, font);
            var cx = (guide.X1 + guide.X2) / 2f;
            var cy = (guide.Y1 + guide.Y2) / 2f;
            // Beside a vertical span, above a horizontal one.
            var box = guide.IsVertical
                ? new RectangleF(cx + 4f * pixel, cy - size.Height / 2f, size.Width + 4f * pixel, size.Height)
                : new RectangleF(cx - size.Width / 2f - 2f * pixel, cy - size.Height - 4f * pixel, size.Width + 4f * pixel, size.Height);
            g.FillRectangle(pill, box);
            g.DrawString(guide.Label, font, ink, box.X + 2f * pixel, box.Y);
        }
    }
}

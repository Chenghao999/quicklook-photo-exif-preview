using System;
using System.Windows;
using System.Windows.Media;
using PhotoExifPreview.Core;

namespace QuickLook.Plugin.PhotoExifPreview
{
    /// <summary>
    /// Compact RGB + luminance histogram drawn with WPF vector primitives (no XAML, no bitmap).
    /// The data is sampled from the preview bitmap on the background thread.
    /// </summary>
    internal sealed class HistogramView : FrameworkElement
    {
        private static readonly Brush WhiteFill = FrozenBrush(0x70, 0xF2, 0xF2, 0xF2);
        private static readonly Pen WhitePen = FrozenPen(0xE0, 0xFF, 0xFF, 0xFF, 1.2);
        private static readonly Brush RedFill = FrozenBrush(0x66, 0xFF, 0x5A, 0x5A);
        private static readonly Brush GreenFill = FrozenBrush(0x66, 0x5A, 0xDD, 0x6E);
        private static readonly Brush BlueFill = FrozenBrush(0x66, 0x5A, 0x96, 0xFF);
        private static readonly Pen LuminancePen = FrozenPen(0xC0, 0xF2, 0xFF, 0xFF, 1.2);
        private static readonly Pen GridPen = FrozenPen(0x26, 0xFF, 0xFF, 0xFF, 1.0);

        private HistogramData _data;
        private bool _colorMode = true;

        /// <summary>True = RGB channels + luminance outline; false = luminance-only "white" histogram.</summary>
        public bool ColorMode
        {
            get { return _colorMode; }
            set
            {
                if (_colorMode == value)
                    return;
                _colorMode = value;
                InvalidateVisual();
            }
        }

        public HistogramData Data
        {
            get { return _data; }
            set
            {
                _data = value;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= 2 || height <= 2)
                return;

            // Very light plot background so the grid is readable on bright photos.
            dc.DrawRectangle(FrozenBrush(0x33, 0x10, 0x11, 0x14), null, new Rect(0, 0, width, height));

            double top = 3;
            double bottom = height - 3;
            double left = 0.5;
            double right = width - 0.5;

            // Grid: 25 / 50 / 75 % horizontal and vertical.
            for (int i = 1; i <= 3; i++)
            {
                double fx = left + (right - left) * i / 4.0;
                dc.DrawLine(GridPen, new Point(fx, top), new Point(fx, bottom));
                double fy = top + (bottom - top) * i / 4.0;
                dc.DrawLine(GridPen, new Point(left, fy), new Point(right, fy));
            }

            var data = _data;
            if (data == null)
                return;
            if (!_colorMode)
            {
                int lumaMax = MaxOf(data.Luminance);
                if (lumaMax <= 0)
                    return;
                DrawChannel(dc, data.Luminance, lumaMax, left, right, top, bottom, WhiteFill, WhitePen);
                return;
            }
            int max = data.MaxValue;
            if (max <= 0)
                return;

            DrawChannel(dc, data.Blue, max, left, right, top, bottom, BlueFill, null);
            DrawChannel(dc, data.Green, max, left, right, top, bottom, GreenFill, null);
            DrawChannel(dc, data.Red, max, left, right, top, bottom, RedFill, null);
            DrawLuminance(dc, data.Luminance, max, left, right, top, bottom);
        }

        private static int MaxOf(int[] bins)
        {
            int max = 0;
            for (int i = 0; i < bins.Length; i++)
            {
                if (bins[i] > max)
                    max = bins[i];
            }
            return max;
        }

        private static void DrawChannel(DrawingContext dc, int[] bins, int max,
            double left, double right, double top, double bottom, Brush fill, Pen stroke)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(new Point(left, bottom), true, stroke != null);
                for (int i = 0; i < HistogramData.BinCount; i++)
                {
                    double x = left + (right - left) * i / (HistogramData.BinCount - 1.0);
                    double v = Math.Min(1.0, bins[i] / (double)max);
                    double y = bottom - v * (bottom - top);
                    ctx.LineTo(new Point(x, y), stroke != null, false);
                }
                ctx.LineTo(new Point(right, bottom), stroke != null, false);
            }
            geometry.Freeze();
            dc.DrawGeometry(fill, stroke, geometry);
        }

        private static void DrawLuminance(DrawingContext dc, int[] bins, int max,
            double left, double right, double top, double bottom)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                bool started = false;
                for (int i = 0; i < HistogramData.BinCount; i++)
                {
                    double x = left + (right - left) * i / (HistogramData.BinCount - 1.0);
                    double v = Math.Min(1.0, bins[i] / (double)max);
                    double y = bottom - v * (bottom - top);
                    if (!started)
                    {
                        ctx.BeginFigure(new Point(x, y), false, false);
                        started = true;
                    }
                    else
                    {
                        ctx.LineTo(new Point(x, y), true, true);
                    }
                }
            }
            geometry.Freeze();
            dc.DrawGeometry(null, LuminancePen, geometry);
        }

        private static Brush FrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Pen FrozenPen(byte a, byte r, byte g, byte b, double thickness)
        {
            var pen = new Pen(FrozenBrush(a, r, g, b), thickness);
            pen.Freeze();
            return pen;
        }
    }
}

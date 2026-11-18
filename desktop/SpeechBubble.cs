// SpeechBubble - a white game-style dialog bubble with chunky pixel text that types itself out.
//
// HOW the pixel font works (no font install needed): we render the text SMALL (12 px Lucida Console)
// into a bitmap, snap every pixel to fully-on or fully-off (no anti-aliasing), thicken each letter by one
// pixel to the right ("pixel bold"), then draw that bitmap 2x bigger with "nearest neighbour" scaling.
// Result: chunky retro pixels, like an old game's text box.
// WHY its own window: the bubble must not spin/squash with the character and can stick out above it.
// HOW to reuse: new SpeechBubble(); bubble.Say("hi"); then call bubble.Tick(dt, tailTipPoint, screenArea)
// every frame. Click the bubble to skip the typing, click again to close it.
// Targets C# 5 (Windows PowerShell 5.1 Add-Type).

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sharko
{
    public class SpeechBubble : Window
    {
        public const double PixelScale = 2;   // 1 text pixel = 2x2 DIPs
        public double FontPx = 12;
        public double WrapPx = 140;           // max text width BEFORE upscaling (so ~280 DIPs on screen)
        public bool PixelBold = true;         // thicken strokes by 1 pixel (classic bitmap-font bold)
        public double CharsPerSecond = 38;
        public FontFamily PixelFont = new FontFamily("Lucida Console");

        internal const double Pad = 13, Tail = 20, ShadowOff = 4, Corner = 9;

        internal BitmapSource bmp;
        internal double bw, bh, tailX;
        string full = "";
        int shown;
        double typeT, holdT, fadeT;
        bool typing;
        readonly BubbleView view;

        public bool IsTalking { get; private set; }

        public SpeechBubble()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = null;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Title = "Sharko says";
            view = new BubbleView(this);
            RenderOptions.SetBitmapScalingMode(view, BitmapScalingMode.NearestNeighbor);
            Content = view;
            Cursor = Cursors.Hand;
            MouseLeftButtonDown += delegate
            {
                if (typing) { shown = full.Length; typing = false; Render(); }
                else Hush();
            };
        }

        // Start saying something (replaces whatever was being said).
        public void Say(string text)
        {
            full = text ?? "";
            shown = 0; typeT = 0; holdT = 0; fadeT = 0;
            typing = true;
            IsTalking = true;
            Opacity = 1;
            Render();
            if (!IsVisible) Show();
        }

        public void Hush()
        {
            IsTalking = false;
            typing = false;
            Hide();
        }

        // anchor = screen point (DIPs) the tail should point at; area = screen rectangle to stay inside.
        public void Tick(double dt, Point anchor, Rect area)
        {
            if (!IsTalking) return;
            if (typing)
            {
                typeT += dt * CharsPerSecond;
                int n = Math.Min(full.Length, (int)typeT);
                if (n != shown) { shown = n; Render(); }
                if (shown >= full.Length) typing = false;
            }
            else
            {
                holdT += dt;
                double hold = 2.6 + full.Length * 0.055;   // longer lines stay up longer
                if (holdT > hold)
                {
                    fadeT += dt;
                    Opacity = Math.Max(0, 1 - fadeT / 0.35);
                    if (fadeT >= 0.35) { Hush(); return; }
                }
            }
            Place(anchor, area);
        }

        void Place(Point anchor, Rect area)
        {
            double w = bw + ShadowOff;
            double left = anchor.X - bw * 0.68;               // tail sits right of centre, like an RPG box
            left = Math.Max(area.Left + 4, Math.Min(area.Right - w - 4, left));
            double top = Math.Max(area.Top + 4, anchor.Y - (bh + Tail));
            Left = Math.Round(left); Top = Math.Round(top);    // whole pixels = sharp pixel text
            double tx = Math.Max(Corner + 12, Math.Min(bw - Corner - 12, anchor.X - Left));
            if (Math.Abs(tx - tailX) > 0.5) { tailX = tx; view.InvalidateVisual(); }
        }

        // Lay out the WHOLE line (unrevealed letters are transparent) so words never jump between lines
        // while typing, then snap it to 1-bit pixels.
        void Render()
        {
            TextBlock tb = new TextBlock();
            tb.FontFamily = PixelFont;
            tb.FontSize = FontPx;
            tb.TextWrapping = TextWrapping.Wrap;
            tb.MaxWidth = WrapPx;
            TextOptions.SetTextFormattingMode(tb, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(tb, TextRenderingMode.Aliased);
            Run seen = new Run(full.Substring(0, shown)); seen.Foreground = Brushes.Black;
            Run rest = new Run(full.Substring(shown)); rest.Foreground = Brushes.Transparent;
            tb.Inlines.Add(seen); tb.Inlines.Add(rest);
            tb.Measure(new Size(WrapPx, double.PositiveInfinity));
            Size sz = tb.DesiredSize;
            tb.Arrange(new Rect(sz));

            int pw = Math.Max(1, (int)Math.Ceiling(sz.Width) + 1), ph = Math.Max(1, (int)Math.Ceiling(sz.Height));
            RenderTargetBitmap rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(tb);
            int stride = pw * 4;
            byte[] px = new byte[stride * ph];
            rtb.CopyPixels(px, stride, 0);
            bool[] ink = new bool[pw * ph];
            for (int i = 0; i < ink.Length; i++) ink[i] = px[i * 4 + 3] >= 100;   // the "snap": half-covered -> on or off
            if (PixelBold)
                for (int y = 0; y < ph; y++)
                    for (int x = pw - 1; x >= 1; x--)
                        if (ink[y * pw + x - 1]) ink[y * pw + x] = true;            // smear 1 px right = bold
            for (int i = 0; i < px.Length; i += 4)
            {
                bool on = ink[i / 4];
                px[i] = on ? (byte)20 : (byte)0;
                px[i + 1] = on ? (byte)18 : (byte)0;
                px[i + 2] = on ? (byte)22 : (byte)0;
                px[i + 3] = on ? (byte)255 : (byte)0;
            }
            BitmapSource b = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Pbgra32, null, px, stride);
            b.Freeze();
            bmp = b;

            bw = Math.Round(pw * PixelScale + Pad * 2);
            bh = Math.Round(ph * PixelScale + Pad * 2);
            Width = bw + ShadowOff;
            Height = bh + Tail + ShadowOff;
            view.InvalidateVisual();
        }
    }

    // Draws the bubble: soft drop shadow, white rounded box + tail, then the pixel text.
    public class BubbleView : FrameworkElement
    {
        static readonly Brush ShadowBrush = Ink.Solid(0, 0, 0, 70);
        readonly SpeechBubble b;
        public BubbleView(SpeechBubble owner) { b = owner; }

        protected override void OnRender(DrawingContext dc)
        {
            if (b.bmp == null) return;
            double bw = b.bw, bh = b.bh, tx = b.tailX;
            StreamGeometry tail = new StreamGeometry();
            using (StreamGeometryContext c = tail.Open())
            {
                c.BeginFigure(new Point(tx - 12, bh - 2), true, true);
                c.LineTo(new Point(tx + 10, bh - 2), true, false);
                c.LineTo(new Point(tx + 1, bh + SpeechBubble.Tail), true, false);
            }
            Geometry shape = new CombinedGeometry(GeometryCombineMode.Union,
                new RectangleGeometry(new Rect(0, 0, bw, bh), SpeechBubble.Corner, SpeechBubble.Corner), tail);
            shape.Freeze();

            dc.PushTransform(new TranslateTransform(SpeechBubble.ShadowOff, SpeechBubble.ShadowOff));
            dc.DrawGeometry(ShadowBrush, null, shape);
            dc.Pop();
            dc.DrawGeometry(Ink.White, null, shape);
            dc.DrawImage(b.bmp, new Rect(SpeechBubble.Pad, SpeechBubble.Pad,
                b.bmp.PixelWidth * SpeechBubble.PixelScale, b.bmp.PixelHeight * SpeechBubble.PixelScale));
        }
    }
}

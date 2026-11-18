// Ink - tiny toolkit for a "hand-drawn cartoon" look: thick dark outlines that wobble a bit,
// flat colours, and "line boil" (the wobble pattern changes a few times a second, like
// hand-drawn animation where every frame is redrawn by hand).
//
// WHAT it does: turns a shape function (angle -> point) into a slightly wobbly closed outline.
// WHY: perfect vector circles look like clip-art; a little low-frequency wobble reads as a pen line.
// HOW to reuse: any character or prop in any project can call Ink.Closed / Ink.Ellipse /
//   Ink.RoundBox and draw the result with Ink.Line(width). Set Ink.Boil once per frame.
// Targets C# 5 (Windows PowerShell 5.1 Add-Type), so no newer syntax.

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Sharko
{
    public static class Ink
    {
        // Which of the 3 "redrawn" frames we're on. Set from the main loop: (int)(seconds * 7) % 3.
        public static int Boil;

        public static readonly SolidColorBrush Black = Solid(24, 20, 22, 255);
        public static readonly SolidColorBrush White = Solid(255, 255, 255, 255);

        public static SolidColorBrush Solid(byte r, byte g, byte b)
        {
            return Solid(r, g, b, 255);
        }

        public static SolidColorBrush Solid(byte r, byte g, byte b, byte a)
        {
            SolidColorBrush s = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            s.Freeze(); // frozen brushes are faster and thread-safe
            return s;
        }

        public static Pen MakePen(Brush b, double w)
        {
            Pen p = new Pen(b, w);
            p.StartLineCap = PenLineCap.Round;
            p.EndLineCap = PenLineCap.Round;
            p.LineJoin = PenLineJoin.Round;
            p.Freeze();
            return p;
        }

        // Cached black pens by width (rounded to 0.1) so we don't allocate pens every frame.
        static readonly Dictionary<int, Pen> pens = new Dictionary<int, Pen>();
        public static Pen Line(double width)
        {
            int key = (int)Math.Round(width * 10);
            Pen p;
            if (!pens.TryGetValue(key, out p))
            {
                p = MakePen(Black, key / 10.0);
                pens[key] = p;
            }
            return p;
        }

        // Cheap integer hash -> number in [-1, 1]. Same inputs always give the same output.
        static double Hash(int n)
        {
            unchecked
            {
                uint x = (uint)n;
                x ^= x >> 16; x *= 0x7feb352du;
                x ^= x >> 15; x *= 0x846ca68bu;
                x ^= x >> 16;
                return x / 2147483647.5 - 1.0;
            }
        }

        // Noise for knot i of shape "seed" on the current boil frame.
        public static double Noise(int seed, int i)
        {
            unchecked { return Hash(seed * 7919 + i * 104729 + Boil * 15485863); }
        }

        // Smooth noise around a loop: K random knots, eased between, wraps cleanly at 1.0.
        static double LoopNoise(int seed, double t01, int knots)
        {
            double t = t01 * knots;
            int i0 = (int)Math.Floor(t);
            double f = t - i0;
            f = f * f * (3 - 2 * f);
            int a = ((i0 % knots) + knots) % knots;
            int b = (a + 1) % knots;
            return Noise(seed, a) * (1 - f) + Noise(seed, b) * f;
        }

        // Closed outline from a shape function. Each point is nudged in/out from "center" by up to
        // "wobble" pixels. 'samples' = smoothness (48-80 is plenty at this size).
        public static Geometry Closed(Func<double, Point> shape, Point center, int samples, double wobble, int seed)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                List<Point> pts = new List<Point>(samples);
                for (int i = 0; i < samples; i++)
                {
                    double t = i / (double)samples;
                    Point p = shape(t * Math.PI * 2);
                    Vector d = p - center;
                    double len = d.Length;
                    if (len > 0.001) d /= len;
                    pts.Add(p + d * (LoopNoise(seed, t, 7) * wobble));
                }
                c.BeginFigure(pts[0], true, true);
                pts.RemoveAt(0);
                c.PolyLineTo(pts, true, true);
            }
            g.Freeze();
            return g;
        }

        // Wobbly ellipse.
        public static Geometry Ellipse(Point c, double rx, double ry, double wobble, int seed)
        {
            return Closed(delegate(double a) { return new Point(c.X + rx * Math.Cos(a), c.Y - ry * Math.Sin(a)); },
                c, 40, wobble, seed);
        }

        // Wobbly rounded box (a "superellipse": exponent 2 = ellipse, 4+ = rounded rectangle),
        // rotated by angleDeg around its centre. Used for horn plates, spots and food bits.
        public static Geometry RoundBox(Point c, double hw, double hh, double angleDeg, double exponent,
            double wobble, int seed)
        {
            double rad = angleDeg * Math.PI / 180, ca = Math.Cos(rad), sa = Math.Sin(rad);
            double e = 2.0 / exponent;
            return Closed(delegate(double a)
            {
                double co = Math.Cos(a), si = Math.Sin(a);
                double x = hw * Math.Sign(co) * Math.Pow(Math.Abs(co), e);
                double y = hh * Math.Sign(si) * Math.Pow(Math.Abs(si), e);
                return new Point(c.X + x * ca - y * sa, c.Y + x * sa + y * ca);
            }, c, 44, wobble, seed);
        }

        // Smooth curve THROUGH a list of points (Catmull-Rom spline). 'steps' = samples per span.
        // WHY: lets you trace a character from a reference picture as a handful of points and still
        // get round, hand-drawn-looking curves instead of a jagged polygon.
        public static List<Point> Spline(IList<Point> pts, bool closed, int steps)
        {
            List<Point> o = new List<Point>();
            int n = pts.Count;
            int spans = closed ? n : n - 1;
            for (int i = 0; i < spans; i++)
            {
                Point p0 = pts[closed ? (i - 1 + n) % n : Math.Max(i - 1, 0)];
                Point p1 = pts[i];
                Point p2 = pts[(i + 1) % n];
                Point p3 = pts[closed ? (i + 2) % n : Math.Min(i + 2, n - 1)];
                for (int s = 0; s < steps; s++)
                {
                    double t = s / (double)steps, t2 = t * t, t3 = t2 * t;
                    o.Add(new Point(
                        0.5 * (2 * p1.X + (p2.X - p0.X) * t + (2 * p0.X - 5 * p1.X + 4 * p2.X - p3.X) * t2 + (3 * p1.X - p0.X - 3 * p2.X + p3.X) * t3),
                        0.5 * (2 * p1.Y + (p2.Y - p0.Y) * t + (2 * p0.Y - 5 * p1.Y + 4 * p2.Y - p3.Y) * t2 + (3 * p1.Y - p0.Y - 3 * p2.Y + p3.Y) * t3)));
                }
            }
            if (!closed) o.Add(pts[n - 1]);
            return o;
        }

        // Closed, slightly wobbly shape through traced points (wobble pushes in/out from the centre).
        public static Geometry Traced(IList<Point> pts, double wobble, int seed)
        {
            List<Point> s = Spline(pts, true, 6);
            double cx = 0, cy = 0;
            foreach (Point p in s) { cx += p.X; cy += p.Y; }
            Point c = new Point(cx / s.Count, cy / s.Count);
            for (int i = 0; i < s.Count; i++)
            {
                Vector d = s[i] - c;
                double len = d.Length;
                if (len > 0.001) d /= len;
                s[i] = s[i] + d * (LoopNoise(seed, i / (double)s.Count, 9) * wobble);
            }
            return Poly(s, true);
        }

        // Smooth open stroke through traced points (mouths, seams).
        public static Geometry TracedOpen(IList<Point> pts)
        {
            return Poly(Spline(pts, false, 6), false);
        }

        // Plain polygon/polyline from points.
        public static Geometry Poly(IList<Point> pts, bool closed)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(pts[0], closed, closed);
                List<Point> rest = new List<Point>(pts);
                rest.RemoveAt(0);
                c.PolyLineTo(rest, true, true);
            }
            g.Freeze();
            return g;
        }

        // Point on a quadratic curve (start, control, end) at t in [0,1].
        public static Point Quad(Point a, Point ctl, Point b, double t)
        {
            double u = 1 - t;
            return new Point(u * u * a.X + 2 * u * t * ctl.X + t * t * b.X,
                             u * u * a.Y + 2 * u * t * ctl.Y + t * t * b.Y);
        }

        // Open quadratic stroke (for mouths, closed eyes, little detail lines).
        public static Geometry Curve(Point a, Point ctl, Point b)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(a, false, false);
                c.QuadraticBezierTo(ctl, b, true, true);
            }
            g.Freeze();
            return g;
        }

        // Cartoon heart, centre (x,y), size s (about s*2 wide).
        public static Geometry Heart(double x, double y, double s)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(new Point(x, y + 0.9 * s), true, true);
                c.BezierTo(new Point(x - 1.4 * s, y + 0.1 * s), new Point(x - 0.9 * s, y - 1.05 * s), new Point(x, y - 0.35 * s), true, true);
                c.BezierTo(new Point(x + 0.9 * s, y - 1.05 * s), new Point(x + 1.4 * s, y + 0.1 * s), new Point(x, y + 0.9 * s), true, true);
            }
            g.Freeze();
            return g;
        }

        // 5-point star, centre (x,y), outer radius r, rotated by rotDeg.
        public static Geometry Star(double x, double y, double r, double rotDeg)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                List<Point> pts = new List<Point>();
                for (int i = 0; i < 10; i++)
                {
                    double a = (rotDeg - 90 + i * 36) * Math.PI / 180;
                    double rr = (i % 2 == 0) ? r : r * 0.45;
                    pts.Add(new Point(x + rr * Math.Cos(a), y + rr * Math.Sin(a)));
                }
                c.BeginFigure(pts[0], true, true);
                pts.RemoveAt(0);
                c.PolyLineTo(pts, true, true);
            }
            g.Freeze();
            return g;
        }
    }
}

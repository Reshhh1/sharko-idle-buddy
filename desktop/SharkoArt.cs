// SharkoArt - draws Sharko, traced from the style reference (docs/reference/sharko-cartoon-style.png):
// a big round grey blob seen from the side, pointed snout, one black eye (+ the far eye peeking over
// the snout), a long grin along the snout, a big fang + a small front fang, a crest of khaki plates on
// the back, slate square spots, and a scalloped bottom of stubby feet. Flat colours, black ink outline.
//
// HOW the tracing works: every shape below is a list of points measured on a 2x crop of the reference
// (the "Ref" coordinates, character facing LEFT). R(x, y) mirrors them to face right and scales them
// down by S. Ink.Spline then draws a smooth curve through the points. To tweak the look, nudge a
// number in a Ref list; to resize Sharko, change S (and the window size in Sharko.cs).
// WHY Pose + Art are split: the brain (Sharko.cs) only fills in numbers on a Pose; this file only reads them.
// Coordinates: origin (0,0) = floor under Sharko, y goes UP as negative numbers. Drawn facing RIGHT,
// mirrored with Dir = -1.
// Targets C# 5 (Windows PowerShell 5.1 Add-Type).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Sharko
{
    // A little floating/falling thing: heart, crumb, star or sweat drop. Brain moves it, art draws it.
    public class Particle
    {
        public int Kind;          // 0 heart, 1 crumb, 2 star, 4 sweat drop
        public double X, Y, VX, VY, Gravity, Age, Life, Rot, Size;
        public Brush Fill;
    }

    // Everything the artist needs for one frame.
    public class Pose
    {
        public double Dir, Tilt, PivotX, Spin, Sx, Sy, Lift, FootL, FootR, Eye, Mouth, LookX, LookY;
        public double ShadowA, Time;
        public bool Happy, Glasses, Dizzy;
        public string Emote;
        public double EmoteY, EmoteA, EmoteSize;
        public readonly List<Particle> Particles = new List<Particle>();

        // Neutral pose; the brain calls this at the start of every frame, then changes what it needs.
        public void Reset(double dir)
        {
            Dir = dir; Tilt = 0; PivotX = 0; Spin = 0; Sx = 1; Sy = 1; Lift = 0;
            FootL = 0; FootR = 0; Eye = 1; Mouth = 0; LookX = 0; LookY = 0; ShadowA = 1;
            Happy = false; Glasses = false; Dizzy = false;
            Emote = ""; EmoteY = 0; EmoteA = 1; EmoteSize = 22;
        }
    }

    public static class SharkoArt
    {
        // ---- size + reference mapping ----
        public const double S = 0.22;            // reference pixels -> DIPs (bigger S = bigger Sharko)
        const double RefCX = 352, RefFloor = 607; // body centre x and floor y in the reference crop

        // Handy points for the brain, worked out from the reference so they follow S automatically.
        public static readonly double CenterY = (350 - RefFloor) * S;    // body centre height (spin pivot)
        public static readonly double HeadTop = (5 - RefFloor) * S;      // top of the plates (emotes, bubble, hearts)
        public static readonly double MouthX = (RefCX - 70) * S;         // where food goes in (front of the snout)
        public static readonly double MouthY = (345 - RefFloor) * S;
        public static readonly double HalfWidth = (662 - 40) * S / 2;    // half the body width

        static Point R(double x, double y) { return new Point((RefCX - x) * S, (y - RefFloor) * S); }

        // ---- colours sampled from the reference ----
        static readonly Brush BodyFill = MakeBodyBrush();
        static readonly Brush PlateFill = Ink.Solid(160, 149, 118);
        static readonly Pen PlateSeam = Ink.MakePen(Ink.Solid(108, 98, 74), 1.3);
        static readonly Brush SpotA = Ink.Solid(88, 101, 103);
        static readonly Brush SpotB = Ink.Solid(78, 92, 96);
        static readonly Brush MouthIn = Ink.Solid(70, 34, 42);
        static readonly Brush Tongue = Ink.Solid(222, 106, 122);
        static readonly Brush Shadow = Ink.Solid(0, 0, 0, 60);
        static readonly Brush Glass = Ink.Solid(255, 255, 255, 70);
        static readonly Brush StarFill = Ink.Solid(255, 214, 80);
        static readonly Brush HeartFill = Ink.Solid(255, 96, 128);
        static readonly Brush SweatFill = Ink.Solid(140, 200, 255);

        // Flat grey, a touch lighter at the front-top and darker toward the back-bottom (like the reference).
        static Brush MakeBodyBrush()
        {
            RadialGradientBrush g = new RadialGradientBrush();
            g.GradientOrigin = new Point(0.66, 0.28);
            g.Center = new Point(0.6, 0.35);
            g.RadiusX = 0.8; g.RadiusY = 0.85;
            g.GradientStops.Add(new GradientStop(Color.FromRgb(217, 213, 208), 0.0));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(212, 208, 203), 0.55));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(198, 194, 189), 0.82));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(180, 177, 173), 1.0));
            g.Freeze();
            return g;
        }

        // ---- traced shapes (Ref coordinates: x, y, foot tag) ----
        // foot tag: 0 = body, 1 = back foot, 2 = middle foot, 3 = front foot (those points lift when walking)
        static readonly double[] BodyRef = {
            40,305,0,  48,272,0,  68,243,0,  98,213,0,  140,183,0, 195,153,0, 255,125,0, 318,104,0,
            380,92,0,  445,88,0,  510,98,0,  570,125,0, 615,170,0, 645,225,0, 658,285,0, 662,345,0,
            658,405,0, 646,465,0, 628,520,0,
            605,560,1, 585,578,1, 560,586,1, 530,586,1, 502,577,0,                 // back foot, notch
            475,590,2, 445,603,2, 410,608,2, 375,607,2, 345,598,2, 318,583,0,      // middle foot, notch
            290,588,3, 258,592,3, 228,588,3, 200,576,3, 178,558,0,                 // front foot
            155,528,0, 135,492,0, 118,452,0, 106,408,0, 100,365,0, 75,350,0, 55,332,0 };

        // The grin: starts at the snout tip, runs back along the face, ends in a little upturned hook.
        static readonly double[] MouthRef = { 40,308, 70,336, 100,358, 150,376, 210,391, 270,402, 330,409, 385,409, 412,401, 421,394, 424,386 };
        const int MouthOpenFrom = 2, MouthOpenTo = 8;   // the part of the grin that can open (100,358)..(412,401)

        // Plates: centre x, centre y, half length, half width, angle (degrees, as seen in the reference).
        // Listed back-to-front, so the big front plate overlaps the others like in the picture.
        static readonly double[] PlateRef = {
            690,268, 62,30, 72,
            650,140, 55,33, 62,
            635,232, 52,38, 28,
            412,62,  52,30,  4,
            545,58,  75,42, 13,
            585,150, 68,50, 40 };

        // Spots: centre x, centre y, width, height, angle.
        static readonly double[] SpotRef = {
            585,335, 46,40, -8,
            646,376, 30,42,  8,
            560,405, 44,40,  4,
            622,450, 40,42, -4 };

        static List<Point> ToLocal(double[] refPts, int stride)
        {
            List<Point> o = new List<Point>();
            for (int i = 0; i < refPts.Length; i += stride) o.Add(R(refPts[i], refPts[i + 1]));
            return o;
        }

        static readonly List<Point> MouthPts = ToLocal(MouthRef, 2);
        static readonly Point EyePos = R(360, 305);
        static readonly Point FarEyePos = R(64, 238);

        // ---------------- parts ----------------

        // Body outline with the feet lifted for the walk cycle.
        static List<Point> BodyPoints(Pose p)
        {
            List<Point> o = new List<Point>();
            for (int i = 0; i < BodyRef.Length; i += 3)
            {
                double x = BodyRef[i], y = BodyRef[i + 1];
                int tag = (int)BodyRef[i + 2];
                double lift = tag == 1 ? p.FootL : tag == 2 ? (p.FootL + p.FootR) * 0.35 : tag == 3 ? p.FootR : 0;
                double w = Math.Max(0, Math.Min(1, (y - 555) / 50));   // only the bottom of a foot moves
                Point q = R(x, y);
                o.Add(new Point(q.X, q.Y - lift * w));
            }
            return o;
        }

        static void DrawPlates(DrawingContext dc)
        {
            for (int i = 0; i < PlateRef.Length; i += 5)
            {
                Point c = R(PlateRef[i], PlateRef[i + 1]);
                double hl = PlateRef[i + 2] * S, hw = PlateRef[i + 3] * S, ang = -PlateRef[i + 4];
                dc.DrawGeometry(PlateFill, Ink.Line(2.3), Ink.RoundBox(c, hl, hw, ang, 4, 0.35, 100 + i));
                // two sketchy seam dashes along each plate, like the pencil lines in the reference
                double a = ang * Math.PI / 180;
                Vector u = new Vector(Math.Cos(a), Math.Sin(a)), v = new Vector(-Math.Sin(a), Math.Cos(a));
                Point s0 = c + v * (hw * 0.25);
                dc.DrawLine(PlateSeam, s0 - u * (hl * 0.62), s0 - u * (hl * 0.12));
                dc.DrawLine(PlateSeam, s0 + u * (hl * 0.02), s0 + u * (hl * 0.5));
            }
        }

        static void DrawSpots(DrawingContext dc)
        {
            for (int i = 0, k = 0; i < SpotRef.Length; i += 5, k++)
                dc.DrawGeometry(k % 2 == 0 ? SpotA : SpotB, Ink.Line(1.8),
                    Ink.RoundBox(R(SpotRef[i], SpotRef[i + 1]), SpotRef[i + 2] * S / 2, SpotRef[i + 3] * S / 2,
                        -SpotRef[i + 4], 4, 0.25, 200 + k));
        }

        static void DrawEye(DrawingContext dc, Point e, Pose p)
        {
            if (p.Dizzy)
            {
                dc.DrawLine(Ink.Line(2.3), new Point(e.X - 4, e.Y - 4), new Point(e.X + 4, e.Y + 4));
                dc.DrawLine(Ink.Line(2.3), new Point(e.X - 4, e.Y + 4), new Point(e.X + 4, e.Y - 4));
            }
            else if (p.Eye < 0.2)
            {
                double k = p.Happy ? -6 : 4;   // ^ happy, u sleepy
                dc.DrawGeometry(null, Ink.Line(2.3), Ink.Curve(new Point(e.X - 5, e.Y), new Point(e.X, e.Y + k), new Point(e.X + 5, e.Y)));
            }
            else if (p.Eye > 1.1)
            {
                dc.DrawGeometry(Ink.White, Ink.Line(2.1), Ink.Ellipse(e, 6, 6.4, 0.3, 301));
                dc.DrawEllipse(Ink.Black, null, new Point(e.X + 1.2, e.Y), 2.3, 2.5);
            }
            else
            {
                // solid black, slightly wider than tall, no shine (like the reference)
                dc.DrawGeometry(Ink.Black, null, Ink.Ellipse(e, 28 * S, 23 * S * p.Eye, 0.25, 302));
            }
        }

        static void DrawFarEye(DrawingContext dc, Pose p)
        {
            if (p.Eye < 0.2 || p.Dizzy) return;
            Point f = new Point(FarEyePos.X + p.LookX * 0.3, FarEyePos.Y + p.LookY);
            dc.DrawGeometry(Ink.Black, null, Ink.Ellipse(f, 14 * S, 20 * S * Math.Min(1, p.Eye), 0.2, 303));
        }

        static void DrawMouth(DrawingContext dc, Pose p)
        {
            double m = Math.Max(0, Math.Min(1, p.Mouth));
            List<Point> upper = Ink.Spline(MouthPts, false, 6);
            if (m > 0.04)
            {
                // The lower jaw drops: same curve pushed down, most in the middle.
                int a = MouthOpenFrom * 6, b = MouthOpenTo * 6;
                List<Point> shape = new List<Point>();
                for (int i = a; i <= b; i++) shape.Add(upper[i]);
                for (int i = b; i >= a; i--)
                {
                    double t = (i - a) / (double)(b - a);
                    shape.Add(new Point(upper[i].X, upper[i].Y + m * 11 * Math.Sin(Math.PI * t)));
                }
                Geometry g = Ink.Poly(shape, true);
                dc.DrawGeometry(MouthIn, null, g);
                dc.PushClip(g);
                Point mid = upper[(a + b) / 2];
                dc.DrawEllipse(Tongue, null, new Point(mid.X + 4, mid.Y + 9 * m), 13, 5 * m);
                dc.Pop();
                dc.DrawGeometry(null, Ink.Line(2.1), g);
            }

            // Fangs hang from the upper lip: a big one under the middle of the grin, a small one at the snout.
            DrawFang(dc, R(302, 418), R(362, 415), R(331, 474));
            DrawFang(dc, R(66, 360), R(97, 367), R(85, 420));
            dc.DrawGeometry(null, Ink.Line(2.6), Ink.Poly(upper, false));
        }

        static void DrawFang(DrawingContext dc, Point a, Point b, Point tip)
        {
            dc.DrawGeometry(Ink.White, Ink.Line(1.7), Ink.Poly(new Point[] { a, b, tip }, true));
        }

        static void DrawGlasses(DrawingContext dc, Point e)
        {
            // Round reading glasses: he only wears them when he's being a genius.
            dc.DrawGeometry(Glass, Ink.Line(2), Ink.Ellipse(e, 8.5, 8, 0.25, 310));
            dc.DrawLine(Ink.Line(1.8), new Point(e.X - 8.5, e.Y - 1), new Point(e.X - 27, e.Y - 6));      // arm
            Point f = FarEyePos;
            dc.DrawLine(Ink.Line(1.8), new Point(e.X + 8, e.Y - 3), new Point(f.X - 4, f.Y + 1));         // bridge
            dc.DrawGeometry(null, Ink.Line(1.8), Ink.Curve(new Point(f.X - 3, f.Y - 6), new Point(f.X + 4, f.Y), new Point(f.X - 3, f.Y + 6))); // far lens
        }

        // ---------------- extras drawn upright (not mirrored, not spun) ----------------

        static readonly Typeface EmoteFace = new Typeface(new FontFamily("Segoe UI Black, Segoe UI Symbol"),
            FontStyles.Normal, FontWeights.Black, FontStretches.Normal);

        static void DrawEmote(DrawingContext dc, Pose p)
        {
            if (string.IsNullOrEmpty(p.Emote) || p.EmoteA <= 0.02) return;
            dc.PushOpacity(Math.Min(1, p.EmoteA));
            double x = p.Dir * 10, y = HeadTop - 14 - p.Lift - p.EmoteY;
            if (p.Emote == "<3")
            {
                dc.DrawGeometry(HeartFill, Ink.Line(2.2), Ink.Heart(x, y + 8, 8));
            }
            else
            {
                FormattedText t = new FormattedText(p.Emote, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    EmoteFace, p.EmoteSize, Ink.White, 1.0);
                Geometry g = t.BuildGeometry(new Point(x - t.Width / 2, y - t.Height / 2 + 6));
                dc.DrawGeometry(null, Ink.Line(4.5), g);   // thick ink behind...
                dc.DrawGeometry(Ink.White, null, g);       // ...white letters on top = sticker look
            }
            dc.Pop();
        }

        static void DrawParticles(DrawingContext dc, Pose p)
        {
            foreach (Particle q in p.Particles)
            {
                double a = 1 - q.Age / q.Life;
                if (a <= 0) continue;
                dc.PushOpacity(Math.Min(1, a * 2));
                switch (q.Kind)
                {
                    case 0: dc.DrawGeometry(HeartFill, Ink.Line(1.8), Ink.Heart(q.X, q.Y, q.Size)); break;
                    case 1: dc.DrawGeometry(q.Fill ?? PlateFill, Ink.Line(1.4), Ink.RoundBox(new Point(q.X, q.Y), q.Size, q.Size * 0.8, q.Rot, 3, 0.2, 500)); break;
                    case 2: dc.DrawGeometry(StarFill, Ink.Line(1.6), Ink.Star(q.X, q.Y, q.Size, q.Rot)); break;
                    case 4: dc.DrawGeometry(SweatFill, Ink.Line(1.5), Ink.Ellipse(new Point(q.X, q.Y), q.Size * 0.7, q.Size, 0.1, 510)); break;
                }
                dc.Pop();
            }
        }

        static void DrawDizzyStars(DrawingContext dc, Pose p)
        {
            for (int i = 0; i < 3; i++)
            {
                double a = p.Time * 4 + i * 2.094;
                double x = Math.Cos(a) * 32, y = HeadTop - 4 + Math.Sin(a) * 6;   // already inside the Lift translate
                dc.DrawGeometry(StarFill, Ink.Line(1.6), Ink.Star(x, y, 6.5, p.Time * 200 + i * 40));
            }
        }

        // ---------------- main entry ----------------

        // cx, gy = where the feet touch the floor, in the canvas.
        public static void Draw(DrawingContext dc, Pose p, double cx, double gy)
        {
            // Ground shadow: shrinks as he jumps, hidden while flying (the whole window is in the air then).
            double k = Math.Max(0.3, 1 - p.Lift / 110.0);
            if (p.ShadowA > 0.01)
            {
                dc.PushOpacity(p.ShadowA);
                dc.DrawEllipse(Shadow, null, new Point(cx, gy), HalfWidth * 0.9 * k, 6 * k);
                dc.Pop();
            }

            dc.PushTransform(new TranslateTransform(cx, gy - p.Lift));
            dc.PushTransform(new RotateTransform(p.Tilt, p.PivotX, 0));
            dc.PushTransform(new RotateTransform(p.Spin, 0, CenterY));
            dc.PushTransform(new ScaleTransform(p.Sx, p.Sy));
            dc.PushTransform(new ScaleTransform(p.Dir < 0 ? -1 : 1, 1));

            // Body first, then everything that sits on top of it (the plates overlap the outline, as in the reference).
            Geometry body = Ink.Traced(BodyPoints(p), 0.45, 1);
            dc.DrawGeometry(BodyFill, Ink.Line(2.5), body);
            DrawSpots(dc);
            DrawPlates(dc);

            Point eye = new Point(EyePos.X + p.LookX, EyePos.Y + p.LookY);
            if (p.Glasses) DrawGlasses(dc, eye);   // under the eye, so the lens tint doesn't grey it out
            DrawEye(dc, eye, p);
            DrawFarEye(dc, p);
            DrawMouth(dc, p);

            dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
            if (p.Dizzy) DrawDizzyStars(dc, p);
            dc.Pop();

            // Particles + emotes live in floor space (they don't spin with him).
            dc.PushTransform(new TranslateTransform(cx, gy));
            DrawParticles(dc, p);
            DrawEmote(dc, p);
            dc.Pop();
        }
    }

    // Tiny element that just asks SharkoArt to draw the current pose.
    public class BuddyCanvas : FrameworkElement
    {
        readonly Pose pose;
        readonly double groundPad;
        public BuddyCanvas(Pose p, double pad) { pose = p; groundPad = pad; }
        protected override void OnRender(DrawingContext dc)
        {
            SharkoArt.Draw(dc, pose, ActualWidth / 2, ActualHeight - groundPad);
        }
    }
}

// Food - snacks you can drop on the taskbar, drag around and throw. Sharko chases and eats them.
//
//   FoodKind   : the menu of snacks.
//   FoodArt    : draws each snack in the same ink style as Sharko. Origin = bottom-centre (y up = negative).
//   FoodWindow : one snack = one small transparent window with Ball physics and a Grabber,
//                so it falls, bounces, rolls and can be thrown exactly like Sharko.
// HOW to add a snack: add a value to FoodKind, a case in FoodArt.Draw, a menu line in Sharko.cs,
//   and reaction lines in SmartTalk.Fed.
// Targets C# 5 (Windows PowerShell 5.1 Add-Type).

using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Sharko
{
    public enum FoodKind { Fish, Cookie, Donut, Pizza }

    public static class FoodArt
    {
        static readonly Brush FishFill = Ink.Solid(120, 164, 200);
        static readonly Brush FishBelly = Ink.Solid(196, 220, 236);
        static readonly Brush Dough = Ink.Solid(214, 160, 92);
        static readonly Brush Chip = Ink.Solid(84, 52, 36);
        static readonly Brush Frosting = Ink.Solid(244, 144, 182);
        static readonly Brush Cheese = Ink.Solid(250, 204, 74);
        static readonly Brush Crust = Ink.Solid(214, 150, 76);
        static readonly Brush Pepperoni = Ink.Solid(206, 64, 56);
        static readonly Brush[] Sprinkle = { Ink.Solid(90, 170, 240), Ink.Solid(255, 240, 120), Ink.Solid(120, 220, 140), Ink.Solid(255, 255, 255) };

        // A good crumb colour per snack (used for the crumbs that fly when Sharko chomps).
        public static Brush CrumbColour(FoodKind k)
        {
            switch (k)
            {
                case FoodKind.Fish: return FishFill;
                case FoodKind.Donut: return Frosting;
                case FoodKind.Pizza: return Cheese;
                default: return Dough;
            }
        }

        public static void Draw(DrawingContext dc, FoodKind k)
        {
            switch (k)
            {
                case FoodKind.Fish:
                    {
                        StreamGeometry tail = new StreamGeometry();
                        using (StreamGeometryContext c = tail.Open())
                        {
                            c.BeginFigure(new Point(-12, -11), true, true);
                            c.LineTo(new Point(-24, -20), true, false);
                            c.LineTo(new Point(-21, -11), true, false);
                            c.LineTo(new Point(-24, -2), true, false);
                        }
                        tail.Freeze();
                        dc.DrawGeometry(FishFill, Ink.Line(2.4), tail);
                        Geometry body = Ink.Ellipse(new Point(2, -11), 17, 10, 0.4, 700);
                        dc.DrawGeometry(FishFill, null, body);
                        dc.PushClip(body);
                        dc.DrawEllipse(FishBelly, null, new Point(4, -2), 16, 6);
                        dc.Pop();
                        dc.DrawGeometry(null, Ink.Line(2.6), body);
                        dc.DrawGeometry(null, Ink.Line(1.8), Ink.Curve(new Point(8, -18), new Point(5, -11), new Point(8, -4))); // gill
                        dc.DrawEllipse(Ink.Black, null, new Point(12, -13), 1.8, 2.2);
                        break;
                    }
                case FoodKind.Cookie:
                    {
                        dc.DrawGeometry(Dough, Ink.Line(2.6), Ink.Ellipse(new Point(0, -14), 14, 13, 0.7, 710));
                        double[,] chips = { { -5, -18 }, { 4, -20 }, { 6, -11 }, { -3, -9 }, { -8, -12 } };
                        for (int i = 0; i < chips.GetLength(0); i++)
                            dc.DrawGeometry(Chip, null, Ink.RoundBox(new Point(chips[i, 0], chips[i, 1]), 2.2, 1.8, i * 40, 3, 0.2, 711 + i));
                        break;
                    }
                case FoodKind.Donut:
                    {
                        Geometry outer = Ink.Ellipse(new Point(0, -13), 16, 12, 0.5, 720);
                        Geometry hole = Ink.Ellipse(new Point(0, -14), 5, 3.5, 0.2, 721);
                        Geometry dough = new CombinedGeometry(GeometryCombineMode.Exclude, outer, hole);
                        Geometry icing = new CombinedGeometry(GeometryCombineMode.Exclude,
                            Ink.Ellipse(new Point(0, -15), 14, 9.5, 1.3, 722), Ink.Ellipse(new Point(0, -14), 6.5, 4.6, 0.3, 723));
                        dc.DrawGeometry(Dough, Ink.Line(2.6), dough);
                        dc.DrawGeometry(Frosting, Ink.Line(1.8), icing);
                        for (int i = 0; i < 7; i++)
                        {
                            double a = i * 0.9 + 0.3, r = 10;
                            Point p = new Point(Math.Cos(a) * r, -15 + Math.Sin(a) * r * 0.62);
                            dc.DrawLine(Ink.MakePen(Sprinkle[i % 4], 2), p, p + new Vector(2.2 * Math.Cos(a * 3), 2.2 * Math.Sin(a * 3)));
                        }
                        break;
                    }
                case FoodKind.Pizza:
                    {
                        StreamGeometry slice = new StreamGeometry();
                        using (StreamGeometryContext c = slice.Open())
                        {
                            c.BeginFigure(new Point(-16, -27), true, true);
                            c.QuadraticBezierTo(new Point(0, -31), new Point(16, -27), true, true);
                            c.LineTo(new Point(1, 0), true, true);
                        }
                        slice.Freeze();
                        dc.DrawGeometry(Cheese, Ink.Line(2.6), slice);
                        dc.DrawGeometry(Crust, Ink.Line(2.6), Ink.RoundBox(new Point(0, -28), 17.5, 4, -1, 4, 0.3, 730));
                        dc.DrawGeometry(Pepperoni, Ink.Line(1.6), Ink.Ellipse(new Point(-5, -18), 3.6, 3.4, 0.2, 731));
                        dc.DrawGeometry(Pepperoni, Ink.Line(1.6), Ink.Ellipse(new Point(5, -14), 3.2, 3.0, 0.2, 732));
                        dc.DrawGeometry(Pepperoni, Ink.Line(1.6), Ink.Ellipse(new Point(0, -7), 2.4, 2.3, 0.2, 733));
                        break;
                    }
            }
        }
    }

    public class FoodWindow : Window
    {
        public const double Size = 64;
        public const double FloorPad = 12;        // canvas pixels below the snack's bottom

        public readonly FoodKind Kind;
        public readonly Ball Body = new Ball();
        readonly Grabber grab;
        readonly FoodView view;
        double spin;
        int bites;

        public FoodWindow(FoodKind kind, double x, double y, Stopwatch clock)
        {
            Kind = kind;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = null;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Width = Size; Height = Size;
            Title = "Snack";
            Cursor = Cursors.Hand;

            Body.X = x; Body.Y = y;
            Body.Bounce = 0.38; Body.WallBounce = 0.5; Body.GroundFriction = 4.5;
            Left = x; Top = y;

            view = new FoodView(this);
            Content = view;
            grab = new Grabber(this, clock);
            grab.Thrown += delegate(Vector v) { Body.VX = v.X; Body.VY = v.Y; };
        }

        public bool IsHeld { get { return grab.IsHolding; } }
        public double Spin { get { return spin; } }
        public double BiteScale { get { return Math.Max(0.2, 1 - bites * 0.22); } }

        // Middle of the snack in screen DIPs (where Sharko aims his mouth).
        public Point Center { get { return new Point(Left + Size / 2, Top + Size - FloorPad - 14); } }

        public void SetArea(Rect wa)
        {
            Body.MinX = wa.Left - 10;
            Body.MaxX = wa.Right - Size + 10;
            Body.MinY = wa.Top;
            Body.MaxY = wa.Bottom - (Size - FloorPad);
        }

        public void Tick(double dt)
        {
            if (grab.IsHolding)
            {
                Body.X = Left; Body.Y = Top; Body.VX = 0; Body.VY = 0;
                return;
            }
            Body.Step(dt);
            // Roll while moving; on the floor ease back upright so a pizza doesn't end up upside-down.
            spin += Body.VX * dt * (180 / Math.PI) / 15;
            if (Body.OnGround && Math.Abs(Body.VX) < 60)
            {
                double s = ((spin % 360) + 540) % 360 - 180;
                spin = s * Math.Exp(-dt * 8);
            }
            Left = Body.X; Top = Body.Y;
            view.InvalidateVisual();
        }

        public void Bite()
        {
            bites++;
            view.InvalidateVisual();
        }
    }

    public class FoodView : FrameworkElement
    {
        readonly FoodWindow f;
        public FoodView(FoodWindow owner) { f = owner; }
        protected override void OnRender(DrawingContext dc)
        {
            double s = f.BiteScale;
            dc.PushTransform(new TranslateTransform(FoodWindow.Size / 2, FoodWindow.Size - FoodWindow.FloorPad));
            dc.PushTransform(new RotateTransform(f.Spin, 0, -14));
            dc.PushTransform(new ScaleTransform(s, s));
            FoodArt.Draw(dc, f.Kind);
            dc.Pop(); dc.Pop(); dc.Pop();
        }
    }
}

// Physics - reusable "pick it up and throw it" kit for little desktop windows.
//
//   Ball          : gravity + bounces inside a box (the screen). No WPF in it, so it's easy to test.
//   ThrowTracker  : remembers the last few mouse positions and turns a release into a throw velocity.
//   ScreenMouse   : real cursor position in WPF units (DIPs), straight from Windows.
//   Grabber       : plug into any Window -> click, drag and fling it. Raises Clicked / PickedUp / Thrown.
//
// WHY separate: Sharko AND the snacks both use these, and any other desktop toy can reuse them
// unchanged (a bouncing ball, a throwable sticky note...).
// Targets C# 5 (Windows PowerShell 5.1 Add-Type).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Sharko
{
    // -------------------------------------------------------------------------
    // Ball: a point (the window's top-left corner) with velocity, falling and bouncing
    // inside [MinX..MaxX] x [MinY..MaxY]. MaxY is the floor (top edge of the taskbar).
    // Units: DIPs (WPF pixels) and seconds.
    // HOW to tune: Gravity = how heavy it feels, Bounce = how bouncy (0 = clay, 1 = superball),
    // GroundFriction = how fast a rolling thing stops.
    // -------------------------------------------------------------------------
    public class Ball
    {
        public double X, Y, VX, VY;
        public double MinX, MaxX, MinY, MaxY;
        public double Gravity = 2600;
        public double Bounce = 0.55;        // floor + ceiling
        public double WallBounce = 0.6;     // left/right screen edges
        public double GroundFriction = 2.2; // per second, while sliding/rolling on the floor
        public double AirDrag = 0.15;       // per second

        public bool OnGround;
        public int Bounces;
        public double LastImpact;           // speed of a hit during the last Step (0 = no hit)
        public string LastHit = "";         // "floor", "wall" or "ceiling"

        public double Speed { get { return Math.Sqrt(VX * VX + VY * VY); } }

        // Resting = on the floor and nearly stopped. Good moment to "land".
        public bool Resting { get { return OnGround && Math.Abs(VX) < 30; } }

        public void Step(double dt)
        {
            LastImpact = 0; LastHit = "";
            VY += Gravity * dt;
            double drag = Math.Exp(-AirDrag * dt);
            VX *= drag;
            X += VX * dt;
            Y += VY * dt;

            if (Y >= MaxY)
            {
                Y = MaxY;
                if (VY > 140) { Hit(VY, "floor"); VY = -VY * Bounce; Bounces++; }
                else VY = 0;
            }
            if (Y <= MinY && VY < 0) { Y = MinY; Hit(-VY, "ceiling"); VY = -VY * Bounce; }
            if (X <= MinX && VX < 0) { X = MinX; Hit(-VX, "wall"); VX = -VX * WallBounce; }
            if (X >= MaxX && VX > 0) { X = MaxX; Hit(VX, "wall"); VX = -VX * WallBounce; }

            OnGround = Y >= MaxY - 0.5 && Math.Abs(VY) < 1;
            if (OnGround) VX *= Math.Exp(-GroundFriction * dt);
        }

        void Hit(double speed, string what)
        {
            if (speed > LastImpact) { LastImpact = speed; LastHit = what; }
        }
    }

    // -------------------------------------------------------------------------
    // ThrowTracker: "how fast was the mouse moving when you let go?"
    // Uses the samples from the last 'Window' seconds, so a drag that stops before release = soft drop.
    // -------------------------------------------------------------------------
    public class ThrowTracker
    {
        readonly List<double[]> samples = new List<double[]>();
        public double Window = 0.09;
        public double MaxSpeed = 4200;

        public void Clear() { samples.Clear(); }

        public void Add(double t, double x, double y)
        {
            samples.Add(new double[] { t, x, y });
            if (samples.Count > 32) samples.RemoveAt(0);
        }

        public Vector Velocity(double now)
        {
            int first = -1;
            for (int i = 0; i < samples.Count; i++)
                if (now - samples[i][0] <= Window) { first = i; break; }
            if (first < 0 || first == samples.Count - 1) return new Vector(0, 0);
            double[] a = samples[first], b = samples[samples.Count - 1];
            double dt = Math.Max(b[0] - a[0], 0.008);
            Vector v = new Vector((b[1] - a[1]) / dt, (b[2] - a[2]) / dt);
            if (v.Length > MaxSpeed) v *= MaxSpeed / v.Length;
            return v;
        }
    }

    // -------------------------------------------------------------------------
    // ScreenMouse: cursor position from Windows itself (GetCursorPos), converted to DIPs.
    // WHY not e.GetPosition: that's relative to a window we're busy moving, which can jitter.
    // -------------------------------------------------------------------------
    public static class ScreenMouse
    {
        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out POINT p);

        public static Point Dip(Visual v)
        {
            POINT p;
            if (!GetCursorPos(out p)) return new Point();
            Point pt = new Point(p.X, p.Y);
            PresentationSource src = v == null ? null : PresentationSource.FromVisual(v);
            if (src != null && src.CompositionTarget != null)
                pt = src.CompositionTarget.TransformFromDevice.Transform(pt);
            return pt;
        }
    }

    // -------------------------------------------------------------------------
    // Grabber: makes a Window throwable.
    //   press + release without moving  -> Clicked
    //   press + move more than ClickSlop -> PickedUp, the window follows the mouse
    //   release while dragging           -> Thrown(velocity in DIPs/second)
    // HOW to use: new Grabber(window, clock) and subscribe to the events. Nothing else.
    // -------------------------------------------------------------------------
    public class Grabber
    {
        readonly Window w;
        readonly Stopwatch clock;
        readonly ThrowTracker tracker = new ThrowTracker();
        Point grabOffset, downAt;
        bool down, dragging;

        public double ClickSlop = 5;
        public event Action Clicked;
        public event Action PickedUp;
        public event Action<Vector> Thrown;

        public bool IsHolding { get { return dragging; } }

        public Grabber(Window window, Stopwatch sharedClock)
        {
            w = window;
            clock = sharedClock;
            w.MouseLeftButtonDown += OnDown;
            w.MouseMove += OnMove;
            w.MouseLeftButtonUp += OnUp;
            w.LostMouseCapture += OnLost;
        }

        void OnDown(object s, MouseButtonEventArgs e)
        {
            Point m = ScreenMouse.Dip(w);
            down = true; dragging = false;
            downAt = m;
            grabOffset = new Point(m.X - w.Left, m.Y - w.Top);
            tracker.Clear();
            tracker.Add(clock.Elapsed.TotalSeconds, w.Left, w.Top);
            w.CaptureMouse(); // keep getting mouse moves even when the cursor leaves the body
            e.Handled = true;
        }

        void OnMove(object s, MouseEventArgs e)
        {
            if (!down) return;
            Point m = ScreenMouse.Dip(w);
            if (!dragging && (m - downAt).Length > ClickSlop)
            {
                dragging = true;
                if (PickedUp != null) PickedUp();
            }
            if (dragging)
            {
                w.Left = m.X - grabOffset.X;
                w.Top = m.Y - grabOffset.Y;
                tracker.Add(clock.Elapsed.TotalSeconds, w.Left, w.Top);
            }
        }

        void OnUp(object s, MouseButtonEventArgs e)
        {
            if (!down) return;
            down = false;
            bool wasDrag = dragging;
            dragging = false;
            w.ReleaseMouseCapture();
            if (wasDrag) { if (Thrown != null) Thrown(tracker.Velocity(clock.Elapsed.TotalSeconds)); }
            else if (Clicked != null) Clicked();
        }

        // Capture can be stolen (e.g. a popup or Alt+Tab). Treat it as a gentle drop.
        void OnLost(object s, MouseEventArgs e)
        {
            if (!down) return;
            down = false;
            if (dragging)
            {
                dragging = false;
                if (Thrown != null) Thrown(new Vector(0, 0));
            }
        }
    }
}

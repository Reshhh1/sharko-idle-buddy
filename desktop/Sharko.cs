// Sharko - a silly (and insanely smart) desktop buddy that waddles along the top of your taskbar.
//
// This file is the BRAIN: a transparent always-on-top window + a behaviour state machine (Mode).
// Every frame it fills in a Pose (what to draw), moves the window, and drives the other modules:
//   Ink.cs          hand-drawn line style            SharkoArt.cs  draws Sharko from a Pose
//   Physics.cs      Ball / ThrowTracker / Grabber    SpeechBubble.cs  pixel-text dialog bubble
//   Food.cs         throwable snacks                 SmartTalk.cs  all of his genius lines
//
// Things you can do to him:
//   click = boop | drag = pick up | drag + let go fast = THROW (he bounces, spins, gets dizzy)
//   rub the mouse back and forth over him = pet | right-click = feed / ask for a fact / nap / quit
// HOW to extend: add a value to Mode, a case in Update(), and a way to enter it (PickNext, a menu, an event).
// Targets C# 5 (what Windows PowerShell 5.1 Add-Type compiles), so no fancy newer syntax.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Sharko
{
    public enum Mode { Walk, Idle, Hop, Trip, Sleep, Wiggle, Boop, Ponder, Petted, Held, Flying, Land, Dizzy, Chase, Eat }

    public class BuddyWindow : Window
    {
        const double W = 270, H = 240;  // window size; big enough for his plates, a hop and an emote
        const double GroundPad = 10;    // canvas pixels below the feet (shadow room)
        static readonly double EdgeMargin = W / 2 - SharkoArt.HalfWidth;   // lets the body reach the screen edge
        const double WalkSpeed = 55;    // DIPs per second
        static readonly double MouthReach = SharkoArt.MouthX;   // mouth distance in front of his centre

        readonly Pose pose = new Pose();
        readonly BuddyCanvas view;
        readonly Random rng = new Random();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Ball ball = new Ball();
        readonly Grabber grab;
        readonly SpeechBubble bubble = new SpeechBubble();
        readonly List<FoodWindow> foods = new List<FoodWindow>();
        readonly Stats stats = new Stats();
        double lastT;

        Mode mode;
        double modeT, modeDur;
        double dir = 1, phase;
        double nextBlink = 2, blinkT = -1;

        // throwing
        double spin, spinFrom, totalSpin, flightT, apexY, maxSpeed, squashT = 9, squashAmt, prevHeldX, heldVX;
        int wallHits;
        ThrowReport lastThrow;
        bool reportPending;

        // petting
        Point lastMouse;
        bool haveMouse, wasOver;
        double petEnergy, petT, heartT;

        // talking + needs
        double nextFact, hungerNagT = 60, greetT = 1.2, hunger = 0.35;
        bool greeted, lecturing, spoke;

        // food
        FoodWindow target, eating;
        int chompsDone;

        // updates: asks GitHub in the background whether a newer release exists (see UpdateCheck.cs)
        const string GitHubRepo = "Reshhh1/sharko-idle-buddy";
        readonly UpdateCheck updater;
        MenuItem updateItem;
        string announcedTag;

        public BuddyWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;      // transparent pixels are click-through -> only his body catches the mouse
            Background = null;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            ShowActivated = false;
            Width = W; Height = H;
            Title = "Sharko";
            Cursor = Cursors.Hand;

            view = new BuddyCanvas(pose, GroundPad);
            Content = view;
            updater = new UpdateCheck(GitHubRepo, RunningVersion());
            ContextMenu = BuildMenu();

            grab = new Grabber(this, clock);
            grab.Clicked += OnClicked;
            grab.PickedUp += OnPickedUp;
            grab.Thrown += OnThrown;

            CompositionTarget.Rendering += OnFrame;
            Closed += delegate
            {
                CompositionTarget.Rendering -= OnFrame;
                bubble.Close();
                foreach (FoodWindow f in foods.ToArray()) f.Close();
                Application.Current.Shutdown();
            };

            // Start just off the left edge and waddle in.
            UpdateArea();
            ball.GroundFriction = 4;        // plush, not a bowling ball: a thrown Sharko rolls a bit, then stops
            ball.X = ball.MinX; ball.Y = FloorTop();
            Left = ball.X; Top = ball.Y;
            nextFact = 40 + rng.NextDouble() * 30;
            SetMode(Mode.Walk, 6);
        }

        // ---------------------------------------------------------------- setup helpers

        // The version comes from the [assembly: AssemblyVersion] line in Program.cs (one place to bump).
        // For testing, the SHARKO_PRETEND_VERSION environment variable (e.g. "0.9.0") overrides it,
        // so you can see the "update available" flow without publishing a release.
        static Version RunningVersion()
        {
            Version fake = UpdateCheck.ParseTag(Environment.GetEnvironmentVariable("SHARKO_PRETEND_VERSION"));
            if (fake != null) return fake;
            Version v = typeof(BuddyWindow).Assembly.GetName().Version;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));   // 3 parts, same shape as a "v1.2.0" tag
        }

        ContextMenu BuildMenu()
        {
            ContextMenu menu = new ContextMenu();
            MenuItem about = new MenuItem(); about.Header = "Sharko v" + updater.Current; about.IsEnabled = false;
            menu.Items.Add(about);
            // Hidden until UpdateCheck finds a newer release; opens the download page in the browser.
            updateItem = new MenuItem(); updateItem.Visibility = Visibility.Collapsed;
            updateItem.Click += delegate
            {
                try { Process.Start(updater.ReleasesPage); }
                catch (Exception) { Say("I tried to open the download page but your browser is hiding. " + updater.ReleasesPage, false); }
            };
            menu.Items.Add(updateItem);
            menu.Items.Add(new Separator());
            MenuItem feed = new MenuItem(); feed.Header = "Feed";
            AddFood(feed, "Fish", FoodKind.Fish);
            AddFood(feed, "Cookie", FoodKind.Cookie);
            AddFood(feed, "Donut", FoodKind.Donut);
            AddFood(feed, "Pizza", FoodKind.Pizza);
            MenuItem smart = new MenuItem(); smart.Header = "Say something smart";
            smart.Click += delegate { if (Calm(mode)) { SetMode(Mode.Ponder, 0); nextFact = 60 + rng.NextDouble() * 30; } };
            MenuItem nap = new MenuItem(); nap.Header = "Take a nap";
            nap.Click += delegate { if (Calm(mode)) { bubble.Hush(); SetMode(Mode.Sleep, 10); } };
            MenuItem quit = new MenuItem(); quit.Header = "Bye Sharko";
            quit.Click += delegate { Close(); };
            menu.Items.Add(feed); menu.Items.Add(smart); menu.Items.Add(nap);
            menu.Items.Add(new Separator()); menu.Items.Add(quit);
            return menu;
        }

        void AddFood(MenuItem parent, string name, FoodKind kind)
        {
            MenuItem it = new MenuItem(); it.Header = name;
            it.Click += delegate { SpawnFood(kind); };
            parent.Items.Add(it);
        }

        // Drop a snack from high up, on whichever side of Sharko has more room. It falls onto the taskbar.
        void SpawnFood(FoodKind kind)
        {
            Rect wa = SystemParameters.WorkArea;
            double cx = Left + W / 2;
            double side = (cx - wa.Left > wa.Right - cx) ? -1 : 1;
            double fx = cx + side * (160 + rng.NextDouble() * 120) - FoodWindow.Size / 2;
            fx = Math.Max(wa.Left, Math.Min(wa.Right - FoodWindow.Size, fx));
            Log("spawn " + kind);
            FoodWindow f = new FoodWindow(kind, fx, wa.Bottom - 380, clock);
            f.SetArea(wa);
            f.Body.VX = -side * (30 + rng.NextDouble() * 60);
            f.Closed += delegate { foods.Remove(f); };
            foods.Add(f);
            f.Show();
        }

        void UpdateArea()
        {
            Rect wa = SystemParameters.WorkArea;
            ball.MinX = wa.Left - EdgeMargin;
            ball.MaxX = wa.Right - W + EdgeMargin;
            ball.MaxY = FloorTop();
            ball.MinY = wa.Top - (H - GroundPad + SharkoArt.HeadTop);   // top of his plates touches the top of the screen
            stats.ScreenWidthDip = wa.Width;
        }

        // Window top so the feet stand exactly on the top edge of the taskbar (= bottom of the work area).
        static double FloorTop()
        {
            return SystemParameters.WorkArea.Bottom - (H - GroundPad);
        }

        void SetMode(Mode m, double dur)
        {
            if (m != mode) Log("mode " + m);
            mode = m; modeT = 0; modeDur = dur; spoke = false;
        }

        // Optional debug trace. Set the SHARKO_LOG environment variable to a file path to turn it on;
        // it writes one line per mode change, snack and spoken line. Off (and free) by default.
        static readonly string LogPath = Environment.GetEnvironmentVariable("SHARKO_LOG");
        void Log(string what)
        {
            if (string.IsNullOrEmpty(LogPath)) return;
            try { System.IO.File.AppendAllText(LogPath, clock.Elapsed.TotalSeconds.ToString("0.00") + " " + what + Environment.NewLine); }
            catch (System.IO.IOException) { }
        }

        // "Calm" = on the floor and not busy, so he can be booped, petted, distracted by food, etc.
        static bool Calm(Mode m)
        {
            return m == Mode.Walk || m == Mode.Idle || m == Mode.Hop || m == Mode.Wiggle || m == Mode.Ponder
                || m == Mode.Sleep || m == Mode.Boop || m == Mode.Land || m == Mode.Trip;
        }

        void Say(string text, bool lecture)
        {
            Log("say " + text);
            bubble.Say(text);
            lecturing = lecture;
        }

        // ---------------------------------------------------------------- mouse events (from Grabber)

        void OnClicked()
        {
            if (mode == Mode.Sleep) { Say(SmartTalk.Woke(), false); SetMode(Mode.Hop, 0.55); return; }
            if (!Calm(mode)) return;
            stats.Boops++;
            SetMode(Mode.Boop, 0.7);
            if (rng.NextDouble() < 0.55) Say(SmartTalk.Booped(), false);
        }

        void OnPickedUp()
        {
            if (mode == Mode.Eat && eating != null) eating = null;   // he drops his snack, it stays where it was
            bool wasAsleep = mode == Mode.Sleep;
            SetMode(Mode.Held, 0);
            prevHeldX = Left; heldVX = 0; spin = 0;
            if (wasAsleep) Say(SmartTalk.Woke(), false);
            else if (rng.NextDouble() < 0.45) Say(SmartTalk.PickedUp(), false);
        }

        void OnThrown(Vector v)
        {
            ball.X = Left; ball.Y = Top;
            ball.VX = v.X; ball.VY = v.Y;
            ball.Bounces = 0;
            flightT = 0; apexY = ball.Y; maxSpeed = v.Length; wallHits = 0; totalSpin = 0;
            if (v.Length > 350) stats.Throws++;
            SetMode(Mode.Flying, 0);
        }

        // ---------------------------------------------------------------- per-frame

        // Re-entrancy guard. Resizing the speech bubble makes WPF render synchronously, which can fire
        // Rendering AGAIN while we're still inside this frame. Without the guard, one "say" turned into
        // ~30 nested frames each saying something (found with SHARKO_LOG). Lesson: never assume an
        // event handler can't be re-entered when it changes window sizes.
        bool inFrame;

        void OnFrame(object sender, EventArgs e)
        {
            if (inFrame) return;
            inFrame = true;
            try { Frame(); }
            finally { inFrame = false; }
        }

        void Frame()
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(now - lastT, 0.05);   // clamp: a frozen PC shouldn't teleport him
            lastT = now;
            Ink.Boil = (int)(now * 7) % 3;             // hand-drawn "line boil", 7 redraws per second
            pose.Time = now;

            UpdateArea();
            SenseMouse(dt);
            TickFoods(dt);
            Update(dt);
            TickParticles(dt);
            view.InvalidateVisual();

            Point head = new Point(Left + W / 2 + dir * 8, Top + H - GroundPad + SharkoArt.HeadTop - 6 - pose.Lift);
            bubble.Tick(dt, head, SystemParameters.WorkArea);
        }

        // Petting = the cursor rubbing over his body without a button pressed.
        // We measure how far the mouse travels while it's over him; enough "rub" in a short time = pets.
        void SenseMouse(double dt)
        {
            Point m = ScreenMouse.Dip(this);
            if (haveMouse)
            {
                double d = (m - lastMouse).Length;
                if (d < 500) stats.MouseDip += d;      // ignore teleports (e.g. jumping across monitors)
                // Only count movement that happened ON him (over him last frame AND this frame),
                // so sweeping the cursor onto him from far away isn't mistaken for a rub.
                bool over = IsMouseOver;
                if (over && wasOver && !grab.IsHolding && (Calm(mode) || mode == Mode.Petted)) petEnergy += Math.Min(d, 60);
                // Hovering over him while he walks makes him stop and wait (so he's easy to pet or grab).
                if (over && mode == Mode.Walk) SetMode(Mode.Idle, 2);
                wasOver = over;
            }
            lastMouse = m; haveMouse = true;
            petEnergy = Math.Max(0, Math.Min(500, petEnergy - dt * 220));

            if (mode != Mode.Petted && petEnergy > 240 && Calm(mode))
            {
                if (mode == Mode.Sleep) bubble.Hush();
                petT = 0; heartT = 0;
                SetMode(Mode.Petted, 0);
            }
        }

        void TickFoods(double dt)
        {
            Rect wa = SystemParameters.WorkArea;
            foreach (FoodWindow f in foods.ToArray())
            {
                f.SetArea(wa);
                if (f == eating && mode == Mode.Eat) continue;   // snack hangs in his mouth while he chomps
                f.Tick(dt);
            }

            if (!Calm(mode) || mode == Mode.Petted) return;

            // A snack right at his mouth (e.g. you dropped it on his face) gets eaten immediately.
            Point mouth = MouthPoint();
            foreach (FoodWindow f in foods)
            {
                if (f.IsHeld) continue;
                if ((f.Center - mouth).Length < 34) { StartEating(f); return; }
            }

            // Otherwise, go after the nearest snack lying on the taskbar.
            if (mode == Mode.Chase) return;
            FoodWindow best = null;
            double bestD = double.MaxValue;
            foreach (FoodWindow f in foods)
            {
                if (f.IsHeld || !f.Body.OnGround) continue;
                double d = Math.Abs(f.Center.X - (Left + W / 2));
                if (d < bestD) { bestD = d; best = f; }
            }
            if (best != null)
            {
                if (mode == Mode.Sleep) bubble.Hush();
                target = best;
                SetMode(Mode.Chase, 14);
                if (rng.NextDouble() < 0.4 && !bubble.IsTalking) Say(SmartTalk.Chase(), false);
            }
        }

        Point MouthPoint()
        {
            return new Point(Left + W / 2 + dir * MouthReach, Top + H - GroundPad + SharkoArt.MouthY - pose.Lift);
        }

        void StartEating(FoodWindow f)
        {
            eating = f;
            target = null;
            chompsDone = 0;
            dir = f.Center.X >= Left + W / 2 ? 1 : -1;
            SetMode(Mode.Eat, 0);
        }

        void PickNext()
        {
            double r = rng.NextDouble();
            if (r < 0.42) { if (rng.NextDouble() < 0.3) dir = -dir; SetMode(Mode.Walk, 3 + rng.NextDouble() * 6); }
            else if (r < 0.59) SetMode(Mode.Idle, 1.5 + rng.NextDouble() * 2.5);
            else if (r < 0.73) SetMode(Mode.Hop, 1.65);
            else if (r < 0.80) SetMode(Mode.Trip, 2.6);
            else if (r < 0.90) SetMode(Mode.Wiggle, 2);
            else SetMode(Mode.Sleep, 6 + rng.NextDouble() * 4);
        }

        // Walk, turning around at the screen edges. Also counts distance for his "live facts".
        void Move(double dx)
        {
            ball.X += dx;
            stats.WalkedDip += Math.Abs(dx);
            if (ball.X < ball.MinX) { ball.X = ball.MinX; dir = 1; }
            if (ball.X > ball.MaxX) { ball.X = ball.MaxX; dir = -1; }
        }

        static double Smooth(double e) { return e * e * (3 - 2 * e); }

        static double NormAngle(double a)
        {
            a = a % 360;
            if (a > 180) a -= 360;
            if (a < -180) a += 360;
            return a;
        }

        void Waddle(double speed)
        {
            pose.Tilt = Math.Sin(phase) * 7;                    // side-to-side waddle
            pose.Lift = Math.Abs(Math.Sin(phase)) * 3 * speed;  // little bounce per step
            pose.Sy = 1 + 0.03 * Math.Cos(2 * phase);
            pose.FootL = Math.Max(0, Math.Sin(phase)) * 5;
            pose.FootR = Math.Max(0, -Math.Sin(phase)) * 5;
        }

        void Update(double dt)
        {
            modeT += dt;
            pose.Reset(dir);
            double u = modeDur > 0 ? Math.Min(1, modeT / modeDur) : 0;
            hunger = Math.Min(1, hunger + dt / 900);           // fully hungry after ~15 minutes
            squashT += dt;

            switch (mode)
            {
                case Mode.Walk:
                    phase += dt * 9;
                    Move(dir * WalkSpeed * dt);
                    Waddle(1);
                    if (modeT > modeDur) PickNext();
                    break;

                case Mode.Idle:
                    pose.Sy = 1 + 0.025 * Math.Sin(modeT * 3);          // breathing
                    pose.Sx = 1 - 0.015 * Math.Sin(modeT * 3);
                    pose.LookX = Math.Sin(modeT * 1.1) * 2.5;           // glances around
                    if (modeT > modeDur) PickNext();
                    break;

                case Mode.Hop:
                    {
                        double c = (modeT / 0.55) % 1.0;
                        double s = 4 * c * (1 - c);                     // 0 on the ground, 1 at the peak
                        pose.Lift = 30 * s;
                        pose.Sy = 0.86 + 0.26 * s; pose.Sx = 1.12 - 0.2 * s;
                        pose.Mouth = 0.6 * s;
                        pose.FootL = pose.FootR = 4 * s;
                        Move(dir * 40 * dt);
                        if (modeT > modeDur) PickNext();
                        break;
                    }

                case Mode.Trip:
                    {
                        double theta = 0;
                        if (modeT < 0.5)
                        {
                            phase += dt * 14;
                            Move(dir * WalkSpeed * 1.4 * dt);
                            Waddle(1.2);
                            if (modeT > 0.3) pose.Emote = "!";
                        }
                        else if (modeT < 0.8)
                        {
                            double e = (modeT - 0.5) / 0.3;
                            theta = 85 * e * e;
                            pose.Mouth = 0.8; pose.Eye = 1.3;
                        }
                        else if (modeT < 1.9)
                        {
                            theta = 85;                                  // face-plant
                            pose.Eye = 0; pose.Mouth = 0.4;
                            pose.Emote = "ow"; pose.EmoteY = (modeT - 0.8) * 8;
                            pose.EmoteA = 1 - (modeT - 0.8) / 1.1;
                        }
                        else
                        {
                            double e = Math.Min(1, (modeT - 1.9) / 0.7);
                            theta = 85 * (1 - Smooth(e));                // wobbles back up
                            pose.Happy = true; pose.Eye = 0; pose.Mouth = 0.2;
                        }
                        pose.PivotX = dir * MouthReach;                  // topple over the snout
                        pose.Tilt += dir * theta;
                        if (modeT > modeDur) PickNext();
                        break;
                    }

                case Mode.Sleep:
                    {
                        pose.Eye = 0;
                        pose.Sy = 0.93 + 0.04 * Math.Sin(modeT * 1.6);
                        pose.Sx = 1.04 - 0.02 * Math.Sin(modeT * 1.6);
                        pose.Tilt = dir * 3;
                        double z = (modeT * 12) % 24;
                        pose.Emote = "Zz"; pose.EmoteY = z; pose.EmoteA = 1 - z / 24; pose.EmoteSize = 18;
                        if (modeT > modeDur) SetMode(Mode.Hop, 0.55);     // wakes up with a startled hop
                        break;
                    }

                case Mode.Wiggle:
                    pose.Tilt = Math.Sin(modeT * 14) * 9;
                    pose.Mouth = 0.5;
                    pose.Eye = 0; pose.Happy = true;
                    pose.FootL = Math.Max(0, Math.Sin(modeT * 14)) * 5;
                    pose.FootR = Math.Max(0, -Math.Sin(modeT * 14)) * 5;
                    pose.Emote = "~"; pose.EmoteY = Math.Sin(modeT * 6) * 4;
                    if (modeT > modeDur) PickNext();
                    break;

                case Mode.Boop:
                    pose.Lift = 26 * 4 * u * (1 - u);
                    pose.Sy = 0.9 + 0.2 * 4 * u * (1 - u); pose.Sx = 2 - pose.Sy;
                    pose.Eye = 0; pose.Happy = true; pose.Mouth = 0.7;
                    pose.Emote = "<3"; pose.EmoteY = u * 24; pose.EmoteA = 1 - u * u;
                    if (modeT > modeDur) SetMode(Mode.Idle, 1.2);
                    break;

                case Mode.Ponder:
                    // Stops, looks up, puts on his glasses, and drops some knowledge.
                    pose.LookY = -2; pose.LookX = 1.5;
                    pose.Sy = 1 + 0.02 * Math.Sin(modeT * 3);
                    pose.Glasses = modeT > 0.35;
                    if (!spoke)
                    {
                        pose.Emote = "..."; pose.EmoteSize = 20;
                        if (modeT > 1.0) { Say(SmartTalk.Fact(stats), true); spoke = true; }
                    }
                    if ((spoke && !bubble.IsTalking) || modeT > 25) PickNext();
                    break;

                case Mode.Petted:
                    {
                        petT += dt;
                        pose.Eye = 0; pose.Happy = true; pose.Mouth = 0.25;
                        double purr = Math.Sin(modeT * 26) * 0.012;  // tiny purr vibration
                        pose.Sy = 0.95 + purr; pose.Sx = 1.04 - purr;
                        pose.Tilt = Math.Max(-9, Math.Min(9, (lastMouse.X - (Left + W / 2)) * 0.08)); // leans into your hand
                        heartT -= dt;
                        if (heartT <= 0) { SpawnHeart(); heartT = 0.32; }
                        if (petEnergy < 60)
                        {
                            stats.Pets++;
                            if (petT > 1.2) Say(SmartTalk.Petted(petT), false);
                            SetMode(Mode.Wiggle, 1.2);
                        }
                        break;
                    }

                case Mode.Held:
                    {
                        // The Grabber moves the window; we just make him dangle and swing.
                        ball.X = Left; ball.Y = Top;
                        double vx = (Left - prevHeldX) / Math.Max(dt, 0.001);
                        prevHeldX = Left;
                        heldVX += (vx - heldVX) * 0.25;
                        pose.Spin = Math.Max(-35, Math.Min(35, -heldVX * 0.02));
                        pose.Eye = modeT < 0.5 ? 1.3 : 1; pose.Mouth = 0.55;
                        pose.Sy = 1.08; pose.Sx = 0.94;
                        pose.FootL = 5 + Math.Sin(modeT * 12) * 3;
                        pose.FootR = 5 - Math.Sin(modeT * 12) * 3;
                        pose.ShadowA = 0;
                        if (modeT < 0.6) pose.Emote = "!";
                        break;
                    }

                case Mode.Flying:
                    UpdateFlying(dt);
                    break;

                case Mode.Land:
                    {
                        pose.Spin = spinFrom * (1 - Smooth(Math.Min(1, modeT / 0.3)));   // roll back upright
                        double sq = (1 - u) * Math.Cos(u * 9);
                        pose.Sy = 1 - 0.25 * sq; pose.Sx = 1 + 0.2 * sq;
                        pose.Eye = 0.4; pose.Mouth = 0.3;
                        if (modeT > modeDur)
                        {
                            if (reportPending && rng.NextDouble() < 0.85) Say(SmartTalk.Thrown(lastThrow), true);
                            reportPending = false;
                            SetMode(Mode.Idle, 1.6);
                        }
                        break;
                    }

                case Mode.Dizzy:
                    pose.Spin = spinFrom * (1 - Smooth(Math.Min(1, modeT / 0.35)));
                    pose.Dizzy = true;
                    pose.Tilt = Math.Sin(modeT * 6) * 10 * (1 - u);
                    pose.Mouth = 0.3;
                    if (!spoke && modeT > 0.7)
                    {
                        Say(rng.NextDouble() < 0.5 || !reportPending ? SmartTalk.Dizzy() : SmartTalk.Thrown(lastThrow), true);
                        reportPending = false; spoke = true;
                    }
                    if (modeT > modeDur) SetMode(Mode.Idle, 1.5);
                    break;

                case Mode.Chase:
                    {
                        if (target == null || !foods.Contains(target) || target.IsHeld || modeT > modeDur)
                        {
                            target = null;
                            SetMode(Mode.Idle, 1.2);
                            break;
                        }
                        double cx = Left + W / 2;
                        dir = target.Center.X >= cx ? 1 : -1;
                        double dx = target.Center.X - (cx + dir * MouthReach);
                        if (Math.Abs(dx) < 10 && target.Body.OnGround) { StartEating(target); break; }
                        phase += dt * 15;
                        Move(Math.Sign(dx) * WalkSpeed * 2.6 * dt);     // waddle-sprint (backs up if too close)
                        Waddle(1.3);
                        pose.Mouth = 0.45;
                        if (modeT < 0.7) pose.Emote = "!";
                        break;
                    }

                case Mode.Eat:
                    {
                        if (eating == null || !foods.Contains(eating) || eating.IsHeld)
                        {
                            if (eating != null && eating.IsHeld) Say("Hey! That was mine. Statistically speaking.", false);
                            eating = null;
                            SetMode(Mode.Idle, 1.2);
                            break;
                        }
                        const double per = 0.42;                       // one chomp every 0.42 s
                        double c = (modeT % per) / per;
                        pose.Mouth = c < 0.5 ? Math.Sin(c / 0.5 * Math.PI) * 0.95 : 0;
                        pose.Eye = c < 0.5 ? 1 : 0; pose.Happy = true;
                        pose.Sy = 1 + 0.04 * Math.Sin(modeT * 15);
                        pose.PivotX = dir * MouthReach;                 // lean over the snout...
                        pose.Tilt = dir * (c < 0.5 ? 16 : 8);           // ...so the mouth reaches snacks on the floor
                        int chomp = (int)(modeT / per);
                        if (chomp > chompsDone && chompsDone < 4)
                        {
                            chompsDone = chomp;
                            eating.Bite();
                            for (int i = 0; i < 4; i++) SpawnCrumb(FoodArt.CrumbColour(eating.Kind));
                        }
                        if (modeT > 4 * per + 0.2)
                        {
                            FoodKind kind = eating.Kind;
                            eating.Close();
                            eating = null;
                            double before = hunger;
                            hunger = Math.Max(0, hunger - 0.5);
                            stats.Snacks++;
                            Say(SmartTalk.Fed(kind, before), true);
                            SetMode(Mode.Wiggle, 1.6);
                        }
                        break;
                    }
            }

            // He always wears his glasses while lecturing.
            if (lecturing && bubble.IsTalking && Calm(mode) && mode != Mode.Sleep) pose.Glasses = true;
            if (!bubble.IsTalking) lecturing = false;

            Blink(dt);
            Chatter(dt);

            // Place the window: on the floor, unless he's flying or being held.
            if (mode != Mode.Flying && mode != Mode.Held) ball.Y = FloorTop();
            if (mode != Mode.Held) { Left = ball.X; Top = ball.Y; }
        }

        void UpdateFlying(double dt)
        {
            ball.Step(dt);
            flightT += dt;
            apexY = Math.Min(apexY, ball.Y);
            maxSpeed = Math.Max(maxSpeed, ball.Speed);

            if (ball.LastImpact > 250)
            {
                squashT = 0;
                squashAmt = Math.Min(1, ball.LastImpact / 1600);
                if (ball.LastHit == "wall") wallHits++;
                if (ball.LastImpact > 900) for (int i = 0; i < 3; i++) SpawnStar();
            }

            // Rolling ball: spin speed = sideways speed / radius.
            double dSpin = ball.VX * dt * (180 / Math.PI) / 40;
            spin += dSpin; totalSpin += Math.Abs(dSpin);
            pose.Spin = spin;

            double height = FloorTop() - ball.Y;
            pose.ShadowA = Math.Max(0, 1 - height / 50);
            pose.Eye = ball.Speed > 700 ? 1.3 : 1;
            pose.Mouth = 0.85;
            pose.FootL = pose.FootR = 5;
            if (squashT < 0.22)
            {
                double s = squashAmt * (1 - squashT / 0.22);
                pose.Sy = 1 - 0.3 * s; pose.Sx = 1 + 0.25 * s;
            }

            if (ball.Resting && flightT > 0.05)
            {
                spinFrom = NormAngle(spin); spin = 0;
                lastThrow = new ThrowReport();
                lastThrow.ApexDip = Math.Max(0, FloorTop() - apexY);
                lastThrow.AirTime = flightT;
                lastThrow.MaxSpeedDip = maxSpeed;
                lastThrow.Bounces = ball.Bounces;
                lastThrow.WallHits = wallHits;
                lastThrow.Restitution = ball.Bounce;
                lastThrow.ThrowNumber = stats.Throws;
                stats.BestApexDip = Math.Max(stats.BestApexDip, lastThrow.ApexDip);
                reportPending = lastThrow.ApexDip > 25 || maxSpeed > 900;
                bool wild = maxSpeed > 1800 || ball.Bounces >= 4 || totalSpin > 540;
                if (wild) SetMode(Mode.Dizzy, 2.8); else SetMode(Mode.Land, 0.55);
            }
        }

        void Blink(double dt)
        {
            if (pose.Dizzy || pose.Eye <= 0.2 || pose.Eye > 1.05) return;
            if (blinkT >= 0)
            {
                blinkT += dt;
                pose.Eye *= 1 - Math.Sin(Math.Min(blinkT / 0.15, 1) * Math.PI);
                if (blinkT > 0.15) { blinkT = -1; nextBlink = 2 + rng.NextDouble() * 3.5; }
            }
            else
            {
                nextBlink -= dt;
                if (nextBlink <= 0) blinkT = 0;
            }
        }

        // Unprompted talking: greeting, a smart fact about once a minute, and complaints when hungry.
        void Chatter(double dt)
        {
            updater.Tick(clock.Elapsed.TotalSeconds);   // checks at start-up, then every 6 hours
            if (updater.IsNewer && updateItem.Visibility != Visibility.Visible)
            {
                updateItem.Header = "Update to " + updater.LatestTag + "...";
                updateItem.Visibility = Visibility.Visible;
            }

            if (!greeted)
            {
                greetT -= dt;
                if (greetT <= 0) { greeted = true; Say(SmartTalk.Greeting(), true); }
                return;
            }
            if (bubble.IsTalking) return;

            // Announce a new release once per version (the menu item stays visible after that).
            if (updater.IsNewer && updater.LatestTag != announcedTag && (mode == Mode.Idle || mode == Mode.Walk))
            {
                announcedTag = updater.LatestTag;
                Log("update " + announcedTag);
                Say(SmartTalk.UpdateAvailable(announcedTag), true);
                return;
            }

            hungerNagT -= dt;
            if (hunger > 0.7 && hungerNagT <= 0 && (mode == Mode.Idle || mode == Mode.Walk))
            {
                hungerNagT = 120;
                Say(SmartTalk.Hungry(), false);
                return;
            }

            nextFact -= dt;
            if (nextFact <= 0 && (mode == Mode.Idle || mode == Mode.Walk))
            {
                nextFact = 45 + rng.NextDouble() * 45;
                SetMode(Mode.Ponder, 0);
            }
        }

        // ---------------------------------------------------------------- particles

        void SpawnHeart()
        {
            Particle p = new Particle();
            p.Kind = 0; p.X = dir * 8 + (rng.NextDouble() - 0.5) * 40; p.Y = SharkoArt.HeadTop + 10;
            p.VX = (rng.NextDouble() - 0.5) * 30; p.VY = -45; p.Life = 1.3; p.Size = 6 + rng.NextDouble() * 3;
            pose.Particles.Add(p);
        }

        void SpawnCrumb(Brush fill)
        {
            Particle p = new Particle();
            p.Kind = 1; p.X = dir * MouthReach; p.Y = SharkoArt.MouthY + 6;
            p.VX = dir * (30 + rng.NextDouble() * 110); p.VY = -60 - rng.NextDouble() * 120;
            p.Gravity = 650; p.Life = 1.1; p.Size = 2 + rng.NextDouble() * 1.5; p.Rot = rng.Next(90); p.Fill = fill;
            pose.Particles.Add(p);
        }

        void SpawnStar()
        {
            Particle p = new Particle();
            p.Kind = 2; p.X = (rng.NextDouble() - 0.5) * 50; p.Y = -40 - rng.NextDouble() * 40;
            p.VX = (rng.NextDouble() - 0.5) * 220; p.VY = -80 - rng.NextDouble() * 120;
            p.Gravity = 300; p.Life = 0.7; p.Size = 5 + rng.NextDouble() * 3; p.Rot = rng.Next(72);
            pose.Particles.Add(p);
        }

        void TickParticles(double dt)
        {
            List<Particle> list = pose.Particles;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Particle p = list[i];
                p.Age += dt;
                if (p.Age >= p.Life) { list.RemoveAt(i); continue; }
                p.VY += p.Gravity * dt;
                p.X += p.VX * dt; p.Y += p.VY * dt;
                p.Rot += p.VX * dt * 3;
                if (p.Kind == 1 && p.Y > 0) { p.Y = 0; p.VY = -p.VY * 0.3; p.VX *= 0.5; }   // crumbs bounce on the taskbar
            }
        }
    }
}

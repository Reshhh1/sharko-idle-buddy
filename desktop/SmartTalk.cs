// SmartTalk - everything Sharko says. He is insanely smart for absolutely no reason.
//
//   Stats       : numbers the brain collects (distance walked, mouse travel, throws...) so some facts
//                 are REAL measurements, which is funnier than random trivia.
//   ThrowReport : one flight's numbers, so he can lecture you about the throw you just did.
//   Bag         : "shuffle bag" - goes through every line once in random order before repeating,
//                 so you don't hear the same joke twice in a row.
//   SmartTalk   : one method per situation. Returns a ready-to-show string.
// HOW to extend: add lines to an array, or add a new method + call it from the brain (Sharko.cs).
// Keep lines short (under ~110 chars) and ASCII-only, so they fit the pixel bubble.
// Targets C# 5 (Windows PowerShell 5.1 Add-Type).

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sharko
{
    public class Stats
    {
        public double WalkedDip, MouseDip, BestApexDip;
        public int Throws, Pets, Snacks, Boops;
        public DateTime Born = DateTime.Now;
        public double ScreenWidthDip = 1920;
    }

    public class ThrowReport
    {
        public double ApexDip, AirTime, MaxSpeedDip;
        public int Bounces, WallHits, ThrowNumber;
        public double Restitution;
    }

    public class Bag
    {
        readonly string[] items;
        readonly Random rng;
        readonly List<int> order = new List<int>();
        int last = -1;

        public Bag(Random r, params string[] lines) { rng = r; items = lines; }

        public string Next()
        {
            if (order.Count == 0)
            {
                for (int i = 0; i < items.Length; i++) order.Add(i);
                for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); int t = order[i]; order[i] = order[j]; order[j] = t; }
                if (order.Count > 1 && order[order.Count - 1] == last) { int t = order[0]; order[0] = order[order.Count - 1]; order[order.Count - 1] = t; }
            }
            int k = order[order.Count - 1];
            order.RemoveAt(order.Count - 1);
            last = k;
            return items[k];
        }
    }

    public static class SmartTalk
    {
        public const double MetresPerDip = 0.0254 / 96;   // 1 DIP = 1/96 inch
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        static readonly Random rng = new Random();

        static string F(string fmt, params object[] args) { return string.Format(C, fmt, args); }

        static readonly Bag facts = new Bag(rng,
            "Fun fact: octopuses have three hearts. I have one, but it's very big and does calculus.",
            "Entropy always increases. Your desktop icons are the proof.",
            "A monad is just a monoid in the category of endofunctors. You're welcome.",
            "If you don't look at me, I'm in a superposition of napping and working.",
            "My back plates are a passive cooling array. This brain runs hot.",
            "I am 70% stuffing and 30% peer-reviewed research.",
            "Honey never spoils. Neither does my intellect.",
            "The Fourier transform of my waddle has one clean peak at 1.4 Hz. Elegant.",
            "Tip: press Ctrl+S. Right now. Trust me, I have seen things.",
            "Tip: Win+V opens clipboard history. I read the manual so you don't have to.",
            "Tip: Win+Shift+S takes a screenshot. Screenshot me. I'm photogenic.",
            "Tip: Ctrl+Shift+T reopens the browser tab you just closed. Mistakes: undone.",
            "Tip: Win+. opens the emoji panel. I recommend the shark.",
            "Tip: drink some water. Your brain is 75% water. Mine is 75% genius.",
            "A day on Venus is longer than its year. Some meetings feel the same.",
            "Bananas are berries. Strawberries are not. Botanists make the rules, not me.",
            "Wombat poop is cube-shaped. I have no follow-up. I just think about it a lot.",
            "Your code doesn't have bugs. It has undocumented features. I documented them.",
            "Rubber duck debugging works. Rubber shark debugging works better. Explain your bug to me.",
            "I have a proof that 0.999... equals 1. It's written on the back of my plates.",
            "Sunlight is 8 minutes old when it hits you. My jokes are older.",
            "Gravity is 9.81 m/s^2. Throw me and I'll confirm it experimentally.",
            "You can rub your mouse over me. Science calls it petting. I call it data collection.",
            "Water isn't wet. It makes other things wet. Sit with that.",
            "There are more ways to shuffle a deck of cards than atoms on Earth. I tried them all. Mostly.",
            "Sharks existed before trees. I existed before your coffee kicked in.",
            "A group of flamingos is called a flamboyance. A group of me is called a peer review.",
            "Tip: the 20-20-20 rule. Every 20 minutes, look 20 feet away for 20 seconds. I'll wait.",
            "I've optimised my nap schedule with linear programming. It says: more naps.");

        // Facts built from real numbers. Picked about 40% of the time.
        static string LiveFact(Stats s)
        {
            switch (rng.Next(6))
            {
                case 0:
                    {
                        DateTime n = DateTime.Now;
                        double pct = (n.Hour * 60 + n.Minute) / 14.4;
                        return F("It's {0:HH:mm}. {1:0.0}% of today is already used up. Spend the rest wisely. Or nap.", n, pct);
                    }
                case 1:
                    {
                        uint ms = unchecked((uint)Environment.TickCount);
                        TimeSpan up = TimeSpan.FromMilliseconds(ms);
                        return F("Your PC has been awake for {0}h {1}m. That's {2:0} of my naps. I'm counting.",
                            (int)up.TotalHours, up.Minutes, up.TotalMinutes / 8);
                    }
                case 2:
                    return F("You have {0} CPU threads. I'm using one of them, purely to be adorable.", Environment.ProcessorCount);
                case 3:
                    {
                        double m = s.MouseDip * MetresPerDip;
                        return F("Your mouse has travelled {0:0.0} m since I woke up. That's {1:0.000}% of a marathon. Proud of you.",
                            m, m / 42195 * 100);
                    }
                case 4:
                    {
                        double m = s.WalkedDip * MetresPerDip;
                        return F("This taskbar is {0:0} px wide. I've walked {1:0.00} m on it so far. That's {2:0} laps. Cardio.",
                            s.ScreenWidthDip, m, s.WalkedDip / Math.Max(1, s.ScreenWidthDip));
                    }
                default:
                    return F("Happy {0}. Statistically my favourite day of the week, tied with the other six.", DateTime.Now.DayOfWeek);
            }
        }

        public static string Fact(Stats s)
        {
            return rng.NextDouble() < 0.4 ? LiveFact(s) : facts.Next();
        }

        public static string Greeting()
        {
            return "Greetings. I'm Sharko, your new desktop assistant. IQ: classified. Right-click me for snacks.";
        }

        public static string Thrown(ThrowReport r)
        {
            double apexM = r.ApexDip * MetresPerDip;
            double speed = r.MaxSpeedDip * MetresPerDip;
            if (r.ApexDip < 25 && r.MaxSpeedDip < 900)
                return rng.NextDouble() < 0.5 ? "A gentle toss. Low energy, high respect."
                                              : "Barely a throw. My stuffing didn't even shift.";
            switch (rng.Next(6))
            {
                case 0:
                    return F("Apex: {0:0} px. Air time: {1:0.00} s. {2} bounce{3}. Coefficient of restitution {4:0.00}. As I predicted mid-air.",
                        r.ApexDip, r.AirTime, r.Bounces, r.Bounces == 1 ? "" : "s", r.Restitution);
                case 1:
                    return F("Peak speed {0:0.00} m/s. That's {1:0}x a garden snail. I felt every snail.", speed, speed / 0.013);
                case 2:
                    return F("{0:0.000} m high. Everest is 8,849 m. I'm {1:0.000000}% of the way to the summit.", apexM, apexM / 8849 * 100);
                case 3:
                    return r.WallHits > 0
                        ? "Newton's third law: I pushed the wall exactly as hard as it pushed me. We're even."
                        : F("Parabolic trajectory, {0} bounces, zero broken bones. Plush has no bones. Checkmate.", r.Bounces);
                case 4:
                    return F("I computed that arc in 3 ms. You computed it never. Again! That was throw #{0}.", Math.Max(1, r.ThrowNumber));
                default:
                    return F("Air time {0:0.00} s. Galileo would be weeping with joy. Or because of what you just did.", r.AirTime);
            }
        }

        static readonly Bag pets = new Bag(rng,
            "Purr frequency 25 Hz. Scientifically soothing. Do continue.",
            "Oxytocin levels rising. You are very good at this.",
            "Petting detected. Serotonin: maximum. Productivity: zero. Worth it.",
            "Acceptable. I rate this petting 9.7 out of 10. Peer review pending.",
            "My fur has 4 million fibres and you got all of them. Impressive.");

        public static string Petted(double seconds)
        {
            if (seconds > 6) return F("{0:0.0} seconds of petting. A new personal record has been logged.", seconds);
            return pets.Next();
        }

        static readonly Bag boops = new Bag(rng,
            "Boop registered. Precisely on my frontal lobe.",
            "You booped me. I've added it to my peer-reviewed paper on boops.",
            "A small but statistically significant boop.",
            "Boop acknowledged. Force: about 0.3 newtons. I'm fine. Probably.");

        public static string Booped() { return boops.Next(); }

        static readonly Bag pickups = new Bag(rng,
            "Put me down! I have three PhDs!",
            "Altitude rising. Recalculating my life choices.",
            "Careful. This brain is worth more than your graphics card.",
            "Unhand me, I'm in the middle of a proof!");

        public static string PickedUp() { return pickups.Next(); }

        static readonly Bag dizzy = new Bag(rng,
            "The room is rotating at about 2 radians per second. Or I am. Investigating.",
            "I can hear colours. That's probably fine.",
            "Note to self: centrifugal force is not a real force. It still hurts.");

        public static string Dizzy() { return dizzy.Next(); }

        public static string Fed(FoodKind k, double hungerBefore)
        {
            if (hungerBefore < 0.1 && rng.NextDouble() < 0.5)
                return "Satiety at 100%. Please stop. Actually, continue.";
            switch (k)
            {
                case FoodKind.Fish:
                    return rng.NextDouble() < 0.5 ? "Omega-3 acquired. My neurons are now load-bearing."
                                                  : "Fish: 20% protein, 100% brain fuel. I can taste the Krebs cycle.";
                case FoodKind.Cookie:
                    return rng.NextDouble() < 0.5 ? "Glucose spike detected. Running calculus at 140% speed."
                                                  : "Sugar, flour and butter in a perfect lattice. Crunchy crystallography.";
                case FoodKind.Donut:
                    return rng.NextDouble() < 0.5 ? "Topologically a donut is a coffee mug. So I just ate a mug. Delicious."
                                                  : "A torus with sprinkles. Genus one, flavour eleven.";
                default:
                    return rng.NextDouble() < 0.5 ? "A circular sector of about 45 degrees. Delicious geometry."
                                                  : "Pizza: proof that cheese always tends toward maximum entropy.";
            }
        }

        public static string Chase()
        {
            return rng.NextDouble() < 0.5 ? "Snack detected! Optimal path computed: it's a straight line."
                                          : "Food! Engaging snack-seeking algorithm.";
        }

        static readonly Bag hungry = new Bag(rng,
            "Ghrelin levels critical. Right-click me for snacks.",
            "My brain runs on snacks. Current fuel: fumes.",
            "I've solved world hunger in theory. Not my own though. Feed me.");

        public static string Hungry() { return hungry.Next(); }

        // A newer release exists on GitHub (tag like "v1.2.0").
        public static string UpdateAvailable(string tag)
        {
            return rng.NextDouble() < 0.5
                ? F("Breaking news: Sharko {0} exists. He's even smarter. Right-click me -> Update.", tag)
                : F("I've detected a newer me ({0}). Evolution is calling. Right-click me -> Update.", tag);
        }

        public static string Woke()
        {
            return rng.NextDouble() < 0.5 ? "I wasn't asleep. I was defragmenting."
                                          : "Hm? Oh. I was dreaming in hexadecimal.";
        }
    }
}

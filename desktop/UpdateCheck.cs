// UpdateCheck - asks GitHub "what is the newest release of this app?" in the background.
//
// WHAT it does: one HTTPS GET to https://api.github.com/repos/<owner>/<repo>/releases/latest on a
//   background thread, reads "tag_name" (e.g. "v1.2.0"), and compares it with the running version.
//   The UI thread just polls IsDone / IsNewer each frame, so nothing ever freezes the app.
// WHY this way:
//   - public repos need no login or API key, and 1 check per start (+ every 6 hours) is far below
//     GitHub's 60-requests-per-hour limit for anonymous calls.
//   - it only TELLS the user; it never downloads or runs anything. A running .exe can't replace itself,
//     and an app that silently downloads files is exactly what antivirus tools hate.
//   - any failure (offline, GitHub down, odd reply) is swallowed: no update hint is better than a crash.
// HOW to reuse: new UpdateCheck("owner/repo", currentVersion).Start(); then in your loop call
//   Tick(seconds) and read IsNewer / LatestTag / ReleasesPage. ParseTag is pure, so it's unit-tested.
// Targets C# 5 (Windows PowerShell 5.1 Add-Type and the .NET Framework csc.exe).

using System;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace Sharko
{
    public class UpdateCheck
    {
        public readonly string Repo;              // "owner/name"
        public readonly Version Current;
        public double IntervalSeconds = 6 * 3600; // re-check while the app keeps running for days

        volatile bool done;
        volatile bool running;
        volatile string latestTag;
        double lastStart = double.NegativeInfinity;

        public UpdateCheck(string repo, Version current)
        {
            Repo = repo;
            Current = current;
        }

        public bool IsDone { get { return done; } }
        public string LatestTag { get { return latestTag; } }

        // True once GitHub reported a release newer than the running version.
        public bool IsNewer
        {
            get
            {
                Version v = ParseTag(latestTag);
                return v != null && Current != null && v > Current;
            }
        }

        // The page friends download from. Built from our own repo name, never from the network reply.
        public string ReleasesPage { get { return "https://github.com/" + Repo + "/releases/latest"; } }

        // Call every frame with a clock in seconds; starts a check now and then every IntervalSeconds.
        public void Tick(double now)
        {
            if (running || now - lastStart < IntervalSeconds) return;
            lastStart = now;
            Start();
        }

        public void Start()
        {
            if (running) return;
            running = true;
            Thread t = new Thread(Run);
            t.IsBackground = true;   // never keeps the app alive on quit
            t.Start();
        }

        void Run()
        {
            try
            {
                // Older .NET Framework defaults can't talk to GitHub (TLS 1.2 only), so switch it on.
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // 3072 = Tls12
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases/latest");
                req.UserAgent = "SharkoIdleBuddy-update-check";   // GitHub rejects requests without one
                req.Accept = "application/vnd.github+json";
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                using (WebResponse resp = req.GetResponse())
                using (StreamReader r = new StreamReader(resp.GetResponseStream()))
                {
                    string json = r.ReadToEnd();
                    Match m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]{1,40})\"");
                    if (m.Success) latestTag = m.Groups[1].Value;
                }
            }
            catch (Exception) { }   // offline / rate-limited / no releases yet: just stay quiet
            finally { done = true; running = false; }
        }

        // "v1.2.0" / "1.2" / "V2.0.1-beta" -> Version (missing parts = 0). Anything else -> null.
        public static Version ParseTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            Match m = Regex.Match(tag.Trim(), @"^[vV]?(\d{1,5})(?:\.(\d{1,5}))?(?:\.(\d{1,5}))?");
            if (!m.Success) return null;
            int major = int.Parse(m.Groups[1].Value);
            int minor = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
            int build = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
            return new Version(major, minor, build);
        }
    }
}

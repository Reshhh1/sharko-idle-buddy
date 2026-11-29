// Program - the entry point used when Sharko is compiled into a real .exe (tools/build-exe.ps1).
//
// WHAT it does: starts a WPF Application and shows the BuddyWindow, exactly like sharko.ps1 does.
// WHY a separate file: sharko.ps1 (Add-Type) doesn't need a Main, but an .exe does. Add-Type compiles
//   this file too and simply never calls Main, so both ways of starting Sharko keep working.
// WHY the crash handler: friends running the .exe have no console, so an error would just make Sharko
//   vanish. Instead we write the error to %TEMP%\sharko-crash.log and show a small message box,
//   so they can send you the log.
// HOW to reuse: copy this file into any WPF-in-one-window project and swap BuddyWindow for your window.
// Targets C# 5 (Windows PowerShell 5.1 Add-Type and the .NET Framework csc.exe).

using System;
using System.IO;
using System.Reflection;
using System.Windows;

[assembly: AssemblyTitle("Sharko Idle Buddy")]
[assembly: AssemblyProduct("Sharko Idle Buddy")]
[assembly: AssemblyDescription("A genius desktop buddy that lives on your taskbar.")]
// Bump these for every release: Sharko compares this version with the newest GitHub release tag.
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace Sharko
{
    public static class Program
    {
        [STAThread]   // WPF needs a single-threaded apartment (same reason run.cmd passes -STA)
        public static void Main()
        {
            Application app = new Application();
            app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                string log = Path.Combine(Path.GetTempPath(), "sharko-crash.log");
                try { File.AppendAllText(log, DateTime.Now + Environment.NewLine + e.Exception + Environment.NewLine + Environment.NewLine); }
                catch (IOException) { }
                MessageBox.Show("Sharko tripped over something and has to go.\n\nDetails were saved to:\n" + log,
                    "Sharko Idle Buddy", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
                app.Shutdown();
            };
            BuddyWindow win = new BuddyWindow();
            win.Show();
            app.Run();
        }
    }
}

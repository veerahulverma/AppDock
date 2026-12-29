using System;
using System.Linq;
using System.Threading;
using System.Windows;

namespace AppDock
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            var export = args.FirstOrDefault(a => a.StartsWith("--export-logo="));
            if (export != null)
            {
                var dir = export.Substring(14);
                foreach (var size in new[] { 16, 24, 32, 48, 64, 256 }) Logo.SavePng(System.IO.Path.Combine(dir, size + ".png"), size);
                return;
            }

            var mutex = new Mutex(false, "AppDock.SingleInstance");
            bool owned;
            try { owned = mutex.WaitOne(args.Contains("--restart") ? 15000 : 0); }
            catch (AbandonedMutexException) { owned = true; }

            if (!owned)
            {
                if (SingleInstance.ShowRunning()) return;
                MessageBox.Show("AppDock is already running. Look for its icon in the system tray.", "AppDock");
                return;
            }

            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (o, e) =>
                {
                    MessageBox.Show("Something went wrong:\n\n" + e.Exception.Message, "AppDock");
                    e.Handled = true;
                };

                var settings = AppSettings.Load();
                var win = new MainWindow(settings);
                using (SingleInstance.Listen(() => app.Dispatcher.BeginInvoke(new Action(win.ShowFromTray))))
                    app.Run(win);
            }
            finally
            {
                try { mutex.ReleaseMutex(); } catch { }
                GC.KeepAlive(mutex);
            }
        }
    }
}

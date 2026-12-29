using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AppDock
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }

        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        public static void Flash(Window w)
        {
            try
            {
                var info = new FLASHWINFO
                {
                    cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(),
                    hwnd = new WindowInteropHelper(w).Handle,
                    dwFlags = 3 | 12, // FLASHW_ALL | FLASHW_TIMERNOFG
                    uCount = 5,
                    dwTimeout = 0
                };
                FlashWindowEx(ref info);
            }
            catch { }
        }

        public static TimeSpan IdleTime()
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.dwTime));
        }
    }

    /// <summary>Lets a second start of AppDock bring the window of the running one to the front.</summary>
    static class SingleInstance
    {
        const string EventName = "AppDock.ShowWindow";
        const int AnyProcess = -1;

        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);

        /// <summary>Asks the running AppDock to show its window. False if it can't be reached.</summary>
        public static bool ShowRunning()
        {
            try
            {
                using var signal = EventWaitHandle.OpenExisting(EventName);
                AllowSetForegroundWindow(AnyProcess); // Windows lets only the program just started pass on the front place
                return signal.Set();
            }
            catch { return false; }
        }

        /// <summary>Calls show() every time another AppDock is started, until the result is disposed.</summary>
        public static IDisposable Listen(Action show)
        {
            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            ThreadPool.RegisterWaitForSingleObject(signal, (o, timedOut) => show(), null, Timeout.Infinite, false);
            return signal;
        }
    }

    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static void Set(bool on)
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true)
                                ?? Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
                if (on) key.SetValue("AppDock", $"\"{Environment.ProcessPath}\"");
                else key.DeleteValue("AppDock", false);
            }
            catch { }
        }
    }

    static class Pin
    {
        public static string NewSalt() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

        public static string Hash(string pin, string salt)
        {
            var bytes = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pin ?? ""), Convert.FromBase64String(salt), 100_000, HashAlgorithmName.SHA256, 32);
            return Convert.ToHexString(bytes);
        }

        public static bool Verify(string pin, string salt, string hash)
        {
            if (string.IsNullOrEmpty(salt) || string.IsNullOrEmpty(hash)) return false;
            try { return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(Hash(pin, salt)), Convert.FromHexString(hash)); }
            catch { return false; }
        }
    }

    /// <summary>App logos, fetched once from Google's public icon service and cached on disk.</summary>
    static class Icons
    {
        static readonly Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>();
        static readonly Dictionary<string, List<Action<ImageSource>>> pending = new Dictionary<string, List<Action<ImageSource>>>();
        static readonly HashSet<string> failed = new HashSet<string>();
        static readonly System.Net.Http.HttpClient http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        static string Dir => Path.Combine(AppSettings.Folder, "icons");

        public static string Host(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host.ToLowerInvariant() : "";

        /// <summary>Calls ready(image) now if the logo is known, or later once it has downloaded. Never calls it if there's no logo.</summary>
        public static void Request(string url, Action<ImageSource> ready)
        {
            var host = Host(url);
            if (host == "" || failed.Contains(host)) return;
            if (cache.TryGetValue(host, out var img)) { ready(img); return; }
            var file = Path.Combine(Dir, host + ".png");
            if (File.Exists(file))
            {
                try { cache[host] = img = LoadFile(file); ready(img); return; } catch { }
            }
            if (pending.TryGetValue(host, out var list)) { list.Add(ready); return; }
            pending[host] = new List<Action<ImageSource>> { ready };
            _ = Fetch(host, file);
        }

        static IEnumerable<string> Candidates(string host)
        {
            yield return host;
            var parts = host.Split('.');
            for (int i = 1; parts.Length - i >= 2; i++) yield return string.Join(".", parts, i, parts.Length - i);
        }

        static async System.Threading.Tasks.Task Fetch(string host, string file)
        {
            byte[] data = null;
            foreach (var h in Candidates(host))
            {
                try
                {
                    using var r = await http.GetAsync($"https://www.google.com/s2/favicons?domain={Uri.EscapeDataString(h)}&sz=128");
                    if (r.IsSuccessStatusCode) { data = await r.Content.ReadAsByteArrayAsync(); break; }
                }
                catch { }
            }
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                pending.Remove(host, out var callbacks);
                if (data == null || data.Length == 0) { failed.Add(host); return; }
                try
                {
                    Directory.CreateDirectory(Dir);
                    File.WriteAllBytes(file, data);
                    var img = LoadFile(file);
                    cache[host] = img;
                    foreach (var cb in callbacks ?? new List<Action<ImageSource>>()) { try { cb(img); } catch { } }
                }
                catch { failed.Add(host); }
            });
        }

        public static BitmapImage LoadFile(string f)
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            b.UriSource = new Uri(f);
            b.EndInit();
            b.Freeze();
            return b;
        }

        public static void SavePng(BitmapSource bmp, string file)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using var fs = File.Create(file);
                enc.Save(fs);
            }
            catch { }
        }
    }

    /// <summary>Your profile picture: a file you chose, or your GitHub picture (cached on disk).</summary>
    static class Avatars
    {
        static readonly Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>();

        public static void Reset() => cache.Clear();

        public static ImageSource Get(Profile p)
        {
            if (p == null) return null;
            try
            {
                if (!string.IsNullOrWhiteSpace(p.AvatarPath) && File.Exists(p.AvatarPath))
                {
                    if (!cache.TryGetValue(p.AvatarPath, out var s)) cache[p.AvatarPath] = s = Icons.LoadFile(p.AvatarPath);
                    return s;
                }
                var user = Ui.GitHubUser(p.GitHub);
                if (!p.UseGitHubAvatar || user == "") return null;
                var key = "gh:" + user.ToLowerInvariant();
                if (cache.TryGetValue(key, out var c)) return c;
                var file = Path.Combine(AppSettings.Folder, "avatars", "github-" + user.ToLowerInvariant() + ".png");
                if (File.Exists(file)) return cache[key] = Icons.LoadFile(file);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri($"https://github.com/{Uri.EscapeDataString(user)}.png?size=256");
                bmp.DecodePixelWidth = 256;
                bmp.EndInit();
                bmp.DownloadCompleted += (o, e) => Icons.SavePng(bmp, file);
                bmp.DownloadFailed += (o, e) => cache.Remove(key);
                return cache[key] = bmp;
            }
            catch { return null; }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AppDock
{
    /// <summary>One app (web service) in the sidebar, with its own look and notification rules.</summary>
    public class ServiceConfig
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public string Url { get; set; } = "https://";
        public string Color { get; set; } = "#6366F1";
        public string CatalogId { get; set; } = "";
        public bool UseFavicon { get; set; } = true;
        public bool ShowBadge { get; set; } = true;
        public bool Enabled { get; set; } = true;

        // Notifications
        public bool NotificationsEnabled { get; set; } = true;
        public bool Muted { get; set; } = false;
        public bool ShowPreview { get; set; } = true;
        public string SoundPath { get; set; } = "";
        public string PopupColor { get; set; } = "";      // "" = follow theme
        public string PopupTextColor { get; set; } = "";  // "" = automatic
        public int PopupSeconds { get; set; } = 6;
        public string QuietFrom { get; set; } = "";
        public string QuietTo { get; set; } = "";

        // Advanced
        public string UserAgent { get; set; } = "";       // "" = Edge, "chrome" = Chrome, otherwise custom
        public double Zoom { get; set; } = 1.0;
        public bool AudioMuted { get; set; } = false;
        public string CustomCss { get; set; } = "";
    }

    /// <summary>Developer details shown on the About page (not user-editable).</summary>
    public class Profile
    {
        public string Name { get; set; } = "Rahul Verma";
        public string Email { get; set; } = "veehosty@gmail.com";
        public string GitHub { get; set; } = "veerahulverma";
        public string Website { get; set; } = "https://veehosty.com";
        public string Company { get; set; } = "VeeHosty";
        public string Location { get; set; } = "India";
        public string AvatarPath { get; set; } = "";
        public bool UseGitHubAvatar { get; set; } = true;
    }

    /// <summary>All settings, stored locally in %APPDATA%\AppDock\settings.json. No account needed.</summary>
    public class AppSettings
    {
        public List<ServiceConfig> Services { get; set; } = new List<ServiceConfig>();
        public List<ExtensionConfig> Extensions { get; set; } = new List<ExtensionConfig>();

        // General
        public bool StartWithWindows { get; set; } = false;
        public bool StartMinimized { get; set; } = false;
        public bool CloseToTray { get; set; } = true;
        public bool RememberLastApp { get; set; } = true;
        public string LastAppId { get; set; } = "";
        public bool LinksInApp { get; set; } = false;
        public bool HardwareAcceleration { get; set; } = true;

        // Appearance
        public string Theme { get; set; } = "Dark";
        public string Accent { get; set; } = "#6366F1";
        public string SidebarSize { get; set; } = "Normal";
        public bool ShowNames { get; set; } = false;
        public bool ShowBadges { get; set; } = true;
        public bool ShowTotalUnread { get; set; } = true;
        public bool FetchIcons { get; set; } = true;

        // Notifications
        public bool DoNotDisturb { get; set; } = false;
        public bool GlobalQuietEnabled { get; set; } = false;
        public string GlobalQuietFrom { get; set; } = "22:00";
        public string GlobalQuietTo { get; set; } = "07:00";
        public string PopupPosition { get; set; } = "BottomRight";
        public int MaxPopups { get; set; } = 3;
        public int Volume { get; set; } = 100;
        public bool FlashTaskbar { get; set; } = true;
        public bool NotifyWhenFocused { get; set; } = true;

        // Privacy & security
        public bool LockEnabled { get; set; } = false;
        public string PinHash { get; set; } = "";
        public string PinSalt { get; set; } = "";
        public bool LockOnStartup { get; set; } = true;
        public int AutoLockMinutes { get; set; } = 0;
        public string TrackingPrevention { get; set; } = "Balanced";

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppDock");

        public static string FilePath => Path.Combine(Folder, "settings.json");

        /// <summary>The settings as they were before the last save. Used when settings.json can't be read.</summary>
        public static string BackupPath => Path.Combine(Folder, "settings.backup.json");

        public static AppSettings Load()
        {
            if (File.Exists(FilePath))
            {
                var s = Read(FilePath);
                if (s != null) return s;

                // Keep the damaged file for a look, and out of the way so that Save() can't copy it over the backup.
                try { File.Move(FilePath, Path.Combine(Folder, "settings.damaged.json"), true); } catch { }
                s = Read(BackupPath);
                if (s != null)
                {
                    s.Save();
                    return s;
                }
            }

            var d = new AppSettings();
            d.Services.Add(new ServiceConfig { Name = "WhatsApp", Url = "https://web.whatsapp.com", Color = "#25D366", CatalogId = "whatsapp" });
            d.Services.Add(new ServiceConfig { Name = "Telegram", Url = "https://web.telegram.org/a/", Color = "#229ED9", CatalogId = "telegram" });
            d.Services.Add(new ServiceConfig { Name = "Gmail", Url = "https://mail.google.com", Color = "#EA4335", CatalogId = "gmail", UserAgent = "chrome" });
            return d;
        }

        /// <summary>The settings in a file, or null if it is missing or damaged.</summary>
        static AppSettings Read(string path)
        {
            try
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path));
                if (s == null) return null;
                s.Extensions ??= new List<ExtensionConfig>();
                s.Services ??= new List<ServiceConfig>();
                return s;
            }
            catch { return null; }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var tmp = FilePath + ".tmp";
                using (var f = File.Create(tmp))
                {
                    JsonSerializer.Serialize(f, this, new JsonSerializerOptions { WriteIndented = true });
                    f.Flush(true); // on the disk before it replaces the old file, so a power cut can't leave it empty
                }
                if (File.Exists(FilePath)) File.Copy(FilePath, BackupPath, true);
                File.Move(tmp, FilePath, true);
            }
            catch { }
        }

        public static T Clone<T>(T x) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(x));

        public static void CopyInto<T>(T from, T to)
        {
            foreach (var p in typeof(T).GetProperties())
                if (p.CanRead && p.CanWrite) p.SetValue(to, p.GetValue(from));
        }
    }
}

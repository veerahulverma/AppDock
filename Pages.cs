using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;

namespace AppDock
{
    partial class MainWindow
    {
        const string Version = "2.2.1";
        ScrollViewer settingsScroll;

        static readonly (string Key, string Glyph, string Sub)[] Sections =
        {
            ("General", "\uE80F", "Startup, links, performance and backups."),
            ("Appearance", "\uE790", "Theme, colors and how the sidebar looks."),
            ("Notifications", "\uEA8F", "When and how AppDock tells you about new messages."),
            ("Extensions", "\uEA86", "Chrome extensions like Grammarly, in all your apps."),
            ("Privacy & security", "\uE72E", "PIN lock, tracking protection and your data."),
            ("About", "\uE946", "Version, credits and keyboard shortcuts."),
        };

        static readonly string[] AccentColors = { "#6366F1", "#3B82F6", "#0EA5E9", "#14B8A6", "#22C55E", "#EAB308", "#F97316", "#EF4444", "#EC4899", "#8B5CF6" };
        static readonly string[] AppColors = { "#25D366", "#229ED9", "#0084FF", "#5865F2", "#EA4335", "#0A66C2", "#E1306C", "#FF4500", "#111827", "#6366F1", "#F59E0B", "#14B8A6" };
        static readonly string[] PopupColors = { "#111827", "#0F172A", "#1E3A8A", "#14532D", "#7F1D1D", "#581C87", "#FFFFFF", "#F3F4F6", "#FEF3C7", "#DCFCE7" };

        static StackPanel PageBody(string title, string sub)
        {
            var sp = new StackPanel { Margin = new Thickness(40, 30, 40, 40), MaxWidth = 900 };
            sp.Children.Add(Ui.Text(title, 26, "Text", FontWeights.SemiBold));
            if (sub != null)
            {
                var s = Ui.Text(sub, 13.5, "SubText", wrap: true);
                s.Margin = new Thickness(0, 6, 0, 22);
                sp.Children.Add(s);
            }
            return sp;
        }

        static ScrollViewer Scroll(UIElement content)
        {
            var sv = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            // Text boxes ask to be scrolled into view when they load; only honor that while you're typing in them.
            sv.AddHandler(FrameworkElement.RequestBringIntoViewEvent, new RequestBringIntoViewEventHandler((o, e) =>
            {
                if (e.TargetObject is TextBoxBase tb && !tb.IsKeyboardFocusWithin) e.Handled = true;
            }), true);
            return sv;
        }

        static TextBlock Note(string text)
        {
            var t = Ui.Text(text, 12, "SubText", wrap: true);
            t.Margin = new Thickness(0, 6, 0, 8);
            return t;
        }

        // ===================== app gallery =====================

        FrameworkElement BuildCatalogPage()
        {
            var sp = new StackPanel { Margin = new Thickness(40, 30, 40, 40) };
            sp.Children.Add(Ui.Text("Add an app", 26, "Text", FontWeights.SemiBold));
            var sub = Ui.Text($"Pick from {Catalog.Apps.Length} popular apps or add any website. No limits – add as many as you like, even the same app twice for a second account.", 13.5, "SubText", wrap: true);
            sub.Margin = new Thickness(0, 6, 0, 20);
            sub.MaxWidth = 760;
            sub.HorizontalAlignment = HorizontalAlignment.Left;
            sp.Children.Add(sub);

            var box = Ui.Input("", 460);
            sp.Children.Add(Ui.Search(box, "Search apps, like WhatsApp, Gmail or Slack…"));

            string category = "All";
            var list = new List<(Border card, CatalogApp app)>();
            TextBlock none = null;
            var labels = new[] { "All" }.Concat(Catalog.Categories).ToArray();
            var chips = Ui.Seg(labels, labels, "All", v => { category = v; Filter(); });
            chips.Margin = new Thickness(0, 16, 0, 16);
            sp.Children.Add(chips);

            var cards = new WrapPanel();
            cards.Children.Add(CustomCard());
            foreach (var app in Catalog.Apps)
            {
                var card = CatalogCard(app);
                list.Add((card, app));
                cards.Children.Add(card);
            }
            sp.Children.Add(cards);

            none = Ui.Text("No apps match. You can still add it as a custom website (first card).", 13.5, "SubText");
            none.Visibility = Visibility.Collapsed;
            none.Margin = new Thickness(0, 4, 0, 16);
            sp.Children.Add(none);

            var noteCard = Ui.Card(sp, "Not available as web apps",
                "Signal, Viber, LINE, iMessage, KakaoTalk and Skype (retired by Microsoft in 2025) have no web version, so no app like this can show them. Use their own Windows apps for those.");
            ((FrameworkElement)noteCard.Parent).MaxWidth = 760;
            ((FrameworkElement)noteCard.Parent).HorizontalAlignment = HorizontalAlignment.Left;
            ((FrameworkElement)noteCard.Parent).Margin = new Thickness(0, 14, 0, 0);

            void Filter()
            {
                var q = box.Text.Trim();
                int shown = 0;
                foreach (var (card, app) in list)
                {
                    bool ok = (category == "All" || app.Category == category) &&
                              (q == "" || app.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || app.Category.Contains(q, StringComparison.OrdinalIgnoreCase));
                    card.Visibility = ok ? Visibility.Visible : Visibility.Collapsed;
                    if (ok) shown++;
                }
                if (none != null) none.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            box.TextChanged += (o, e) => Filter();

            var scroll = Scroll(sp);
            scroll.Loaded += (o, e) => box.Focus();
            return scroll;
        }

        Border CardShell()
        {
            var card = new Border
            {
                Width = 168, Height = 140, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 14, 14), Cursor = Cursors.Hand, Padding = new Thickness(12)
            };
            card.SetResourceReference(Border.BackgroundProperty, "Surface");
            card.SetResourceReference(Border.BorderBrushProperty, "Line");
            card.MouseEnter += (o, e) => card.SetResourceReference(Border.BorderBrushProperty, "Accent");
            card.MouseLeave += (o, e) => card.SetResourceReference(Border.BorderBrushProperty, "Line");
            return card;
        }

        Border CatalogCard(CatalogApp app)
        {
            var card = CardShell();
            card.ToolTip = app.Url;
            var g = new Grid();
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var tile = Ui.IconTile(app.Url, app.Name, app.Color, 48, settings.FetchIcons);
            tile.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(tile);
            var n = Ui.Text(app.Name, 13.5, "Text", FontWeights.SemiBold);
            n.HorizontalAlignment = HorizontalAlignment.Center;
            n.Margin = new Thickness(0, 10, 0, 0);
            sp.Children.Add(n);
            var c = Ui.Text(app.Note ?? app.Category, 11.5, "SubText");
            c.HorizontalAlignment = HorizontalAlignment.Center;
            c.Margin = new Thickness(0, 2, 0, 0);
            sp.Children.Add(c);
            g.Children.Add(sp);

            int count = views.Count(v => v.Config.CatalogId == app.Id);
            if (count > 0)
            {
                var tag = Ui.Chip(count > 1 ? $"Added ×{count}" : "Added");
                tag.HorizontalAlignment = HorizontalAlignment.Right;
                tag.VerticalAlignment = VerticalAlignment.Top;
                tag.Margin = new Thickness(0, -4, -4, 0);
                g.Children.Add(tag);
            }
            card.Child = g;
            card.MouseLeftButtonUp += (o, e) => AddFromCatalog(app);
            return card;
        }

        Border CustomCard()
        {
            var card = CardShell();
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var tile = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(13), Child = Ui.Glyph("\uE710", 20, "Accent"), HorizontalAlignment = HorizontalAlignment.Center };
            tile.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            sp.Children.Add(tile);
            var n = Ui.Text("Custom website", 13.5, "Text", FontWeights.SemiBold);
            n.HorizontalAlignment = HorizontalAlignment.Center;
            n.Margin = new Thickness(0, 10, 0, 0);
            sp.Children.Add(n);
            var c = Ui.Text("Any web address", 11.5, "SubText");
            c.HorizontalAlignment = HorizontalAlignment.Center;
            c.Margin = new Thickness(0, 2, 0, 0);
            sp.Children.Add(c);
            card.Child = sp;
            card.MouseLeftButtonUp += (o, e) =>
                ShowPage("Add a custom app", "\uE710", Scroll(BuildAppEditor(new ServiceConfig(), true, ShowCatalog)));
            return card;
        }

        void AddFromCatalog(CatalogApp app)
        {
            var name = app.Name;
            int n = 2;
            while (settings.Services.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) name = $"{app.Name} {n++}";
            name = Dialog.Prompt(this, $"Add {app.Name}", "Give it a name. Tip: add the same app twice with names like \"WhatsApp – Work\" for a second account.", name, "Add app");
            if (string.IsNullOrWhiteSpace(name)) return;
            AddService(new ServiceConfig { Name = name, Url = app.Url, Color = app.Color, UserAgent = app.UserAgent, CatalogId = app.Id });
        }

        // ===================== settings =====================

        FrameworkElement BuildSettingsPage(string section, ServiceView edit)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            g.ColumnDefinitions.Add(new ColumnDefinition());

            var nav = new Border { BorderThickness = new Thickness(0, 0, 1, 0) };
            nav.SetResourceReference(Border.BackgroundProperty, "Surface");
            nav.SetResourceReference(Border.BorderBrushProperty, "Line");
            var dock = new DockPanel();

            var head = Ui.Text("Settings", 20, "Text", FontWeights.SemiBold);
            head.Margin = new Thickness(26, 24, 0, 16);
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            var list = new StackPanel { Margin = new Thickness(12, 0, 12, 0) };
            dock.Children.Add(list);
            nav.Child = dock;
            g.Children.Add(nav);

            settingsScroll = Scroll(null);
            Grid.SetColumn(settingsScroll, 1);
            g.Children.Add(settingsScroll);

            var group = Guid.NewGuid().ToString("N");
            foreach (var (key, glyph, _) in Sections)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                var gl = Ui.Glyph(glyph, 15);
                gl.Width = 18;
                gl.Margin = new Thickness(0, 0, 12, 0);
                sp.Children.Add(gl);
                sp.Children.Add(new TextBlock { Text = key, VerticalAlignment = VerticalAlignment.Center });
                var rb = new RadioButton { Content = sp, Style = Ui.St("Nav"), GroupName = group, IsChecked = key == section };
                var k = key;
                rb.Checked += (o, e) => { settingsScroll.Content = BuildSection(k); settingsScroll.ScrollToTop(); };
                list.Children.Add(rb);
            }

            settingsScroll.Content = BuildSection(Sections.Any(x => x.Key == section) ? section : "General");
            settingsScroll.Loaded += (o, e) => settingsScroll.ScrollToTop();
            return g;
        }

        void ShowSection(string key)
        {
            if (key == "Apps") { ShowApps(); return; }
            if (settingsScroll != null && pageOpen && pageTitle == "Settings") settingsScroll.Content = BuildSection(key);
            else ShowSettings(key);
        }

        ScrollViewer appsScroll;

        void ShowApps()
        {
            var p = PageBody("My apps", "Every app you added. Each one has its own login, look and notifications.");
            AppsSection(p);
            appsScroll = Scroll(p);
            ShowPage("My apps", "\uE71D", appsScroll);
        }

        void ShowAppEditor(ServiceView v)
        {
            var sc = Scroll(BuildAppEditor(v.Config, false, ShowApps));
            appsScroll = sc;
            sc.Loaded += (o, e) => Dispatcher.BeginInvoke(new Action(() => sc.ScrollToTop()), System.Windows.Threading.DispatcherPriority.ContextIdle);
            ShowPage("My apps", "\uE71D", sc);
        }

        string currentSection = "General";

        FrameworkElement BuildSection(string key)
        {
            currentSection = key;
            var info = Sections.FirstOrDefault(s => s.Key == key);
            var p = PageBody(key, info.Sub);
            switch (key)
            {
                case "General": GeneralSection(p); break;
                case "Appearance": AppearanceSection(p); break;
                case "Notifications": NotificationsSection(p); break;
                case "Apps": AppsSection(p); break;
                case "Extensions": ExtensionsSection(p); break;
                case "Privacy & security": PrivacySection(p); break;
                case "About": AboutSection(p); break;
            }
            return p;
        }

        void Save() => settings.Save();

        // ---------- General ----------

        void GeneralSection(StackPanel p)
        {
            var c = Ui.Card(p, "Startup");
            Ui.Row(c, "Start with Windows", "Open AppDock automatically when you sign in.",
                Ui.Toggle(settings.StartWithWindows, v => { settings.StartWithWindows = v; Startup.Set(v); Save(); }));
            Ui.Row(c, "Start hidden in the tray", "AppDock starts quietly in the system tray and keeps your notifications coming.",
                Ui.Toggle(settings.StartMinimized, v => { settings.StartMinimized = v; Save(); }));
            Ui.Row(c, "Keep running when closed", "Closing the window hides AppDock in the tray instead of quitting.",
                Ui.Toggle(settings.CloseToTray, v => { settings.CloseToTray = v; Save(); }));
            Ui.Row(c, "Reopen the last app", "Start on the app you used last, instead of the first one.",
                Ui.Toggle(settings.RememberLastApp, v => { settings.RememberLastApp = v; Save(); }));

            c = Ui.Card(p, "Links");
            Ui.RowStacked(c, "Open links from apps in", "Sign-in pages always open inside AppDock, so you stay logged in.",
                Ui.Seg(new[] { "Your default browser", "An AppDock window" }, new[] { "browser", "app" }, settings.LinksInApp ? "app" : "browser",
                    v => { settings.LinksInApp = v == "app"; Save(); }));

            c = Ui.Card(p, "Performance");
            Ui.Row(c, "Hardware acceleration", "Uses your graphics card to draw pages. Turn off if pages flicker or look blank. Applies after a restart.",
                Ui.Toggle(settings.HardwareAcceleration, v => { settings.HardwareAcceleration = v; Save(); }));
            int sleeping = views.Count(v => !v.Config.Enabled);
            Ui.Row(c, "Sleeping apps", sleeping == 0
                    ? "All apps are awake. Put apps you rarely use to sleep (right-click them) – they then use no memory."
                    : $"{sleeping} app(s) are asleep and use no memory. They don't send notifications until woken.",
                sleeping == 0 ? null : Ui.Btn("Wake all", () => { foreach (var v in views.Where(x => !x.Config.Enabled).ToList()) SetEnabled(v, true); ShowSection("General"); }));
            Ui.Row(c, "Restart AppDock", "Applies settings that need a restart.", Ui.Btn("Restart", Restart, glyph: "\uE72C"));

            c = Ui.Card(p, "Backup");
            Ui.Row(c, "Export settings", "Save your apps and all settings to a file. Logins aren't included.", Ui.Btn("Export…", ExportSettings, glyph: "\uE74E"));
            Ui.Row(c, "Import settings", "Replace your current apps and settings with a backup. AppDock restarts.", Ui.Btn("Import…", ImportSettings, glyph: "\uE8B5"));
            Ui.Row(c, "Data folder", AppSettings.Folder, Ui.Btn("Open", () => OpenFolder(AppSettings.Folder), glyph: "\uE838"));
        }

        void ExportSettings()
        {
            var d = new Microsoft.Win32.SaveFileDialog { FileName = "AppDock-settings.json", Filter = "AppDock settings (*.json)|*.json" };
            if (d.ShowDialog(this) != true) return;
            Save();
            try { File.Copy(AppSettings.FilePath, d.FileName, true); Dialog.Info(this, "Settings exported", d.FileName); }
            catch (Exception ex) { Dialog.Info(this, "Couldn't export", ex.Message); }
        }

        void ImportSettings()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "AppDock settings (*.json)|*.json|All files (*.*)|*.*" };
            if (d.ShowDialog(this) != true) return;
            try
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(d.FileName));
                if (s == null || s.Services == null) throw new Exception("This isn't an AppDock settings file.");
                if (!Dialog.Confirm(this, "Import these settings?", $"This replaces your current setup with {s.Services.Count} apps from the backup. AppDock will restart.", "Import and restart")) return;
                File.Copy(d.FileName, AppSettings.FilePath, true);
                quitting = true;
                try { Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart") { UseShellExecute = false }); } catch { }
                Close();
            }
            catch (Exception ex) { Dialog.Info(this, "Couldn't import", ex.Message); }
        }

        static void OpenFolder(string path)
        {
            try { Directory.CreateDirectory(path); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
        }

        // ---------- Appearance ----------

        void AppearanceSection(StackPanel p)
        {
            var c = Ui.Card(p, "Theme");
            Ui.Row(c, "Mode", "System follows your Windows setting. Apps with their own dark mode follow along automatically.",
                Ui.Seg(new[] { "Dark", "Light", "System" }, new[] { "Dark", "Light", "System" }, settings.Theme,
                    v => { settings.Theme = v; Save(); ThemeChanged(); }));
            Ui.RowStacked(c, "Accent color", "Used for buttons, switches, selection and the app icon.",
                Ui.Swatches(AccentColors, settings.Accent, v => { if (!Ui.IsColor(v)) return; settings.Accent = v; Save(); ApplyLook(); }));

            c = Ui.Card(p, "Sidebar");
            Ui.Row(c, "Icon size", null,
                Ui.Seg(new[] { "Compact", "Normal", "Large" }, new[] { "Compact", "Normal", "Large" }, settings.SidebarSize,
                    v => { settings.SidebarSize = v; Save(); RebuildSidebar(); }));
            Ui.Row(c, "Show app names", "Show each app's name under its icon.",
                Ui.Toggle(settings.ShowNames, v => { settings.ShowNames = v; Save(); RebuildSidebar(); }));
            Ui.Row(c, "Unread badges", "Red unread counts on app icons.",
                Ui.Toggle(settings.ShowBadges, v => { settings.ShowBadges = v; Save(); RebuildSidebar(); }));
            Ui.Row(c, "Total unread count", "Show the total on the taskbar icon, window title and tray.",
                Ui.Toggle(settings.ShowTotalUnread, v => { settings.ShowTotalUnread = v; Save(); UpdateTotal(); }));
            Ui.Row(c, "Real app icons", "Download each app's logo. Off shows colored letters instead.",
                Ui.Toggle(settings.FetchIcons, v => { settings.FetchIcons = v; Save(); RebuildSidebar(); UpdateHeader(); }));
        }

        // ---------- Notifications ----------

        void NotificationsSection(StackPanel p)
        {
            var c = Ui.Card(p, "General");
            Ui.Row(c, "Do not disturb", "Silence every app. Shortcut: Ctrl+Shift+D, or the moon button in the header.",
                Ui.Toggle(settings.DoNotDisturb, v => { settings.DoNotDisturb = v; trayDnd.Checked = v; Save(); UpdateHeader(); }));
            Ui.Row(c, "Notify while I'm using that app", "Off: no popup for an app that's open on screen in front of you.",
                Ui.Toggle(settings.NotifyWhenFocused, v => { settings.NotifyWhenFocused = v; Save(); }));
            Ui.Row(c, "Flash the taskbar", "Flash AppDock's taskbar button when a message arrives in the background.",
                Ui.Toggle(settings.FlashTaskbar, v => { settings.FlashTaskbar = v; Save(); }));

            c = Ui.Card(p, "Quiet hours for all apps", "No popups or sounds from any app between these times. Each app can also have its own quiet hours.");
            var from = Ui.Input(settings.GlobalQuietFrom, 80);
            var to = Ui.Input(settings.GlobalQuietTo, 80);
            void SaveQuiet()
            {
                if (TimeSpan.TryParse(from.Text.Trim(), out _)) settings.GlobalQuietFrom = from.Text.Trim();
                if (TimeSpan.TryParse(to.Text.Trim(), out _)) settings.GlobalQuietTo = to.Text.Trim();
                Save();
            }
            from.LostFocus += (o, e) => SaveQuiet();
            to.LostFocus += (o, e) => SaveQuiet();
            Ui.Row(c, "Use quiet hours", null, Ui.Toggle(settings.GlobalQuietEnabled, v => { settings.GlobalQuietEnabled = v; SaveQuiet(); }));
            Ui.Row(c, "From – to", "24-hour time, for example 22:00 to 07:00.", TimeRange(from, to));

            c = Ui.Card(p, "Popups");
            Ui.RowStacked(c, "Position on screen", null,
                Ui.Seg(new[] { "Top left", "Top right", "Bottom left", "Bottom right" }, new[] { "TopLeft", "TopRight", "BottomLeft", "BottomRight" },
                    settings.PopupPosition, v => { settings.PopupPosition = v; Save(); }));
            Ui.Row(c, "Most popups at once", "Older popups close when more arrive.",
                Ui.Seg(new[] { "1", "3", "5", "8" }, new[] { "1", "3", "5", "8" }, settings.MaxPopups.ToString(),
                    v => { settings.MaxPopups = int.Parse(v); Save(); }));
            Ui.Row(c, "Sound volume", "For custom sound files. The Windows sound uses your system volume.",
                Ui.Seg(new[] { "Off", "25%", "50%", "75%", "100%" }, new[] { "0", "25", "50", "75", "100" }, settings.Volume.ToString(),
                    v => { settings.Volume = int.Parse(v); Save(); }));
            Ui.Row(c, "Try it", "Shows a popup with your current settings.",
                Ui.Btn("Send a test notification", () =>
                    Toasts.Show(new ServiceConfig { Name = "AppDock", Color = settings.Accent, Url = "", UseFavicon = false },
                        "Test notification", "This is where your notifications will appear.", null), "PrimaryBtn", "\uEA8F"));

            Note("Each app has its own sound, popup colors, popup time, message preview and quiet hours: My apps (header) → Edit, or right-click the app in the sidebar.")
                .Also(p);
        }

        static StackPanel TimeRange(TextBox from, TextBox to)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(from);
            var dash = Ui.Text("to", 13, "SubText");
            dash.Margin = new Thickness(10, 0, 10, 0);
            dash.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(dash);
            sp.Children.Add(to);
            return sp;
        }

        // ---------- Apps ----------

        void AppsSection(StackPanel p)
        {
            var bar = Ui.Buttons(
                Ui.Btn("Add an app", ShowCatalog, "PrimaryBtn", "\uE710"),
                Ui.Btn("Custom website", () => ShowPage("Add a custom app", "\uE710", Scroll(BuildAppEditor(new ServiceConfig(), true, ShowApps))), glyph: "\uE774"),
                Ui.Btn("Clear cache", () => ClearCacheAll(), glyph: "\uE74D"));
            bar.Margin = new Thickness(0, 0, 0, 16);
            p.Children.Add(bar);

            var c = Ui.Card(p, $"{views.Count} apps", "Switch an app off to put it to sleep: it uses no memory and sends no notifications.");
            if (views.Count == 0) c.Children.Add(Note("No apps yet. Click \"Add an app\" to get started."));
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                var cfg = v.Config;
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var tile = Ui.IconTile(cfg.Url, cfg.Name, cfg.Color, 36, FetchIcon(cfg));
                if (!cfg.Enabled) tile.Opacity = 0.4;
                g.Children.Add(tile);

                var info = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(Ui.Text(cfg.Name, 14, "Text", FontWeights.SemiBold));
                var bits = new List<string> { Icons.Host(cfg.Url) };
                if (!cfg.Enabled) bits.Add("Sleeping");
                if (!cfg.NotificationsEnabled) bits.Add("Notifications off");
                else if (cfg.Muted) bits.Add("Sound muted");
                if (Ui.IsColor(cfg.PopupColor) || !string.IsNullOrEmpty(cfg.SoundPath)) bits.Add("Custom notifications");
                info.Children.Add(Ui.Text(string.Join("  ·  ", bits), 12, "SubText"));
                Grid.SetColumn(info, 1);
                g.Children.Add(info);

                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var toggle = Ui.Toggle(cfg.Enabled, on => { SetEnabled(v, on); ShowSection("Apps"); });
                toggle.ToolTip = cfg.Enabled ? "Awake – switch off to put to sleep" : "Asleep – switch on to wake up";
                toggle.Margin = new Thickness(0, 0, 10, 0);
                actions.Children.Add(toggle);
                var up = Ui.IconBtn("\uE70E", "Move up", () => { Move(v, -1); ShowSection("Apps"); }, 13);
                up.IsEnabled = i > 0;
                var down = Ui.IconBtn("\uE70D", "Move down", () => { Move(v, 1); ShowSection("Apps"); }, 13);
                down.IsEnabled = i < views.Count - 1;
                actions.Children.Add(Ui.IconBtn("\uE8AC", "Rename", () => { RenameService(v); ShowApps(); }, 13));
                actions.Children.Add(up);
                actions.Children.Add(down);
                actions.Children.Add(Ui.IconBtn("\uE70F", "Edit app and notifications", () => ShowAppEditor(v), 13));
                actions.Children.Add(Ui.IconBtn("\uE74D", "Remove", () => { if (ConfirmRemove(v)) ShowSection("Apps"); }, 13));
                Grid.SetColumn(actions, 2);
                g.Children.Add(actions);

                Ui.Row(c, null, null, null);
                ((Border)c.Children[^1]).Child = g;
            }
        }

        // ---------- App editor ----------

        FrameworkElement BuildAppEditor(ServiceConfig original, bool isNew, Action back)
        {
            var cfg = AppSettings.Clone(original);
            var v = views.FirstOrDefault(x => x.Config == original);
            var p = new StackPanel { Margin = new Thickness(40, 22, 40, 40), MaxWidth = 900 };

            var backBtn = Ui.Btn("Back", back, "Ghost", "\uE72B");
            backBtn.HorizontalAlignment = HorizontalAlignment.Left;
            backBtn.Margin = new Thickness(-8, 0, 0, 10);
            p.Children.Add(backBtn);

            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 22) };
            if (!isNew) head.Children.Add(Ui.IconTile(cfg.Url, cfg.Name, cfg.Color, 48, FetchIcon(cfg)));
            var ht = new StackPanel { Margin = new Thickness(isNew ? 0 : 16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            ht.Children.Add(Ui.Text(isNew ? "Add a custom app" : cfg.Name, 26, "Text", FontWeights.SemiBold));
            ht.Children.Add(Ui.Text(isNew ? "Any website can be an app – with its own login and notifications." : Icons.Host(cfg.Url), 13, "SubText"));
            head.Children.Add(ht);
            p.Children.Add(head);

            // App
            var c = Ui.Card(p, "App");
            var name = Ui.Input(cfg.Name, 380);
            name.TextChanged += (o, e) => cfg.Name = name.Text;
            Ui.RowStacked(c, "Name", null, name);
            var url = Ui.Input(cfg.Url, 520);
            url.TextChanged += (o, e) => cfg.Url = url.Text;
            Ui.RowStacked(c, "Web address", "For example https://web.whatsapp.com", url);
            Ui.RowStacked(c, "Color", "Used for the icon (when there's no logo), popups and highlights.",
                Ui.Swatches(AppColors, cfg.Color, x => { if (Ui.IsColor(x)) cfg.Color = x; }));
            Ui.Row(c, "Use the app's logo", "Off shows a colored letter.", Ui.Toggle(cfg.UseFavicon, x => cfg.UseFavicon = x));
            if (!isNew)
                Ui.Row(c, "Awake", "Off puts the app to sleep: no memory use, no notifications.", Ui.Toggle(cfg.Enabled, x => cfg.Enabled = x));

            // Notifications
            c = Ui.Card(p, "Notifications", "Your own notification style for this app only.");
            Ui.Row(c, "Show notifications", null, Ui.Toggle(cfg.NotificationsEnabled, x => cfg.NotificationsEnabled = x));
            Ui.Row(c, "Show sender and message", "Off shows only \"New message\" – more private.", Ui.Toggle(cfg.ShowPreview, x => cfg.ShowPreview = x));
            Ui.Row(c, "Unread count on the icon", null, Ui.Toggle(cfg.ShowBadge, x => cfg.ShowBadge = x));
            Ui.Row(c, "Play a sound", null, Ui.Toggle(!cfg.Muted, x => cfg.Muted = !x));

            var sound = Ui.Input(cfg.SoundPath, 330);
            sound.IsReadOnly = true;
            var soundRow = new StackPanel { Orientation = Orientation.Horizontal };
            soundRow.Children.Add(sound);
            var browse = Ui.Btn("Choose…", () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = "Sounds (*.wav;*.mp3;*.wma;*.m4a)|*.wav;*.mp3;*.wma;*.m4a|All files (*.*)|*.*", Title = "Choose a notification sound" };
                if (d.ShowDialog(this) == true) { sound.Text = d.FileName; cfg.SoundPath = d.FileName; }
            }, glyph: "\uE8E5");
            browse.Margin = new Thickness(8, 0, 0, 0);
            soundRow.Children.Add(browse);
            var play = Ui.IconBtn("\uE768", "Play", () => Toasts.PlaySound(cfg.SoundPath), 13);
            play.Margin = new Thickness(4, 0, 0, 0);
            soundRow.Children.Add(play);
            soundRow.Children.Add(Ui.IconBtn("\uE711", "Use the Windows sound", () => { sound.Text = ""; cfg.SoundPath = ""; }, 13));
            Ui.RowStacked(c, "Sound", "Your own .wav or .mp3 file. Empty uses the Windows notification sound.", soundRow);

            Ui.RowStacked(c, "Popup background", "\"A\" follows the light/dark theme.",
                Ui.Swatches(PopupColors, cfg.PopupColor, x => cfg.PopupColor = x, allowAuto: true));
            Ui.Row(c, "Popup text", null,
                Ui.Seg(new[] { "Auto", "White", "Black" }, new[] { "", "#FFFFFF", "#111111" }, cfg.PopupTextColor ?? "", x => cfg.PopupTextColor = x));
            Ui.Row(c, "Popup stays for", "Hovering a popup keeps it open.",
                Ui.Seg(new[] { "3 s", "6 s", "10 s", "20 s", "60 s" }, new[] { "3", "6", "10", "20", "60" }, cfg.PopupSeconds.ToString(), x => cfg.PopupSeconds = int.Parse(x)));

            var qf = Ui.Input(cfg.QuietFrom, 80);
            var qt = Ui.Input(cfg.QuietTo, 80);
            Ui.Row(c, "Quiet hours", "No popups from this app between these times. Leave empty for none.", TimeRange(qf, qt));
            Ui.Row(c, "Preview", "See this app's popup with the settings above.",
                Ui.Btn("Send a test notification", () =>
                {
                    var tmp = AppSettings.Clone(cfg);
                    if (string.IsNullOrWhiteSpace(tmp.Name)) tmp.Name = "New app";
                    Toasts.Show(tmp, "Alex", "Hey! Are we still on for tomorrow?", null);
                }, "Btn", "\uEA8F"));

            // Advanced
            c = Ui.Card(p, "Advanced");
            var uaMode = string.IsNullOrEmpty(cfg.UserAgent) ? "" : cfg.UserAgent == "chrome" ? "chrome" : "custom";
            var uaBox = Ui.Input(uaMode == "custom" ? cfg.UserAgent : "", 520);
            uaBox.Visibility = uaMode == "custom" ? Visibility.Visible : Visibility.Collapsed;
            uaBox.Margin = new Thickness(0, 4, 0, 0);
            var uaPanel = new StackPanel();
            uaPanel.Children.Add(Ui.Seg(new[] { "Edge (default)", "Chrome", "Custom" }, new[] { "", "chrome", "custom" }, uaMode, x =>
            {
                uaMode = x;
                uaBox.Visibility = x == "custom" ? Visibility.Visible : Visibility.Collapsed;
            }));
            uaPanel.Children.Add(uaBox);
            Ui.RowStacked(c, "Browser identity", "Choose Chrome if the app says your browser isn't supported, or Google sign-in fails.", uaPanel);
            Ui.Row(c, "Zoom", null,
                Ui.Seg(new[] { "75%", "90%", "100%", "110%", "125%", "150%" }, new[] { "0.75", "0.9", "1", "1.1", "1.25", "1.5" },
                    cfg.Zoom.ToString("0.##", CultureInfo.InvariantCulture), x => cfg.Zoom = double.Parse(x, CultureInfo.InvariantCulture)));
            Ui.Row(c, "Mute the app's own sounds", "Silences videos, calls and in-page sounds. AppDock popup sounds aren't affected.",
                Ui.Toggle(cfg.AudioMuted, x => cfg.AudioMuted = x));
            var css = Ui.Input(cfg.CustomCss, 520);
            css.AcceptsReturn = true;
            css.TextWrapping = TextWrapping.Wrap;
            css.Height = 110;
            css.VerticalContentAlignment = VerticalAlignment.Top;
            css.FontFamily = new FontFamily("Cascadia Mono, Consolas");
            css.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            Ui.RowStacked(c, "Custom CSS", "Restyle the page, for example hide a banner: .banner { display: none !important; }", css);

            // Footer
            var footer = new DockPanel { Margin = new Thickness(0, 6, 0, 0), LastChildFill = false };
            var save = Ui.Btn(isNew ? "Add app" : "Save changes", async () =>
            {
                cfg.Name = cfg.Name.Trim();
                cfg.QuietFrom = qf.Text.Trim();
                cfg.QuietTo = qt.Text.Trim();
                cfg.CustomCss = css.Text;
                cfg.UserAgent = uaMode == "custom" ? uaBox.Text.Trim() : uaMode;
                var u = (cfg.Url ?? "").Trim();
                if (!u.Contains("://")) u = "https://" + u;
                cfg.Url = u;

                if (cfg.Name == "") { Dialog.Info(this, "Name needed", "Please give this app a name."); return; }
                if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https") || uri.Host == "")
                { Dialog.Info(this, "Check the web address", "Please enter a web address, like https://web.whatsapp.com"); return; }
                if ((cfg.QuietFrom != "" || cfg.QuietTo != "") && (!TimeSpan.TryParse(cfg.QuietFrom, out _) || !TimeSpan.TryParse(cfg.QuietTo, out _)))
                { Dialog.Info(this, "Check quiet hours", "Use 24-hour times like 22:00 and 07:00, or leave both empty."); return; }

                if (isNew) { AddService(cfg); return; }

                string oldUrl = original.Url, oldUa = original.UserAgent, oldCss = original.CustomCss;
                AppSettings.CopyInto(cfg, original);
                Save();
                RebuildSidebar();
                if (v != null) await ApplyServiceChanges(v, oldUrl, oldUa, oldCss);
                back();
            }, "PrimaryBtn", "\uE73E");
            footer.Children.Add(save);
            var cancel = Ui.Btn("Cancel", back);
            cancel.Margin = new Thickness(8, 0, 0, 0);
            footer.Children.Add(cancel);

            if (!isNew && v != null)
            {
                var remove = Ui.Btn("Remove app", () => { if (ConfirmRemove(v)) back(); }, "DangerBtn", "\uE74D");
                DockPanel.SetDock(remove, Dock.Right);
                footer.Children.Add(remove);
                var signout = Ui.Btn("Sign out", async () =>
                {
                    if (!Dialog.Confirm(this, $"Sign out of {original.Name}?", "This deletes its login, cookies and saved data in AppDock. The app stays in your sidebar.", "Sign out", danger: true)) return;
                    var core = v.Web?.CoreWebView2;
                    if (core == null) { Dialog.Info(this, "App is asleep", "Wake the app up first, then sign out."); return; }
                    try { await core.Profile.ClearBrowsingDataAsync(); } catch { }
                    Navigate(v, original.Url);
                }, "Btn", "\uF3B1");
                DockPanel.SetDock(signout, Dock.Right);
                signout.Margin = new Thickness(0, 0, 8, 0);
                footer.Children.Add(signout);
            }
            p.Children.Add(footer);
            return p;
        }

        // ---------- Privacy & security ----------

        void PrivacySection(StackPanel p)
        {
            var c = Ui.Card(p, "App lock", "Hide all your apps behind a PIN when you step away.");
            CheckBox lockToggle = null;
            lockToggle = Ui.Toggle(settings.LockEnabled && HasPin, on =>
            {
                if (on && !HasPin)
                {
                    Dialog.Info(this, "Set a PIN first", "Type a PIN below and click Save PIN.");
                    lockToggle.IsChecked = false;
                    return;
                }
                settings.LockEnabled = on;
                Save();
            });
            Ui.Row(c, "Lock with a PIN", null, lockToggle);

            var pin1 = new PasswordBox { Style = Ui.St("Pw"), Width = 150 };
            var pin2 = new PasswordBox { Style = Ui.St("Pw"), Width = 150, Margin = new Thickness(8, 0, 8, 0) };
            var pinRow = new StackPanel { Orientation = Orientation.Horizontal };
            pinRow.Children.Add(pin1);
            pinRow.Children.Add(pin2);
            pinRow.Children.Add(Ui.Btn("Save PIN", () =>
            {
                var a = pin1.Password;
                if (a.Length < 4) { Dialog.Info(this, "PIN too short", "Use at least 4 characters."); return; }
                if (a != pin2.Password) { Dialog.Info(this, "PINs don't match", "Type the same PIN in both boxes."); return; }
                settings.PinSalt = Pin.NewSalt();
                settings.PinHash = Pin.Hash(a, settings.PinSalt);
                settings.LockEnabled = true;
                Save();
                Dialog.Info(this, "PIN saved", "App lock is on. Lock any time with Ctrl+L or the lock button in the header.");
                ShowSection("Privacy & security");
            }, "PrimaryBtn"));
            Ui.RowStacked(c, HasPin ? "Change PIN" : "Set a PIN", "Type it twice. At least 4 characters. If you forget it, delete the PinHash line in settings.json.", pinRow);
            Ui.Row(c, "Lock when AppDock starts", null, Ui.Toggle(settings.LockOnStartup, v => { settings.LockOnStartup = v; Save(); }));
            Ui.Row(c, "Lock automatically", "After this long without using the computer.",
                Ui.Seg(new[] { "Never", "5 min", "15 min", "30 min", "1 hour" }, new[] { "0", "5", "15", "30", "60" }, settings.AutoLockMinutes.ToString(),
                    v => { settings.AutoLockMinutes = int.Parse(v); Save(); }));
            var lockNow = Ui.Btn("Lock now", LockFromUser, glyph: "\uE72E");
            lockNow.IsEnabled = HasPin;
            Ui.Row(c, "Lock now", "Shortcut: Ctrl+L", lockNow);

            c = Ui.Card(p, "Tracking prevention", "Blocks trackers that follow you from site to site. Strict can break some sign-ins.");
            Ui.Row(c, "Level", null,
                Ui.Seg(new[] { "Off", "Basic", "Balanced", "Strict" }, new[] { "Off", "Basic", "Balanced", "Strict" }, settings.TrackingPrevention, async v =>
                {
                    settings.TrackingPrevention = v;
                    Save();
                    var level = TrackingLevel();
                    await ForEachLoaded(core => { core.Profile.PreferredTrackingPreventionLevel = level; return System.Threading.Tasks.Task.CompletedTask; });
                }));

            c = Ui.Card(p, "Your data");
            Ui.Row(c, "Clear cache", "Deletes cached files of every app to free space. Logins, cookies and chats are kept – you stay signed in.",
                Ui.Btn("Clear cache", () => ClearCacheAll(), glyph: "\uE74D"));
            Ui.Row(c, "Sign out of all apps", "Deletes every login, cookie and saved page data in AppDock. Your apps and settings stay.",
                Ui.Btn("Sign out everywhere", async () =>
                {
                    if (!Dialog.Confirm(this, "Sign out of all apps?", "You'll need to log in to each app again. Sleeping apps are signed out when you remove them.", "Sign out of all", danger: true)) return;
                    await ForEachLoaded(async core => { await core.Profile.ClearBrowsingDataAsync(); core.Reload(); });
                }, "DangerBtn", "\uF3B1"));

            c = Ui.Card(p, "Privacy");
            c.Children.Add(Note("No account, no sign-up and no tracking. AppDock doesn't collect or send any of your data. Everything is stored on this PC in " + AppSettings.Folder + "."));
            c.Children.Add(Note("App logos are downloaded once from Google's public icon service. Turn off \"Real app icons\" in Appearance to skip the logo downloads."));
        }

        /// <summary>The developer credited on the About page.</summary>
        static readonly Profile Developer = new Profile();

        StackPanel ProfileLinks(Profile pr)
        {
            var sp = new WrapPanel();
            void Link(string glyph, string text, string url, UIElement icon = null)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                var b = Ui.Btn(text, () => Ui.OpenExternal(url), "Btn", glyph);
                if (icon != null)
                {
                    var content = new StackPanel { Orientation = Orientation.Horizontal };
                    content.Children.Add(icon);
                    content.Children.Add(new TextBlock { Text = text, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                    b.Content = content;
                }
                b.Margin = new Thickness(0, 4, 8, 8);
                b.ToolTip = url;
                sp.Children.Add(b);
            }
            Link("\uE715", pr.Email, "mailto:" + pr.Email);
            var gh = Ui.GitHubUser(pr.GitHub);
            if (gh != "") Link(null, "github.com/" + gh, "https://github.com/" + gh, Ui.GitHubMark(14));
            if (!string.IsNullOrWhiteSpace(pr.Website))
            {
                var site = pr.Website.Contains("://") ? pr.Website : "https://" + pr.Website;
                Link("\uE774", Icons.Host(site), site);
            }
            var holder = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            holder.Children.Add(sp);
            return holder;
        }

        // ---------- About ----------

        void AboutSection(StackPanel p)
        {
            var c = Ui.Card(p);
            var hero = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 12) };
            hero.Children.Add(Logo.Create(76));
            var ht = new StackPanel { Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            ht.Children.Add(Ui.Text("AppDock", 26, "Text", FontWeights.Bold));
            ht.Children.Add(Ui.Text($"Version {Version}  ·  All your messaging, email and work apps in one window", 13, "SubText"));
            var chips = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            foreach (var t in new[] { "Free", "No account", "No tracking", "Unlimited apps", "Per-app notifications" }) chips.Children.Add(Ui.Chip(t));
            ht.Children.Add(chips);
            hero.Children.Add(ht);
            c.Children.Add(hero);

            var pr = Developer;
            c = Ui.Card(p, "Made by");
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 4) };
            row.Children.Add(Ui.Avatar(pr, 64));
            var who = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            who.Children.Add(Ui.Text(pr.Name, 18, "Text", FontWeights.SemiBold));
            who.Children.Add(Ui.Text(string.Join(" · ", new[] { pr.Company, pr.Location }.Where(x => !string.IsNullOrWhiteSpace(x))), 13, "SubText"));
            row.Children.Add(who);
            c.Children.Add(row);
            c.Children.Add(ProfileLinks(pr));

            c = Ui.Card(p, "At a glance");
            int total = views.Sum(x => x.Unread);
            var stats = new WrapPanel { Margin = new Thickness(0, 6, 0, 10) };
            foreach (var (num, label) in new[] { (views.Count.ToString(), "apps"), (views.Count(x => x.Config.Enabled).ToString(), "awake"), (views.Count(x => !x.Config.Enabled).ToString(), "sleeping"), (total.ToString(), "unread") })
            {
                var box = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 12, 18, 12), Margin = new Thickness(0, 0, 10, 0), MinWidth = 110 };
                box.SetResourceReference(Border.BackgroundProperty, "Surface2");
                var s = new StackPanel();
                s.Children.Add(Ui.Text(num, 22, "Text", FontWeights.SemiBold));
                s.Children.Add(Ui.Text(label, 12, "SubText"));
                box.Child = s;
                stats.Children.Add(box);
            }
            c.Children.Add(stats);

            c = Ui.Card(p, "Keyboard shortcuts");
            var keys = new[]
            {
                ("Ctrl + 1 … 9", "Switch to app 1–9"), ("Ctrl + Tab  /  Ctrl + Shift + Tab", "Next / previous app"),
                ("F5  or  Ctrl + R", "Reload the app"), ("Alt + Left  /  Alt + Right", "Back / forward"),
                ("Ctrl + N", "Add an app"), ("Ctrl + ,", "Settings"),
                ("Ctrl + L", "Lock AppDock"), ("Ctrl + Shift + D", "Do not disturb on / off"), ("Ctrl + Shift + T", "Dark / light mode"),
            };
            var grid = new Grid { Margin = new Thickness(0, 6, 0, 10) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < keys.Length; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var k = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 4), Margin = new Thickness(0, 4, 0, 4), HorizontalAlignment = HorizontalAlignment.Left, Child = Ui.Text(keys[i].Item1, 12, "Text", FontWeights.SemiBold) };
                k.SetResourceReference(Border.BackgroundProperty, "Surface2");
                Grid.SetRow(k, i);
                grid.Children.Add(k);
                var d = Ui.Text(keys[i].Item2, 13, "SubText");
                d.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(d, i);
                Grid.SetColumn(d, 1);
                grid.Children.Add(d);
            }
            c.Children.Add(grid);
        }

        // ===================== lock screen =====================

        FrameworkElement BuildLockPage()
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1), Padding = new Thickness(40, 36, 40, 36),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Width = 380
            };
            card.SetResourceReference(Border.BackgroundProperty, "Surface");
            card.SetResourceReference(Border.BorderBrushProperty, "Line");
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var logo = Logo.Create(72);
            logo.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(logo);
            var hi = Ui.Text("AppDock is locked", 20, "Text", FontWeights.SemiBold);
            hi.HorizontalAlignment = HorizontalAlignment.Center;
            hi.Margin = new Thickness(0, 16, 0, 4);
            sp.Children.Add(hi);
            var sub = Ui.Text("Enter your PIN to continue.", 13, "SubText");
            sub.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(sub);
            var pin = new PasswordBox { Style = Ui.St("Pw"), Width = 240, Margin = new Thickness(0, 22, 0, 8), HorizontalContentAlignment = HorizontalAlignment.Center };
            sp.Children.Add(pin);
            var err = Ui.Text("Wrong PIN – try again.", 12.5, "Danger");
            err.HorizontalAlignment = HorizontalAlignment.Center;
            err.Visibility = Visibility.Collapsed;
            sp.Children.Add(err);
            void Try()
            {
                if (!TryUnlock(pin.Password)) { err.Visibility = Visibility.Visible; pin.Clear(); pin.Focus(); }
            }
            pin.KeyDown += (o, e) => { if (e.Key == Key.Enter) Try(); };
            var btn = Ui.Btn("Unlock", Try, "PrimaryBtn", "\uE785");
            btn.Width = 240;
            btn.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(btn);
            card.Child = sp;
            var g = new Grid();
            g.Children.Add(card);
            g.Loaded += (o, e) => pin.Focus();
            return g;
        }
    }

    static class UiExtensions
    {
        public static void Also(this TextBlock t, Panel parent) => parent.Children.Add(t);
    }
}

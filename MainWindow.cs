using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AppDock
{
    /// <summary>Everything that belongs to one app on screen: its web view and its sidebar item.</summary>
    class ServiceView
    {
        public ServiceConfig Config;
        public WebView2 Web;
        public Grid Item;
        public Border SelectBar, Badge;
        public TextBlock BadgeText;
        public int Unread;
        public string DefaultUserAgent;
        public string CssScriptId;
    }

    partial class MainWindow : Window
    {
        readonly AppSettings settings;
        readonly List<ServiceView> views = new List<ServiceView>();
        CoreWebView2Environment env;
        ServiceView current;
        bool pageOpen, locked, quitting, hideAfterInit;
        string pageTitle = "", pageGlyph = "";
        string chromeUa;

        Border outer;
        Grid root, body, content, headerTitleHost;
        Border sidebar, pageHost;
        StackPanel sidebarList, sidebarBottom, navButtons, actionButtons;
        ScrollViewer sidebarScroll;
        Button backBtn, fwdBtn, dndBtn, themeBtn, maxBtn;
        System.Windows.Forms.NotifyIcon tray;
        System.Windows.Forms.ToolStripMenuItem trayDnd;
        readonly DispatcherTimer idleTimer;

        public MainWindow(AppSettings s)
        {
            settings = s;
            Toasts.Settings = s;
            Theme.Apply(s);

            Title = "AppDock";
            Width = 1320; Height = 840; MinWidth = 760; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (Environment.GetCommandLineArgs().Contains("--noactivate")) { ShowActivated = false; Topmost = false; }
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            SetResourceReference(BackgroundProperty, "Bg");
            Icon = Logo.Render(64);
            TaskbarItemInfo = new TaskbarItemInfo();
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 44,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

            foreach (var cfg in s.Services) views.Add(new ServiceView { Config = cfg });
            BuildShell();

            if (s.StartMinimized)
            {
                hideAfterInit = true;
                WindowState = WindowState.Minimized;
                ShowInTaskbar = false;
            }

            SetupTray();
            StateChanged += (o, e) => OnStateChanged();
            Loaded += async (o, e) => await InitAsync();
            Closing += OnClosing;
            Closed += (o, e) => { tray.Visible = false; tray.Dispose(); Application.Current.Shutdown(); };
            PreviewKeyDown += OnKey;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (o, e) =>
            {
                if (settings.Theme == "System") Dispatcher.BeginInvoke(new Action(() => Theme.Apply(settings)));
            };

            idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            idleTimer.Tick += (o, e) => CheckIdle();
            idleTimer.Start();
        }

        // ===================== layout =====================

        double TileSize => settings.SidebarSize == "Compact" ? 34 : settings.SidebarSize == "Large" ? 48 : 40;
        double SidebarWidth => (settings.SidebarSize == "Compact" ? 58 : settings.SidebarSize == "Large" ? 80 : 68) + (settings.ShowNames ? 14 : 0);

        void BuildShell()
        {
            root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            root.RowDefinitions.Add(new RowDefinition());
            root.Children.Add(BuildHeader());

            body = new Grid();
            Grid.SetRow(body, 1);
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SidebarWidth) });
            body.ColumnDefinitions.Add(new ColumnDefinition());
            sidebar = BuildSidebar();
            body.Children.Add(sidebar);

            content = new Grid();
            Grid.SetColumn(content, 1);
            pageHost = new Border { Visibility = Visibility.Collapsed };
            pageHost.SetResourceReference(Border.BackgroundProperty, "Bg");
            content.Children.Add(pageHost);
            body.Children.Add(content);
            root.Children.Add(body);

            outer = new Border { BorderThickness = new Thickness(1), Child = root };
            outer.SetResourceReference(Border.BorderBrushProperty, "Line");
            Content = outer;
            RebuildSidebar();
            UpdateHeader();
        }

        FrameworkElement BuildHeader()
        {
            var h = new Grid();
            h.SetResourceReference(Panel.BackgroundProperty, "Surface");
            for (int i = 0; i < 5; i++)
                h.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });

            var logo = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 12, 0) };
            var mark = Logo.Create(24);
            logo.Children.Add(mark);
            var name = Ui.Text("AppDock", 14, "Text", FontWeights.SemiBold);
            name.Margin = new Thickness(10, 0, 0, 0);
            name.VerticalAlignment = VerticalAlignment.Center;
            logo.Children.Add(name);
            h.Children.Add(logo);

            navButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
            backBtn = HeaderBtn("\uE72B", "Back (Alt+Left)", () => current?.Web?.CoreWebView2?.GoBack());
            fwdBtn = HeaderBtn("\uE72A", "Forward (Alt+Right)", () => current?.Web?.CoreWebView2?.GoForward());
            navButtons.Children.Add(backBtn);
            navButtons.Children.Add(fwdBtn);
            navButtons.Children.Add(HeaderBtn("\uE72C", "Reload (F5)", () => current?.Web?.CoreWebView2?.Reload()));
            navButtons.Children.Add(HeaderBtn("\uE80F", "Go to the app's home page", () => { if (current != null) Navigate(current, current.Config.Url); }));
            Grid.SetColumn(navButtons, 1);
            h.Children.Add(navButtons);

            headerTitleHost = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
            Grid.SetColumn(headerTitleHost, 2);
            h.Children.Add(headerTitleHost);

            actionButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            themeBtn = HeaderBtn("\uE706", "Switch to light mode", ToggleTheme);
            actionButtons.Children.Add(themeBtn);
            dndBtn = HeaderBtn("\uEA8F", "Do not disturb (Ctrl+Shift+D)", ToggleDnd);
            actionButtons.Children.Add(dndBtn);
            actionButtons.Children.Add(HeaderBtn("\uE72E", "Lock (Ctrl+L)", LockFromUser));
            actionButtons.Children.Add(HeaderBtn("\uE710", "Add an app (Ctrl+N)", ShowCatalog));
            actionButtons.Children.Add(HeaderBtn("\uE71D", "My apps", ShowApps));
            Button extBtn = null;
            extBtn = HeaderBtn("\uEA86", "Extensions", () => ShowExtensionsMenu(extBtn));
            actionButtons.Children.Add(extBtn);
            actionButtons.Children.Add(HeaderBtn("\uE713", "Settings (Ctrl+,)", () => ShowSettings()));
            Grid.SetColumn(actionButtons, 3);
            h.Children.Add(actionButtons);

            var caps = new StackPanel { Orientation = Orientation.Horizontal };
            caps.Children.Add(CapBtn("\uE921", "Cap", "Minimize", () => WindowState = WindowState.Minimized));
            maxBtn = CapBtn("\uE922", "Cap", "Maximize", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            caps.Children.Add(maxBtn);
            caps.Children.Add(CapBtn("\uE8BB", "CapClose", "Close", Close));
            Grid.SetColumn(caps, 4);
            h.Children.Add(caps);

            var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
            line.SetResourceReference(Border.BackgroundProperty, "Line");
            Grid.SetColumnSpan(line, 5);
            h.Children.Add(line);
            return h;
        }

        Button HeaderBtn(string glyph, string tip, Action click)
        {
            var b = Ui.IconBtn(glyph, tip, click, 14);
            b.Width = 34; b.Height = 32; b.Padding = new Thickness(0);
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            return b;
        }

        Button CapBtn(string glyph, string style, string tip, Action click)
        {
            var b = new Button { Content = Ui.Glyph(glyph, 10), Style = Ui.St(style), Width = 46, ToolTip = tip };
            b.Click += (o, e) => click();
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            return b;
        }

        void OnStateChanged()
        {
            bool max = WindowState == WindowState.Maximized;
            outer.Margin = max ? new Thickness(7) : new Thickness(0);
            outer.BorderThickness = max ? new Thickness(0) : new Thickness(1);
            maxBtn.Content = Ui.Glyph(max ? "\uE923" : "\uE922", 10);
            maxBtn.ToolTip = max ? "Restore" : "Maximize";
        }


        void UpdateHeader()
        {
            if (headerTitleHost == null) return;
            headerTitleHost.Children.Clear();
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bool showNav = false;

            TextBlock HeaderText(string t) { var x = Ui.Text(t, 13.5, "Text", FontWeights.SemiBold); x.Margin = new Thickness(10, 0, 0, 0); x.VerticalAlignment = VerticalAlignment.Center; return x; }

            if (locked)
            {
                sp.Children.Add(Ui.Glyph("\uE72E", 14, "SubText"));
                sp.Children.Add(HeaderText("Locked"));
            }
            else if (pageOpen)
            {
                sp.Children.Add(Ui.Glyph(pageGlyph, 14, "SubText"));
                sp.Children.Add(HeaderText(pageTitle));
            }
            else if (current != null)
            {
                var c = current.Config;
                sp.Children.Add(Ui.IconTile(c.Url, c.Name, c.Color, 22, FetchIcon(c)));
                sp.Children.Add(HeaderText(c.Name));
                var core = current.Web?.CoreWebView2;
                if (current.Unread > 0)
                {
                    var unread = Ui.Chip($"{current.Unread} unread");
                    unread.Margin = new Thickness(10, 0, 0, 0);
                    sp.Children.Add(unread);
                }
                if (!c.NotificationsEnabled || c.Muted)
                {
                    var m = Ui.Chip(!c.NotificationsEnabled ? "Notifications off" : "Sound muted", "Surface2", "SubText");
                    m.Margin = new Thickness(10, 0, 0, 0);
                    sp.Children.Add(m);
                }
                if (core != null)
                {
                    showNav = true;
                    backBtn.IsEnabled = core.CanGoBack;
                    fwdBtn.IsEnabled = core.CanGoForward;
                }
            }
            headerTitleHost.Children.Add(sp);
            navButtons.Visibility = showNav ? Visibility.Visible : Visibility.Collapsed;
            actionButtons.Visibility = locked ? Visibility.Collapsed : Visibility.Visible;

            if (settings.DoNotDisturb)
            {
                dndBtn.Content = Ui.Glyph("\uE7ED", 14);
                dndBtn.SetResourceReference(ForegroundProperty, "Accent");
                dndBtn.ToolTip = "Do not disturb is ON: notifications are muted. Click to turn off (Ctrl+Shift+D)";
            }
            else
            {
                dndBtn.Content = Ui.Glyph("\uEA8F", 14);
                dndBtn.ClearValue(ForegroundProperty);
                dndBtn.ToolTip = "Do not disturb: mute all notifications (Ctrl+Shift+D)";
            }

            // sun in dark mode (click for light), moon in light mode (click for dark)
            themeBtn.Content = Ui.Glyph(Theme.IsDark ? "\uE706" : "\uE708", 14);
            themeBtn.ToolTip = Theme.IsDark ? "Switch to light mode (Ctrl+Shift+T)" : "Switch to dark mode (Ctrl+Shift+T)";
        }

        bool FetchIcon(ServiceConfig c) => settings.FetchIcons && c.UseFavicon;

        // ===================== sidebar =====================

        Border BuildSidebar()
        {
            var b = new Border { BorderThickness = new Thickness(0, 0, 1, 0) };
            b.SetResourceReference(Border.BackgroundProperty, "Surface");
            b.SetResourceReference(Border.BorderBrushProperty, "Line");
            var dock = new DockPanel();
            sidebarBottom = new StackPanel { Margin = new Thickness(0, 6, 0, 14) };
            DockPanel.SetDock(sidebarBottom, Dock.Bottom);
            dock.Children.Add(sidebarBottom);
            sidebarList = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            sidebarScroll = new ScrollViewer { Content = sidebarList, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            dock.Children.Add(sidebarScroll);
            b.Child = dock;
            return b;
        }

        void RebuildSidebar()
        {
            body.ColumnDefinitions[0].Width = new GridLength(SidebarWidth);
            sidebarList.Children.Clear();
            foreach (var v in views) sidebarList.Children.Add(BuildSidebarItem(v));

            sidebarBottom.Children.Clear();
            double s = TileSize;
            var add = new Border
            {
                Width = s, Height = s, CornerRadius = new CornerRadius(s * 0.28), Cursor = Cursors.Hand, ToolTip = "Add an app (Ctrl+N)",
                BorderThickness = new Thickness(1.5), HorizontalAlignment = HorizontalAlignment.Center, Background = Brushes.Transparent,
                Child = Ui.Glyph("\uE710", s * 0.36, "SubText")
            };
            add.SetResourceReference(Border.BorderBrushProperty, "Line");
            add.MouseEnter += (o, e) => add.SetResourceReference(Border.BorderBrushProperty, "Accent");
            add.MouseLeave += (o, e) => add.SetResourceReference(Border.BorderBrushProperty, "Line");
            add.MouseLeftButtonUp += (o, e) => ShowCatalog();
            sidebarBottom.Children.Add(add);
            UpdateSelection();
            UpdateTotal();
        }

        Grid BuildSidebarItem(ServiceView v)
        {
            var c = v.Config;
            double s = TileSize;
            var item = new Grid
            {
                Margin = new Thickness(0, 3, 0, 3), Background = Brushes.Transparent, Cursor = Cursors.Hand,
                ToolTip = c.Enabled ? c.Name : c.Name + " – sleeping (click to wake up)"
            };
            var bar = new Border
            {
                Width = 3, Height = s * 0.6, CornerRadius = new CornerRadius(0, 3, 3, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Hidden
            };
            bar.SetResourceReference(Border.BackgroundProperty, "Accent");

            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var tileHost = new Grid { Width = s + 12, Height = s + 8 };
            var tile = Ui.IconTile(c.Url, c.Name, c.Color, s, FetchIcon(c));
            tile.HorizontalAlignment = HorizontalAlignment.Center;
            tile.VerticalAlignment = VerticalAlignment.Center;
            if (!c.Enabled) tile.Opacity = 0.35;
            tileHost.Children.Add(tile);

            var badgeText = new TextBlock
            {
                FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            var badge = new Border
            {
                MinWidth = 19, Height = 19, CornerRadius = new CornerRadius(10), Padding = new Thickness(4, 0, 4, 0),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Child = badgeText, Visibility = Visibility.Collapsed, BorderThickness = new Thickness(2)
            };
            badge.SetResourceReference(Border.BackgroundProperty, "Danger");
            badge.SetResourceReference(Border.BorderBrushProperty, "Surface");
            tileHost.Children.Add(badge);

            if (!c.Enabled || !c.NotificationsEnabled || c.Muted)
            {
                var glyph = !c.Enabled ? "\uE708" : !c.NotificationsEnabled ? "\uE7ED" : "\uE74F";
                var mark = new Border
                {
                    Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(2),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                    Child = Ui.Glyph(glyph, 8, "Text")
                };
                mark.SetResourceReference(Border.BackgroundProperty, "Surface2");
                mark.SetResourceReference(Border.BorderBrushProperty, "Surface");
                tileHost.Children.Add(mark);
            }
            stack.Children.Add(tileHost);

            if (settings.ShowNames)
            {
                var n = Ui.Text(c.Name, 10.5, "SubText");
                n.MaxWidth = SidebarWidth - 8;
                n.HorizontalAlignment = HorizontalAlignment.Center;
                n.TextAlignment = TextAlignment.Center;
                n.Margin = new Thickness(0, 0, 0, 3);
                stack.Children.Add(n);
            }

            item.Children.Add(bar);
            item.Children.Add(stack);
            item.MouseEnter += (o, e) => { if (v != current || pageOpen) { bar.Visibility = Visibility.Visible; bar.Opacity = 0.35; } };
            item.MouseLeave += (o, e) => UpdateSelection();
            item.MouseLeftButtonUp += (o, e) => ShowService(v);
            item.MouseRightButtonUp += (o, e) =>
            {
                var m = BuildAppMenu(v);
                m.PlacementTarget = item;
                m.IsOpen = true;
                e.Handled = true;
            };

            v.Item = item; v.SelectBar = bar; v.Badge = badge; v.BadgeText = badgeText;
            RefreshBadge(v);
            return item;
        }

        void UpdateSelection()
        {
            foreach (var x in views)
            {
                if (x.SelectBar == null) continue;
                bool sel = x == current && !pageOpen && !locked;
                x.SelectBar.Visibility = sel ? Visibility.Visible : Visibility.Hidden;
                x.SelectBar.Opacity = 1;
            }
        }

        void RefreshBadge(ServiceView v)
        {
            if (v.Badge == null) return;
            bool show = settings.ShowBadges && v.Config.ShowBadge && v.Unread > 0;
            v.Badge.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            v.BadgeText.Text = v.Unread > 99 ? "99+" : v.Unread.ToString();
        }

        ContextMenu BuildAppMenu(ServiceView v)
        {
            var c = v.Config;
            var m = new ContextMenu();
            m.Items.Add(MakeMenuItem("\uE8A7", "Open", () => ShowService(v)));
            m.Items.Add(MakeMenuItem("\uE8AC", "Rename…", () => RenameService(v)));
            m.Items.Add(MakeMenuItem("\uE70F", "Edit app and notifications…", () => ShowAppEditor(v)));
            m.Items.Add(new Separator { Style = Ui.St("Sep") });
            m.Items.Add(MakeMenuItem(c.NotificationsEnabled ? "\uE7ED" : "\uEA8F", c.NotificationsEnabled ? "Turn notifications off" : "Turn notifications on", () =>
            {
                c.NotificationsEnabled = !c.NotificationsEnabled; settings.Save(); RebuildSidebar(); UpdateHeader();
            }));
            m.Items.Add(MakeMenuItem(c.Muted ? "\uE767" : "\uE74F", c.Muted ? "Unmute notification sound" : "Mute notification sound", () =>
            {
                c.Muted = !c.Muted; settings.Save(); RebuildSidebar(); UpdateHeader();
            }));
            m.Items.Add(new Separator { Style = Ui.St("Sep") });
            m.Items.Add(MakeMenuItem("\uE72C", "Reload", () => v.Web?.CoreWebView2?.Reload()));
            m.Items.Add(MakeMenuItem("\uE80F", "Go to home page", () => Navigate(v, c.Url)));
            m.Items.Add(MakeMenuItem("\uE74D", "Clear cache (stay signed in)", () => ClearCache(new[] { v })));
            m.Items.Add(MakeMenuItem("\uE774", "Open in browser", () => Ui.OpenExternal(v.Web?.CoreWebView2?.Source ?? c.Url)));
            m.Items.Add(new Separator { Style = Ui.St("Sep") });
            m.Items.Add(MakeMenuItem("\uE708", c.Enabled ? "Put to sleep" : "Wake up", () => SetEnabled(v, !c.Enabled)));
            m.Items.Add(MakeMenuItem("\uE70E", "Move up", () => Move(v, -1)));
            m.Items.Add(MakeMenuItem("\uE70D", "Move down", () => Move(v, +1)));
            m.Items.Add(new Separator { Style = Ui.St("Sep") });
            m.Items.Add(MakeMenuItem("\uE74D", "Remove…", () => ConfirmRemove(v)));
            return m;
        }

        static MenuItem MakeMenuItem(string glyph, string text, Action click)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var g = Ui.Glyph(glyph, 13, "SubText");
            g.Width = 18;
            g.Margin = new Thickness(0, 0, 10, 0);
            sp.Children.Add(g);
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            var i = new MenuItem { Header = sp };
            i.Click += (o, e) => click();
            return i;
        }

        // ===================== showing apps and pages =====================

        void ShowService(ServiceView v)
        {
            if (locked || v == null) return;
            if (!v.Config.Enabled)
            {
                v.Config.Enabled = true;
                settings.Save();
                RebuildSidebar();
            }
            pageOpen = false;
            pageHost.Visibility = Visibility.Collapsed;
            pageHost.Child = null;
            current = v;
            foreach (var x in views)
                if (x.Web != null) x.Web.Visibility = x == v ? Visibility.Visible : Visibility.Hidden;
            if (v.Web == null) _ = LoadWeb(v);
            if (settings.LastAppId != v.Config.Id) { settings.LastAppId = v.Config.Id; settings.Save(); }
            UpdateSelection();
            UpdateHeader();
        }

        void ShowPage(string title, string glyph, FrameworkElement page)
        {
            if (locked) return;
            pageOpen = true;
            pageTitle = title;
            pageGlyph = glyph;
            foreach (var x in views) if (x.Web != null) x.Web.Visibility = Visibility.Hidden;
            pageHost.Child = page;
            pageHost.Visibility = Visibility.Visible;
            UpdateSelection();
            UpdateHeader();
        }

        void ShowCatalog() => ShowPage("Add an app", "\uE710", BuildCatalogPage());

        void ShowSettings(string section = "General") =>
            ShowPage("Settings", "\uE713", BuildSettingsPage(section, null));

        // ===================== web views =====================

        async Task InitAsync()
        {
            try
            {
                var opts = new CoreWebView2EnvironmentOptions();
                var args = new List<string>();
                if (!settings.HardwareAcceleration) args.Add("--disable-gpu");
                if (args.Count > 0) opts.AdditionalBrowserArguments = string.Join(" ", args);
                opts.AreBrowserExtensionsEnabled = true;
                env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(AppSettings.Folder, "WebData"), opts);
            }
            catch (Exception ex)
            {
                Dialog.Info(this, "WebView2 is missing", "AppDock needs Microsoft Edge WebView2, which comes with Windows 11.\n\n" + ex.Message);
                return;
            }

            if (settings.LockEnabled && settings.LockOnStartup && HasPin) Lock();

            var first = (settings.RememberLastApp ? views.FirstOrDefault(x => x.Config.Id == settings.LastAppId && x.Config.Enabled) : null)
                        ?? views.FirstOrDefault(x => x.Config.Enabled);
            if (first != null) { current = first; if (!locked) ShowService(first); }
            else if (!locked) ShowCatalog();

            foreach (var v in views.ToList())
                if (v.Config.Enabled) await LoadWeb(v);

            var openArg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--open="))?.Substring(7);
            if (openArg == "catalog") ShowCatalog();
            else if (openArg == "lock") Lock();
            else if (openArg?.StartsWith("edit:") == true) { var ev = views.FirstOrDefault(x => x.Config.Name == openArg.Substring(5)); if (ev != null) ShowAppEditor(ev); }
            else if (openArg == "apps") ShowApps();
            else if (!string.IsNullOrEmpty(openArg)) ShowSettings(openArg);
            if (Environment.GetCommandLineArgs().Contains("--toast") && views.Count > 0)
                Toasts.Show(views[0].Config, "Alex Johnson", "Hey! Are we still meeting tomorrow at 10? I booked the room.", null);

            if (hideAfterInit)
            {
                Hide();
                ShowInTaskbar = true;
                WindowState = WindowState.Normal;
            }
        }

        async Task LoadWeb(ServiceView v)
        {
            if (v.Web != null || env == null) return;
            var cfg = v.Config;
            var wv = new WebView2 { Visibility = Visibility.Hidden };
            v.Web = wv;
            content.Children.Insert(0, wv);
            try
            {
                var opts = env.CreateCoreWebView2ControllerOptions();
                opts.ProfileName = "app_" + cfg.Id;
                await wv.EnsureCoreWebView2Async(env, opts);
                if (v.Web != wv) return; // put to sleep or removed meanwhile

                var core = wv.CoreWebView2;
                core.Settings.IsStatusBarEnabled = false;
                v.DefaultUserAgent = core.Settings.UserAgent;
                chromeUa ??= Regex.Replace(v.DefaultUserAgent, @"\s*Edg/[\d.]+", "");
                ApplyUserAgent(v);
                wv.ZoomFactor = cfg.Zoom > 0.2 ? cfg.Zoom : 1.0;
                core.IsMuted = cfg.AudioMuted;
                try { core.Profile.PreferredTrackingPreventionLevel = TrackingLevel(); } catch { }
                try { core.Profile.PreferredColorScheme = ColorScheme(); appliedScheme = ColorScheme(); } catch { }

                await core.AddScriptToExecuteOnDocumentCreatedAsync(Inject.Script);
                await ApplyCss(v);
                await SyncExtensions(core);

                core.WebMessageReceived += (o, e) => OnWebMessage(v, e);
                core.PermissionRequested += (o, e) =>
                {
                    if (e.PermissionKind == CoreWebView2PermissionKind.Notifications) e.State = CoreWebView2PermissionState.Allow;
                };
                core.NewWindowRequested += (o, e) => OnNewWindow(e, o);
                core.DocumentTitleChanged += (o, e) => UpdateBadge(v);
                core.HistoryChanged += (o, e) => { if (v == current) UpdateHeader(); };
                core.NavigationCompleted += (o, e) => { if (v == current) UpdateHeader(); };
                core.ProcessFailed += (o, e) =>
                {
                    if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited ||
                        e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
                        Dispatcher.BeginInvoke(new Action(() => { try { core.Reload(); } catch { } }));
                };

                Navigate(v, cfg.Url);
                if (v == current && !pageOpen && !locked) wv.Visibility = Visibility.Visible;
                if (v == current) UpdateHeader();
            }
            catch (Exception ex)
            {
                if (v.Web == wv) Dialog.Info(this, $"Couldn't open {cfg.Name}", ex.Message);
            }
        }

        void Navigate(ServiceView v, string url)
        {
            try { v.Web?.CoreWebView2?.Navigate(url); }
            catch (Exception ex) { Dialog.Info(this, "Couldn't open that address", url + "\n\n" + ex.Message); }
        }

        void ApplyUserAgent(ServiceView v)
        {
            var core = v.Web?.CoreWebView2;
            if (core == null) return;
            var ua = v.Config.UserAgent ?? "";
            core.Settings.UserAgent = ua == "" ? v.DefaultUserAgent : ua == "chrome" ? (chromeUa ?? v.DefaultUserAgent) : ua;
        }

        async Task ApplyCss(ServiceView v)
        {
            var core = v.Web?.CoreWebView2;
            if (core == null) return;
            if (v.CssScriptId != null)
            {
                core.RemoveScriptToExecuteOnDocumentCreated(v.CssScriptId);
                v.CssScriptId = null;
            }
            if (string.IsNullOrWhiteSpace(v.Config.CustomCss)) return;
            var js = "(function(){var css=" + JsonSerializer.Serialize(v.Config.CustomCss) +
                     ";function add(){if(document.getElementById('appdock-css'))return;var s=document.createElement('style');s.id='appdock-css';s.textContent=css;(document.head||document.documentElement).appendChild(s);}" +
                     "if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',add);else add();})();";
            v.CssScriptId = await core.AddScriptToExecuteOnDocumentCreatedAsync(js);
        }

        CoreWebView2TrackingPreventionLevel TrackingLevel() => settings.TrackingPrevention switch
        {
            "Off" => CoreWebView2TrackingPreventionLevel.None,
            "Basic" => CoreWebView2TrackingPreventionLevel.Basic,
            "Strict" => CoreWebView2TrackingPreventionLevel.Strict,
            _ => CoreWebView2TrackingPreventionLevel.Balanced
        };

        void OnNewWindow(CoreWebView2NewWindowRequestedEventArgs e, object sender = null)
        {
            var uri = e.Uri ?? "";
            // Links from an extension, or to an extension's own website (e.g. Grammarly sign-in), open in your browser.
            string from = null;
            try { from = e.OriginalSourceFrameInfo?.Source; } catch { }
            if (IsExtensionSignIn(uri))
            {
                var app = views.FirstOrDefault(x => x.Web?.CoreWebView2 != null && ReferenceEquals(x.Web.CoreWebView2, sender)) ?? current;
                if (app != null && env != null) { OpenSignInWindow(this, env, "app_" + app.Config.Id, e); return; }
            }
            if ((from != null && from.StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase)) || IsExtensionSite(uri))
            {
                e.Handled = true;
                if (uri.StartsWith("http", StringComparison.OrdinalIgnoreCase)) Ui.OpenExternal(uri);
                return;
            }
            // Sign-in popups stay inside AppDock so the login is kept for that app.
            if (settings.LinksInApp || uri == "" || uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || Ui.IsSignInUrl(uri)) return;
            e.Handled = true;
            Ui.OpenExternal(uri);
        }

        // ===================== unread counts and notifications =====================

        static readonly Regex countRx = new Regex(@"\((\d+)\+?\)");

        void UpdateBadge(ServiceView v)
        {
            var title = v.Web?.CoreWebView2?.DocumentTitle ?? "";
            var m = countRx.Match(title);
            v.Unread = m.Success && int.TryParse(m.Groups[1].Value, out var n) ? n : 0;
            RefreshBadge(v);
            if (v == current) UpdateHeader();
            UpdateTotal();
        }

        void UpdateTotal()
        {
            int total = views.Where(x => x.Config.ShowBadge).Sum(x => x.Unread);
            bool show = settings.ShowTotalUnread && total > 0;
            Title = show ? $"AppDock ({total})" : "AppDock";
            if (tray != null) tray.Text = show ? $"AppDock – {total} unread" : "AppDock";
            if (TaskbarItemInfo != null) TaskbarItemInfo.Overlay = show ? MakeBadge(total) : null;
        }

        ImageSource MakeBadge(int n)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawEllipse(Ui.Brush("#EF4444"), null, new Point(10, 10), 10, 10);
                var ft = new FormattedText(n > 99 ? "99+" : n.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    n > 9 ? 9 : 12, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(ft, new Point(10 - ft.Width / 2, 10 - ft.Height / 2));
            }
            var rtb = new RenderTargetBitmap(20, 20, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        void OnWebMessage(ServiceView v, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string json;
            try { json = e.TryGetWebMessageAsString(); } catch { return; }
            try
            {
                using var doc = JsonDocument.Parse(json);
                var r = doc.RootElement;
                if (r.TryGetProperty("type", out var t) && t.GetString() == "notify")
                {
                    var title = r.TryGetProperty("title", out var ti) ? ti.GetString() : "";
                    var body = r.TryGetProperty("body", out var b) ? b.GetString() : "";
                    Notify(v, title, body);
                }
            }
            catch { }
        }

        void Notify(ServiceView v, string title, string body)
        {
            var c = v.Config;
            if (!c.NotificationsEnabled || settings.DoNotDisturb) return;
            if (settings.GlobalQuietEnabled && Ui.InQuietHours(settings.GlobalQuietFrom, settings.GlobalQuietTo)) return;
            if (Ui.InQuietHours(c.QuietFrom, c.QuietTo)) return;
            if (!settings.NotifyWhenFocused && IsActive && !pageOpen && current == v) return;
            Toasts.Show(c, title, body, () => { ShowFromTray(); ShowService(v); }, hidePreview: locked);
            if (settings.FlashTaskbar && !IsActive) Native.Flash(this);
        }

        // ===================== app management =====================

        void AddService(ServiceConfig cfg)
        {
            settings.Services.Add(cfg);
            settings.Save();
            var v = new ServiceView { Config = cfg };
            views.Add(v);
            RebuildSidebar();
            ShowService(v);
        }

        void SetEnabled(ServiceView v, bool on)
        {
            v.Config.Enabled = on;
            settings.Save();
            if (on) _ = LoadWeb(v);
            else
            {
                Sleep(v);
                if (current == v && !pageOpen)
                {
                    var next = views.FirstOrDefault(x => x != v && x.Config.Enabled);
                    if (next != null) ShowService(next); else ShowCatalog();
                }
            }
            RebuildSidebar();
            UpdateHeader();
        }

        void Sleep(ServiceView v)
        {
            if (v.Web == null) return;
            var wv = v.Web;
            v.Web = null;
            v.Unread = 0;
            v.CssScriptId = null;
            content.Children.Remove(wv);
            try { wv.Dispose(); } catch { }
            UpdateTotal();
        }

        void Move(ServiceView v, int dir)
        {
            int i = views.IndexOf(v), j = i + dir;
            if (i < 0 || j < 0 || j >= views.Count) return;
            views.RemoveAt(i); views.Insert(j, v);
            settings.Services.Remove(v.Config); settings.Services.Insert(j, v.Config);
            settings.Save();
            RebuildSidebar();
        }

        bool ConfirmRemove(ServiceView v)
        {
            if (!Dialog.Confirm(this, $"Remove {v.Config.Name}?",
                "You'll be signed out of it, and its saved data in AppDock will be deleted.", "Remove", danger: true)) return false;
            RemoveService(v);
            return true;
        }

        async void RemoveService(ServiceView v)
        {
            var core = v.Web?.CoreWebView2;
            if (core != null) { try { await core.Profile.ClearBrowsingDataAsync(); } catch { } }
            Sleep(v);
            views.Remove(v);
            settings.Services.Remove(v.Config);
            settings.Save();
            RebuildSidebar();
            if (current == v)
            {
                current = null;
                if (!pageOpen)
                {
                    var next = views.FirstOrDefault(x => x.Config.Enabled);
                    if (next != null) ShowService(next); else ShowCatalog();
                }
            }
            UpdateHeader();
        }

        async Task ApplyServiceChanges(ServiceView v, string oldUrl, string oldUa, string oldCss)
        {
            var c = v.Config;
            if (!c.Enabled) { Sleep(v); return; }
            if (v.Web == null) { await LoadWeb(v); return; }
            var core = v.Web.CoreWebView2;
            if (core == null) return;
            ApplyUserAgent(v);
            v.Web.ZoomFactor = c.Zoom > 0.2 ? c.Zoom : 1.0;
            core.IsMuted = c.AudioMuted;
            bool reload = oldUa != c.UserAgent;
            if (oldCss != c.CustomCss) { await ApplyCss(v); reload = true; }
            if (oldUrl != c.Url) Navigate(v, c.Url);
            else if (reload) core.Reload();
        }

        async Task ForEachLoaded(Func<CoreWebView2, Task> action)
        {
            foreach (var v in views.ToList())
            {
                var core = v.Web?.CoreWebView2;
                if (core == null) continue;
                try { await action(core); } catch { }
            }
        }

        void ApplyLook()
        {
            Theme.Apply(settings);
            RebuildSidebar();
            UpdateHeader();
            ApplyColorScheme();
        }

        /// <summary>
        /// Called when the theme changes. AppDock's own screens switch at once, and every app is told your
        /// preference; sites with their own dark mode switch themselves. Nothing is forced onto a site.
        /// </summary>
        void ThemeChanged() => ApplyLook();

        CoreWebView2PreferredColorScheme ColorScheme() => settings.Theme switch
        {
            "Light" => CoreWebView2PreferredColorScheme.Light,
            "System" => CoreWebView2PreferredColorScheme.Auto,
            _ => CoreWebView2PreferredColorScheme.Dark
        };

        /// <summary>Tells every app page to use light or dark mode, for sites that support it.</summary>
        async void ApplyColorScheme()
        {
            var scheme = ColorScheme();
            if (scheme == appliedScheme) return;
            appliedScheme = scheme;
            await ForEachLoaded(core => { core.Profile.PreferredColorScheme = scheme; return Task.CompletedTask; });

            // Some sites only read dark/light when the page loads. Reload just those so they pick up
            // their own official theme (you stay signed in). Sites that switch live are left alone.
            foreach (var v in views.ToList())
            {
                var core = v.Web?.CoreWebView2;
                if (core == null) continue;
                var host = Icons.Host(core.Source ?? v.Config.Url);
                if (ThemeOnLoadHosts.Any(h => host == h || host.EndsWith("." + h)))
                    try { core.Reload(); } catch { }
            }
        }

        CoreWebView2PreferredColorScheme? appliedScheme;

        /// <summary>Sites that check the system theme only when they load.</summary>
        static readonly string[] ThemeOnLoadHosts = { "web.whatsapp.com" };

        void RenameService(ServiceView v)
        {
            var name = Dialog.Prompt(this, "Rename app", "This name is shown in the sidebar, the header and on notifications.", v.Config.Name, "Rename");
            if (string.IsNullOrWhiteSpace(name) || name == v.Config.Name) return;
            v.Config.Name = name;
            settings.Save();
            RebuildSidebar();
            UpdateHeader();
        }

        static string ProfileDir(ServiceConfig c) => Path.Combine(AppSettings.Folder, "WebData", "EBWebView", "WV2Profile_app_" + c.Id);

        static readonly string[] CacheFolders = { "Cache", "Code Cache", "GPUCache", "DawnGraphiteCache", "DawnWebGPUCache", Path.Combine("Service Worker", "CacheStorage"), Path.Combine("Service Worker", "ScriptCache") };

        static long FolderSize(string dir)
        {
            try { return Directory.Exists(dir) ? new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0; }
            catch { return 0; }
        }

        static long CacheSize(ServiceConfig c) => CacheFolders.Sum(f => FolderSize(Path.Combine(ProfileDir(c), f)));

        void ClearCacheAll() => ClearCache(views.ToList());

        /// <summary>
        /// Deletes cached files only. Cookies, logins, local storage and chats are never touched, so you stay signed in.
        /// Awake apps are cleared through the browser engine; sleeping apps by deleting their cache folders.
        /// </summary>
        async void ClearCache(IList<ServiceView> list)
        {
            long before = list.Sum(v => CacheSize(v.Config));
            foreach (var v in list)
            {
                var core = v.Web?.CoreWebView2;
                if (core != null)
                {
                    try { await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache | CoreWebView2BrowsingDataKinds.CacheStorage); } catch { }
                }
                else
                {
                    foreach (var f in CacheFolders)
                    {
                        try { var d = Path.Combine(ProfileDir(v.Config), f); if (Directory.Exists(d)) Directory.Delete(d, true); } catch { }
                    }
                }
            }
            long after = list.Sum(v => CacheSize(v.Config));
            double freed = Math.Max(0, before - after) / 1048576.0;
            var who = list.Count == 1 ? list[0].Config.Name : $"{list.Count} apps";
            Dialog.Info(this, "Cache cleared", $"Freed {freed:0.#} MB from {who}. You're still signed in everywhere.");
        }

        // ===================== lock =====================

        bool HasPin => !string.IsNullOrEmpty(settings.PinHash);

        void LockFromUser()
        {
            if (!HasPin || !settings.LockEnabled) { ShowSettings("Privacy & security"); return; }
            Lock();
        }

        void Lock()
        {
            if (locked || !HasPin) return;
            locked = true;
            foreach (var x in views) if (x.Web != null) x.Web.Visibility = Visibility.Hidden;
            sidebarScroll.Visibility = Visibility.Hidden;
            sidebarBottom.Visibility = Visibility.Hidden;
            pageOpen = true;
            pageHost.Child = BuildLockPage();
            pageHost.Visibility = Visibility.Visible;
            UpdateSelection();
            UpdateHeader();
        }

        bool TryUnlock(string pin)
        {
            if (!Pin.Verify(pin, settings.PinSalt, settings.PinHash)) return false;
            locked = false;
            sidebarScroll.Visibility = Visibility.Visible;
            sidebarBottom.Visibility = Visibility.Visible;
            var target = current != null && current.Config.Enabled ? current : views.FirstOrDefault(x => x.Config.Enabled);
            if (target != null) ShowService(target); else ShowCatalog();
            return true;
        }

        void CheckIdle()
        {
            if (locked || !settings.LockEnabled || !HasPin || settings.AutoLockMinutes <= 0) return;
            if (Native.IdleTime().TotalMinutes >= settings.AutoLockMinutes) Lock();
        }

        // ===================== tray, keys, closing =====================

        void SetupTray()
        {
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Open AppDock", null, (o, e) => ShowFromTray());
            trayDnd = new System.Windows.Forms.ToolStripMenuItem("Do not disturb") { CheckOnClick = true, Checked = settings.DoNotDisturb };
            trayDnd.CheckedChanged += (o, e) =>
            {
                if (settings.DoNotDisturb == trayDnd.Checked) return;
                settings.DoNotDisturb = trayDnd.Checked;
                settings.Save();
                UpdateHeader();
            };
            menu.Items.Add(trayDnd);
            menu.Items.Add("Lock", null, (o, e) => { ShowFromTray(); LockFromUser(); });
            menu.Items.Add("Settings", null, (o, e) => { ShowFromTray(); ShowSettings(); });
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("Quit AppDock", null, (o, e) => Quit());

            tray = new System.Windows.Forms.NotifyIcon
            {
                Icon = Logo.TrayIcon(), Text = "AppDock", Visible = true, ContextMenuStrip = menu
            };
            tray.MouseClick += (o, e) =>
            {
                if (e.Button == System.Windows.Forms.MouseButtons.Left) ShowFromTray();
            };
        }

        void ToggleTheme()
        {
            settings.Theme = Theme.IsDark ? "Light" : "Dark";
            settings.Save();
            ThemeChanged();
            // keep the Settings page's Dark/Light buttons in step if it's open
            if (pageOpen && pageTitle == "Settings" && currentSection == "Appearance") settingsScroll.Content = BuildSection("Appearance");
        }

        void ToggleDnd()
        {
            settings.DoNotDisturb = !settings.DoNotDisturb;
            settings.Save();
            trayDnd.Checked = settings.DoNotDisturb;
            UpdateHeader();
        }

        internal void ShowFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        void Quit()
        {
            quitting = true;
            Close();
        }

        void Restart()
        {
            settings.Save();
            try { Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart") { UseShellExecute = false }); } catch { }
            Quit();
        }

        void OnClosing(object sender, CancelEventArgs e)
        {
            if (!quitting && settings.CloseToTray)
            {
                e.Cancel = true;
                Hide();
            }
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (locked) return;
            var mods = Keyboard.Modifiers;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;

            if (mods == ModifierKeys.Control && key >= Key.D1 && key <= Key.D9)
            {
                int i = key - Key.D1;
                if (i < views.Count) ShowService(views[i]);
            }
            else if (mods.HasFlag(ModifierKeys.Control) && key == Key.Tab && views.Count > 0)
            {
                int i = current == null ? 0 : views.IndexOf(current);
                int step = mods.HasFlag(ModifierKeys.Shift) ? -1 : 1;
                ShowService(views[(i + step + views.Count) % views.Count]);
            }
            else if (key == Key.F5 || (mods == ModifierKeys.Control && key == Key.R)) current?.Web?.CoreWebView2?.Reload();
            else if (mods == ModifierKeys.Control && key == Key.N) ShowCatalog();
            else if (mods == ModifierKeys.Control && key == Key.OemComma) ShowSettings();
            else if (mods == ModifierKeys.Control && key == Key.L) LockFromUser();
            else if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.D) ToggleDnd();
            else if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.T) ToggleTheme();
            else if (mods == ModifierKeys.Alt && key == Key.Left) current?.Web?.CoreWebView2?.GoBack();
            else if (mods == ModifierKeys.Alt && key == Key.Right) current?.Web?.CoreWebView2?.GoForward();
            else return;
            e.Handled = true;
        }
    }
}

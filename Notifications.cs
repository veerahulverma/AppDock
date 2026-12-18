using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace AppDock
{
    /// <summary>
    /// Script injected into every app page. It replaces the browser's Notification API so every
    /// notification a website sends is handed to AppDock, which shows it with that app's own settings.
    /// </summary>
    static class Inject
    {
        public const string Script = """
(function () {
  if (window.__appdock) return; window.__appdock = true;
  function send(t, b) {
    try { window.chrome.webview.postMessage(JSON.stringify({ type: 'notify', title: String(t || ''), body: String(b || '') })); } catch (e) {}
  }
  function AppDockNotification(title, options) {
    options = options || {};
    this.title = title; this.body = options.body || ''; this.icon = options.icon || '';
    this.tag = options.tag || ''; this.data = options.data;
    this.onclick = null; this.onclose = null; this.onshow = null; this.onerror = null;
    send(title, this.body);
    var self = this;
    setTimeout(function () { if (typeof self.onshow === 'function') { try { self.onshow(); } catch (e) {} } }, 0);
  }
  AppDockNotification.prototype.close = function () {};
  AppDockNotification.prototype.addEventListener = function () {};
  AppDockNotification.prototype.removeEventListener = function () {};
  AppDockNotification.permission = 'granted';
  AppDockNotification.maxActions = 2;
  AppDockNotification.requestPermission = function (cb) {
    if (typeof cb === 'function') cb('granted');
    return Promise.resolve('granted');
  };
  try { Object.defineProperty(window, 'Notification', { value: AppDockNotification, writable: true, configurable: true }); }
  catch (e) { window.Notification = AppDockNotification; }
  try {
    if (window.ServiceWorkerRegistration) {
      ServiceWorkerRegistration.prototype.showNotification = function (t, o) { send(t, (o || {}).body); return Promise.resolve(); };
    }
  } catch (e) {}
  try {
    if (navigator.permissions && navigator.permissions.query) {
      var q = navigator.permissions.query.bind(navigator.permissions);
      navigator.permissions.query = function (p) {
        if (p && p.name === 'notifications')
          return Promise.resolve({ state: 'granted', status: 'granted', onchange: null, addEventListener: function () {}, removeEventListener: function () {} });
        return q(p);
      };
    }
  } catch (e) {}
})();
""";
    }

    /// <summary>Shows AppDock's own popup notifications, stacked in the corner you choose.</summary>
    static class Toasts
    {
        public static AppSettings Settings;
        static readonly List<ToastWindow> open = new List<ToastWindow>();
        static readonly MediaPlayer player = new MediaPlayer();

        public static void Show(ServiceConfig c, string title, string body, Action onClick, bool hidePreview = false)
        {
            if (!c.Muted) PlaySound(c.SoundPath);

            if (!c.ShowPreview || hidePreview) { title = "New message"; body = ""; }
            if (string.IsNullOrWhiteSpace(title)) title = "New notification";

            int max = Math.Max(1, Settings?.MaxPopups ?? 3);
            while (open.Count >= max) open[0].Close();

            var w = new ToastWindow(c, title, body, onClick, Settings?.FetchIcons != false);
            w.Closed += (o, e) => { open.Remove(w); Layout(); };
            open.Add(w);
            w.Left = -10000; w.Top = -10000;
            w.Show();
            Layout();
        }

        static void Layout()
        {
            var wa = SystemParameters.WorkArea;
            var pos = Settings?.PopupPosition ?? "BottomRight";
            bool top = pos.StartsWith("Top");
            bool left = pos.EndsWith("Left");
            double y = top ? wa.Top + 4 : wa.Bottom - 4;
            for (int i = open.Count - 1; i >= 0; i--)
            {
                var w = open[i];
                w.UpdateLayout();
                double h = w.ActualHeight;
                if (top) { w.Top = y; y += h - 6; }
                else { y -= h; w.Top = y; y += 6; }
                w.Left = left ? wa.Left + 4 : wa.Right - w.ActualWidth - 4;
            }
        }

        public static void PlaySound(string path)
        {
            try
            {
                double vol = Math.Clamp((Settings?.Volume ?? 100) / 100.0, 0, 1);
                if (vol <= 0) return;
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                {
                    player.Open(new Uri(path, UriKind.Absolute));
                    player.Volume = vol;
                    player.Play();
                }
                else System.Media.SystemSounds.Asterisk.Play();
            }
            catch { }
        }
    }

    class ToastWindow : Window
    {
        public ToastWindow(ServiceConfig c, string title, string body, Action onClick, bool fetchIcons)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 384;
            SizeToContent = SizeToContent.Height;
            Cursor = System.Windows.Input.Cursors.Hand;
            Opacity = 0;

            bool customBg = Ui.IsColor(c.PopupColor);
            Brush fg = Ui.IsColor(c.PopupTextColor) ? Ui.Brush(c.PopupTextColor)
                     : customBg ? Ui.ContrastText(c.PopupColor) : null;

            TextBlock T(string text, double size, FontWeight w, bool sub = false)
            {
                var t = new TextBlock { Text = text, FontSize = size, FontWeight = w, TextTrimming = TextTrimming.CharacterEllipsis };
                if (fg != null) { t.Foreground = fg; if (sub) t.Opacity = 0.75; }
                else t.SetResourceReference(TextBlock.ForegroundProperty, sub ? "SubText" : "Text");
                return t;
            }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            var icon = Ui.IconTile(c.Url, c.Name, c.Color, 40, fetchIcons && c.UseFavicon);
            icon.VerticalAlignment = VerticalAlignment.Top;
            grid.Children.Add(icon);

            var right = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
            Grid.SetColumn(right, 1);

            var head = new DockPanel();
            var close = new Button { Content = Ui.Glyph("\uE8BB", 9), Style = Ui.St("Ghost"), Padding = new Thickness(6), Margin = new Thickness(6, -4, -6, 0) };
            close.Click += (o, e) => Close();
            DockPanel.SetDock(close, Dock.Right);
            var when = T("now", 11.5, FontWeights.Normal, true);
            when.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(when, Dock.Right);
            var app = new TextBlock { Text = c.Name, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ui.Brush(c.Color), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            head.Children.Add(close);
            head.Children.Add(when);
            head.Children.Add(app);
            right.Children.Add(head);

            var titleText = T(title, 14, FontWeights.SemiBold);
            titleText.Margin = new Thickness(0, 2, 0, 0);
            right.Children.Add(titleText);
            if (!string.IsNullOrWhiteSpace(body))
            {
                var b = T(body, 13, FontWeights.Normal, true);
                b.TextWrapping = TextWrapping.Wrap;
                b.MaxHeight = 38;
                b.Margin = new Thickness(0, 3, 0, 0);
                right.Children.Add(b);
            }
            grid.Children.Add(right);

            var card = new Border
            {
                CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(14, 12, 14, 14),
                Margin = new Thickness(12), Child = grid,
                Effect = new DropShadowEffect { BlurRadius = 18, Opacity = 0.35, ShadowDepth = 3, Direction = 270 }
            };
            if (customBg) card.Background = Ui.Brush(c.PopupColor);
            else card.SetResourceReference(Border.BackgroundProperty, "Surface");
            card.SetResourceReference(Border.BorderBrushProperty, "Line");
            Content = card;

            MouseLeftButtonUp += (o, e) => { onClick?.Invoke(); Close(); };

            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(1, c.PopupSeconds)) };
            timer.Tick += (o, e) => { timer.Stop(); Close(); };
            MouseEnter += (o, e) => timer.Stop();
            MouseLeave += (o, e) => timer.Start();
            Loaded += (o, e) =>
            {
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
                timer.Start();
            };
            Closed += (o, e) => timer.Stop();
        }
    }
}

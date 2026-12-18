using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AppDock
{
    /// <summary>Small builders for the modern UI pieces used everywhere.</summary>
    static class Ui
    {
        public static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        // ---------- colors ----------

        public static Color ColorOf(string hex, string fallback = "#6366F1")
        {
            foreach (var h in new[] { hex, fallback })
            {
                if (string.IsNullOrWhiteSpace(h)) continue;
                try { return (Color)ColorConverter.ConvertFromString(h.Trim()); } catch { }
            }
            return Colors.Gray;
        }

        public static bool IsColor(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return false;
            try { ColorConverter.ConvertFromString(hex.Trim()); return true; } catch { return false; }
        }

        public static SolidColorBrush Brush(string hex, string fallback = "#6366F1")
        {
            var b = new SolidColorBrush(ColorOf(hex, fallback));
            b.Freeze();
            return b;
        }

        public static SolidColorBrush ContrastText(string bgHex)
        {
            var c = ColorOf(bgHex, "#16181D");
            double l = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
            return l > 0.6 ? Brush("#111111") : Brushes.White;
        }

        public static Style St(string key) => (Style)Application.Current.FindResource(key);

        // ---------- text and buttons ----------

        public static TextBlock Text(string text, double size = 13, string color = "Text", FontWeight? weight = null, bool wrap = false)
        {
            var t = new TextBlock
            {
                Text = text ?? "",
                FontSize = size,
                FontWeight = weight ?? FontWeights.Normal,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis
            };
            if (color != null) t.SetResourceReference(TextBlock.ForegroundProperty, color);
            return t;
        }

        public static TextBlock Glyph(string glyph, double size = 14, string color = null)
        {
            var t = new TextBlock
            {
                Text = glyph, FontFamily = IconFont, FontSize = size,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
            };
            if (color != null) t.SetResourceReference(TextBlock.ForegroundProperty, color);
            return t;
        }

        public static Button Btn(string text, Action click, string style = "Btn", string glyph = null)
        {
            object content = text;
            if (glyph != null)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(Glyph(glyph, 13));
                if (!string.IsNullOrEmpty(text))
                    sp.Children.Add(new TextBlock { Text = text, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                content = sp;
            }
            var b = new Button { Content = content, Style = St(style) };
            System.Windows.Automation.AutomationProperties.SetName(b, text ?? "");
            b.Click += (o, e) => click();
            return b;
        }

        public static Button IconBtn(string glyph, string tip, Action click, double size = 15)
        {
            var b = new Button { Content = Glyph(glyph, size), Style = St("Ghost"), ToolTip = tip };
            System.Windows.Automation.AutomationProperties.SetName(b, tip ?? "");
            b.Click += (o, e) => click();
            return b;
        }

        public static StackPanel Buttons(params UIElement[] items)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items)
            {
                if (i is FrameworkElement f) f.Margin = new Thickness(0, 0, 8, 0);
                sp.Children.Add(i);
            }
            return sp;
        }

        public static Border Chip(string text, string bg = "AccentSoft", string fg = "Accent")
        {
            var b = new Border { CornerRadius = new CornerRadius(20), Padding = new Thickness(10, 3, 10, 4), Margin = new Thickness(0, 0, 6, 6) };
            b.SetResourceReference(Border.BackgroundProperty, bg);
            b.Child = Text(text, 11.5, fg, FontWeights.SemiBold);
            return b;
        }

        // ---------- inputs ----------

        public static TextBox Input(string text, double width = double.NaN)
            => new TextBox { Text = text ?? "", Style = St("Input"), Width = width, HorizontalAlignment = HorizontalAlignment.Left };

        public static Grid Search(TextBox box, string placeholder)
        {
            var g = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
            box.Padding = new Thickness(34, 10, 10, 10);
            box.FontSize = 14;
            var icon = Glyph("\uE721", 14, "SubText");
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            icon.Margin = new Thickness(13, 0, 0, 0);
            icon.IsHitTestVisible = false;
            var ph = Text(placeholder, 14, "SubText");
            ph.Margin = new Thickness(36, 0, 0, 0);
            ph.VerticalAlignment = VerticalAlignment.Center;
            ph.IsHitTestVisible = false;
            box.TextChanged += (o, e) => ph.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            g.Children.Add(box);
            g.Children.Add(icon);
            g.Children.Add(ph);
            return g;
        }

        public static CheckBox Toggle(bool value, Action<bool> changed)
        {
            var c = new CheckBox { Style = St("Toggle"), IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
            c.Checked += (o, e) => changed(true);
            c.Unchecked += (o, e) => changed(false);
            return c;
        }

        public static WrapPanel Seg(string[] labels, string[] values, string selected, Action<string> changed)
        {
            var wrap = new WrapPanel();
            var group = Guid.NewGuid().ToString("N");
            for (int i = 0; i < labels.Length; i++)
            {
                var val = values[i];
                var rb = new RadioButton { Content = labels[i], GroupName = group, Style = St("Seg"), IsChecked = val == selected };
                rb.Checked += (o, e) => changed(val);
                wrap.Children.Add(rb);
            }
            return wrap;
        }

        public static FrameworkElement Swatches(string[] colors, string selected, Action<string> changed, bool allowAuto = false, bool hexBox = true)
        {
            var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var rings = new List<(Border ring, string color)>();
            TextBox box = null;

            void Highlight(string c)
            {
                foreach (var r in rings)
                {
                    if (string.Equals(r.color, c ?? "", StringComparison.OrdinalIgnoreCase)) r.ring.SetResourceReference(Border.BorderBrushProperty, "Text");
                    else r.ring.BorderBrush = Brushes.Transparent;
                }
            }

            var list = allowAuto ? new[] { "" }.Concat(colors) : colors;
            foreach (var color in list)
            {
                var inner = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1) };
                inner.SetResourceReference(Border.BorderBrushProperty, "Line");
                if (color == "")
                {
                    inner.SetResourceReference(Border.BackgroundProperty, "Surface2");
                    inner.Child = Text("A", 11, "SubText", FontWeights.SemiBold);
                    ((TextBlock)inner.Child).HorizontalAlignment = HorizontalAlignment.Center;
                    ((TextBlock)inner.Child).VerticalAlignment = VerticalAlignment.Center;
                }
                else inner.Background = Brush(color);
                var ring = new Border
                {
                    Width = 30, Height = 30, CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(2),
                    Padding = new Thickness(2), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand,
                    ToolTip = color == "" ? "Automatic (matches the theme)" : color, Child = inner
                };
                var c = color;
                ring.MouseLeftButtonUp += (o, e) =>
                {
                    Highlight(c);
                    if (box != null) box.Text = c;
                    changed(c);
                };
                rings.Add((ring, color));
                wrap.Children.Add(ring);
            }

            if (hexBox)
            {
                box = Input(selected, 96);
                box.Margin = new Thickness(4, 0, 0, 6);
                box.ToolTip = "Any color code, like #FF5722";
                box.TextChanged += (o, e) =>
                {
                    var t = box.Text.Trim();
                    if ((allowAuto && t == "") || IsColor(t)) { Highlight(t); changed(t); }
                };
                wrap.Children.Add(box);
            }
            Highlight(selected);
            return wrap;
        }

        // ---------- cards and rows ----------

        public static StackPanel Card(Panel parent, string title = null, string desc = null)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1),
                Padding = new Thickness(22, 18, 22, 8), Margin = new Thickness(0, 0, 0, 16)
            };
            b.SetResourceReference(Border.BackgroundProperty, "Surface");
            b.SetResourceReference(Border.BorderBrushProperty, "Line");
            var sp = new StackPanel();
            var head = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            if (title != null) head.Children.Add(Text(title, 15.5, "Text", FontWeights.SemiBold));
            if (desc != null)
            {
                var d = Text(desc, 12.5, "SubText", wrap: true);
                d.Margin = new Thickness(0, 4, 0, 0);
                head.Children.Add(d);
            }
            if (title != null || desc != null) sp.Children.Add(head);
            b.Child = sp;
            parent.Children.Add(b);
            return sp;
        }

        static Border Divided(Panel card, UIElement child)
        {
            bool first = card.Children.Count == 0 || (card.Children.Count == 1 && card.Children[0] is StackPanel);
            var b = new Border
            {
                BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
                Padding = new Thickness(0, 13, 0, 13),
                Child = child
            };
            b.SetResourceReference(Border.BorderBrushProperty, "Line");
            return b;
        }

        public static void Row(Panel card, string title, string desc, FrameworkElement control)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 24, 0) };
            left.Children.Add(Text(title, 13.5));
            if (!string.IsNullOrEmpty(desc))
            {
                var d = Text(desc, 12, "SubText", wrap: true);
                d.Margin = new Thickness(0, 3, 0, 0);
                left.Children.Add(d);
            }
            g.Children.Add(left);
            if (control != null)
            {
                control.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(control, 1);
                g.Children.Add(control);
            }
            card.Children.Add(Divided(card, g));
        }

        public static void RowStacked(Panel card, string title, string desc, FrameworkElement control)
        {
            var sp = new StackPanel();
            sp.Children.Add(Text(title, 13.5));
            if (!string.IsNullOrEmpty(desc))
            {
                var d = Text(desc, 12, "SubText", wrap: true);
                d.Margin = new Thickness(0, 3, 0, 0);
                sp.Children.Add(d);
            }
            if (control != null)
            {
                control.Margin = new Thickness(0, 10, 0, 0);
                control.HorizontalAlignment = HorizontalAlignment.Left;
                sp.Children.Add(control);
            }
            card.Children.Add(Divided(card, sp));
        }

        // ---------- icons and avatars ----------

        public static Border IconTile(string url, string name, string color, double size, bool fetch)
        {
            var tile = new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.28), Background = Brush(color),
                BorderThickness = new Thickness(1),
                // soft shadow so white logo tiles stand out on a white (light mode) background
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Direction = 270, Opacity = 0.14 }
            };
            tile.SetResourceReference(Border.BorderBrushProperty, "Line");
            var g = new Grid();
            var letter = new TextBlock
            {
                Text = Initial(name), Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = Math.Max(9, size * 0.44),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            g.Children.Add(letter);
            tile.Child = g;

            if (fetch)
            {
                var image = new Image
                {
                    Width = size * 0.64, Height = size * 0.64, Visibility = Visibility.Collapsed,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                g.Children.Add(image);
                Icons.Request(url, src =>
                {
                    image.Source = src;
                    image.Visibility = Visibility.Visible;
                    tile.Background = Brushes.White;
                    letter.Visibility = Visibility.Collapsed;
                });
            }
            return tile;
        }

        /// <summary>The GitHub mark (Octicons, MIT license), drawn in the text color.</summary>
        public static FrameworkElement GitHubMark(double size)
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27.68 0 1.36.09 2 .27 1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.013 8.013 0 0 0 16 8c0-4.42-3.58-8-8-8z"),
                Stretch = Stretch.Uniform, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center
            };
            path.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Text");
            return path;
        }

        public static Border Avatar(Profile p, double size)
        {
            var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2) };
            b.SetResourceReference(Border.BackgroundProperty, "Accent");
            var g = new Grid();
            g.Children.Add(new TextBlock
            {
                Text = Initials(p?.Name), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = size * 0.38,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });
            var src = Avatars.Get(p);
            if (src != null) g.Children.Add(new Ellipse { Fill = new ImageBrush(src) { Stretch = Stretch.UniformToFill } });
            b.Child = g;
            return b;
        }

        public static string Initial(string name) =>
            string.IsNullOrWhiteSpace(name) ? "?" : name.Trim().Substring(0, 1).ToUpperInvariant();

        public static string Initials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 1 ? parts[0].Substring(0, 1).ToUpperInvariant()
                                     : (parts[0].Substring(0, 1) + parts[^1].Substring(0, 1)).ToUpperInvariant();
        }

        public static string GitHubUser(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            s = s.Trim();
            foreach (var pre in new[] { "https://github.com/", "http://github.com/", "https://www.github.com/", "www.github.com/", "github.com/", "@" })
                if (s.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) s = s.Substring(pre.Length);
            return s.Trim('/').Split('/')[0];
        }

        // ---------- misc ----------

        /// <summary>True when now is inside the quiet window, e.g. 22:00–07:00 (overnight is fine).</summary>
        public static bool InQuietHours(string from, string to)
        {
            if (!TimeSpan.TryParse(from, out var a) || !TimeSpan.TryParse(to, out var b)) return false;
            var now = DateTime.Now.TimeOfDay;
            return a <= b ? (now >= a && now < b) : (now >= a || now < b);
        }

        static readonly string[] signInHosts =
        {
            "accounts.google.com", "login.microsoftonline.com", "login.live.com", "login.microsoft.com",
            "appleid.apple.com", "facebook.com", "slack.com", "auth0.com", "okta.com", "id.atlassian.com",
            "github.com", "discord.com", "x.com", "twitter.com", "zoom.us", "notion.so", "linkedin.com"
        };

        /// <summary>Sign-in popups stay inside AppDock (so you stay logged in); other links follow your setting.</summary>
        public static bool IsSignInUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return false;
            var path = u.AbsolutePath.ToLowerInvariant();
            foreach (var h in signInHosts)
            {
                bool hostMatch = u.Host.Equals(h, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase);
                if (!hostMatch) continue;
                if (h.StartsWith("accounts.") || h.StartsWith("login.") || h.StartsWith("appleid.") || h.StartsWith("id.") || h.Contains("auth0") || h.Contains("okta")) return true;
                if (path.Contains("login") || path.Contains("oauth") || path.Contains("signin") || path.Contains("sign_in") || path.Contains("auth")) return true;
            }
            return false;
        }

        public static void OpenExternal(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return;
            if (u.Scheme != "http" && u.Scheme != "https" && u.Scheme != "mailto") return;
            try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch { }
        }
    }
}

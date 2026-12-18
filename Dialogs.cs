using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace AppDock
{
    /// <summary>Modern confirm / message boxes that match the theme.</summary>
    class Dialog : Window
    {
        TextBox input;

        Dialog(Window owner, string title, string message, string ok, string cancel, bool danger, string inputText = null)
        {
            Owner = owner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = owner != null && owner.IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;

            var sp = new StackPanel { Width = 380 };
            sp.Children.Add(Ui.Text(title, 17, "Text", FontWeights.SemiBold));
            var msg = Ui.Text(message, 13.5, "SubText", wrap: true);
            msg.Margin = new Thickness(0, 8, 0, 22);
            sp.Children.Add(msg);
            if (inputText != null)
            {
                msg.Margin = new Thickness(0, 8, 0, 12);
                input = Ui.Input(inputText, 380);
                input.FontSize = 14;
                input.Margin = new Thickness(0, 0, 0, 22);
                sp.Children.Add(input);
                Loaded += (o, e) => { input.Focus(); input.SelectAll(); };
            }

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (cancel != null)
            {
                var c = Ui.Btn(cancel, () => DialogResult = false);
                c.IsCancel = true;
                c.Margin = new Thickness(0, 0, 8, 0);
                buttons.Children.Add(c);
            }
            var okBtn = Ui.Btn(ok, () => DialogResult = true, danger ? "DangerBtn" : "PrimaryBtn");
            okBtn.IsDefault = true;
            if (cancel == null) okBtn.IsCancel = true;
            buttons.Children.Add(okBtn);
            sp.Children.Add(buttons);

            var card = new Border
            {
                CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Padding = new Thickness(26, 22, 26, 22),
                Margin = new Thickness(20), Child = sp,
                Effect = new DropShadowEffect { BlurRadius = 24, Opacity = 0.4, ShadowDepth = 4, Direction = 270 }
            };
            card.SetResourceReference(Border.BackgroundProperty, "Surface");
            card.SetResourceReference(Border.BorderBrushProperty, "Line");
            card.MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            Content = card;
        }

        public static bool Confirm(Window owner, string title, string message, string ok = "OK", bool danger = false)
            => new Dialog(owner, title, message, ok, "Cancel", danger).ShowDialog() == true;

        /// <summary>Asks for a line of text. Returns null if cancelled.</summary>
        public static string Prompt(Window owner, string title, string message, string initial, string ok = "OK")
        {
            var d = new Dialog(owner, title, message, ok, "Cancel", false, initial ?? "");
            return d.ShowDialog() == true ? d.input.Text.Trim() : null;
        }

        public static void Info(Window owner, string title, string message)
            => new Dialog(owner, title, message, "OK", null, false).ShowDialog();
    }
}

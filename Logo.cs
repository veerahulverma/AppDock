using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AppDock
{
    /// <summary>
    /// The AppDock logo: a violet rounded square holding a 2×2 dock of app tiles,
    /// one of which is an amber "new message" dot. Drawn as vectors, so it is sharp at any size.
    /// </summary>
    static class Logo
    {
        static DrawingImage image;

        public static DrawingImage Drawing => image ??= Build();

        static DrawingImage Build()
        {
            var g = new DrawingGroup();
            var bg = new LinearGradientBrush(Color.FromRgb(0x4F, 0x46, 0xE5), Color.FromRgb(0xA8, 0x55, 0xF7), new Point(0, 0), new Point(1, 1));
            g.Children.Add(new GeometryDrawing(bg, null, new RectangleGeometry(new Rect(0, 0, 100, 100), 26, 26)));

            // soft highlight on the top half
            var shine = new LinearGradientBrush(Color.FromArgb(46, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), new Point(0, 0), new Point(0, 1));
            g.Children.Add(new GeometryDrawing(shine, null, new RectangleGeometry(new Rect(0, 0, 100, 55), 26, 26)));

            var white = Brushes.White;
            g.Children.Add(new GeometryDrawing(white, null, new RectangleGeometry(new Rect(23, 23, 24, 24), 7, 7)));
            g.Children.Add(new GeometryDrawing(white, null, new RectangleGeometry(new Rect(23, 53, 24, 24), 7, 7)));
            g.Children.Add(new GeometryDrawing(white, null, new RectangleGeometry(new Rect(53, 53, 24, 24), 7, 7)));
            var amber = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
            g.Children.Add(new GeometryDrawing(amber, new Pen(white, 3.5), new EllipseGeometry(new Point(65, 35), 12.5, 12.5)));

            var img = new DrawingImage(g);
            img.Freeze();
            return img;
        }

        /// <summary>The logo as a UI element.</summary>
        public static FrameworkElement Create(double size) =>
            new Image { Source = Drawing, Width = size, Height = size, SnapsToDevicePixels = true };

        /// <summary>The logo as a bitmap, e.g. for the window icon.</summary>
        public static BitmapSource Render(int size)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) dc.DrawImage(Drawing, new Rect(0, 0, size, size));
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }

        static System.Drawing.Icon tray;

        /// <summary>The logo for the system tray.</summary>
        public static System.Drawing.Icon TrayIcon()
        {
            if (tray != null) return tray;
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Render(32)));
            using var ms = new MemoryStream();
            enc.Save(ms);
            ms.Position = 0;
            using var bmp = new System.Drawing.Bitmap(ms);
            tray = System.Drawing.Icon.FromHandle(bmp.GetHicon());
            return tray;
        }

        /// <summary>Saves the logo as a PNG (used to make the .exe icon).</summary>
        public static void SavePng(string path, int size)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Render(size)));
            using var fs = File.Create(path);
            enc.Save(fs);
        }
    }
}

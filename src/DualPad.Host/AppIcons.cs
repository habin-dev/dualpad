using System.Drawing;
using System.Drawing.Drawing2D;

namespace DualPad.Host;

/// <summary>
/// The DualPad logo for windows and the tray (rendered from tools/icons/dualpad.svg by tools/icons/render.js).
/// The tray icon is the logo with a small status dot in the corner.
/// </summary>
internal static class AppIcons
{
    private static readonly int[] TraySizes = { 16, 20, 24, 32, 40, 48 };
    private static readonly Dictionary<Color, Icon> Tray = new();
    private static Icon? _main;

    /// <summary>Window icon (title bar, task bar, Alt+Tab).</summary>
    public static Icon Main => _main ??= LoadMain();

    private static Icon LoadMain()
    {
        using var s = typeof(AppIcons).Assembly.GetManifestResourceStream("DualPad.ico");
        return s != null ? new Icon(s) : SystemIcons.Application;
    }

    /// <summary>
    /// Logo sized for the tray at the current DPI, with a status dot in <paramref name="status"/>
    /// (<see cref="Color.Empty"/>: no dot, the idle state).
    /// </summary>
    public static Icon TrayIcon(Color status)
    {
        if (Tray.TryGetValue(status, out var cached)) return cached;
        var size = SystemInformation.SmallIconSize.Width;
        var pick = TraySizes.FirstOrDefault(s => s >= size, TraySizes[^1]);
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Color.Transparent);
            using (var s = typeof(AppIcons).Assembly.GetManifestResourceStream($"tray-{pick}.png"))
            {
                if (s != null)
                {
                    using var logo = new Bitmap(s);
                    g.DrawImage(logo, 0, 0, size, size);
                }
            }
            if (!status.IsEmpty)
            {
                // Status dot, bottom right, with a dark ring so it reads on light and dark task bars.
                var d = Math.Max(6f, size * 0.42f);
                var r = new RectangleF(size - d - 0.5f, size - d - 0.5f, d, d);
                using var ring = new SolidBrush(Color.FromArgb(230, 17, 24, 39));
                using var fill = new SolidBrush(status);
                g.FillEllipse(ring, r);
                var inset = Math.Max(1f, d * 0.18f);
                g.FillEllipse(fill, RectangleF.Inflate(r, -inset, -inset));
            }
        }
        var h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        Native.DestroyIcon(h);
        Tray[status] = icon;
        return icon;
    }
}

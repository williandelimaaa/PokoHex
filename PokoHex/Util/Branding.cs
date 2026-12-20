using System;
using System.Drawing;
using System.Reflection;

namespace PokoHex;

/// <summary>The program's own icon and logo, kept inside the program file.</summary>
public static class Branding
{
    private static Icon? WindowIconCache;
    private static Image? LogoCache;
    private static Image? SplashIconCache;

    /// <summary>The icon of the windows (the title bar and the taskbar).</summary>
    public static Icon? WindowIcon => WindowIconCache ??= Load<Icon>(stream => new Icon(stream), "PokoHex.Brand.ico");

    /// <summary>The logo with the name, for the Credits window.</summary>
    public static Image? Logo => LogoCache ??= Load<Image>(stream =>
    {
        // A copy, because a picture loaded from a stream needs the stream to stay open.
        using var original = Image.FromStream(stream);
        return new Bitmap(original);
    }, "PokoHex.Brand.logo.png");

    /// <summary>The app icon without its six outline bars, for the opening screen (which draws the bars as a loading bar).</summary>
    public static Image? SplashIcon => SplashIconCache ??= Load<Image>(stream =>
    {
        using var original = Image.FromStream(stream);
        return new Bitmap(original);
    }, "PokoHex.Brand.splash-icon.png");

    private static T? Load<T>(Func<System.IO.Stream, T> create, string name) where T : class
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            return stream == null ? null : create(stream);
        }
        catch (Exception ex) when (ex is ArgumentException or System.IO.IOException or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
    }
}

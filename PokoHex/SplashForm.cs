using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// The opening screen: the hexagon of the logo floats in the middle of the screen with no window around it, and its outline fills up
/// like a loading bar while the program opens. It runs on a thread of its own, so it keeps moving while the main window is built.
/// </summary>
internal static class Splash
{
    private static SplashForm? Window;
    private static readonly ManualResetEventSlim Ready = new(false);

    /// <summary>Shows the screen (when it is turned on in the menu). Never stops the program from starting if something goes wrong.</summary>
    public static void Start()
    {
        if (!AppSettings.ShowSplash)
            return;
        try
        {
            var worker = new Thread(Run) { IsBackground = true, Name = "PokoHex splash" };
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            Ready.Wait(2000);
        }
        catch (Exception ex) when (ex is ThreadStartException or OutOfMemoryException or InvalidOperationException) { }
    }

    private static void Run()
    {
        try
        {
            var form = new SplashForm();
            Window = form;
            Ready.Set();
            Application.Run(form);
        }
        catch (Exception)
        {
            // The splash is only decoration: if it fails, the program opens without it.
            Ready.Set();
        }
    }

    /// <summary>How far the opening is (0 to 100). It only goes forward.</summary>
    public static void Report(int percent) => Window?.SetTarget(percent);

    /// <summary>The main window is ready: the bar fills up and the screen fades out.</summary>
    public static void Finish() => Window?.SetTarget(100);

    /// <summary>Something went wrong while opening: the screen goes away at once.</summary>
    public static void Abort() => Window?.RequestClose(quick: true);
}

internal sealed class SplashForm : Form
{
    private const int DesignWidth = 300, DesignHeight = 320;
    private const double FadeInMs = 250, MinimumMs = 800, PulseMs = 250, FadeOutMs = 250, QuickFadeMs = 150, GiveUpMs = 20000;

    // The six sides of the outline of the app icon, in the coordinates of the icon drawing (viewBox 4.75 -8 246.5 272), in the order the icon draws them.
    private static readonly (PointF From, PointF To, Color Color)[] Sides =
    [
        (new(128, 12), new(228, 70), Color.FromArgb(0x2b, 0xc3, 0xf0)),
        (new(228, 70), new(228, 186), Color.FromArgb(0xff, 0xa2, 0x3a)),
        (new(228, 186), new(128, 244), Color.FromArgb(0xb0, 0x7b, 0xff)),
        (new(128, 244), new(28, 186), Color.FromArgb(0xff, 0x5a, 0x3c)),
        (new(28, 186), new(28, 70), Color.FromArgb(0x5f, 0xd0, 0x2a)),
        (new(28, 70), new(128, 12), Color.FromArgb(0xff, 0x8a, 0x3d)),
    ];

    private const float IconLeft = 4.75f, IconTop = -8f, IconWidth = 246.5f, IconHeight = 272f, LineWidth = 25f;

    private readonly System.Windows.Forms.Timer Clock = new() { Interval = 16 };
    private readonly Stopwatch Watch = Stopwatch.StartNew();
    private readonly float ScaleFactor;
    private volatile int Target;
    private volatile bool QuickClose;
    private double Progress;
    private double Last;
    private bool Finishing;
    private double FinishAt;
    private double FadeLength = FadeOutMs;
    private double PulseLength = PulseMs;

    public SplashForm()
    {
        using (var screen = Graphics.FromHwnd(IntPtr.Zero))
            ScaleFactor = Math.Max(1f, screen.DpiX / 96f);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Size = new Size((int)(DesignWidth * ScaleFactor), (int)(DesignHeight * ScaleFactor));
        var area = Screen.FromPoint(Cursor.Position).Bounds;
        Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        Clock.Tick += (_, _) => Step();
    }

    public void SetTarget(int percent)
    {
        if (percent > Target)
            Target = Math.Min(100, percent);
    }

    public void RequestClose(bool quick)
    {
        QuickClose = quick;
        Target = 100;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x00080000 | 0x00000080 | 0x08000000; // layered, tool window (not in Alt+Tab), never takes the focus
            return parameters;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Last = Watch.Elapsed.TotalMilliseconds;
        Draw(0, 1, 0);
        Clock.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // Everything is drawn by Draw, into the layered window.
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        // A click on the logo skips the rest.
        QuickClose = true;
        Target = 100;
        Progress = 100;
        base.OnMouseDown(e);
    }

    private void Step()
    {
        var now = Watch.Elapsed.TotalMilliseconds;
        var dt = Math.Min(100, now - Last);
        Last = now;
        double alpha = Math.Min(1, now / FadeInMs);
        double pulse = 1;

        if (!Finishing)
        {
            var goal = Target;
            if (Progress < goal)
                Progress = Math.Min(goal, Progress + Math.Max(70, (goal - Progress) * 5) * dt / 1000);
            if ((Progress >= 99.99 && now >= MinimumMs) || now > GiveUpMs || QuickClose)
            {
                Finishing = true;
                FinishAt = now;
                if (QuickClose)
                {
                    PulseLength = 0;
                    FadeLength = QuickFadeMs;
                }
            }
        }
        if (Finishing)
        {
            var k = now - FinishAt;
            if (k < PulseLength)
            {
                alpha = 1;
                pulse = 1 + 0.05 * Math.Sin(Math.PI * k / PulseLength);
            }
            else
            {
                alpha = 1 - (k - PulseLength) / FadeLength;
                if (alpha <= 0)
                {
                    Clock.Stop();
                    base.Close();
                    return;
                }
            }
        }
        Draw((float)Progress, (float)pulse, (byte)Math.Clamp(alpha * 255, 0, 255));
    }

    private void Draw(float percent, float pulse, byte alpha)
    {
        if (!IsHandleCreated || IsDisposed)
            return;
        using var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bitmap))
            Render(g, percent, pulse);
        Present(bitmap, alpha);
    }

    private void Render(Graphics g, float percent, float pulse)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);
        g.ScaleTransform(ScaleFactor, ScaleFactor);

        // The app icon itself (the same drawing), at this size; its outline is drawn below, side by side, as the loading bar.
        const float size = 0.95f;
        var left = (DesignWidth - IconWidth * size) / 2f;
        var top = (DesignHeight - IconHeight * size) / 2f;
        PointF At(PointF p) => new((p.X - IconLeft) * size + left, (p.Y - IconTop) * size + top);
        var width = LineWidth * size;

        // The icon grows a little at the end, around its center.
        var state = g.Save();
        g.TranslateTransform(DesignWidth / 2f, top + IconHeight * size / 2f);
        g.ScaleTransform(pulse, pulse);
        g.TranslateTransform(-DesignWidth / 2f, -(top + IconHeight * size / 2f));

        var image = Branding.SplashIcon;
        if (image != null)
            g.DrawImage(image, new RectangleF(left, top, IconWidth * size, IconHeight * size));

        // The outline: each side appears already colored and grows clockwise; what has not been reached yet stays invisible.
        for (var i = 0; i < Sides.Length; i++)
        {
            var done = Math.Clamp((percent - i * 100f / Sides.Length) / (100f / Sides.Length), 0f, 1f);
            if (done <= 0)
                continue;
            var (from, to, color) = Sides[i];
            using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var start = At(from);
            var end = At(to);
            g.DrawLine(pen, start, new PointF(start.X + (end.X - start.X) * done, start.Y + (end.Y - start.Y) * done));
        }
        g.Restore(state);
    }

    // ---- Puts the picture on the screen with its own transparency ----

#pragma warning disable SYSLIB1054
    [StructLayout(LayoutKind.Sequential)]
    private struct Point32 { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Size32 { public int Width, Height; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Blend { public byte Operation, Flags, Alpha, Format; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destination, ref Point32 position, ref Size32 size, IntPtr source, ref Point32 sourcePosition, int key, ref Blend blend, int flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr handle);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
#pragma warning restore SYSLIB1054

    private void Present(Bitmap bitmap, byte alpha)
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memoryDc = CreateCompatibleDC(screenDc);
        var handle = IntPtr.Zero;
        var previous = IntPtr.Zero;
        try
        {
            handle = bitmap.GetHbitmap(Color.FromArgb(0));
            previous = SelectObject(memoryDc, handle);
            var size = new Size32 { Width = bitmap.Width, Height = bitmap.Height };
            var position = new Point32 { X = Left, Y = Top };
            var origin = new Point32();
            var blend = new Blend { Operation = 0, Flags = 0, Alpha = alpha, Format = 1 }; // AC_SRC_OVER, with the transparency of each pixel
            UpdateLayeredWindow(Handle, screenDc, ref position, ref size, memoryDc, ref origin, 0, ref blend, 2);
        }
        finally
        {
            if (handle != IntPtr.Zero)
            {
                SelectObject(memoryDc, previous);
                DeleteObject(handle);
            }
            DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Clock.Dispose();
        base.Dispose(disposing);
    }
}

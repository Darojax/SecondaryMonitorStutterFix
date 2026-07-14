using System.Drawing.Drawing2D;

namespace SecondaryMonitorStutterFix;

internal sealed class AnimatedSurfaceForm : Form
{
    private readonly Screen _targetScreen;
    private readonly SurfacePlacement _placement;
    private int _phase;

    internal AnimatedSurfaceForm(Screen targetScreen, SurfaceSpec spec)
    {
        _targetScreen = targetScreen;
        _placement = spec.Placement;

        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Black;
        ClientSize = spec.Size;
        ControlBox = false;
        DoubleBuffered = true;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        Opacity = 0.01;
        ShowIcon = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "Secondary Monitor Composition Surface";
        TopMost = true;

        PlaceOnTargetScreen();
    }

    internal long FrameCount { get; private set; }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= NativeMethods.WsExTransparent |
                                  NativeMethods.WsExToolWindow |
                                  NativeMethods.WsExNoActivate;
            return parameters;
        }
    }

    internal void ShowSurface()
    {
        Show();
        Invalidate();
    }

    internal void RenderNextFrame(bool synchronous)
    {
        _phase = (_phase + 4) % 360;
        FrameCount++;

        if (synchronous)
        {
            Refresh();
        }
        else
        {
            Invalidate();
        }
    }

    internal void SetProbeVisible(bool visible)
    {
        Opacity = visible ? 0.85 : 0.01;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var secondHue = (_phase + 180) % 360;
        using var brush = new LinearGradientBrush(
            ClientRectangle,
            ColorFromHsv(_phase, 0.8, 1.0),
            ColorFromHsv(secondHue, 0.8, 1.0),
            _phase);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }

    private void PlaceOnTargetScreen()
    {
        // Keep the test surface fully inside the target output and away from the taskbar.
        const int margin = 8;
        var area = _targetScreen.WorkingArea;
        var x = _placement is SurfacePlacement.TopLeft or SurfacePlacement.BottomLeft
            ? area.Left + margin
            : area.Right - Width - margin;
        var y = _placement is SurfacePlacement.TopLeft or SurfacePlacement.TopRight
            ? area.Top + margin
            : area.Bottom - Height - margin;
        Location = new Point(Math.Max(area.Left, x), Math.Max(area.Top, y));
    }

    private static Color ColorFromHsv(double hue, double saturation, double value)
    {
        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs(hue / 60d % 2 - 1));
        var match = value - chroma;

        (double red, double green, double blue) = hue switch
        {
            < 60 => (chroma, x, 0d),
            < 120 => (x, chroma, 0d),
            < 180 => (0d, chroma, x),
            < 240 => (0d, x, chroma),
            < 300 => (x, 0d, chroma),
            _ => (chroma, 0d, x)
        };

        return Color.FromArgb(
            (int)Math.Round((red + match) * 255),
            (int)Math.Round((green + match) * 255),
            (int)Math.Round((blue + match) * 255));
    }
}

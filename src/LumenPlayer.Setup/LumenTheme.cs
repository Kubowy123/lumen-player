using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;

namespace LumenPlayer.Setup;

/// <summary>
/// Paleta i kontrolki instalatora wzorowane na motywach Lumen Player.
/// Kolory są odczytywane z ustawień aplikacji, więc instalator dopasowuje się do
/// wybranego motywu i akcentu (a przy pierwszej instalacji używa motywu domyślnego).
/// </summary>
internal static class LumenTheme
{
    public static Color Background { get; private set; } = ParseHex("#0C0F14", Color.FromArgb(12, 15, 20));
    public static Color Elevated { get; private set; } = ParseHex("#11161D", Color.FromArgb(17, 22, 29));
    public static Color Surface { get; private set; } = ParseHex("#161C24", Color.FromArgb(22, 28, 36));
    public static Color SurfaceAlt { get; private set; } = ParseHex("#1B2430", Color.FromArgb(27, 36, 48));
    public static Color SurfaceHover { get; private set; } = ParseHex("#233040", Color.FromArgb(35, 48, 64));
    public static Color Border { get; private set; } = ParseHex("#26313D", Color.FromArgb(38, 49, 61));
    public static Color BorderStrong { get; private set; } = ParseHex("#35434F", Color.FromArgb(53, 67, 79));
    public static Color Text { get; private set; } = ParseHex("#E9EFF6", Color.FromArgb(233, 239, 246));
    public static Color TextMuted { get; private set; } = ParseHex("#93A1B0", Color.FromArgb(147, 161, 176));
    public static Color TextDim { get; private set; } = ParseHex("#647383", Color.FromArgb(100, 115, 131));
    public static Color Accent { get; private set; } = ParseHex("#FFB454", Color.FromArgb(255, 180, 84));

    public static Color AccentHover => Lighten(Accent, 0.14f);
    public static Color AccentPressed => Darken(Accent, 0.12f);
    public static Color AccentText => Luminance(Accent) > 0.62 ? Background : Color.White;
    public static Color AccentSoft => Blend(Accent, Background, 0.10f);
    public static Color AccentBorder => Blend(Accent, Background, 0.34f);
    public static Color AccentDisabled => Blend(Accent, Background, 0.34f);

    public static void Load()
    {
        var themeKey = SetupSettings.GetString("appearanceTheme");
        if (!string.IsNullOrWhiteSpace(themeKey))
        {
            ApplyPalette(themeKey);
        }

        Accent = ParseHex(SetupSettings.GetString("accentColor"), Accent);
    }

    private static void ApplyPalette(string key)
    {
        string[] colors;
        switch (key.Trim().ToLowerInvariant())
        {
            case "oled":
                colors = ["#000000", "#050607", "#0A0C0E", "#101316", "#181C20", "#22272C", "#333A41"];
                break;
            case "graphite":
                colors = ["#101113", "#16181B", "#1C1F23", "#24282D", "#2D3239", "#363C44", "#4A525C"];
                break;
            case "navy":
                colors = ["#080E1C", "#0C1426", "#111C33", "#172441", "#1F3056", "#25375C", "#324A78"];
                break;
            case "forest":
                colors = ["#07110D", "#0A1812", "#0F2219", "#152E22", "#1C3B2C", "#244A37", "#2F5F47"];
                break;
            default:
                colors = ["#0C0F14", "#11161D", "#161C24", "#1B2430", "#233040", "#26313D", "#35434F"];
                break;
        }

        Background = ParseHex(colors[0], Background);
        Elevated = ParseHex(colors[1], Elevated);
        Surface = ParseHex(colors[2], Surface);
        SurfaceAlt = ParseHex(colors[3], SurfaceAlt);
        SurfaceHover = ParseHex(colors[4], SurfaceHover);
        Border = ParseHex(colors[5], Border);
        BorderStrong = ParseHex(colors[6], BorderStrong);
    }

    public static Color ParseHex(string? text, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        var value = text.Trim().TrimStart('#');
        if (value.Length == 8)
        {
            value = value[2..];
        }

        if (value.Length != 6 ||
            !int.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return fallback;
        }

        return Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
    }

    public static Color Blend(Color foreground, Color background, float alpha)
    {
        alpha = Math.Clamp(alpha, 0f, 1f);
        return Color.FromArgb(
            (int)(foreground.R * alpha + background.R * (1 - alpha)),
            (int)(foreground.G * alpha + background.G * (1 - alpha)),
            (int)(foreground.B * alpha + background.B * (1 - alpha)));
    }

    public static Color Lighten(Color color, float amount) => Blend(Color.White, color, amount);

    public static Color Darken(Color color, float amount) => Blend(Color.Black, color, amount);

    private static double Luminance(Color color) =>
        (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;

    public static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        if (diameter <= 1f)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>Zaokrąglony panel-karta z tłem i obramowaniem.</summary>
internal sealed class LumenCard : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = LumenTheme.Surface;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = LumenTheme.Border;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float CornerRadius { get; set; } = 10f;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float BorderWidth { get; set; } = 1f;

    public LumenCard()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = LumenTheme.Background;
        DoubleBuffered = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e) =>
        e.Graphics.Clear(Parent?.BackColor ?? LumenTheme.Background);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(
            BorderWidth / 2f,
            BorderWidth / 2f,
            Width - BorderWidth - 0.5f,
            Height - BorderWidth - 0.5f);

        using var path = LumenTheme.Rounded(rect, CornerRadius);
        using (var fill = new SolidBrush(FillColor))
        {
            graphics.FillPath(fill, path);
        }

        if (BorderWidth > 0)
        {
            using var pen = new Pen(BorderColor, BorderWidth);
            graphics.DrawPath(pen, path);
        }
    }
}

/// <summary>Przycisk w stylu Lumen: akcentowany (primary) albo powierzchniowy.</summary>
internal sealed class LumenButton : Button
{
    private bool _hover;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Primary { get; set; } = true;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 9;

    public LumenButton()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI Semibold", 9.75F);
        TabStop = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e) =>
        e.Graphics.Clear(Parent?.BackColor ?? LumenTheme.Background);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

        Color fill;
        Color border;
        Color foreground;
        if (!Enabled)
        {
            fill = LumenTheme.Surface;
            border = LumenTheme.Border;
            foreground = LumenTheme.TextDim;
        }
        else if (Primary)
        {
            fill = _pressed
                ? LumenTheme.AccentPressed
                : _hover ? LumenTheme.AccentHover : LumenTheme.Accent;
            border = fill;
            foreground = LumenTheme.AccentText;
        }
        else
        {
            fill = _pressed
                ? LumenTheme.SurfaceAlt
                : _hover ? LumenTheme.SurfaceHover : LumenTheme.Surface;
            border = _hover ? LumenTheme.BorderStrong : LumenTheme.Border;
            foreground = LumenTheme.Text;
        }

        using (var path = LumenTheme.Rounded(rect, CornerRadius))
        {
            using (var brush = new SolidBrush(fill))
            {
                graphics.FillPath(brush, path);
            }

            if (border != fill)
            {
                using var pen = new Pen(border);
                graphics.DrawPath(pen, path);
            }
        }

        if (Focused && ShowFocusCues)
        {
            using var focusPath = LumenTheme.Rounded(
                RectangleF.Inflate(rect, -3f, -3f),
                Math.Max(2f, CornerRadius - 2f));
            using var focusPen = new Pen(Color.FromArgb(150, foreground))
            {
                DashStyle = DashStyle.Dot
            };
            graphics.DrawPath(focusPen, focusPath);
        }

        TextRenderer.DrawText(
            graphics,
            Text,
            Font,
            Rectangle.Round(rect),
            foreground,
            TextFormatFlags.HorizontalCenter |
            TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }

        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Invalidate();
        base.OnEnabledChanged(e);
    }
}

/// <summary>Pole wyboru rysowane w ciemnym motywie.</summary>
internal sealed class LumenCheckBox : CheckBox
{
    private const int BoxSize = 18;

    public LumenCheckBox()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        AutoSize = false;
        Height = 24;
        ForeColor = LumenTheme.Text;
        BackColor = LumenTheme.Background;
        Font = new Font("Segoe UI", 9F);
        Cursor = Cursors.Hand;
    }

    protected override void OnPaintBackground(PaintEventArgs e) =>
        e.Graphics.Clear(BackColor);

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var graphics = pevent.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(BackColor);

        var boxTop = (Height - BoxSize) / 2f;
        var boxRect = new RectangleF(0.5f, boxTop, BoxSize - 1f, BoxSize - 1f);

        using (var path = LumenTheme.Rounded(boxRect, 5f))
        {
            using (var fill = new SolidBrush(Checked ? LumenTheme.Accent : LumenTheme.Surface))
            {
                graphics.FillPath(fill, path);
            }

            if (!Checked)
            {
                using var border = new Pen(LumenTheme.BorderStrong);
                graphics.DrawPath(border, path);
            }
        }

        if (Checked)
        {
            using var checkPen = new Pen(LumenTheme.AccentText, 2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            graphics.DrawLines(checkPen,
            [
                new PointF(boxRect.X + 4f, boxRect.Y + 9f),
                new PointF(boxRect.X + 7.5f, boxRect.Y + 12.5f),
                new PointF(boxRect.X + 14f, boxRect.Y + 5.5f)
            ]);
        }

        var textRect = new Rectangle(
            BoxSize + 9,
            0,
            Math.Max(0, Width - BoxSize - 9),
            Height);

        TextRenderer.DrawText(
            graphics,
            Text,
            Font,
            textRect,
            Enabled ? LumenTheme.Text : LumenTheme.TextDim,
            TextFormatFlags.Left |
            TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix);
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        Invalidate();
        base.OnCheckedChanged(e);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        Invalidate();
        base.OnMouseEnter(e);
    }
}

/// <summary>Smukły pasek postępu z zaokrąglonym wypełnieniem akcentu.</summary>
internal sealed class LumenProgressBar : Control
{
    private int _value;
    private int _maximum = 100;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(1, value);
            _value = Math.Min(_value, _maximum);
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, 0, Maximum);
            if (clamped == _value)
            {
                return;
            }

            _value = clamped;
            Invalidate();
        }
    }

    public LumenProgressBar()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = LumenTheme.Background;
        Height = 8;
    }

    protected override void OnPaintBackground(PaintEventArgs e) =>
        e.Graphics.Clear(Parent?.BackColor ?? LumenTheme.Background);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var track = new RectangleF(0, 0, Width, Height);
        using (var trackPath = LumenTheme.Rounded(track, Height / 2f))
        using (var trackBrush = new SolidBrush(LumenTheme.SurfaceAlt))
        {
            graphics.FillPath(trackBrush, trackPath);
        }

        if (_value <= 0)
        {
            return;
        }

        var width = Math.Max(Height, Width * (_value / (float)Maximum));
        var fill = new RectangleF(0, 0, width, Height);
        using var fillPath = LumenTheme.Rounded(fill, Height / 2f);
        using var fillBrush = new SolidBrush(LumenTheme.Accent);
        graphics.FillPath(fillBrush, fillPath);
    }
}

/// <summary>Okrągła plakietka z symbolem potwierdzenia na ekranie końcowym.</summary>
internal sealed class LumenBadge : Control
{
    public LumenBadge()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = LumenTheme.Background;
    }

    protected override void OnPaintBackground(PaintEventArgs e) =>
        e.Graphics.Clear(Parent?.BackColor ?? LumenTheme.Background);

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var size = Math.Min(Width, Height);
        var center = new PointF(Width / 2f, Height / 2f);
        var radius = size / 2f - 1f;
        var circle = new RectangleF(center.X - radius, center.Y - radius, radius * 2f, radius * 2f);

        using (var fill = new SolidBrush(LumenTheme.AccentSoft))
        {
            graphics.FillEllipse(fill, circle);
        }

        using (var border = new Pen(LumenTheme.AccentBorder, 1.25f))
        {
            graphics.DrawEllipse(border, circle);
        }

        using var check = new Pen(LumenTheme.Accent, Math.Max(2.4f, size * 0.065f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        graphics.DrawLines(check,
        [
            new PointF(center.X - size * 0.20f, center.Y + size * 0.01f),
            new PointF(center.X - size * 0.05f, center.Y + size * 0.16f),
            new PointF(center.X + size * 0.22f, center.Y - size * 0.14f)
        ]);
    }
}

/// <summary>Ciemny pasek tytułu okna dopasowany do motywu (Windows 10/11).</summary>
internal static class WindowChrome
{
    private const int DwmwaUseImmersiveDarkModeLegacy = 19;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void ApplyDarkTitleBar(Form form)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            return;
        }

        var enabled = 1;
        if (DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
        {
            _ = DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkModeLegacy, ref enabled, sizeof(int));
        }

        // Windows 11: pełna kolorystyka paska tytułu i obramowania.
        var caption = ToColorRef(LumenTheme.Elevated);
        _ = DwmSetWindowAttribute(form.Handle, DwmwaCaptionColor, ref caption, sizeof(int));
        var border = ToColorRef(LumenTheme.Border);
        _ = DwmSetWindowAttribute(form.Handle, DwmwaBorderColor, ref border, sizeof(int));
        var text = ToColorRef(LumenTheme.Text);
        _ = DwmSetWindowAttribute(form.Handle, DwmwaTextColor, ref text, sizeof(int));
    }

    private static int ToColorRef(Color color) =>
        color.R | (color.G << 8) | (color.B << 16);
}

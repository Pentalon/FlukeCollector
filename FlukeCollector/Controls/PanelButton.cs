using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace FlukeCollector.Controls;

internal enum KeyStyle
{
    Dark,
    Soft,
    Light,
    Accent,
    Power,
}

/// <summary>
/// Front panel key. Draws itself and derives the font size from its own size,
/// so it scales with the window.
/// </summary>
internal sealed class PanelButton : Button
{
    private bool _hover;
    private bool _pressed;
    private bool _lit;

    public PanelButton(string text, KeyStyle style = KeyStyle.Dark)
    {
        Text = text;
        KeyStyle = style;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        TabStop = false;
        SetStyle(ControlStyles.Selectable, false);
        SetStyle(ControlStyles.UserPaint
                 | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
    }

    public KeyStyle KeyStyle { get; }

    /// <summary>Highlights the key, e.g. the active measurement function.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Lit
    {
        get => _lit;
        set
        {
            if (_lit != value)
            {
                _lit = value;
                Invalidate();
            }
        }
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
        _pressed = true;
        Invalidate();
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        Graphics g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.Clear(Parent?.BackColor ?? PanelTheme.Body);

        // Gap around the key is part of the control, so it scales too.
        float gapX = Width * 0.10f;
        float gapY = Height * 0.14f;
        var face = new RectangleF(gapX, gapY, Width - 2 * gapX, Height - 2 * gapY);
        if (face.Width < 4 || face.Height < 4)
        {
            return;
        }

        (Color back, Color fore) = KeyStyle switch
        {
            KeyStyle.Soft => (PanelTheme.KeySoft, PanelTheme.KeySoftText),
            KeyStyle.Light => (PanelTheme.KeyLight, PanelTheme.KeyLightText),
            KeyStyle.Accent => (PanelTheme.KeyAccent, PanelTheme.KeyAccentText),
            KeyStyle.Power => (PanelTheme.KeyLight, PanelTheme.KeyLightText),
            _ => (PanelTheme.KeyDark, PanelTheme.KeyDarkText),
        };

        if (_pressed)
        {
            back = ControlPaint.Dark(back, 0.15f);
            face.Offset(0, Math.Max(1f, Height * 0.02f));
        }
        else if (_hover)
        {
            back = ControlPaint.Light(back, 0.35f);
        }

        float radius = Math.Min(face.Width, face.Height) * 0.22f;
        using GraphicsPath path = RoundedRect(face, radius);
        using (var brush = new SolidBrush(back))
        {
            g.FillPath(brush, path);
        }

        float borderWidth = Math.Max(1f, Height * 0.03f);
        Color borderColor = PanelTheme.KeyBorder;
        if (_lit)
        {
            borderColor = KeyStyle == KeyStyle.Power ? PanelTheme.KeyPowerOn : PanelTheme.Vfd;
            borderWidth *= 2.2f;
        }

        using (var pen = new Pen(borderColor, borderWidth))
        {
            g.DrawPath(pen, path);
        }

        DrawLabel(g, face, fore);
    }

    private void DrawLabel(Graphics g, RectangleF face, Color fore)
    {
        if (string.IsNullOrEmpty(Text))
        {
            return;
        }

        int lines = Text.Split('\n').Length;
        float px = Math.Min(face.Height * (lines == 1 ? 0.40f : 0.30f), face.Width * 0.30f);
        px = Math.Max(6f, px);

        using var format = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };

        // Shrink until the label fits into the key.
        Font font = new(PanelTheme.LabelFont, px, FontStyle.Bold, GraphicsUnit.Pixel);
        try
        {
            for (int i = 0; i < 12; i++)
            {
                SizeF size = g.MeasureString(Text, font, PointF.Empty, format);
                if (size.Width <= face.Width * 0.94f && size.Height <= face.Height * 0.94f)
                {
                    break;
                }

                px = Math.Max(5f, px * 0.9f);
                font.Dispose();
                font = new Font(PanelTheme.LabelFont, px, FontStyle.Bold, GraphicsUnit.Pixel);
            }

            using var brush = new SolidBrush(fore);
            g.DrawString(Text, font, brush, face, format);
        }
        finally
        {
            font.Dispose();
        }
    }

    internal static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = Math.Max(1f, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

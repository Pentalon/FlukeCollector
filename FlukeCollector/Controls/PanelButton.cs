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

    /// <summary>Round green key with power symbol, no text.</summary>
    Power,

    /// <summary>Gear icon without key face, no text.</summary>
    Gear,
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

        if (KeyStyle == KeyStyle.Power)
        {
            PaintPowerKey(g);
            return;
        }

        if (KeyStyle == KeyStyle.Gear)
        {
            PaintGear(g);
            return;
        }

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
            borderColor = PanelTheme.Vfd;
            borderWidth *= 2.2f;
        }

        using (var pen = new Pen(borderColor, borderWidth))
        {
            g.DrawPath(pen, path);
        }

        DrawLabel(g, face, fore);
    }

    /// <summary>Round green key with the power symbol.</summary>
    private void PaintPowerKey(Graphics g)
    {
        float d = Math.Min(Width, Height) * 0.74f;
        if (d < 6)
        {
            return;
        }

        float cx = Width / 2f;
        float cy = Height / 2f + (_pressed ? Math.Max(1f, Height * 0.02f) : 0f);
        var circle = new RectangleF(cx - d / 2, cy - d / 2, d, d);

        Color back = _lit ? PanelTheme.KeyPowerOn : PanelTheme.KeyPowerOff;
        if (_pressed)
        {
            back = ControlPaint.Dark(back, 0.10f);
        }
        else if (_hover)
        {
            back = ControlPaint.Light(back, 0.35f);
        }

        using (var brush = new SolidBrush(back))
        {
            g.FillEllipse(brush, circle);
        }

        using (var border = new Pen(PanelTheme.KeyBorder, Math.Max(1f, d * 0.04f)))
        {
            g.DrawEllipse(border, circle);
        }

        // Power symbol: open ring with a vertical bar in the gap.
        float ring = d * 0.44f;
        var arc = new RectangleF(cx - ring / 2, cy - ring / 2 + d * 0.03f, ring, ring);
        using var pen = new Pen(PanelTheme.KeyPowerGlyph, Math.Max(1.5f, d * 0.085f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        g.DrawArc(pen, arc, -55f, 290f);
        g.DrawLine(pen, cx, arc.Top - d * 0.06f, cx, arc.Top + ring * 0.42f);
    }

    /// <summary>Gear icon, drawn directly on the panel.</summary>
    private void PaintGear(Graphics g)
    {
        float d = Math.Min(Width, Height) * 0.70f;
        if (d < 6)
        {
            return;
        }

        float cx = Width / 2f;
        float cy = Height / 2f + (_pressed ? Math.Max(1f, Height * 0.02f) : 0f);
        float outer = d / 2f;
        float inner = outer * 0.74f;
        float hole = outer * 0.36f;

        const int Teeth = 8;
        double step = 2 * Math.PI / Teeth;
        var points = new PointF[Teeth * 4];
        for (int i = 0; i < Teeth; i++)
        {
            double a = i * step;
            points[i * 4] = Polar(cx, cy, inner, a - 0.32 * step);
            points[i * 4 + 1] = Polar(cx, cy, outer, a - 0.19 * step);
            points[i * 4 + 2] = Polar(cx, cy, outer, a + 0.19 * step);
            points[i * 4 + 3] = Polar(cx, cy, inner, a + 0.32 * step);
        }

        // Alternate fill mode punches the hole out of the gear.
        using var path = new GraphicsPath(FillMode.Alternate);
        path.AddPolygon(points);
        path.AddEllipse(cx - hole, cy - hole, 2 * hole, 2 * hole);

        Color color = PanelTheme.GearIcon;
        if (_pressed)
        {
            color = ControlPaint.Dark(color, 0.20f);
        }
        else if (_hover)
        {
            color = ControlPaint.Light(color, 0.90f);
        }

        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    private static PointF Polar(float cx, float cy, float radius, double angle) =>
        new(cx + (float)(radius * Math.Cos(angle)), cy + (float)(radius * Math.Sin(angle)));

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

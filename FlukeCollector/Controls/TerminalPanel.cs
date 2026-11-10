using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace FlukeCollector.Controls;

internal enum TerminalSelection
{
    Unknown,
    Front,
    Rear,
}

/// <summary>
/// Left part of the front panel with the input jacks. Display only:
/// the jacks cannot be switched over LAN, the FRONT/REAR state can be shown.
/// </summary>
internal sealed class TerminalPanel : Control
{
    private TerminalSelection _selection = TerminalSelection.Unknown;

    public TerminalPanel()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        SetStyle(ControlStyles.UserPaint
                 | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TerminalSelection Selection
    {
        get => _selection;
        set
        {
            if (_selection != value)
            {
                _selection = value;
                Invalidate();
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.Clear(Parent?.BackColor ?? PanelTheme.Body);

        float w = Width;
        float h = Height;
        if (w < 20 || h < 20)
        {
            return;
        }

        float px = Math.Max(6f, h * 0.045f);
        using var bold = new Font(PanelTheme.LabelFont, px, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font(PanelTheme.LabelFont, px * 0.8f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var textBrush = new SolidBrush(PanelTheme.KeyLightText);
        using var redBrush = new SolidBrush(PanelTheme.JackRed);
        using var center = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };

        float colInput = w * 0.30f;
        float colSense = w * 0.68f;
        float jack = Math.Min(w * 0.17f, h * 0.15f);

        // Column titles
        g.DrawString("INPUT", bold, textBrush, new RectangleF(colInput - w * 0.25f, h * 0.03f, w * 0.5f, px * 1.4f), center);
        g.DrawString("SENSE", bold, textBrush, new RectangleF(colSense - w * 0.25f, h * 0.03f, w * 0.5f, px * 1.4f), center);
        g.DrawString("V Ω", small, textBrush, new RectangleF(colInput - w * 0.25f, h * 0.03f + px * 1.3f, w * 0.5f, px * 1.2f), center);
        g.DrawString("4W Ω", small, textBrush, new RectangleF(colSense - w * 0.25f, h * 0.03f + px * 1.3f, w * 0.5f, px * 1.2f), center);

        // Upper four jacks
        DrawJack(g, colInput, h * 0.30f, jack, PanelTheme.JackRed);
        DrawJack(g, colSense, h * 0.30f, jack, PanelTheme.JackRed);
        DrawJack(g, colInput, h * 0.50f, jack, PanelTheme.JackBlack);
        DrawJack(g, colSense, h * 0.50f, jack, PanelTheme.JackBlack);
        g.DrawString("HI", bold, redBrush, new RectangleF(w * 0.84f, h * 0.30f - px, w * 0.16f, px * 2), center);
        g.DrawString("LO", bold, textBrush, new RectangleF(w * 0.84f, h * 0.50f - px, w * 0.16f, px * 2), center);

        // Current jacks
        DrawJack(g, colInput, h * 0.70f, jack, PanelTheme.JackRed);
        DrawJack(g, colSense, h * 0.70f, jack, PanelTheme.JackRed);
        g.DrawString("400mA", small, redBrush, new RectangleF(colInput - w * 0.25f, h * 0.70f + jack * 0.55f, w * 0.5f, px * 1.2f), center);
        g.DrawString("10A", bold, redBrush, new RectangleF(colSense - w * 0.25f, h * 0.70f + jack * 0.55f, w * 0.5f, px * 1.2f), center);

        // FRONT / REAR indicator
        DrawSelector(g, colInput, h * 0.92f, w * 0.30f, h * 0.085f, "REAR", _selection == TerminalSelection.Rear, bold);
        DrawSelector(g, colSense, h * 0.92f, w * 0.30f, h * 0.085f, "FRONT", _selection == TerminalSelection.Front, bold);
    }

    private static void DrawJack(Graphics g, float cx, float cy, float diameter, Color color)
    {
        var outer = new RectangleF(cx - diameter / 2, cy - diameter / 2, diameter, diameter);
        var inner = RectangleF.Inflate(outer, -diameter * 0.30f, -diameter * 0.30f);
        using var ring = new SolidBrush(color);
        using var hole = new SolidBrush(Color.FromArgb(15, 15, 15));
        using var pen = new Pen(PanelTheme.BodyDark, Math.Max(1f, diameter * 0.05f));
        g.FillEllipse(ring, outer);
        g.DrawEllipse(pen, outer);
        g.FillEllipse(hole, inner);
    }

    private static void DrawSelector(Graphics g, float cx, float cy, float width, float height, string text, bool active, Font font)
    {
        var box = new RectangleF(cx - width / 2, cy - height / 2, width, height);
        using GraphicsPath path = PanelButton.RoundedRect(box, height * 0.3f);
        using var back = new SolidBrush(active ? PanelTheme.KeyDark : PanelTheme.KeyLight);
        using var fore = new SolidBrush(active ? PanelTheme.Vfd : PanelTheme.BodyDark);
        using var pen = new Pen(PanelTheme.BodyDark, Math.Max(1f, height * 0.06f));
        using var center = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };
        g.FillPath(back, path);
        g.DrawPath(pen, path);
        g.DrawString(text, font, fore, box, center);
    }
}

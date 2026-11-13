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
        using var rightAligned = new StringFormat
        {
            Alignment = StringAlignment.Far,
            LineAlignment = StringAlignment.Center,
        };
        using var leftAligned = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
        };

        // Two columns of jacks. The FRONT / REAR buttons below have the same
        // diameter as the jacks and sit in the same columns.
        float colInput = w * 0.30f;
        float colSense = w * 0.68f;
        float jack = Math.Min(w * 0.17f, h * 0.15f);
        float row1 = h * 0.28f;
        float row2 = h * 0.46f;
        float row3 = h * 0.64f;
        float labelRow = h * 0.775f;
        float buttonRow = h * 0.89f;

        // Column titles
        g.DrawString("INPUT", bold, textBrush, new RectangleF(colInput - w * 0.25f, h * 0.03f, w * 0.5f, px * 1.4f), center);
        g.DrawString("SENSE", bold, textBrush, new RectangleF(colSense - w * 0.25f, h * 0.03f, w * 0.5f, px * 1.4f), center);
        g.DrawString("V Ω", small, textBrush, new RectangleF(colInput - w * 0.25f, h * 0.03f + px * 1.3f, w * 0.5f, px * 1.2f), center);
        g.DrawString("4W Ω", small, textBrush, new RectangleF(colSense - w * 0.25f, h * 0.03f + px * 1.3f, w * 0.5f, px * 1.2f), center);

        // Voltage / resistance jacks
        DrawJack(g, colInput, row1, jack, PanelTheme.JackRed);
        DrawJack(g, colSense, row1, jack, PanelTheme.JackRed);
        DrawJack(g, colInput, row2, jack, PanelTheme.JackBlack);
        DrawJack(g, colSense, row2, jack, PanelTheme.JackBlack);
        g.DrawString("HI", bold, redBrush, new RectangleF(w * 0.84f, row1 - px, w * 0.16f, px * 2), center);
        g.DrawString("LO", bold, textBrush, new RectangleF(w * 0.84f, row2 - px, w * 0.16f, px * 2), center);

        // Current jacks, labelled at the sides like on the meter
        DrawJack(g, colInput, row3, jack, PanelTheme.JackRed);
        DrawJack(g, colSense, row3, jack, PanelTheme.JackRed);
        float gap = jack * 0.12f;
        g.DrawString("400\nmA", small, redBrush, new RectangleF(0, row3 - px * 1.3f, colInput - jack / 2 - gap, px * 2.6f), rightAligned);
        float rightOfSense = colSense + jack / 2 + gap;
        g.DrawString("10A", bold, redBrush, new RectangleF(rightOfSense, row3 - px, w - rightOfSense, px * 2), leftAligned);

        // FRONT / REAR: label above, round button below
        g.DrawString("REAR", bold, textBrush, new RectangleF(colInput - w * 0.25f, labelRow - px * 0.7f, w * 0.5f, px * 1.4f), center);
        g.DrawString("FRONT", bold, textBrush, new RectangleF(colSense - w * 0.25f, labelRow - px * 0.7f, w * 0.5f, px * 1.4f), center);
        DrawRoundButton(g, colInput, buttonRow, jack, _selection == TerminalSelection.Rear);
        DrawRoundButton(g, colSense, buttonRow, jack, _selection == TerminalSelection.Front);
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

    /// <summary>Round push button in the size of a jack. The selected one is drawn pressed with a lit ring.</summary>
    private static void DrawRoundButton(Graphics g, float cx, float cy, float diameter, bool active)
    {
        // Collar around the button
        var collar = new RectangleF(cx - diameter / 2, cy - diameter / 2, diameter, diameter);
        using var collarBrush = new SolidBrush(PanelTheme.KeyLight);
        using var collarPen = new Pen(PanelTheme.BodyDark, Math.Max(1f, diameter * 0.05f));
        g.FillEllipse(collarBrush, collar);
        g.DrawEllipse(collarPen, collar);

        // Button cap
        var cap = RectangleF.Inflate(collar, -diameter * 0.13f, -diameter * 0.13f);
        using var capBrush = new SolidBrush(active ? PanelTheme.BodyDark : PanelTheme.Body);
        using var capPen = new Pen(active ? PanelTheme.Vfd : PanelTheme.BodyDark, Math.Max(1f, diameter * (active ? 0.07f : 0.04f)));
        g.FillEllipse(capBrush, cap);
        g.DrawEllipse(capPen, cap);
    }
}

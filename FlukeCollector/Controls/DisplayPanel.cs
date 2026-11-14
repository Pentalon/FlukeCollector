using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using FlukeCollector.Menus;

namespace FlukeCollector.Controls;

/// <summary>
/// The display of the front panel: bezel with header, big reading, unit,
/// annunciators and the five softkey labels. Everything is drawn relative
/// to the control size.
/// </summary>
internal sealed class DisplayPanel : Control
{
    /// <summary>Number of key columns below the display (BACK, F1..F5, MEMORY).</summary>
    public const int KeyColumns = 7;

    private readonly SoftkeyLabel[] _softkeys = new SoftkeyLabel[5];
    private string _valueText = "-.------";
    private string _unitText = string.Empty;
    private string _statusText = string.Empty;
    private string _rangeText = string.Empty;
    private string _secondaryText = string.Empty;
    private string _headerTitle = "FlukeCollector";
    private string _headerSubtitle = string.Empty;
    private bool _isError;

    // Tooltip for softkey labels that carry an explanation.
    private readonly ToolTip _toolTip = new();
    private int _tipIndex = -1;

    public DisplayPanel()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        SetStyle(ControlStyles.UserPaint
                 | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
    }

    /// <summary>The reading, or a message such as "Connection lost".</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string ValueText { get => _valueText; set => Set(ref _valueText, value); }

    /// <summary>Unit right of the reading, e.g. "V DC".</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string UnitText { get => _unitText; set => Set(ref _unitText, value); }

    /// <summary>Small text top left, e.g. "REMOTE".</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string StatusText { get => _statusText; set => Set(ref _statusText, value); }

    /// <summary>Small text top right, e.g. "AUTO 10 V".</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string RangeText { get => _rangeText; set => Set(ref _rangeText, value); }

    /// <summary>
    /// The second measurement, e.g. "2ND   18.04 µV AC". Shown as a line of
    /// its own above the reading. Empty when there is none.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SecondaryText { get => _secondaryText; set => Set(ref _secondaryText, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string HeaderTitle { get => _headerTitle; set => Set(ref _headerTitle, value); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string HeaderSubtitle { get => _headerSubtitle; set => Set(ref _headerSubtitle, value); }

    /// <summary>Draws the reading in red.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsError
    {
        get => _isError;
        set
        {
            if (_isError != value)
            {
                _isError = value;
                Invalidate();
            }
        }
    }

    /// <summary>Sets the labels above F1..F5. Missing entries are cleared.</summary>
    public void SetSoftkeys(params SoftkeyLabel[] labels)
    {
        for (int i = 0; i < _softkeys.Length; i++)
        {
            _softkeys[i] = i < labels.Length ? labels[i] : SoftkeyLabel.None;
        }

        // The labels changed under the mouse: the tooltip is found anew with the next move.
        _tipIndex = -1;
        _toolTip.SetToolTip(this, string.Empty);
        Invalidate();
    }

    private void Set(ref string field, string value)
    {
        value ??= string.Empty;
        if (field != value)
        {
            field = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.Clear(Parent?.BackColor ?? PanelTheme.Body);

        if (Width < 20 || Height < 20)
        {
            return;
        }

        // Bezel
        var bezel = new RectangleF(0, 0, Width - 1, Height - 1);
        using (GraphicsPath bezelPath = PanelButton.RoundedRect(bezel, Height * 0.05f))
        using (var bezelBrush = new SolidBrush(PanelTheme.Bezel))
        {
            g.FillPath(bezelBrush, bezelPath);
        }

        float headerHeight = Height * 0.15f;
        float sideGap = Width * 0.025f;
        DrawHeader(g, new RectangleF(sideGap, 0, Width - 2 * sideGap, headerHeight));

        // Screen
        RectangleF screen = ScreenBounds();
        using (var screenBrush = new SolidBrush(PanelTheme.Screen))
        {
            g.FillRectangle(screenBrush, screen);
        }

        DrawAnnunciators(g, screen);
        DrawReading(g, screen);
        DrawSoftkeys(g, screen);
    }

    private void DrawHeader(Graphics g, RectangleF area)
    {
        float px = Math.Max(6f, area.Height * 0.50f);
        using var titleFont = new Font(PanelTheme.LabelFont, px, FontStyle.Bold, GraphicsUnit.Pixel);
        using var subFont = new Font(PanelTheme.LabelFont, px * 0.72f, FontStyle.Italic, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(PanelTheme.BezelText);
        using var format = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center };

        g.DrawString(_headerTitle, titleFont, brush, area, format);
        float titleWidth = g.MeasureString(_headerTitle, titleFont).Width;
        var subArea = new RectangleF(area.X + titleWidth + px * 0.6f, area.Y, area.Width - titleWidth - px * 0.6f, area.Height);
        if (subArea.Width > 10)
        {
            g.DrawString(_headerSubtitle, subFont, brush, subArea, format);
        }
    }

    private void DrawAnnunciators(Graphics g, RectangleF screen)
    {
        float px = Math.Max(6f, screen.Height * 0.085f);
        using var font = new Font(PanelTheme.DisplayFont, px, FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(PanelTheme.VfdDim);
        var area = new RectangleF(screen.X + px * 0.6f, screen.Y + px * 0.4f, screen.Width - px * 1.2f, px * 1.4f);

        using var left = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Near };
        using var right = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Far };
        g.DrawString(_statusText, font, brush, area, left);
        g.DrawString(_rangeText, font, brush, area, right);
    }

    private void DrawReading(Graphics g, RectangleF screen)
    {
        // Area between annunciators (top) and softkey labels (bottom). A
        // second measurement takes a line at the top of it.
        bool hasSecondary = _secondaryText.Length > 0 && !_isError;
        float top = hasSecondary ? 0.29f : 0.16f;
        var area = new RectangleF(
            screen.X + screen.Width * 0.03f,
            screen.Y + screen.Height * top,
            screen.Width * 0.94f,
            screen.Height * (0.72f - top));

        if (hasSecondary)
        {
            float px = Math.Max(6f, screen.Height * 0.105f);
            using var secondaryFont = new Font(PanelTheme.DisplayFont, px, FontStyle.Bold, GraphicsUnit.Pixel);
            using var secondaryBrush = new SolidBrush(PanelTheme.Vfd);
            using var right = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
            var line = new RectangleF(area.X, screen.Y + screen.Height * 0.165f, area.Width, screen.Height * 0.125f);
            g.DrawString(_secondaryText, secondaryFont, secondaryBrush, line, right);
        }

        Color color = _isError ? PanelTheme.Error : PanelTheme.Vfd;
        using var brush = new SolidBrush(color);
        using var format = new StringFormat(StringFormatFlags.NoWrap);

        float valuePx = Math.Max(8f, area.Height * 0.92f);
        float unitPx = valuePx * 0.36f;
        bool hasUnit = _unitText.Length > 0 && !_isError;

        // Shrink until reading plus unit fit into the width.
        Font valueFont = new(PanelTheme.DisplayFont, valuePx, FontStyle.Bold, GraphicsUnit.Pixel);
        Font unitFont = new(PanelTheme.DisplayFont, unitPx, FontStyle.Bold, GraphicsUnit.Pixel);
        try
        {
            SizeF valueSize = SizeF.Empty;
            SizeF unitSize = SizeF.Empty;
            for (int i = 0; i < 20; i++)
            {
                valueSize = g.MeasureString(_valueText, valueFont, PointF.Empty, format);
                unitSize = hasUnit ? g.MeasureString(_unitText, unitFont, PointF.Empty, format) : SizeF.Empty;
                if (valueSize.Width + unitSize.Width <= area.Width)
                {
                    break;
                }

                valuePx = Math.Max(8f, valuePx * 0.92f);
                unitPx = valuePx * 0.36f;
                valueFont.Dispose();
                unitFont.Dispose();
                valueFont = new Font(PanelTheme.DisplayFont, valuePx, FontStyle.Bold, GraphicsUnit.Pixel);
                unitFont = new Font(PanelTheme.DisplayFont, unitPx, FontStyle.Bold, GraphicsUnit.Pixel);
            }

            float total = valueSize.Width + unitSize.Width;
            float x = area.X + (area.Width - total) / 2f;
            float y = area.Y + (area.Height - valueSize.Height) / 2f;
            g.DrawString(_valueText, valueFont, brush, x, y, format);

            if (hasUnit)
            {
                // Unit sits on the baseline of the reading.
                float unitY = y + valueSize.Height * 0.86f - unitSize.Height;
                g.DrawString(_unitText, unitFont, brush, x + valueSize.Width, unitY, format);
            }
        }
        finally
        {
            valueFont.Dispose();
            unitFont.Dispose();
        }
    }

    /// <summary>The dark area of the display inside the bezel.</summary>
    private RectangleF ScreenBounds()
    {
        float headerHeight = Height * 0.15f;
        float sideGap = Width * 0.025f;
        return new RectangleF(sideGap, headerHeight, Width - 2 * sideGap, Height - headerHeight - Height * 0.06f);
    }

    /// <summary>Height of a softkey label: room for two lines, like the menus of the meter.</summary>
    private static float SoftkeyHeight(RectangleF screen) => screen.Height * 0.24f;

    /// <summary>Area of the label above the key F1..F5 with the given index (0..4).</summary>
    private RectangleF SoftkeyBounds(int index, RectangleF screen)
    {
        float columnWidth = Width / (float)KeyColumns;
        float labelHeight = SoftkeyHeight(screen);
        float top = screen.Bottom - labelHeight - screen.Height * 0.03f;
        var box = new RectangleF(columnWidth * (index + 1) + columnWidth * 0.04f, top, columnWidth * 0.92f, labelHeight);
        box.Intersect(screen);
        return box;
    }

    /// <summary>Shows the explanation of the softkey label under the mouse as a tooltip.</summary>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        RectangleF screen = ScreenBounds();
        int index = -1;
        for (int i = 0; i < _softkeys.Length; i++)
        {
            if (!string.IsNullOrEmpty(_softkeys[i].Tip) && SoftkeyBounds(i, screen).Contains(e.Location))
            {
                index = i;
                break;
            }
        }

        if (index != _tipIndex)
        {
            _tipIndex = index;
            _toolTip.SetToolTip(this, index < 0 ? string.Empty : _softkeys[index].Tip);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    private void DrawSoftkeys(Graphics g, RectangleF screen)
    {
        // The key row below spans the full control width with KeyColumns
        // equal columns. F1..F5 are columns 1..5.
        float labelHeight = SoftkeyHeight(screen);
        float px = Math.Max(6f, labelHeight * 0.38f);

        using var font = new Font(PanelTheme.DisplayFont, px, FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(PanelTheme.Vfd);
        using var dimBrush = new SolidBrush(PanelTheme.VfdDim);
        using var inverseBrush = new SolidBrush(PanelTheme.Screen);
        using var pen = new Pen(PanelTheme.Vfd, Math.Max(1f, labelHeight * 0.05f));
        using var dimPen = new Pen(PanelTheme.VfdDim, Math.Max(1f, labelHeight * 0.05f));
        using var format = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };

        for (int i = 0; i < _softkeys.Length; i++)
        {
            SoftkeyLabel label = _softkeys[i];
            if (string.IsNullOrEmpty(label.Text))
            {
                continue;
            }

            RectangleF box = SoftkeyBounds(i, screen);
            if (box.Width < 8)
            {
                continue;
            }

            // Tab shape: open at the bottom, like the menu labels of the meter.
            float r = labelHeight * 0.2f;
            using var tab = new GraphicsPath();
            tab.AddLine(box.Left, box.Bottom, box.Left, box.Top + r);
            tab.AddArc(box.Left, box.Top, 2 * r, 2 * r, 180, 90);
            tab.AddLine(box.Left + r, box.Top, box.Right - r, box.Top);
            tab.AddArc(box.Right - 2 * r, box.Top, 2 * r, 2 * r, 270, 90);
            tab.AddLine(box.Right, box.Top + r, box.Right, box.Bottom);
            g.DrawPath(label.Enabled ? pen : dimPen, tab);

            var textBox = new RectangleF(box.X, box.Y + labelHeight * 0.06f, box.Width, box.Height - labelHeight * 0.06f);
            if (label.Selected)
            {
                // The active setting is shown inverse: bright block, dark text.
                SizeF size = g.MeasureString(label.Text, font, new SizeF(textBox.Width, textBox.Height), format);
                float blockWidth = Math.Min(textBox.Width - 2f, size.Width + px * 0.2f);
                float blockHeight = Math.Min(textBox.Height - 2f, size.Height);
                var block = new RectangleF(
                    textBox.X + (textBox.Width - blockWidth) / 2f,
                    textBox.Y + (textBox.Height - blockHeight) / 2f,
                    blockWidth,
                    blockHeight);
                g.FillRectangle(brush, block);
                g.DrawString(label.Text, font, inverseBrush, textBox, format);
            }
            else
            {
                g.DrawString(label.Text, font, label.Enabled ? brush : dimBrush, textBox, format);
            }
        }
    }
}

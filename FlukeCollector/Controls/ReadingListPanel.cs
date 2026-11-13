using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using FlukeCollector.Logging;

namespace FlukeCollector.Controls;

/// <summary>
/// The list of the last readings left of the display: one line per reading
/// with time, value and remark, the newest at the bottom. Drawn relative to
/// the control size like the rest of the panel. The list follows new
/// readings as long as it is scrolled to the end.
/// </summary>
internal sealed class ReadingListPanel : Control
{
    // Characters a line is laid out for: time (8), value (12), remark (10), two gaps.
    private const int TimeChars = 8;
    private const int ValueChars = 12;
    private const int LineChars = 32;

    // Width of a character of the display font relative to its height (Consolas).
    private const float CharAspect = 0.55f;

    private readonly ReadingHistory _history;
    private readonly VScrollBar _scroll = new() { Minimum = 0, SmallChange = 1, Enabled = false, TabStop = false };
    private int _top;              // index of the first visible line
    private bool _follow = true;   // keep the newest line in view
    private bool _updatingScroll;

    public ReadingListPanel(ReadingHistory history)
    {
        _history = history;
        Dock = DockStyle.Fill;
        Margin = new Padding(0, 0, 6, 0);
        SetStyle(ControlStyles.UserPaint
                 | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw
                 | ControlStyles.Selectable, true);

        _scroll.ValueChanged += OnScrollChanged;
        Controls.Add(_scroll);

        _history.Added += OnRowAdded;
        _history.Reset += OnHistoryReset;
    }

    // ---------------------------------------------------------------------
    // Geometry
    // ---------------------------------------------------------------------

    /// <summary>The dark area inside the bezel.</summary>
    private RectangleF Screen
    {
        get
        {
            float gap = Math.Max(4f, Width * 0.03f);
            return new RectangleF(gap, gap, Width - 2 * gap, Height - 2 * gap);
        }
    }

    /// <summary>Area of the text: the screen without the scroll bar.</summary>
    private RectangleF TextArea
    {
        get
        {
            RectangleF screen = Screen;
            float pad = Math.Max(2f, screen.Width * 0.02f);
            return new RectangleF(screen.X + pad, screen.Y, screen.Width - _scroll.Width - 2 * pad, screen.Height);
        }
    }

    private float FontPx => Math.Max(7f, TextArea.Width / (LineChars * CharAspect));

    private float RowHeight => FontPx * 1.3f;

    /// <summary>Lines that fit below the header line.</summary>
    private int VisibleRows => Math.Max(1, (int)((TextArea.Height - RowHeight * 1.4f) / RowHeight));

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        RectangleF screen = Screen;
        int width = SystemInformation.VerticalScrollBarWidth;
        _scroll.SetBounds((int)(screen.Right - width), (int)screen.Y, width, (int)screen.Height);
        UpdateScroll();
    }

    // ---------------------------------------------------------------------
    // Scrolling
    // ---------------------------------------------------------------------

    private int MaxTop => Math.Max(0, _history.Count - VisibleRows);

    private void OnRowAdded(int dropped)
    {
        if (!_follow)
        {
            // Keep the same lines in view while old ones drop out at the top.
            _top = Math.Max(0, _top - dropped);
        }

        UpdateScroll();
        Invalidate();
    }

    private void OnHistoryReset()
    {
        _follow = true;
        UpdateScroll();
        Invalidate();
    }

    /// <summary>Brings position and range of the scroll bar in line with the list.</summary>
    private void UpdateScroll()
    {
        int visible = VisibleRows;
        int maxTop = MaxTop;
        _top = _follow ? maxTop : Math.Clamp(_top, 0, maxTop);

        _updatingScroll = true;
        try
        {
            _scroll.Enabled = _history.Count > visible;
            _scroll.LargeChange = visible;

            // The bar reaches Maximum - LargeChange + 1 at most.
            _scroll.Maximum = Math.Max(0, _history.Count - 1);
            _scroll.Value = Math.Clamp(_top, 0, Math.Max(0, _scroll.Maximum - _scroll.LargeChange + 1));
        }
        finally
        {
            _updatingScroll = false;
        }
    }

    private void OnScrollChanged(object? sender, EventArgs e)
    {
        if (_updatingScroll)
        {
            return;
        }

        ScrollTo(_scroll.Value);
    }

    private void ScrollTo(int top)
    {
        int maxTop = MaxTop;
        _top = Math.Clamp(top, 0, maxTop);
        _follow = _top >= maxTop; // back at the end: follow new readings again
        UpdateScroll();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        int lines = e.Delta / 120 * 3;
        if (lines != 0)
        {
            ScrollTo(_top - lines);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus(); // the mouse wheel goes to the focused control
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.KeyCode)
        {
            case Keys.Up: ScrollTo(_top - 1); break;
            case Keys.Down: ScrollTo(_top + 1); break;
            case Keys.PageUp: ScrollTo(_top - VisibleRows); break;
            case Keys.PageDown: ScrollTo(_top + VisibleRows); break;
            case Keys.Home: ScrollTo(0); break;
            case Keys.End: ScrollTo(MaxTop); break;
        }
    }

    // ---------------------------------------------------------------------
    // Drawing
    // ---------------------------------------------------------------------

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.Clear(Parent?.BackColor ?? PanelTheme.Body);

        if (Width < 40 || Height < 40)
        {
            return;
        }

        var bezel = new RectangleF(0, 0, Width - 1, Height - 1);
        using (GraphicsPath bezelPath = PanelButton.RoundedRect(bezel, Width * 0.04f))
        using (var bezelBrush = new SolidBrush(PanelTheme.Bezel))
        {
            g.FillPath(bezelBrush, bezelPath);
        }

        using (var screenBrush = new SolidBrush(PanelTheme.Screen))
        {
            g.FillRectangle(screenBrush, Screen);
        }

        RectangleF area = TextArea;
        float px = FontPx;
        float rowHeight = RowHeight;
        float charWidth = px * CharAspect;
        float valueLeft = area.X + TimeChars * charWidth;
        float valueRight = valueLeft + (1 + ValueChars) * charWidth;
        float remarkLeft = valueRight + charWidth;

        using var font = new Font(PanelTheme.DisplayFont, px, FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(PanelTheme.Vfd);
        using var dimBrush = new SolidBrush(PanelTheme.VfdDim);
        using var errorBrush = new SolidBrush(PanelTheme.Error);
        using var dimPen = new Pen(PanelTheme.VfdDim, 1f);

        // GenericTypographic: no padding around the text, so the columns line up.
        using var left = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
        using var right = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Alignment = StringAlignment.Far };

        // Header line
        float y = area.Y + rowHeight * 0.2f;
        g.DrawString("TIME", font, dimBrush, new RectangleF(area.X, y, TimeChars * charWidth, rowHeight), left);
        g.DrawString("VALUE", font, dimBrush, new RectangleF(valueLeft, y, valueRight - valueLeft, rowHeight), right);
        g.DrawString("REMARK", font, dimBrush, new RectangleF(remarkLeft, y, area.Right - remarkLeft, rowHeight), left);
        y += rowHeight * 1.1f;
        g.DrawLine(dimPen, area.X, y, area.Right, y);
        y += rowHeight * 0.1f;

        int end = Math.Min(_history.Count, _top + VisibleRows);
        for (int i = _top; i < end; i++, y += rowHeight)
        {
            HistoryRow row = _history[i];
            string time = row.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            g.DrawString(time, font, dimBrush, new RectangleF(area.X, y, TimeChars * charWidth, rowHeight), left);

            if (row.Value.Length > 0)
            {
                g.DrawString(row.Value, font, brush, new RectangleF(valueLeft, y, valueRight - valueLeft, rowHeight), right);
                g.DrawString(row.Remark, font, dimBrush, new RectangleF(remarkLeft, y, area.Right - remarkLeft, rowHeight), left);
            }
            else
            {
                // No value: the remark is the content of the line and gets the room of the value too.
                float x = area.X + (TimeChars + 1) * charWidth;
                g.DrawString(row.Remark, font, errorBrush, new RectangleF(x, y, area.Right - x, rowHeight), left);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _history.Added -= OnRowAdded;
            _history.Reset -= OnHistoryReset;
        }

        base.Dispose(disposing);
    }
}

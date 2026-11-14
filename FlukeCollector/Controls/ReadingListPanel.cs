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
/// The scroll bar is drawn by the control itself: a narrow bar at the right
/// edge that only appears when there are more lines than fit.
/// </summary>
internal sealed class ReadingListPanel : Control
{
    // Characters a line is laid out for: time (8), value (12), remark (10), two gaps.
    private const int TimeChars = 8;
    private const int ValueChars = 12;
    private const int LineChars = TimeChars + 1 + ReadingHistory.TextChars; // 32

    // Width of a character of the display font relative to its height (Consolas).
    private const float CharAspect = 0.55f;

    private readonly ReadingHistory _history;
    private int _top;              // index of the first visible line
    private bool _follow = true;   // keep the newest line in view
    private bool _hover;           // mouse is over the list: the scroll bar is drawn brighter
    private bool _dragging;        // the thumb of the scroll bar is being dragged
    private float _dragOffset;     // distance from the top of the thumb to the mouse at the start of the drag

    // Shows the whole text of a line whose remark does not fit.
    private readonly ToolTip _toolTip = new();
    private string _tipText = string.Empty;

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

    /// <summary>Width of the scroll bar: narrow, it only shows the position.</summary>
    private float BarWidth => Math.Max(3f, Screen.Width * 0.02f);

    /// <summary>Area of the text: the screen without the scroll bar.</summary>
    private RectangleF TextArea
    {
        get
        {
            RectangleF screen = Screen;
            float pad = Math.Max(2f, screen.Width * 0.02f);
            return new RectangleF(screen.X + pad, screen.Y, screen.Width - BarWidth - 2.5f * pad, screen.Height);
        }
    }

    /// <summary>Path of the scroll bar thumb at the right edge of the screen.</summary>
    private RectangleF Track
    {
        get
        {
            RectangleF screen = Screen;
            float width = BarWidth;
            float inset = width * 0.6f;
            return new RectangleF(screen.Right - width - inset, screen.Y + inset, width, screen.Height - 2 * inset);
        }
    }

    /// <summary>The thumb: its length shows the visible share of the list, its place the position.</summary>
    private RectangleF Thumb
    {
        get
        {
            RectangleF track = Track;
            int count = Math.Max(1, _history.Count);
            float height = Math.Clamp(track.Height * VisibleRows / count, Math.Min(track.Height, track.Width * 4), track.Height);
            int maxTop = MaxTop;
            float y = maxTop == 0 ? track.Y : track.Y + (track.Height - height) * _top / maxTop;
            return new RectangleF(track.X, y, track.Width, height);
        }
    }

    /// <summary>More lines than fit: there is something to scroll.</summary>
    private bool CanScroll => _history.Count > VisibleRows;

    private float FontPx => Math.Max(7f, TextArea.Width / (LineChars * CharAspect));

    private float RowHeight => FontPx * 1.3f;

    /// <summary>Lines that fit below the header line.</summary>
    private int VisibleRows => Math.Max(1, (int)((TextArea.Height - RowHeight * 1.4f) / RowHeight));

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ClampTop(); // the number of visible lines changed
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
            _top -= dropped;
        }

        ClampTop();
        Invalidate();
    }

    private void OnHistoryReset()
    {
        ShowTip(string.Empty);
        _follow = true;
        ClampTop();
        Invalidate();
    }

    /// <summary>Keeps the first visible line inside the list, at its end while following.</summary>
    private void ClampTop()
    {
        int maxTop = MaxTop;
        _top = _follow ? maxTop : Math.Clamp(_top, 0, maxTop);
    }

    private void ScrollTo(int top)
    {
        int maxTop = MaxTop;
        _top = Math.Clamp(top, 0, maxTop);
        _follow = _top >= maxTop; // back at the end: follow new readings again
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

        // The bar is narrow, so a wider strip at the right edge counts as the bar.
        RectangleF track = Track;
        if (e.Button != MouseButtons.Left || !CanScroll || e.X < track.X - track.Width * 2)
        {
            return;
        }

        RectangleF thumb = Thumb;
        _dragging = true;
        Capture = true;

        // On the thumb: drag it from where it was caught. Beside it: the thumb jumps to the mouse.
        _dragOffset = e.Y >= thumb.Top && e.Y <= thumb.Bottom ? e.Y - thumb.Top : thumb.Height / 2f;
        DragTo(e.Y);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            DragTo(e.Y);
        }

        ShowTip(TipAt(e.Y));
    }

    /// <summary>The whole remark of the line at this height when it is cut off in the list, else empty.</summary>
    private string TipAt(float mouseY)
    {
        float first = TextArea.Y + RowHeight * 1.4f; // below the header line
        if (_dragging || mouseY < first)
        {
            return string.Empty;
        }

        int index = _top + (int)((mouseY - first) / RowHeight);
        if (index >= Math.Min(_history.Count, _top + VisibleRows))
        {
            return string.Empty;
        }

        HistoryRow row = _history[index];
        int room = row.Value.Length > 0 ? LineChars - TimeChars - ValueChars - 3 : LineChars - TimeChars - 1;
        return row.Remark.Length > room ? row.Remark : string.Empty;
    }

    private void ShowTip(string text)
    {
        if (text != _tipText)
        {
            _tipText = text;
            _toolTip.SetToolTip(this, text);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
            Invalidate();
        }
    }

    /// <summary>Moves the thumb so that it follows the mouse, and the list with it.</summary>
    private void DragTo(float mouseY)
    {
        RectangleF track = Track;
        float range = track.Height - Thumb.Height;
        float position = range <= 0 ? 0 : Math.Clamp((mouseY - _dragOffset - track.Y) / range, 0f, 1f);
        ScrollTo((int)Math.Round(position * MaxTop));
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        ShowTip(string.Empty);
        Invalidate();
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
        using var debugBrush = new SolidBrush(PanelTheme.Debug);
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
            if (!row.Continued) // a line that carries on the one above has no time of its own
            {
                string time = row.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                g.DrawString(time, font, dimBrush, new RectangleF(area.X, y, TimeChars * charWidth, rowHeight), left);
            }

            if (row.Value.Length > 0)
            {
                g.DrawString(row.Value, font, brush, new RectangleF(valueLeft, y, valueRight - valueLeft, rowHeight), right);
                g.DrawString(row.Remark, font, dimBrush, new RectangleF(remarkLeft, y, area.Right - remarkLeft, rowHeight), left);
            }
            else
            {
                // No value: the remark is the content of the line and gets the room of the value too.
                float x = area.X + (TimeChars + 1) * charWidth;
                g.DrawString(row.Remark, font, row.Debug ? debugBrush : errorBrush, new RectangleF(x, y, area.Right - x, rowHeight), left);
            }
        }

        DrawScrollBar(g);
    }

    /// <summary>The thumb alone, without a visible track. Brighter while the mouse is over the list.</summary>
    private void DrawScrollBar(Graphics g)
    {
        if (!CanScroll)
        {
            return;
        }

        RectangleF thumb = Thumb;
        using GraphicsPath path = PanelButton.RoundedRect(thumb, thumb.Width / 2f);
        using var brush = new SolidBrush(_hover || _dragging ? PanelTheme.Vfd : PanelTheme.VfdDim);
        g.FillPath(brush, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _history.Added -= OnRowAdded;
            _history.Reset -= OnHistoryReset;
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }
}

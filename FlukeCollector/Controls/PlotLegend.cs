using System.ComponentModel;
using System.Drawing.Drawing2D;
using FlukeCollector.Resources;

namespace FlukeCollector.Controls;

/// <summary>
/// Legend of the Analyze window: a small field that lies on top of the plot.
/// It has a title and one line per curve with a sample of its colour.
/// Dragging with the left button moves it inside its parent, a click on the
/// title folds it to the title alone and opens it again.
/// The field fits its own size to its lines. Where it lies is the business
/// of the window: it sets the location and hears of a drag or a click
/// through the events.
/// </summary>
internal sealed class PlotLegend : Control
{
    /// <summary>One line: the text and the colour of the curve.</summary>
    internal readonly record struct Entry(string Text, Color Color);

    // NoPrefix: a file name may hold an ampersand.
    private const TextFormatFlags TextFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

    private IReadOnlyList<Entry> _entries = Array.Empty<Entry>();
    private bool _collapsed;
    private Color _borderColor = Color.Gray;

    // Left button is down on the field / the mouse moved far enough for a
    // drag / where on the field the button went down.
    private bool _pressed;
    private bool _dragged;
    private Point _grip;

    public PlotLegend()
    {
        SetStyle(ControlStyles.UserPaint
                 | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        Fit();
    }

    /// <summary>The user dropped the field at a new place.</summary>
    public event EventHandler? Dragged;

    /// <summary>The user folded or opened the field with a click on its title.</summary>
    public event EventHandler? CollapsedChanged;

    /// <summary>Folded to the title alone.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Collapsed
    {
        get => _collapsed;
        set
        {
            if (_collapsed != value)
            {
                _collapsed = value;
                Fit();
            }
        }
    }

    /// <summary>The field is being moved with the mouse right now.</summary>
    public bool IsDragging => _pressed && _dragged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor
    {
        get => _borderColor;
        set
        {
            _borderColor = value;
            Invalidate();
        }
    }

    public void SetEntries(IReadOnlyList<Entry> entries)
    {
        _entries = entries;
        Fit();
    }

    /// <summary>The nearest location at which the whole field lies inside its parent.</summary>
    public Point Clamp(Point place)
    {
        Size room = Parent?.ClientSize ?? Size;
        return new Point(
            Math.Clamp(place.X, 0, Math.Max(0, room.Width - Width)),
            Math.Clamp(place.Y, 0, Math.Max(0, room.Height - Height)));
    }

    // ---------------------------------------------------------------------
    // Geometry, in pixels of the screen the field is on
    // ---------------------------------------------------------------------

    private int Scaled(int pixels) => (int)Math.Round(pixels * DeviceDpi / 96d);

    private int Pad => Scaled(6);

    private int TriangleSize => Scaled(8);

    private int SampleWidth => Scaled(22);

    private int LineHeight => Font.Height;

    private int RowHeight => LineHeight + Scaled(2);

    private int HeaderHeight => LineHeight + Scaled(6);

    /// <summary>Left edge of the title text, right of the triangle.</summary>
    private int TitleLeft => Pad + TriangleSize + Scaled(5);

    /// <summary>Left edge of the text of a line, right of the colour sample.</summary>
    private int TextLeft => Pad + SampleWidth + Scaled(6);

    private int WidthOf(string text) =>
        TextRenderer.MeasureText(text, Font, new Size(int.MaxValue, int.MaxValue), TextFlags).Width;

    /// <summary>Sets the size to what the title and the lines need.</summary>
    private void Fit()
    {
        int width = TitleLeft + WidthOf(UiText.PlotLegendTitle) + Pad;
        int height = HeaderHeight;
        if (!_collapsed && _entries.Count > 0)
        {
            foreach (Entry entry in _entries)
            {
                width = Math.Max(width, TextLeft + WidthOf(entry.Text) + Pad);
            }

            height += Scaled(4) + _entries.Count * RowHeight + Scaled(3);
        }

        var size = new Size(width, height);
        if (Size != size)
        {
            Size = size;
        }

        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Fit();
    }

    // ---------------------------------------------------------------------
    // Drawing
    // ---------------------------------------------------------------------

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);

        int header = HeaderHeight;
        using var frame = new Pen(_borderColor);
        g.DrawRectangle(frame, 0, 0, Width - 1, Height - 1);

        // Triangle: points to the right when folded, down when open.
        float size = TriangleSize;
        float centerX = Pad + size / 2;
        float centerY = header / 2f;
        PointF[] triangle = _collapsed
            ? new[]
            {
                new PointF(centerX - size / 3, centerY - size / 2),
                new PointF(centerX - size / 3, centerY + size / 2),
                new PointF(centerX + size / 2, centerY),
            }
            : new[]
            {
                new PointF(centerX - size / 2, centerY - size / 3),
                new PointF(centerX + size / 2, centerY - size / 3),
                new PointF(centerX, centerY + size / 2),
            };
        using var fill = new SolidBrush(ForeColor);
        SmoothingMode before = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillPolygon(fill, triangle);
        g.SmoothingMode = before;

        TextRenderer.DrawText(g, UiText.PlotLegendTitle, Font, new Point(TitleLeft, (header - LineHeight) / 2), ForeColor, TextFlags);
        if (_collapsed || _entries.Count == 0)
        {
            return;
        }

        g.DrawLine(frame, 1, header, Width - 2, header);
        int y = header + Scaled(4);
        foreach (Entry entry in _entries)
        {
            using var sample = new Pen(entry.Color, Scaled(2));
            int middle = y + LineHeight / 2;
            g.DrawLine(sample, Pad, middle, Pad + SampleWidth, middle);
            TextRenderer.DrawText(g, entry.Text, Font, new Point(TextLeft, y), ForeColor, TextFlags);
            y += RowHeight;
        }
    }

    // ---------------------------------------------------------------------
    // Mouse: drag = move, click on the title = fold or open
    // ---------------------------------------------------------------------

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            _pressed = true;
            _dragged = false;
            _grip = e.Location;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_pressed)
        {
            // The title takes a click, the rest only moves the field.
            Cursor = e.Y < HeaderHeight ? Cursors.Hand : Cursors.SizeAll;
            return;
        }

        int dx = e.X - _grip.X;
        int dy = e.Y - _grip.Y;
        if (!_dragged)
        {
            // A click with a slightly unsteady hand is not a drag.
            Size limit = SystemInformation.DragSize;
            if (Math.Abs(dx) <= limit.Width / 2 && Math.Abs(dy) <= limit.Height / 2)
            {
                return;
            }

            _dragged = true;
            Cursor = Cursors.SizeAll;
        }

        // The mouse position is relative to the field, which moves along:
        // the distance to the grip is what is still to go.
        Point place = Clamp(new Point(Left + dx, Top + dy));
        if (Location != place)
        {
            Location = place;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_pressed || e.Button != MouseButtons.Left)
        {
            return;
        }

        _pressed = false;
        if (_dragged)
        {
            _dragged = false;
            Dragged?.Invoke(this, EventArgs.Empty);
        }
        else if (e.Y < HeaderHeight)
        {
            Collapsed = !_collapsed;
            CollapsedChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

using System.ComponentModel;
using System.Globalization;
using FlukeCollector.Logging;
using FlukeCollector.Resources;
using FlukeCollector.Settings;

namespace FlukeCollector;

/// <summary>
/// Plot window, opened with ANALYZE. Shows the rows of the current CSV file
/// and follows the running logging. Mouse: drag = pan, wheel = zoom,
/// right-drag = zoom, as built into ScottPlot.
/// ScottPlot types are written with their full name on purpose: a
/// "using ScottPlot" would collide with Color, Label and others of WinForms.
/// </summary>
[DesignerCategory("Code")]
internal sealed class PlotForm : Form
{
    /// <summary>A run of consecutive readings. Rows without a value start a new one, which shows as a gap.</summary>
    private sealed class Segment
    {
        public readonly List<double> Xs = new();
        public readonly List<double> Ys = new();
        public ScottPlot.Plottables.Scatter? Line;
        public bool Dirty;
    }

    private static readonly ScottPlot.Color LineColor = ScottPlot.Color.FromHex("#1F77B4");
    private static readonly ScottPlot.Color CursorColor = ScottPlot.Color.FromHex("#808080");

    /// <summary>Above this number of points in a run the markers are left out.</summary>
    private const int MarkerLimit = 500;

    private readonly CsvLogger _logger;
    private readonly AppSettings _settings;
    private readonly ScottPlot.WinForms.FormsPlot _plot = new() { Dock = DockStyle.Fill };
    private readonly ScottPlot.Plottables.Crosshair _crosshair;
    private readonly CheckBox _follow;
    private readonly Label _readout;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 500 };

    private readonly List<Segment> _segments = new();

    // Rows that have a value, in time order, for the cursor readout.
    private readonly List<double> _pointTimes = new();
    private readonly List<LogRow> _pointRows = new();

    private int _session = -1;
    private int _rowCount;
    private bool _gap = true;

    public PlotForm(CsvLogger logger, AppSettings settings)
    {
        _logger = logger;
        _settings = settings;

        Text = $"{AppInfo.Name} - {UiText.PlotTitle}";
        Font = SystemFonts.MessageBoxFont ?? Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1000, 560);
        MinimumSize = new Size(480, 320);
        StartPosition = FormStartPosition.WindowsDefaultLocation;

        // Toolbar
        _follow = new CheckBox { Text = UiText.PlotFollow, Checked = true, AutoSize = true, Margin = new Padding(6, 8, 12, 4) };
        var fit = new Button { Text = UiText.PlotFit, AutoSize = true, MinimumSize = new Size(86, 0) };
        var save = new Button { Text = UiText.PlotSavePng, AutoSize = true, MinimumSize = new Size(86, 0) };
        fit.Click += (_, _) => FitAll();
        save.Click += (_, _) => SavePng();
        _follow.CheckedChanged += (_, _) =>
        {
            if (_follow.Checked)
            {
                FitAll();
            }
        };

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(4),
        };
        toolbar.Controls.Add(_follow);
        toolbar.Controls.Add(fit);
        toolbar.Controls.Add(save);

        // Readout of the point under the mouse
        _readout = new Label
        {
            Dock = DockStyle.Bottom,
            AutoSize = false,
            Height = 28,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 8, 0),
            Text = UiText.PlotReadoutHint,
        };

        // The fill control first, then the edges.
        Controls.Add(_plot);
        Controls.Add(toolbar);
        Controls.Add(_readout);

        // Plot
        _plot.Plot.Axes.DateTimeTicksBottom();
        _crosshair = _plot.Plot.Add.Crosshair(0, 0);
        _crosshair.IsVisible = false;
        _crosshair.LineColor = CursorColor;

        _plot.MouseMove += OnPlotMouseMove;
        _plot.MouseLeave += (_, _) => HideCursor();

        // Panning or zooming by hand ends the automatic view.
        _plot.MouseDown += (_, _) => _follow.Checked = false;
        _plot.MouseWheel += (_, _) => _follow.Checked = false;

        _timer.Tick += (_, _) => UpdateFromLogger();
        _timer.Start();
        UpdateFromLogger();
    }

    /// <summary>Takes over the rows written since the last call.</summary>
    private void UpdateFromLogger()
    {
        if (_logger.SessionId != _session)
        {
            ResetData();
            _session = _logger.SessionId;
        }

        IReadOnlyList<LogRow> rows = _logger.GetRowsFrom(_rowCount);
        if (rows.Count == 0)
        {
            return;
        }

        _rowCount += rows.Count;
        string label = string.Empty;
        foreach (LogRow row in rows)
        {
            if (row.Value is not { } value)
            {
                _gap = true; // connection lost or overload: break the line here
                continue;
            }

            if (_gap || _segments.Count == 0)
            {
                _segments.Add(new Segment());
                _gap = false;
            }

            double time = row.Timestamp.ToOADate();
            Segment segment = _segments[^1];
            segment.Xs.Add(time);
            segment.Ys.Add(value);
            segment.Dirty = true;
            _pointTimes.Add(time);
            _pointRows.Add(row);
            label = row.Unit.Length > 0 ? $"{row.Function} [{row.Unit}]" : row.Function;
        }

        // Only the runs that received points are rebuilt.
        foreach (Segment segment in _segments)
        {
            if (!segment.Dirty)
            {
                continue;
            }

            if (segment.Line is not null)
            {
                _plot.Plot.Remove(segment.Line);
            }

            segment.Line = _plot.Plot.Add.Scatter(segment.Xs.ToArray(), segment.Ys.ToArray(), LineColor);
            segment.Line.LineWidth = 1.5f;
            segment.Line.MarkerSize = segment.Xs.Count > MarkerLimit ? 0 : 4;
            segment.Dirty = false;
        }

        if (label.Length > 0)
        {
            _plot.Plot.YLabel(label);
        }

        if (_follow.Checked)
        {
            _plot.Plot.Axes.AutoScale();
        }

        _plot.Refresh();
    }

    /// <summary>A new file was started (or none exists yet): empty plot.</summary>
    private void ResetData()
    {
        foreach (Segment segment in _segments)
        {
            if (segment.Line is not null)
            {
                _plot.Plot.Remove(segment.Line);
            }
        }

        _segments.Clear();
        _pointTimes.Clear();
        _pointRows.Clear();
        _rowCount = 0;
        _gap = true;
        _crosshair.IsVisible = false;
        _readout.Text = UiText.PlotReadoutHint;
        _plot.Plot.Title(_logger.FilePath is null ? UiText.PlotNoData : Path.GetFileName(_logger.FilePath));
        _plot.Refresh();
    }

    private void FitAll()
    {
        _follow.Checked = true;
        _plot.Plot.Axes.AutoScale();
        _plot.Refresh();
    }

    /// <summary>Cursor: snaps to the logged point nearest in time to the mouse.</summary>
    private void OnPlotMouseMove(object? sender, MouseEventArgs e)
    {
        if (_pointTimes.Count == 0)
        {
            return;
        }

        ScottPlot.Coordinates mouse = _plot.Plot.GetCoordinates(new ScottPlot.Pixel(e.X, e.Y));
        int index = _pointTimes.BinarySearch(mouse.X);
        if (index < 0)
        {
            index = ~index; // first point later than the mouse
            if (index >= _pointTimes.Count)
            {
                index = _pointTimes.Count - 1;
            }
            else if (index > 0 && mouse.X - _pointTimes[index - 1] < _pointTimes[index] - mouse.X)
            {
                index--;
            }
        }

        LogRow row = _pointRows[index];
        double value = row.Value ?? double.NaN;
        _crosshair.Position = new ScottPlot.Coordinates(_pointTimes[index], value);
        _crosshair.IsVisible = true;

        string time = row.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        string number = value.ToString("G9", CultureInfo.InvariantCulture);
        string remark = row.Remark.Length > 0 ? $"   ({row.Remark})" : string.Empty;
        _readout.Text = $"{time}     {number} {row.Unit}     {row.Function}{remark}";
        _plot.Refresh();
    }

    private void HideCursor()
    {
        if (_crosshair.IsVisible)
        {
            _crosshair.IsVisible = false;
            _plot.Refresh();
        }
    }

    private void SavePng()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "PNG (*.png)|*.png",
            DefaultExt = "png",
            FileName = Path.ChangeExtension(Path.GetFileName(_logger.FilePath) ?? "plot", ".png"),
        };

        if (Directory.Exists(_settings.DataFolder))
        {
            dialog.InitialDirectory = _settings.DataFolder;
        }

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _plot.Plot.SavePng(dialog.FileName, Math.Max(_plot.Width, 100), Math.Max(_plot.Height, 100));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            MessageBox.Show(this, $"{UiText.ErrorSavePng}\n\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
        }

        base.Dispose(disposing);
    }
}

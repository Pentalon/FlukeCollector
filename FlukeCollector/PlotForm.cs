using System.ComponentModel;
using System.Globalization;
using FlukeCollector.Device;
using FlukeCollector.Logging;
using FlukeCollector.Resources;
using FlukeCollector.Settings;

namespace FlukeCollector;

/// <summary>
/// Analyze window, opened with ANALYZE: logging (interval, start, stop) and
/// plot in one place. Zoom: the mouse wheel over the plot zooms both axes,
/// over an axis only that axis; Shift + wheel zooms only Y, Ctrl + wheel only
/// the time axis (ScottPlot defaults). The logging itself belongs to the main window and keeps
/// running when this window is closed. Live mode shows the rows of the current
/// CSV file and follows the running logging. A saved CSV file can be loaded
/// for analysis instead; Live returns to the running logging. Mouse: drag = pan, wheel = zoom,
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
    private readonly RadioButton _absolute;
    private readonly RadioButton _relative;
    private readonly ToolTip _toolTip = new();

    // Logging bar
    private readonly NumericUpDown _interval = new()
    {
        DecimalPlaces = 2,
        Minimum = 0.25m,
        Maximum = 86400m,
        Increment = 1m,
        Width = 80,
        TextAlign = HorizontalAlignment.Right,
        Margin = new Padding(6, 6, 0, 4),
    };

    private readonly ComboBox _unit = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 60,
        Margin = new Padding(4, 6, 12, 4),
    };

    private readonly Button _logButton = new() { AutoSize = true, MinimumSize = new Size(86, 0) };
    private readonly Label _logState = new() { AutoSize = true, Margin = new Padding(12, 10, 6, 4) };

    // Seconds per unit, in the order of the entries in the unit list.
    private static readonly double[] UnitSeconds = { 1, 60, 3600 };
    private readonly Button _live;
    private readonly Button _open;
    private readonly CheckBox _showDate;
    private readonly ScottPlot.TickGenerators.DateTimeAutomatic? _timeTicks;

    // Null in live mode, otherwise the loaded file.
    private string? _loadedFile;
    private readonly Label _readout;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 500 };

    private readonly List<Segment> _segments = new();

    // Rows that have a value, in time order, for the cursor readout.
    private readonly List<double> _pointTimes = new();
    private readonly List<LogRow> _pointRows = new();

    // Range of all values in the plot, for the absolute Y axis.
    private double _minY = double.PositiveInfinity;
    private double _maxY = double.NegativeInfinity;

    // Function and base unit of the plotted values, and the Y label currently shown.
    private string _axisFunction = string.Empty;
    private string _axisUnit = string.Empty;
    private string _yLabel = string.Empty;

    // Tooltip currently shown for an axis.
    private string _axisTip = string.Empty;

    private int _session = -1;
    private int _rowCount;
    private bool _gap = true;

    public PlotForm(CsvLogger logger, AppSettings settings)
    {
        _logger = logger;
        _settings = settings;

        Text = $"{AppInfo.Name} - {UiText.PlotTitle}";
        AppIcon.ApplyTo(this);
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
        _open = new Button { Text = UiText.PlotOpenCsv, AutoSize = true, MinimumSize = new Size(86, 0) };
        _showDate = new CheckBox { Text = UiText.PlotShowDate, Checked = settings.PlotShowDate, AutoSize = true, Margin = new Padding(0, 8, 12, 4) };
        _live = new Button { Text = UiText.PlotLive, AutoSize = true, MinimumSize = new Size(86, 0), Enabled = false };
        // Y axis: absolute = from 0, relative = only the range of the data.
        // Two radio buttons in the same panel switch each other off.
        var axisLabel = new Label { Text = UiText.PlotAxisLabel, AutoSize = true, Margin = new Padding(12, 10, 0, 4) };
        _absolute = new RadioButton { Text = UiText.PlotAbsolute, Checked = settings.PlotYFromZero, AutoSize = true, Margin = new Padding(6, 8, 0, 4) };
        _relative = new RadioButton { Text = UiText.PlotRelative, Checked = !settings.PlotYFromZero, AutoSize = true, Margin = new Padding(6, 8, 12, 4) };
        _toolTip.SetToolTip(_absolute, UiText.TipPlotAbsolute);
        _toolTip.SetToolTip(_relative, UiText.TipPlotRelative);
        fit.Click += (_, _) => FitAll();
        save.Click += (_, _) => SavePng();
        var help = new Button { Text = "?", AutoSize = true, MinimumSize = new Size(32, 0) };
        help.Click += (_, _) => MessageBox.Show(this, UiText.PlotHelp, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        _toolTip.SetToolTip(help, UiText.TipPlotHelp);
        _open.Click += (_, _) => OpenCsv();
        _showDate.CheckedChanged += (_, _) => OnShowDateChanged();
        _live.Click += (_, _) => ShowLive();
        _absolute.CheckedChanged += (_, _) => OnAxisModeChanged();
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
        toolbar.Controls.Add(axisLabel);
        toolbar.Controls.Add(_absolute);
        toolbar.Controls.Add(_relative);
        toolbar.Controls.Add(_showDate);
        toolbar.Controls.Add(_open);
        toolbar.Controls.Add(_live);
        toolbar.Controls.Add(save);
        toolbar.Controls.Add(help);

        // Logging bar: interval, start/stop, state
        _unit.Items.AddRange(new object[] { UiText.UnitSeconds, UiText.UnitMinutes, UiText.UnitHours });
        ShowInterval(logger.IsRunning ? logger.Interval.TotalSeconds : settings.LogIntervalSeconds);
        _logButton.Click += OnLogButtonClicked;

        var logBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(4, 4, 4, 0),
        };
        logBar.Controls.Add(new Label { Text = UiText.LabelLogging, AutoSize = true, Margin = new Padding(6, 10, 6, 4), Font = new Font(Font, FontStyle.Bold) });
        logBar.Controls.Add(new Label { Text = UiText.LabelInterval, AutoSize = true, Margin = new Padding(6, 10, 0, 4) });
        logBar.Controls.Add(_interval);
        logBar.Controls.Add(_unit);
        logBar.Controls.Add(_logButton);
        logBar.Controls.Add(_logState);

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

        // The fill control first, then the edges. Of two controls docked to
        // the top, the one added later lies further out: logging bar on top.
        Controls.Add(_plot);
        Controls.Add(toolbar);
        Controls.Add(logBar);
        Controls.Add(_readout);

        // Plot
        _timeTicks = _plot.Plot.Axes.DateTimeTicksBottom().TickGenerator as ScottPlot.TickGenerators.DateTimeAutomatic;
        ApplyTimeAxisFormat();

        // Y axis without exponents: the labels are scaled to the unit prefix
        // shown in the axis title, e.g. 3.5 with the title DCV [\u00B5V].
        _plot.Plot.Axes.Left.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic { LabelFormatter = FormatYTick };
        _crosshair = _plot.Plot.Add.Crosshair(0, 0);
        _crosshair.IsVisible = false;
        _crosshair.LineColor = CursorColor;

        _plot.MouseMove += OnPlotMouseMove;
        _plot.MouseLeave += (_, _) => HideCursor();

        // Panning or zooming by hand ends the automatic view.
        _plot.MouseDown += (_, _) => _follow.Checked = false;
        _plot.MouseWheel += (_, _) => _follow.Checked = false;

        _timer.Tick += (_, _) =>
        {
            UpdateLoggingBar();
            UpdateFromLogger();

            // Zooming by hand can change the prefix of the Y axis.
            if (UpdateYAxisLabel())
            {
                _plot.Refresh();
            }
        };
        _timer.Start();
        UpdateLoggingBar();
        UpdateFromLogger();
    }

    // ---------------------------------------------------------------------
    // Logging
    // ---------------------------------------------------------------------

    /// <summary>Shows seconds in the largest unit that gives a whole number.</summary>
    private void ShowInterval(double seconds)
    {
        int unit = 0;
        if (seconds >= 3600 && seconds % 3600 == 0)
        {
            unit = 2;
        }
        else if (seconds >= 60 && seconds % 60 == 0)
        {
            unit = 1;
        }

        _unit.SelectedIndex = unit;
        decimal value = (decimal)(seconds / UnitSeconds[unit]);
        _interval.Value = Math.Clamp(value, _interval.Minimum, _interval.Maximum);
    }

    /// <summary>Button text, state text and locking of the interval follow the logger.</summary>
    private void UpdateLoggingBar()
    {
        bool running = _logger.IsRunning;
        _logButton.Text = running ? UiText.ButtonStop : UiText.ButtonStart;
        _interval.Enabled = !running;
        _unit.Enabled = !running;
        _open.Enabled = !running; // no loading of other files while logging runs

        string state = running ? UiText.LogStateRunning : UiText.LogStateStopped;
        if (_logger.FilePath is not null)
        {
            state += $"   {_logger.RowCount} {UiText.LogRows}   {Path.GetFileName(_logger.FilePath)}";
        }

        _logState.Text = state;
    }

    private async void OnLogButtonClicked(object? sender, EventArgs e)
    {
        if (_logger.IsRunning)
        {
            _logButton.Enabled = false;
            await _logger.StopAsync();
            if (IsDisposed)
            {
                return;
            }

            _logButton.Enabled = true;
            UpdateLoggingBar();
            return;
        }

        double seconds = (double)_interval.Value * UnitSeconds[Math.Max(0, _unit.SelectedIndex)];
        if (!AppSettings.IsValidLogInterval(seconds))
        {
            MessageBox.Show(this, UiText.ErrorInterval, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _settings.LogIntervalSeconds = seconds; // remembered for the next start
        SaveSettingsQuietly();

        try
        {
            _logger.Start(_settings.DataFolder, TimeSpan.FromSeconds(seconds));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            MessageBox.Show(this, $"{UiText.ErrorLogStart}\n\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Show the new logging, also when a loaded file was on screen.
        if (_loadedFile is not null)
        {
            ShowLive();
        }
        else
        {
            _follow.Checked = true;
            UpdateFromLogger();
        }

        UpdateLoggingBar();
    }

    private void SaveSettingsQuietly()
    {
        try
        {
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not worth a message: the choice just is not remembered.
        }
    }

    // ---------------------------------------------------------------------
    // Plot
    // ---------------------------------------------------------------------

    /// <summary>Takes over the rows written since the last call.</summary>
    private void UpdateFromLogger()
    {
        if (_loadedFile is not null)
        {
            return; // a loaded file is shown, the live data waits
        }

        if (_logger.SessionId != _session)
        {
            string title = _logger.FilePath is null
                ? UiText.PlotNoData
                : $"{Path.GetFileName(_logger.FilePath)}  -  {UiText.PlotModeLive}";
            ResetData(title);
            _session = _logger.SessionId;
        }

        IReadOnlyList<LogRow> rows = _logger.GetRowsFrom(_rowCount);
        if (rows.Count == 0)
        {
            return;
        }

        _rowCount += rows.Count;
        AddRows(rows);
    }

    /// <summary>Appends rows to the plot and redraws.</summary>
    private void AddRows(IReadOnlyList<LogRow> rows)
    {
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
            _minY = Math.Min(_minY, value);
            _maxY = Math.Max(_maxY, value);
            segment.Dirty = true;
            _pointTimes.Add(time);
            _pointRows.Add(row);
            _axisFunction = row.Function;
            _axisUnit = row.Unit;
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

        if (_follow.Checked)
        {
            AutoScale();
        }

        UpdateYAxisLabel();
        _plot.Refresh();
    }

    /// <summary>Factor and prefix for the Y axis, from the range that is visible right now.</summary>
    private (double Factor, string Prefix) CurrentYScale()
    {
        if (!ReadingFormatter.TakesPrefix(_axisUnit))
        {
            return (1d, string.Empty);
        }

        ScottPlot.AxisLimits limits = _plot.Plot.Axes.GetLimits();
        return ReadingFormatter.PrefixFor(Math.Max(Math.Abs(limits.Bottom), Math.Abs(limits.Top)));
    }

    /// <summary>Tick label of the Y axis: plain number in the unit of the axis title, no exponent.</summary>
    private string FormatYTick(double value)
    {
        double scaled = value * CurrentYScale().Factor;
        return scaled.ToString("0.#########", CultureInfo.CurrentCulture);
    }

    /// <summary>Sets the Y axis title, e.g. DCV [mV]. Returns true when it changed.</summary>
    private bool UpdateYAxisLabel()
    {
        string label = _axisUnit.Length > 0
            ? $"{_axisFunction} [{CurrentYScale().Prefix}{_axisUnit}]"
            : _axisFunction;
        if (label == _yLabel)
        {
            return false;
        }

        _yLabel = label;
        _plot.Plot.YLabel(label);
        return true;
    }

    /// <summary>
    /// Fits the view to the data.
    /// Relative: the Y axis shows only the range of the data, so even the
    /// smallest changes fill the height.
    /// Absolute: the Y axis starts at 0, so the readings are seen in relation
    /// to zero. Some room is left beyond the data so the line does not lie
    /// on the frame.
    /// </summary>
    private void AutoScale()
    {
        _plot.Plot.Axes.AutoScale();
        if (!_absolute.Checked || _pointTimes.Count == 0)
        {
            return;
        }

        double bottom = Math.Min(0, _minY);
        double top = Math.Max(0, _maxY);
        double span = top - bottom;
        if (span <= 0)
        {
            span = 1; // all readings are exactly 0
        }

        // 10 % room on a side that holds data, 5 % on a side that ends at 0.
        top += span * (_maxY > 0 ? AbsoluteDataMargin : AbsoluteZeroMargin);
        bottom -= span * (_minY < 0 ? AbsoluteDataMargin : AbsoluteZeroMargin);
        _plot.Plot.Axes.SetLimitsY(bottom, top);
    }

    private const double AbsoluteDataMargin = 0.10;
    private const double AbsoluteZeroMargin = 0.05;

    /// <summary>Time axis: time only, or date and time as ScottPlot labels it by default.</summary>
    private void ApplyTimeAxisFormat()
    {
        if (_timeTicks is not null)
        {
            Func<DateTime, string>? formatter = FormatTimeOnly;
            _timeTicks.LabelFormatter = _showDate.Checked ? null : formatter;
        }
    }

    /// <summary>Time of day. Fractions of a second appear when the visible span is short.</summary>
    private string FormatTimeOnly(DateTime time)
    {
        ScottPlot.AxisLimits limits = _plot.Plot.Axes.GetLimits();
        double visibleSeconds = (limits.Right - limits.Left) * 86400;
        string format = visibleSeconds < 10 ? "HH:mm:ss.ff" : "HH:mm:ss";
        return time.ToString(format, CultureInfo.InvariantCulture);
    }

    private void OnShowDateChanged()
    {
        ApplyTimeAxisFormat();
        _plot.Refresh();
        _settings.PlotShowDate = _showDate.Checked;
        SaveSettingsQuietly();
    }

    private void OnAxisModeChanged()
    {
        FitAll();
        _settings.PlotYFromZero = _absolute.Checked;
        SaveSettingsQuietly();
    }

    /// <summary>Loads a CSV file for analysis. The live data is not affected.</summary>
    private void OpenCsv()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "CSV (*.csv)|*.csv|*.*|*.*",
        };

        if (Directory.Exists(_settings.DataFolder))
        {
            dialog.InitialDirectory = _settings.DataFolder;
        }

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        CsvReader.Result result;
        try
        {
            result = CsvReader.Read(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"{UiText.ErrorOpenCsv}\n\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!result.Rows.Exists(row => row.Value is not null))
        {
            MessageBox.Show(this, UiText.ErrorCsvEmpty, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _loadedFile = dialog.FileName;
        _live.Enabled = true;
        string title = $"{Path.GetFileName(_loadedFile)}  -  {UiText.PlotModeFile}";
        if (result.Skipped > 0)
        {
            title += $"  ({result.Skipped} {UiText.PlotSkippedLines})";
        }

        ResetData(title);
        _follow.Checked = true;
        AddRows(result.Rows);
    }

    /// <summary>Back to the running (or last) logging.</summary>
    private void ShowLive()
    {
        _loadedFile = null;
        _live.Enabled = false;
        _session = -1; // forces a fresh read of the live rows
        _follow.Checked = true;
        UpdateFromLogger();
    }

    /// <summary>Empties the plot for a new data set.</summary>
    private void ResetData(string title)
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
        _axisFunction = string.Empty;
        _axisUnit = string.Empty;
        _yLabel = string.Empty;
        _plot.Plot.YLabel(string.Empty);
        _minY = double.PositiveInfinity;
        _maxY = double.NegativeInfinity;
        _rowCount = 0;
        _gap = true;
        _crosshair.IsVisible = false;
        _readout.Text = UiText.PlotReadoutHint;
        _plot.Plot.Title(title);
        _plot.Refresh();
    }

    private void FitAll()
    {
        _follow.Checked = true;
        AutoScale();
        _plot.Refresh();
    }

    /// <summary>Cursor: snaps to the logged point nearest in time to the mouse.</summary>
    private void OnPlotMouseMove(object? sender, MouseEventArgs e)
    {
        UpdateAxisTip(e);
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
        string number = ReadingFormatter.FormatScaled(value, row.Unit, CultureInfo.CurrentCulture);
        string remark = row.Remark.Length > 0 ? $"   ({row.Remark})" : string.Empty;
        _readout.Text = $"{time}     {number}     {row.Function}{remark}";
        _plot.Refresh();
    }

    /// <summary>
    /// Shows a tooltip while the mouse is over an axis, where the wheel zooms
    /// only that axis. Shown by hand: the plot consists of nested controls, so
    /// an ordinary tooltip of the outer control would never appear.
    /// </summary>
    private void UpdateAxisTip(MouseEventArgs e)
    {
        ScottPlot.PixelRect data = _plot.Plot.LastRender.DataRect;
        string tip = string.Empty;
        if (e.X < data.Left)
        {
            tip = UiText.TipZoomY;
        }
        else if (e.Y > data.Bottom)
        {
            tip = UiText.TipZoomTime;
        }

        if (tip == _axisTip)
        {
            return;
        }

        _axisTip = tip;
        if (tip.Length > 0)
        {
            _toolTip.Show(tip, _plot, e.X + 16, e.Y + 16, 5000);
        }
        else
        {
            _toolTip.Hide(_plot);
        }
    }

    private void HideCursor()
    {
        if (_axisTip.Length > 0)
        {
            _axisTip = string.Empty;
            _toolTip.Hide(_plot);
        }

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
            FileName = Path.ChangeExtension(Path.GetFileName(_loadedFile ?? _logger.FilePath) ?? "plot", ".png"),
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
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }
}

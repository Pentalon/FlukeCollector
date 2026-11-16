using System.ComponentModel;
using System.Globalization;
using FlukeCollector.Controls;
using FlukeCollector.Device;
using FlukeCollector.Logging;
using FlukeCollector.Plotting;
using FlukeCollector.Resources;
using FlukeCollector.Settings;

namespace FlukeCollector;

/// <summary>
/// Analyze window, opened with ANALYZE: logging (interval, start, stop) and
/// plot in one place. The plot has four channels, CH1 to CH4, as curves in
/// one diagram with a common Y axis. CH1 is the channel of the logging and
/// follows it. A saved CSV file can be loaded into the channel chosen with
/// the colour keys, to compare recordings. The time axis shows the time
/// since the start, so every curve begins at 0.
/// The logging itself belongs to the main window and keeps running when this
/// window is closed.
/// Zoom: the mouse wheel over the plot zooms both axes, over an axis only
/// that axis; Shift + wheel zooms only Y, Ctrl + wheel only the time axis
/// (ScottPlot defaults). Mouse: drag = pan, wheel = zoom, right-drag = zoom,
/// as built into ScottPlot.
/// ScottPlot types are written with their full name on purpose: a
/// "using ScottPlot" would collide with Color, Label and others of WinForms.
/// </summary>
[DesignerCategory("Code")]
internal sealed class PlotForm : Form
{
    // Colours of CH1..CH4 on a white and on a dark plot. Pure red and pure
    // blue are hard to read on dark grey, so the dark set is lighter.
    private static readonly Color[] LightColors =
    {
        Color.Black, Color.FromArgb(214, 39, 40), Color.FromArgb(0, 140, 60), Color.FromArgb(31, 91, 221),
    };

    private static readonly Color[] DarkColors =
    {
        Color.White, Color.FromArgb(255, 107, 107), Color.FromArgb(102, 221, 119), Color.FromArgb(110, 170, 255),
    };

    private static readonly ScottPlot.Color CursorColor = ScottPlot.Color.FromHex("#808080");

    /// <summary>Size of the point that marks a reading.</summary>
    private const float MarkerSize = 4;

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
    private readonly Button _open;
    private readonly CheckBox _dark;
    private readonly CheckBox _points;

    // Help window, made on first use. Not modal: it can stay open beside the plot.
    private PlotHelpForm? _help;
    private readonly ScottPlot.TickGenerators.DateTimeAutomatic? _timeTicks;

    private readonly PlotChannel[] _channels = new PlotChannel[PlotChannel.Count];
    private readonly RadioButton[] _channelButtons = new RadioButton[PlotChannel.Count];

    // Font of the chosen channel key, made on first use.
    private Font? _boldFont;

    // Offset of the chosen channel: slider for coarse, number field for exact
    // setting. The slider has a fixed number of steps that is spread over
    // the range of the field.
    private const int SliderSteps = 1000;
    private readonly Label _offsetLabel = new() { AutoSize = true, Margin = new Padding(6, 9, 0, 4) };
    private readonly TrackBar _offsetSlider = new()
    {
        Minimum = -SliderSteps,
        Maximum = SliderSteps,
        TickStyle = TickStyle.None,
        SmallChange = 1,
        LargeChange = 10,
        AutoSize = false,
        Size = new Size(320, 26),
        Margin = new Padding(6, 4, 0, 0),
    };

    private readonly NumericUpDown _offsetField = new()
    {
        DecimalPlaces = 2,
        Width = 96,
        TextAlign = HorizontalAlignment.Right,
        Margin = new Padding(6, 5, 0, 4),
    };

    private readonly Button _offsetZero = new() { Text = "0", AutoSize = true, MinimumSize = new Size(32, 0), Margin = new Padding(8, 3, 3, 3) };

    // Set while the program itself writes the number field, so that this is
    // not taken for an entry of the user.
    private bool _settingOffset;

    // Channel chosen with the colour keys: Open CSV loads into it, the cursor reads it.
    private int _active;

    // CH1 shows a loaded file instead of the logging. Ends with the next start.
    private bool _fileInFirst;

    // Legend: a field of its own on top of the plot, so that it can be
    // moved and folded. The legend of the plot library is drawn only into a
    // saved picture, from the same lines.
    private readonly PlotLegend _legend = new() { Visible = false };
    private readonly List<ScottPlot.LegendItem> _legendItems = new();

    // Places the plot library has for its legend, by row and column of the
    // third of the diagram the legend field lies in.
    private static readonly ScottPlot.Alignment[,] LegendPlaces =
    {
        { ScottPlot.Alignment.UpperLeft, ScottPlot.Alignment.UpperCenter, ScottPlot.Alignment.UpperRight },
        { ScottPlot.Alignment.MiddleLeft, ScottPlot.Alignment.MiddleCenter, ScottPlot.Alignment.MiddleRight },
        { ScottPlot.Alignment.LowerLeft, ScottPlot.Alignment.LowerCenter, ScottPlot.Alignment.LowerRight },
    };

    // What legend and title showed last: they are rebuilt only when something changed.
    private string _legendKey = string.Empty;
    private string _title = string.Empty;
    private readonly Label _readout;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 500 };

    // Y label currently shown.
    private string _yLabel = string.Empty;

    // Tooltip currently shown for an axis.
    private string _axisTip = string.Empty;

    // Logging session shown in CH1, and how many of its rows were taken over.
    private int _session = -1;
    private int _rowCount;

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
        _dark = new CheckBox { Text = UiText.PlotDark, Checked = settings.PlotDark, AutoSize = true, Margin = new Padding(0, 8, 12, 4) };
        _toolTip.SetToolTip(_dark, UiText.TipPlotDark);
        _points = new CheckBox { Text = UiText.PlotPoints, Checked = settings.PlotPoints, AutoSize = true, Margin = new Padding(0, 8, 12, 4) };
        _toolTip.SetToolTip(_points, UiText.TipPlotPoints);

        // Channel keys CH1..CH4 in the colour of their curve. A panel of
        // their own: radio buttons of one panel switch each other off, and
        // the toolbar holds another pair of them.
        var channelPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(4, 2, 8, 0),
        };
        for (int i = 0; i < PlotChannel.Count; i++)
        {
            int index = i;
            _channels[i] = new PlotChannel(i);
            var key = new RadioButton
            {
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                Text = _channels[i].Name,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                Size = new Size(54, 27),
                Margin = new Padding(2, 2, 2, 2),
                Checked = i == 0,
            };
            key.CheckedChanged += (_, _) =>
            {
                if (key.Checked)
                {
                    OnChannelChosen(index);
                }
            };
            key.ContextMenuStrip = BuildChannelMenu(index);
            _channelButtons[i] = key;
            channelPanel.Controls.Add(key);
        }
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
        help.Click += (_, _) => ShowHelp();
        _toolTip.SetToolTip(help, UiText.TipPlotHelp);
        _open.Click += (_, _) => OpenCsv();
        _dark.CheckedChanged += (_, _) => OnThemeChanged();
        _points.CheckedChanged += (_, _) => OnPointsChanged();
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
        toolbar.Controls.Add(channelPanel);
        toolbar.Controls.Add(_open);
        toolbar.Controls.Add(_follow);
        toolbar.Controls.Add(fit);
        toolbar.Controls.Add(axisLabel);
        toolbar.Controls.Add(_absolute);
        toolbar.Controls.Add(_relative);
        toolbar.Controls.Add(_dark);
        toolbar.Controls.Add(_points);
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

        // Offset bar: label, slider, number field in seconds, back to 0
        _toolTip.SetToolTip(_offsetSlider, UiText.TipOffset);
        _toolTip.SetToolTip(_offsetField, UiText.TipOffset);
        _toolTip.SetToolTip(_offsetZero, UiText.TipOffsetZero);
        _offsetSlider.Scroll += (_, _) => OnOffsetSlider();
        _offsetField.ValueChanged += (_, _) => OnOffsetField();
        _offsetZero.Click += (_, _) => SetOffset(0);

        var offsetBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(4, 0, 4, 2),
        };
        offsetBar.Controls.Add(_offsetLabel);
        offsetBar.Controls.Add(_offsetSlider);
        offsetBar.Controls.Add(_offsetField);
        offsetBar.Controls.Add(new Label { Text = UiText.UnitSeconds, AutoSize = true, Margin = new Padding(3, 9, 0, 4) });
        offsetBar.Controls.Add(_offsetZero);

        // The fill control first, then the edges. Of two controls docked to
        // the top, the one added later lies further out: logging bar on top,
        // the offset bar next to the plot.
        Controls.Add(_plot);
        Controls.Add(offsetBar);

        // The legend is a child of the plot control and lies in front of
        // its drawing surface.
        _legend.Collapsed = settings.PlotLegendCollapsed;
        _toolTip.SetToolTip(_legend, UiText.TipPlotLegend);
        _legend.Dragged += (_, _) => OnLegendDragged();
        _legend.CollapsedChanged += (_, _) => OnLegendCollapsedChanged();
        _plot.Controls.Add(_legend);
        _legend.BringToFront();
        _plot.SizeChanged += (_, _) => PlaceLegend();
        Controls.Add(toolbar);
        Controls.Add(logBar);
        Controls.Add(_readout);

        // Plot. The time axis is the date axis of the library with a fixed
        // zero, labelled as time since the start (see PlotTime).
        _timeTicks = _plot.Plot.Axes.DateTimeTicksBottom().TickGenerator as ScottPlot.TickGenerators.DateTimeAutomatic;
        if (_timeTicks is not null)
        {
            _timeTicks.LabelFormatter = FormatElapsed;
        }

        _plot.Plot.XLabel(UiText.PlotTimeAxis);

        // Y axis without exponents: the labels are scaled to the unit prefix
        // shown in the axis title, e.g. 3.5 with the title DCV [\u00B5V].
        _plot.Plot.Axes.Left.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic { LabelFormatter = FormatYTick };
        _crosshair = _plot.Plot.Add.Crosshair(0, 0);
        _crosshair.IsVisible = false;
        _crosshair.LineColor = CursorColor;
        ApplyTheme();
        ShowOffset();

        _plot.MouseMove += OnPlotMouseMove;
        _plot.MouseLeave += (_, _) => HideCursor();

        // Panning or zooming by hand ends the automatic view.
        _plot.MouseDown += (_, _) => _follow.Checked = false;
        _plot.MouseWheel += (_, _) => _follow.Checked = false;

        _timer.Tick += (_, _) =>
        {
            UpdateLoggingBar();
            UpdateFromLogger();

            // Zooming by hand can change the prefix of the Y axis, and the
            // end of the logging the legend. A legend that was never moved
            // follows the corner of the diagram, which moves with the width
            // of the axis labels.
            UpdateLegend();
            PlaceLegend();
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

        // CH1 shows the new logging, also when a loaded file was in it.
        _fileInFirst = false;
        _session = -1;
        _follow.Checked = true;
        UpdateFromLogger();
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

    /// <summary>Takes over the rows the logger wrote since the last call into CH1.</summary>
    private void UpdateFromLogger()
    {
        if (_fileInFirst)
        {
            return; // CH1 shows a loaded file, the logged rows wait
        }

        PlotChannel channel = _channels[0];
        bool changed = false;
        if (_logger.SessionId != _session)
        {
            ClearChannel(channel);
            channel.Source = _logger.FilePath is null ? string.Empty : Path.GetFileName(_logger.FilePath);
            _session = _logger.SessionId;
            _rowCount = 0;
            changed = true;
        }

        IReadOnlyList<LogRow> rows = _logger.GetRowsFrom(_rowCount);
        if (rows.Count > 0)
        {
            _rowCount += rows.Count;
            channel.Add(rows);
            changed = true;
        }

        if (changed)
        {
            Redraw();
        }
    }

    /// <summary>Takes the curve of a channel out of the plot and empties the channel.</summary>
    private void ClearChannel(PlotChannel channel)
    {
        foreach (PlotChannel.Run run in channel.Runs)
        {
            if (run.Line is ScottPlot.IPlottable line)
            {
                _plot.Plot.Remove(line);
            }
        }

        channel.Clear();
    }

    /// <summary>
    /// Draws the runs that received points and brings axis title, legend,
    /// title and view up to date.
    /// </summary>
    private void Redraw()
    {
        foreach (PlotChannel channel in _channels)
        {
            foreach (PlotChannel.Run run in channel.Runs)
            {
                if (!run.Dirty)
                {
                    continue;
                }

                if (run.Line is ScottPlot.IPlottable old)
                {
                    _plot.Plot.Remove(old);
                }

                var xs = new double[run.Seconds.Count];
                for (int i = 0; i < xs.Length; i++)
                {
                    xs[i] = PlotTime.ToAxis(run.Seconds[i] + channel.Offset);
                }

                ScottPlot.Plottables.Scatter line = _plot.Plot.Add.Scatter(xs, run.Values.ToArray(), LineColorOf(channel));
                line.LineWidth = 1.5f;
                line.MarkerSize = MarkerSizeOf(xs.Length);
                line.IsVisible = channel.Visible;
                run.Line = line;
                run.Dirty = false;
            }
        }

        if (_follow.Checked)
        {
            AutoScale();
        }

        UpdateYAxisLabel();
        UpdateLegend();
        UpdateTitle();
        UpdateChannelTips();
        ShowOffset(); // its range follows the longest recording
        _plot.Refresh();
    }

    // ---------------------------------------------------------------------
    // Channels, colours, legend
    // ---------------------------------------------------------------------

    private Color[] ChannelColors => _dark.Checked ? DarkColors : LightColors;

    private ScottPlot.Color LineColorOf(PlotChannel channel) => ScottPlot.Color.FromColor(ChannelColors[channel.Index]);

    /// <summary>The first channel that holds readings: it gives the Y axis its function and unit. Null when all are empty.</summary>
    private PlotChannel? AxisChannel() => Array.Find(_channels, channel => channel.HasData);

    private void OnChannelChosen(int index)
    {
        _active = index;
        StyleChannelButtons();
        ShowOffset();
        HideCursor();
        _readout.Text = UiText.PlotReadoutHint;
    }

    // ---------------------------------------------------------------------
    // Offset of the chosen channel
    // ---------------------------------------------------------------------

    /// <summary>
    /// Largest offset that can be set: the duration of the longest recording
    /// in the plot, at least one second, and never less than the offset the
    /// chosen channel already has.
    /// </summary>
    private double OffsetRange()
    {
        double range = 1;
        foreach (PlotChannel channel in _channels)
        {
            range = Math.Max(range, channel.Duration);
        }

        return Math.Ceiling(Math.Max(range, Math.Abs(_channels[_active].Offset)));
    }

    /// <summary>
    /// Brings label, slider and number field in line with the chosen channel.
    /// CH1 is the reference of the others and has no offset.
    /// </summary>
    private void ShowOffset()
    {
        PlotChannel channel = _channels[_active];
        bool enabled = channel.Index > 0;
        double range = OffsetRange();

        _settingOffset = true;
        try
        {
            _offsetLabel.Text = string.Format(UiText.LabelOffset, channel.Name);
            _offsetSlider.Enabled = enabled;
            _offsetField.Enabled = enabled;
            _offsetZero.Enabled = enabled;

            // First the widest limits, then the value, then the limits: the
            // field would otherwise cut a value that lies outside the old ones.
            _offsetField.Minimum = decimal.MinValue;
            _offsetField.Maximum = decimal.MaxValue;
            _offsetField.Value = (decimal)Math.Round(channel.Offset, 2);
            _offsetField.Minimum = (decimal)-range;
            _offsetField.Maximum = (decimal)range;
            _offsetField.Increment = (decimal)Math.Round(channel.Step, 2);
            _offsetSlider.Value = Math.Clamp((int)Math.Round(channel.Offset / range * SliderSteps), -SliderSteps, SliderSteps);
        }
        finally
        {
            _settingOffset = false;
        }
    }

    private void OnOffsetSlider() =>
        SetOffset(Math.Round(_offsetSlider.Value / (double)SliderSteps * OffsetRange(), 2));

    private void OnOffsetField()
    {
        if (!_settingOffset)
        {
            SetOffset((double)_offsetField.Value);
        }
    }

    /// <summary>Shifts the curve of the chosen channel to this offset in seconds.</summary>
    private void SetOffset(double seconds)
    {
        PlotChannel channel = _channels[_active];
        if (channel.Index == 0 || seconds == channel.Offset)
        {
            ShowOffset();
            return;
        }

        channel.Offset = seconds;
        channel.Touch();
        _crosshair.IsVisible = false;
        Redraw(); // draws the shifted curve, and shows the offset in field, slider and legend
    }

    /// <summary>
    /// Menu of a channel key (right click): empty the channel, or hide and
    /// show its curve.
    /// </summary>
    private ContextMenuStrip BuildChannelMenu(int index)
    {
        var clear = new ToolStripMenuItem(UiText.PlotChannelClear, null, (_, _) => ClearChosen(index));
        var hide = new ToolStripMenuItem(UiText.PlotChannelHide, null, (_, _) => ToggleVisible(index));
        var menu = new ContextMenuStrip();
        menu.Items.Add(clear);
        menu.Items.Add(hide);
        menu.Opening += (_, _) =>
        {
            PlotChannel channel = _channels[index];

            // The curve of a running logging stays: CH1 belongs to it.
            bool logging = index == 0 && !_fileInFirst && _logger.IsRunning;
            clear.Enabled = channel.HasData && !logging;
            hide.Enabled = channel.HasData;
            hide.Text = channel.Visible ? UiText.PlotChannelHide : UiText.PlotChannelShow;
        };
        return menu;
    }

    /// <summary>Empties a channel and takes its curve out of the plot.</summary>
    private void ClearChosen(int index)
    {
        ClearChannel(_channels[index]);
        if (index == 0)
        {
            // CH1 is free for the next logging. The rows of the last one do
            // not come back: they were taken over already.
            _fileInFirst = false;
        }

        _crosshair.IsVisible = false;
        StyleChannelButtons();
        Redraw();
        _readout.Text = UiText.PlotReadoutHint;
    }

    /// <summary>Hides the curve of a channel, or shows it again. The data stays.</summary>
    private void ToggleVisible(int index)
    {
        PlotChannel channel = _channels[index];
        channel.Visible = !channel.Visible;
        foreach (PlotChannel.Run run in channel.Runs)
        {
            if (run.Line is ScottPlot.IPlottable line)
            {
                line.IsVisible = channel.Visible;
            }
        }

        if (index == _active)
        {
            _crosshair.IsVisible = false;
        }

        StyleChannelButtons();
        Redraw(); // legend and view follow
    }

    /// <summary>
    /// The keys carry the colour of their curve; the chosen one has a thick
    /// frame and bold text. The key of a hidden curve is grey with the text
    /// in the colour of the curve.
    /// </summary>
    private void StyleChannelButtons()
    {
        Color[] colors = ChannelColors;
        Color grey = _dark.Checked ? Color.FromArgb(64, 64, 64) : SystemColors.Control;
        for (int i = 0; i < _channelButtons.Length; i++)
        {
            RadioButton key = _channelButtons[i];
            bool hidden = !_channels[i].Visible;
            Color color = hidden ? grey : colors[i];
            bool chosen = i == _active;
            key.BackColor = color;
            key.ForeColor = hidden ? colors[i]
                : color.R * 0.299 + color.G * 0.587 + color.B * 0.114 > 140 ? Color.Black : Color.White;
            key.FlatAppearance.CheckedBackColor = color;
            key.FlatAppearance.MouseOverBackColor = color;
            key.FlatAppearance.MouseDownBackColor = color;
            key.FlatAppearance.BorderColor = chosen ? SystemColors.Highlight : SystemColors.ControlDark;
            key.FlatAppearance.BorderSize = chosen ? 3 : 1;
            key.Font = chosen ? _boldFont ??= new Font(Font, FontStyle.Bold) : Font;
        }
    }

    /// <summary>Tooltip of each key: what the channel holds.</summary>
    private void UpdateChannelTips()
    {
        foreach (PlotChannel channel in _channels)
        {
            string content = channel.HasData ? channel.Source : UiText.PlotChannelEmpty;
            if (channel.Index == 0)
            {
                content += $" ({UiText.TipChannelLogging})";
            }

            if (!channel.Visible)
            {
                content += $" ({UiText.PlotChannelHidden})";
            }

            string tip = string.Format(UiText.TipChannel, channel.Name, content);
            RadioButton key = _channelButtons[channel.Index];
            if (!Equals(key.Tag, tip))
            {
                key.Tag = tip;
                _toolTip.SetToolTip(key, tip);
            }
        }
    }

    /// <summary>Colours of the plot: dark grey with light curves, or white.</summary>
    private void ApplyTheme()
    {
        bool dark = _dark.Checked;
        ScottPlot.Color figure = ScottPlot.Color.FromHex(dark ? "#2B2B2B" : "#FFFFFF");
        ScottPlot.Color data = ScottPlot.Color.FromHex(dark ? "#1E1E1E" : "#FFFFFF");
        ScottPlot.Color text = ScottPlot.Color.FromHex(dark ? "#D0D0D0" : "#000000");
        ScottPlot.Color grid = dark ? new ScottPlot.Color(255, 255, 255, 34) : new ScottPlot.Color(0, 0, 0, 26);

        ScottPlot.Plot plot = _plot.Plot;
        plot.FigureBackground.Color = figure;
        plot.DataBackground.Color = data;
        plot.Axes.Color(text); // labels, ticks and frame of all axes, and the title
        plot.Grid.MajorLineColor = grid;
        plot.Legend.BackgroundColor = figure;
        plot.Legend.FontColor = text;
        plot.Legend.OutlineColor = text;
        plot.Legend.ShadowColor = ScottPlot.Colors.Transparent;
        _legend.BackColor = dark ? Color.FromArgb(0x2B, 0x2B, 0x2B) : Color.White;
        _legend.ForeColor = dark ? Color.FromArgb(0xD0, 0xD0, 0xD0) : Color.Black;
        _legend.BorderColor = Color.FromArgb(128, 128, 128);

        foreach (PlotChannel channel in _channels)
        {
            foreach (PlotChannel.Run run in channel.Runs)
            {
                if (run.Line is ScottPlot.Plottables.Scatter line)
                {
                    line.Color = LineColorOf(channel);
                }
            }
        }

        StyleChannelButtons();
        _legendKey = string.Empty; // the colours of its entries changed
        UpdateLegend();
        _plot.Refresh();
    }

    private void OnThemeChanged()
    {
        ApplyTheme();
        _settings.PlotDark = _dark.Checked;
        SaveSettingsQuietly();
    }

    /// <summary>
    /// Size of the points of a run. With Points every reading is marked.
    /// Without it only the line is drawn; a reading that stands alone has
    /// no line and is marked always, it would not be seen otherwise.
    /// </summary>
    private float MarkerSizeOf(int points) => _points.Checked || points == 1 ? MarkerSize : 0;

    private void OnPointsChanged()
    {
        foreach (PlotChannel channel in _channels)
        {
            foreach (PlotChannel.Run run in channel.Runs)
            {
                if (run.Line is ScottPlot.Plottables.Scatter line)
                {
                    line.MarkerSize = MarkerSizeOf(run.Seconds.Count);
                }
            }
        }

        _plot.Refresh();
        _settings.PlotPoints = _points.Checked;
        SaveSettingsQuietly();
    }

    /// <summary>Opens the help window, or brings it to the front when it is open.</summary>
    private void ShowHelp()
    {
        if (_help is null || _help.IsDisposed)
        {
            _help = new PlotHelpForm($"{Text} - {UiText.PlotHelpTitle}", UiText.PlotHelp);
            _help.Show(this);
        }
        else
        {
            _help.Activate();
        }
    }

    /// <summary>
    /// Legend: one entry per channel that holds readings, with its colour,
    /// the name of its file and the interval of its readings.
    /// </summary>
    private void UpdateLegend()
    {
        var items = new List<ScottPlot.LegendItem>();
        var entries = new List<PlotLegend.Entry>();
        string key = _dark.Checked ? "dark" : "light";
        foreach (PlotChannel channel in _channels)
        {
            if (!channel.HasData || !channel.Visible)
            {
                continue; // a hidden curve is not named either, the picture shows what is drawn
            }

            string text = $"{channel.Name}  {channel.Source}";
            if (channel.Interval > 0)
            {
                // Recordings with different intervals look alike as lines.
                text += "  " + string.Format(UiText.PlotEvery, PlotTime.FormatInterval(channel.Interval));
            }

            if (channel.Index == 0 && !_fileInFirst && _logger.IsRunning)
            {
                text += $"  ({UiText.PlotLive})";
            }

            if (channel.Offset != 0)
            {
                // A shifted curve says so, also in a saved picture.
                text += string.Create(CultureInfo.InvariantCulture, $"  ({channel.Offset:+0.##;-0.##} {UiText.UnitSeconds})");
            }

            key += "|" + text;
            entries.Add(new PlotLegend.Entry(text, ChannelColors[channel.Index]));
            items.Add(new ScottPlot.LegendItem
            {
                LabelText = text,
                LineColor = LineColorOf(channel),
                LineWidth = 2,
                MarkerShape = ScottPlot.MarkerShape.None,
            });
        }

        if (key == _legendKey)
        {
            return;
        }

        _legendKey = key;
        _legendItems.Clear();
        _legendItems.AddRange(items);
        _legend.SetEntries(entries);
        _legend.Visible = entries.Count > 0;
        PlaceLegend(); // its width changed
    }

    /// <summary>
    /// Puts the legend field where it belongs: at the place the user gave
    /// it, kept as a part of the room in the plot so that it survives a
    /// change of the window size, or in the upper left corner of the diagram.
    /// </summary>
    private void PlaceLegend()
    {
        if (!_legend.Visible || _legend.IsDragging)
        {
            return;
        }

        Point place;
        if (_settings.PlotLegendX >= 0 && _settings.PlotLegendY >= 0)
        {
            place = new Point(
                (int)Math.Round(Math.Min(_settings.PlotLegendX, 1) * Math.Max(0, _plot.Width - _legend.Width)),
                (int)Math.Round(Math.Min(_settings.PlotLegendY, 1) * Math.Max(0, _plot.Height - _legend.Height)));
        }
        else
        {
            // Before the first drawing the diagram has no size yet.
            ScottPlot.PixelRect data = _plot.Plot.LastRender.DataRect;
            int gap = (int)Math.Round(8 * DeviceDpi / 96d);
            place = data.Right > data.Left
                ? new Point((int)data.Left + gap, (int)data.Top + gap)
                : new Point(10 * gap, 5 * gap);
        }

        place = _legend.Clamp(place);
        if (_legend.Location != place)
        {
            _legend.Location = place;
        }
    }

    /// <summary>Part of the room that lies before a position, 0 to 1.</summary>
    private static double PartOf(int position, int room) =>
        room > 0 ? Math.Clamp(position / (double)room, 0, 1) : 0;

    private void RememberLegendPlace()
    {
        _settings.PlotLegendX = PartOf(_legend.Left, _plot.Width - _legend.Width);
        _settings.PlotLegendY = PartOf(_legend.Top, _plot.Height - _legend.Height);
    }

    private void OnLegendDragged()
    {
        RememberLegendPlace();
        SaveSettingsQuietly();
    }

    private void OnLegendCollapsedChanged()
    {
        // The field keeps its upper left corner as far as it fits. A legend
        // that was never moved stays in the corner of the diagram anyway.
        Point place = _legend.Clamp(_legend.Location);
        if (_legend.Location != place)
        {
            _legend.Location = place;
        }

        if (_settings.PlotLegendX >= 0 && _settings.PlotLegendY >= 0)
        {
            RememberLegendPlace();
        }

        _settings.PlotLegendCollapsed = _legend.Collapsed;
        SaveSettingsQuietly();
    }

    /// <summary>
    /// Place of the legend in a saved picture: the corner, edge or middle
    /// of the diagram that is nearest to the legend field.
    /// </summary>
    private ScottPlot.Alignment LegendPlaceInPicture()
    {
        ScottPlot.PixelRect data = _plot.Plot.LastRender.DataRect;
        if (data.Right <= data.Left || data.Bottom <= data.Top)
        {
            return ScottPlot.Alignment.UpperLeft;
        }

        double x = (_legend.Left + _legend.Width / 2d - data.Left) / (data.Right - data.Left);
        double y = (_legend.Top + _legend.Height / 2d - data.Top) / (data.Bottom - data.Top);
        return LegendPlaces[Third(y), Third(x)];
    }

    /// <summary>The third a position lies in: 0, 1 or 2. Positions outside count to the nearest third.</summary>
    private static int Third(double part) => part < 1 / 3d ? 0 : part < 2 / 3d ? 1 : 2;

    /// <summary>
    /// Title of the plot: a hint while it is empty, and a warning when the
    /// logging measures another quantity than the loaded channels hold.
    /// </summary>
    private void UpdateTitle()
    {
        string title = string.Empty;
        PlotChannel first = _channels[0];
        if (AxisChannel() is null)
        {
            title = UiText.PlotNoData;
        }
        else if (first.HasData && PlotChannel.FirstOther(_channels, first, first.Function, first.Unit) is { } other)
        {
            title = string.Format(UiText.PlotMismatch, first.Quantity, other.Quantity);
        }

        if (title != _title)
        {
            _title = title;
            _plot.Plot.Title(title);
        }
    }

    /// <summary>Factor and prefix for the Y axis, from the range that is visible right now.</summary>
    private (double Factor, string Prefix) CurrentYScale()
    {
        if (!ReadingFormatter.TakesPrefix(AxisChannel()?.Unit ?? string.Empty))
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
        string function = AxisChannel()?.Function ?? string.Empty;
        string unit = AxisChannel()?.Unit ?? string.Empty;
        string label = unit.Length > 0
            ? $"{function} [{CurrentYScale().Prefix}{unit}]"
            : function;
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
        if (!_absolute.Checked || AxisChannel() is null)
        {
            return;
        }

        // Range of the readings of all channels.
        double minY = double.PositiveInfinity;
        double maxY = double.NegativeInfinity;
        foreach (PlotChannel channel in _channels)
        {
            if (channel.HasData && channel.Visible)
            {
                minY = Math.Min(minY, channel.MinY);
                maxY = Math.Max(maxY, channel.MaxY);
            }
        }

        double bottom = Math.Min(0, minY);
        double top = Math.Max(0, maxY);
        double span = top - bottom;
        if (span <= 0)
        {
            span = 1; // all readings are exactly 0
        }

        // 10 % room on a side that holds data, 5 % on a side that ends at 0.
        top += span * (maxY > 0 ? AbsoluteDataMargin : AbsoluteZeroMargin);
        bottom -= span * (minY < 0 ? AbsoluteDataMargin : AbsoluteZeroMargin);
        _plot.Plot.Axes.SetLimitsY(bottom, top);
    }

    private const double AbsoluteDataMargin = 0.10;
    private const double AbsoluteZeroMargin = 0.05;

    /// <summary>
    /// Label of the time axis: time since the start. Fractions of a second
    /// appear when the visible span is short.
    /// </summary>
    private string FormatElapsed(DateTime axisTime)
    {
        ScottPlot.AxisLimits limits = _plot.Plot.Axes.GetLimits();
        double visibleSeconds = (limits.Right - limits.Left) * 86400;
        return PlotTime.Format(PlotTime.Seconds(axisTime), visibleSeconds < 10);
    }

    private void OnAxisModeChanged()
    {
        FitAll();
        _settings.PlotYFromZero = _absolute.Checked;
        SaveSettingsQuietly();
    }

    /// <summary>
    /// Loads a CSV file into the chosen channel. CH1 belongs to the logging
    /// while it runs; the other channels can be loaded at any time.
    /// </summary>
    private void OpenCsv()
    {
        PlotChannel channel = _channels[_active];
        if (channel.Index == 0 && _logger.IsRunning)
        {
            MessageBox.Show(this, UiText.PlotFirstIsLogging, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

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

        // Only readings of the same quantity share the Y axis.
        LogRow reading = result.Rows.Find(row => row.Value is not null);
        if (PlotChannel.FirstOther(_channels, channel, reading.Function, reading.Unit) is { } other)
        {
            string message = string.Format(
                UiText.ErrorCsvOtherQuantity,
                PlotChannel.QuantityOf(reading.Function, reading.Unit),
                other.Quantity,
                other.Name);
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        ClearChannel(channel);
        channel.Source = Path.GetFileName(dialog.FileName);
        channel.Skipped = result.Skipped;
        channel.Add(result.Rows);
        if (channel.Index == 0)
        {
            _fileInFirst = true; // until the next start of the logging
        }

        _crosshair.IsVisible = false;
        _follow.Checked = true;
        StyleChannelButtons(); // a hidden channel is visible again with its new file
        Redraw();

        string loaded = string.Format(UiText.PlotLoaded, channel.Name, channel.Source);
        _readout.Text = result.Skipped > 0 ? $"{loaded}  ({result.Skipped} {UiText.PlotSkippedLines})" : loaded;
    }

    private void FitAll()
    {
        _follow.Checked = true;
        AutoScale();
        _plot.Refresh();
    }

    /// <summary>Cursor: snaps to the point of the chosen channel nearest in time to the mouse.</summary>
    private void OnPlotMouseMove(object? sender, MouseEventArgs e)
    {
        UpdateAxisTip(e);
        PlotChannel channel = _channels[_active];
        ScottPlot.Coordinates mouse = _plot.Plot.GetCoordinates(new ScottPlot.Pixel(e.X, e.Y));
        int point = channel.Visible ? channel.Nearest(PlotTime.FromAxis(mouse.X)) : -1;
        if (point < 0)
        {
            return; // the chosen channel is empty or hidden
        }

        LogRow row = channel.RowAt(point);
        double value = row.Value ?? double.NaN;
        double seconds = channel.SecondsAt(point) + channel.Offset;
        _crosshair.Position = new ScottPlot.Coordinates(PlotTime.ToAxis(seconds), value);
        _crosshair.IsVisible = true;

        // Time on the axis, and the real time of the reading as in the file.
        string elapsed = PlotTime.Format(seconds, true);
        string time = row.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        string number = ReadingFormatter.FormatScaled(value, row.Unit, CultureInfo.CurrentCulture);
        string remark = row.Remark.Length > 0 ? $"   ({row.Remark})" : string.Empty;
        _readout.Text = $"{channel.Name}     {elapsed}     {time}     {number}     {row.Function}{remark}";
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
            FileName = Path.ChangeExtension(AxisChannel()?.Source ?? "plot", ".png"),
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
            // The legend field is not part of the drawing. For the picture
            // the legend of the plot library is switched on, always with
            // all lines, also when the field is folded.
            try
            {
                if (_legendItems.Count > 0)
                {
                    _plot.Plot.ShowLegend(_legendItems, LegendPlaceInPicture());
                    _plot.Plot.Legend.DisplayPlottableLegendItems = false; // only the entries made here
                }

                _plot.Plot.SavePng(dialog.FileName, Math.Max(_plot.Width, 100), Math.Max(_plot.Height, 100));
            }
            finally
            {
                _plot.Plot.HideLegend();
            }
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
            _boldFont?.Dispose();
        }

        base.Dispose(disposing);
    }
}

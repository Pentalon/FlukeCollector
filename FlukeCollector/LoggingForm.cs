using System.ComponentModel;
using FlukeCollector.Logging;
using FlukeCollector.Resources;
using FlukeCollector.Settings;

namespace FlukeCollector;

/// <summary>What the main window has to do after the logging dialog.</summary>
internal enum LoggingRequest
{
    None,
    Start,
    Stop,
}

/// <summary>
/// Logging dialog, opened with MEMORY: interval, start and stop.
/// Built in code. On Start the interval is written to the settings.
/// </summary>
[DesignerCategory("Code")]
internal sealed class LoggingForm : Form
{
    private readonly AppSettings _settings;
    private readonly bool _running;
    private readonly NumericUpDown _interval = new()
    {
        DecimalPlaces = 2,
        Minimum = 0.25m,
        Maximum = 86400m,
        Increment = 1m,
        Width = 90,
        Anchor = AnchorStyles.Left,
        TextAlign = HorizontalAlignment.Right,
    };

    private readonly ComboBox _unit = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 70,
        Anchor = AnchorStyles.Left,
    };

    private readonly ErrorProvider _errors = new();

    // Seconds per unit, in the order of the entries in the unit list.
    private static readonly double[] UnitSeconds = { 1, 60, 3600 };

    public LoggingForm(AppSettings settings, CsvLogger logger)
    {
        _settings = settings;
        _running = logger.IsRunning;

        Text = UiText.LoggingTitle;
        Font = SystemFonts.MessageBoxFont ?? Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        _errors.ContainerControl = this;
        _errors.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            Dock = DockStyle.Fill,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // Row 0: interval
        _unit.Items.AddRange(new object[] { UiText.UnitSeconds, UiText.UnitMinutes, UiText.UnitHours });
        ShowInterval(_running ? logger.Interval.TotalSeconds : settings.LogIntervalSeconds);
        _interval.Enabled = !_running;
        _unit.Enabled = !_running;
        grid.Controls.Add(CreateLabel(UiText.LabelInterval), 0, 0);
        grid.Controls.Add(_interval, 1, 0);
        grid.Controls.Add(_unit, 2, 0);

        // Row 1: folder
        AddInfoRow(grid, 1, UiText.LabelDataFolder, settings.DataFolder);

        // Rows 2-4: state of the logging
        AddInfoRow(grid, 2, UiText.LabelLogState, _running ? UiText.LogStateRunning : UiText.LogStateStopped);
        AddInfoRow(grid, 3, UiText.LabelLogFile, logger.FilePath is null ? "-" : Path.GetFileName(logger.FilePath));
        AddInfoRow(grid, 4, UiText.LabelLogRows, logger.FilePath is null ? "-" : logger.RowCount.ToString());

        // Row 5: buttons
        var action = new Button { Text = _running ? UiText.ButtonStop : UiText.ButtonStart, AutoSize = true, MinimumSize = new Size(86, 0) };
        var close = new Button { Text = UiText.ButtonClose, AutoSize = true, MinimumSize = new Size(86, 0), DialogResult = DialogResult.Cancel };
        action.Click += OnActionClicked;

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 0),
        };
        buttons.Controls.Add(close);
        buttons.Controls.Add(action);
        grid.Controls.Add(buttons, 0, 5);
        grid.SetColumnSpan(buttons, 3);

        Controls.Add(grid);
        AcceptButton = action;
        CancelButton = close;
    }

    /// <summary>Start or Stop was pressed. Valid after the dialog closed with OK.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public LoggingRequest Request { get; private set; } = LoggingRequest.None;

    private static Label CreateLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 8, 12, 8),
    };

    private static void AddInfoRow(TableLayoutPanel grid, int row, string caption, string value)
    {
        var label = new Label
        {
            Text = value,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 8, 3, 8),
        };
        grid.Controls.Add(CreateLabel(caption), 0, row);
        grid.Controls.Add(label, 1, row);
        grid.SetColumnSpan(label, 2);
    }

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

    private void OnActionClicked(object? sender, EventArgs e)
    {
        if (_running)
        {
            Request = LoggingRequest.Stop;
            DialogResult = DialogResult.OK;
            return;
        }

        _errors.Clear();
        double seconds = (double)_interval.Value * UnitSeconds[Math.Max(0, _unit.SelectedIndex)];
        if (!AppSettings.IsValidLogInterval(seconds))
        {
            _errors.SetError(_unit, UiText.ErrorInterval);
            return; // keep the dialog open
        }

        _settings.LogIntervalSeconds = seconds;
        Request = LoggingRequest.Start;
        DialogResult = DialogResult.OK;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _errors.Dispose();
        }

        base.Dispose(disposing);
    }
}

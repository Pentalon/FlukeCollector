using System.Runtime.InteropServices;
using FlukeCollector.Controls;
using FlukeCollector.Device;
using FlukeCollector.Logging;
using FlukeCollector.Menus;
using FlukeCollector.Resources;
using FlukeCollector.Settings;

namespace FlukeCollector;

public partial class MainForm : Form
{
    // Client area width : height. All sizes inside derive from the window size.
    private const float AspectRatio = 2.6f;
    private const int BaseClientWidth = 1040;
    private const int MinClientWidth = 650;

    private readonly DisplayPanel _display = new();
    private readonly ReadingHistory _history;
    private readonly ReadingListPanel _readingList;
    private readonly Dictionary<string, PanelButton> _functionKeys = new();
    private readonly PanelButton[] _softkeys = new PanelButton[5];
    private PanelButton _powerKey = null!;
    private readonly ToolTip _toolTip = new();
    private readonly MeterSession _session = new();
    private readonly CsvLogger _logger;
    private PanelButton _analyzeKey = null!;
    private PanelButton _zeroKey = null!;
    private PanelButton _measSetupKey = null!;

    // The softkey labels on the display at the moment.
    private SoftkeyLabel[] _shownSoftkeys = Array.Empty<SoftkeyLabel>();
    private readonly MeasSetupMenu _measMenu;
    private readonly FunctionKeys _functionKeysMenu = new();
    private PlotForm? _plotForm;
    private string _status = string.Empty;
    private DateTime _noticeUntil = DateTime.MinValue;
    private string _shownFunction = string.Empty;
    // Latest known settings of the meter (function, range, zero, trigger),
    // from the last reading or status. Its value is not used.
    private Reading? _meter;

    // Function the value on the display belongs to. Empty when no value is shown.
    private string _valueFunction = string.Empty;
    private const string NoValue = "-.------";
    private readonly AppSettings _settings;
    private readonly string? _settingsLoadError;

    public MainForm()
    {
        InitializeComponent();
        Text = AppInfo.Title;
        AppIcon.ApplyTo(this);
        _settings = AppSettings.Load(out _settingsLoadError);
        _history = new ReadingHistory(_settings.HistorySize);
        _readingList = new ReadingListPanel(_history) { ContextMenuStrip = BuildHistoryMenu() };
        _logger = new CsvLogger(_session);
        _measMenu = new MeasSetupMenu(_session.QueryAsync, _session.Enqueue, AskTriggerDelay, AskSamples);
        BuildFrontPanel();

        // AutoScaleMode is None: the panel scales itself with the window.
        // Only the start size has to follow the monitor scaling.
        float dpiScale = DeviceDpi / 96f;
        ClientSize = ClientSizeForWidth((int)(BaseClientWidth * dpiScale));
        MinimumSize = SizeFromClientSize(ClientSizeForWidth((int)(MinClientWidth * dpiScale)));
        MaximizeBox = false; // a maximized window cannot keep the aspect ratio

        ShowPlaceholder();

        _session.StateChanged += (state, text) => Post(() => OnMeterStateChanged(state));
        _session.ReadingReceived += reading => Post(() => OnReadingReceived(reading));
        _session.StatusReceived += status => Post(() => OnStatusReceived(status));

        // The meter rejected a command (it beeps then): say which error it reports.
        _session.ErrorReported += error => Post(() => _history.AddDebug(DateTime.Now, error));
        _logger.Changed += () => Post(OnLoggerChanged);

        // The menu is used from the UI thread only, so its events arrive there.
        _measMenu.Changed += ShowSoftkeys;
        _measMenu.NotAnswered += () => ShowNotice(UiText.StatusNotAnswered);
    }

    private static Size ClientSizeForWidth(int width) => new(width, (int)Math.Round(width / AspectRatio));

    // ---------------------------------------------------------------------
    // Layout
    // ---------------------------------------------------------------------

    private void BuildFrontPanel()
    {
        BackColor = PanelTheme.Body;

        // Root: list of the last readings left (in place of the terminals of
        // the meter), everything else right.
        var root = new BufferedTable { BackColor = PanelTheme.Body, Padding = new Padding(6) };
        root.SetColumns(23f, 77f);
        root.SetRows(100f);
        root.Controls.Add(_readingList, 0, 0);

        // Right side: display, softkey row, key block.
        var right = new BufferedTable { BackColor = PanelTheme.Body };
        right.SetColumns(100f);
        right.SetRows(52f, 12f, 36f);
        root.Controls.Add(right, 1, 0);

        _display.HeaderTitle = AppInfo.Name;
        _display.HeaderSubtitle = "LAN data collector for the 8846A";
        right.Controls.Add(_display, 0, 0);
        right.Controls.Add(BuildSoftkeyRow(), 0, 1);
        right.Controls.Add(BuildKeyBlock(), 0, 2);

        Controls.Add(root);
    }

    /// <summary>BACK, F1..F5, MEMORY. Same column grid as the softkey labels in the display.</summary>
    private BufferedTable BuildSoftkeyRow()
    {
        var row = new BufferedTable { BackColor = PanelTheme.Body };
        row.SetEqualColumns(DisplayPanel.KeyColumns);
        row.SetRows(100f);

        row.Controls.Add(CreateKey("BACK", KeyStyle.Soft, OnBackClicked), 0, 0);
        for (int i = 0; i < _softkeys.Length; i++)
        {
            int index = i;
            _softkeys[i] = CreateKey($"F{i + 1}", KeyStyle.Soft, (_, _) => OnSoftkeyClicked(index));
            row.Controls.Add(_softkeys[i], i + 1, 0);
        }

        row.Controls.Add(CreateKey("MEMORY", KeyStyle.Light, OnMemoryClicked), 6, 0);
        return row;
    }

    /// <summary>
    /// Key block in the arrangement of the meter:
    /// column 0 = RANGE up / RANGE / RANGE down, columns 1..7 = two rows of keys,
    /// column 8 = gear (program settings) and power key (exit).
    /// </summary>
    private BufferedTable BuildKeyBlock()
    {
        var block = new BufferedTable { BackColor = PanelTheme.Body };
        block.SetEqualColumns(9);
        block.SetEqualRows(6); // range keys span 2 rows, all other keys 3 rows

        // Range column
        AddKey(block, CreateKey("▲", KeyStyle.Dark, OnRangeUpClicked), 0, 0, 2);
        AddKey(block, CreateKey("RANGE", KeyStyle.Dark, OnRangeAutoClicked), 0, 2, 2);
        AddKey(block, CreateKey("▼", KeyStyle.Dark, OnRangeDownClicked), 0, 4, 2);

        // Upper row
        AddFunctionKey(block, "DCV", 1, 0);
        AddFunctionKey(block, "ACV", 2, 0);
        AddFunctionKey(block, "DCI", 3, 0);
        AddFunctionKey(block, "ACI", 4, 0);
        AddFunctionKey(block, "Ω", 5, 0);
        AddKey(block, CreateKey("TRIG", KeyStyle.Light, OnTrigClicked), 6, 0, 3);
        AddKey(block, CreateKey("INSTR\nSETUP", KeyStyle.Light, OnInstrSetupClicked), 7, 0, 3);

        // Lower row
        AddFunctionKey(block, "CONT\nDIODE", 1, 3);
        AddFunctionKey(block, "FREQ\nPERIOD", 2, 3);
        AddFunctionKey(block, "CAP", 3, 3);
        AddFunctionKey(block, "TEMP", 4, 3);
        _zeroKey = CreateKey("ZERO", KeyStyle.Dark, OnZeroClicked);
        AddKey(block, _zeroKey, 5, 3, 3);
        _analyzeKey = CreateKey("ANALYZE", KeyStyle.Accent, OnAnalyzeClicked);
        AddKey(block, _analyzeKey, 6, 3, 3);
        _measSetupKey = CreateKey("MEAS\nSETUP", KeyStyle.Light, OnMeasSetupClicked);
        AddKey(block, _measSetupKey, 7, 3, 3);

        // Program settings, at the place of the USB port of the meter
        PanelButton appSetupKey = CreateKey(string.Empty, KeyStyle.Gear, OnAppSetupClicked);
        _toolTip.SetToolTip(appSetupKey, UiText.TipAppSetup);
        AddKey(block, appSetupKey, 8, 0, 3);

        // Power key = exit the program
        _powerKey = CreateKey(string.Empty, KeyStyle.Power, OnPowerClicked);
        _toolTip.SetToolTip(_powerKey, UiText.TipExit);
        AddKey(block, _powerKey, 8, 3, 3);

        return block;
    }

    private static PanelButton CreateKey(string text, KeyStyle style, EventHandler onClick)
    {
        var key = new PanelButton(text, style);
        key.Click += onClick;
        return key;
    }

    private static void AddKey(TableLayoutPanel block, PanelButton key, int column, int row, int rowSpan)
    {
        block.Controls.Add(key, column, row);
        block.SetRowSpan(key, rowSpan);
    }

    private void AddFunctionKey(TableLayoutPanel block, string text, int column, int row)
    {
        PanelButton key = CreateKey(text, KeyStyle.Dark, (_, _) => OnFunctionClicked(text));
        _functionKeys[text] = key;
        AddKey(block, key, column, row, 3);
    }

    // ---------------------------------------------------------------------
    // Key handlers. No device communication yet: they only show that the
    // key was recognized. The real functions follow step by step.
    // ---------------------------------------------------------------------

    /// <summary>Right click on the list of readings: save it as a CSV file, or empty it.</summary>
    private ContextMenuStrip BuildHistoryMenu()
    {
        var save = new ToolStripMenuItem(UiText.HistorySave, null, (_, _) => SaveHistory());
        var clear = new ToolStripMenuItem(UiText.HistoryClear, null, (_, _) => ClearHistory());
        var menu = new ContextMenuStrip();
        menu.Items.Add(save);
        menu.Items.Add(clear);
        menu.Opening += (_, _) => save.Enabled = clear.Enabled = _history.Count > 0;
        return menu;
    }

    private void SaveHistory()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            DefaultExt = "csv",
            FileName = $"readings-{DateTime.Now:yyyyMMdd-HHmmss}.csv",
            OverwritePrompt = true,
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
            _history.Save(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"{UiText.ErrorSaveHistory}\n\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>Empties the list of readings after a confirmation. The CSV files are not touched.</summary>
    private void ClearHistory()
    {
        string question = string.Format(UiText.HistoryClearConfirm, _history.Count);
        if (MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
        {
            _history.Clear();
        }
    }

    /// <summary>Address of the meter as shown top right in the display.</summary>
    private string TargetText => $"{_settings.Host}:{_settings.Port}";

    private void ShowPlaceholder()
    {
        _display.IsError = false;
        _display.ValueText = NoValue;
        _display.UnitText = string.Empty;
        _display.SecondaryText = string.Empty;
        _valueFunction = string.Empty;
        SetStatus(_settingsLoadError is null ? UiText.StatusNotConnected : UiText.StatusSettingsUnreadable);
        _display.RangeText = TargetText;
        ShowSoftkeys();
        LightFunctionKey(string.Empty);
    }

    /// <summary>
    /// Function key: switches the meter to that function. The lit key is not
    /// set here, it follows what the meter reports afterwards.
    /// </summary>
    private void OnFunctionClicked(string key)
    {
        // One file holds one quantity: no change of function while logging runs.
        if (RefuseWhileLogging())
        {
            return;
        }

        if (_session.State != MeterState.Connected)
        {
            _display.StatusText = key.Replace('\n', '/');
            return;
        }

        string? function = MeterFunctions.ForKey(key, _meter?.Function ?? string.Empty);
        if (function is not null)
        {
            _session.Enqueue(MeterFunctions.FunctionCommand(function));
        }
    }

    /// <summary>RANGE up / down: next fixed range. This ends autoranging.</summary>
    private void StepRange(bool up)
    {
        if (_session.State != MeterState.Connected || _meter is not { } reading)
        {
            return;
        }

        double? next = MeterFunctions.NextRange(reading.Function, reading.Range, up);
        string? command = next is { } range ? MeterFunctions.RangeCommand(reading.Function, range) : null;
        if (command is not null)
        {
            _session.Enqueue(command);
        }
    }

    /// <summary>F1..F5: act on the open menu. Without a menu the keys have no function yet.</summary>
    private async void OnSoftkeyClicked(int index)
    {
        if (_measMenu.IsOpen)
        {
            if (!RefuseWhileLogging())
            {
                await _measMenu.PressAsync(index);
            }

            return;
        }

        // No menu: the softkeys of the measurement function.
        if (_session.State != MeterState.Connected || _meter is not { } meter)
        {
            _display.StatusText = $"F{index + 1}";
            return;
        }

        if (RefuseWhileLogging())
        {
            return; // settings belong before a measurement series
        }

        if (_functionKeysMenu.Entry(index, meter) is { } entry)
        {
            // The key asks for a number (R0, ALPHA).
            using var dialog = new NumberForm(entry.Title, entry.Label, entry.Current, entry.Minimum, entry.Maximum, entry.Decimals, entry.Increment);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                foreach (string command in entry.CommandsFor(dialog.Number))
                {
                    _session.Enqueue(command);
                }
            }

            return;
        }

        foreach (string command in _functionKeysMenu.Press(index, meter))
        {
            _session.Enqueue(command);
        }

        ShowSoftkeys(); // the key may have opened a sub page
    }

    /// <summary>BACK: one menu level up, from the first level out of the menu.</summary>
    private void OnBackClicked(object? sender, EventArgs e)
    {
        if (_measMenu.IsOpen)
        {
            _measMenu.Back();
        }
        else if (_functionKeysMenu.Back())
        {
            ShowSoftkeys();
        }
        else
        {
            _display.StatusText = "BACK";
        }
    }

    /// <summary>The menu changed: show its labels and its path, or remove them.</summary>
    private void ShowSoftkeys()
    {
        if (IsDisposed)
        {
            return;
        }

        // An open menu owns the softkeys. Otherwise they belong to the
        // measurement function, as far as the meter has reported its settings.
        SoftkeyLabel[] labels = _measMenu.IsOpen
            ? _measMenu.Labels()
            : _session.State == MeterState.Connected && _meter is { } meter
                ? _functionKeysMenu.Labels(meter)
                : Array.Empty<SoftkeyLabel>();

        // Called with every reading: only touch the display when something changed.
        if (!labels.AsSpan().SequenceEqual(_shownSoftkeys))
        {
            _shownSoftkeys = labels;
            _display.SetSoftkeys(labels);

            // A label with an explanation shows it also over the key below.
            for (int i = 0; i < _softkeys.Length; i++)
            {
                _toolTip.SetToolTip(_softkeys[i], i < labels.Length ? labels[i].Tip : string.Empty);
            }
        }

        _measSetupKey.Lit = _measMenu.IsOpen;
        SetStatus(_status);
    }

    /// <summary>SET DELAY: asks for the trigger delay in seconds. Null when cancelled.</summary>
    private double? AskTriggerDelay(double current)
    {
        string label = string.Format(UiText.LabelDelay, MeasSetupMenu.MaxDelaySeconds);
        using var dialog = new NumberForm(UiText.DelayTitle, label, current, 0, MeasSetupMenu.MaxDelaySeconds, 3);
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Number : null;
    }

    /// <summary># SAMPLES: asks for the samples per trigger, up to the given number. Null when cancelled.</summary>
    private int? AskSamples(int current, int most)
    {
        using var dialog = new NumberForm(UiText.SamplesTitle, string.Format(UiText.LabelSamples, most), current, 1, most, 0);
        return dialog.ShowDialog(this) == DialogResult.OK ? (int)Math.Round(dialog.Number) : null;
    }

    // The memory functions of the meter (internal and USB memory) are used on the meter only.
    private void OnMemoryClicked(object? sender, EventArgs e) => ShowMeterOnly("MEMORY");

    /// <summary>
    /// MEMORY and INSTR SETUP are not remote controlled (decision of
    /// 2026-11-14). The key tells so, and that the keys of the meter only
    /// work after the remote control was ended.
    /// </summary>
    private void ShowMeterOnly(string key) =>
        MessageBox.Show(this, string.Format(UiText.InfoMeterOnly, key), key, MessageBoxButtons.OK, MessageBoxIcon.Information);

    /// <summary>A row was written or the logging ended.</summary>
    private void OnLoggerChanged()
    {
        _analyzeKey.Lit = _logger.IsRunning; // logging is started and stopped in the Analyze window
        if (_logger.IsRunning)
        {
            _measMenu.Close(); // no change of settings while logging runs
        }

        SetStatus(_status);

        string? error = _logger.TakeError();
        if (error is not null)
        {
            MessageBox.Show(this, $"{UiText.ErrorLogWrite}\n\n{error}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>Status top left in the display, followed by the row counter while logging.</summary>
    private void SetStatus(string status)
    {
        _status = status;
        if (DateTime.UtcNow < _noticeUntil)
        {
            return; // a notice is on display, the status follows afterwards
        }

        if (_measMenu.IsOpen)
        {
            _display.StatusText = _measMenu.Title; // like the meter: the menu path in place of the status
            return;
        }

        if (_meter is { } meter && _functionKeysMenu.Title(meter) is { Length: > 0 } page)
        {
            _display.StatusText = page; // sub page of the function softkeys, e.g. "ACV > FILTER"
            return;
        }

        _display.StatusText = _logger.IsRunning
            ? $"{status}   {UiText.StatusLog} {_logger.RowCount}"
            : status;
    }

    /// <summary>True while logging runs. Then the key press is refused with a beep and a notice.</summary>
    private bool RefuseWhileLogging()
    {
        if (!_logger.IsRunning)
        {
            return false;
        }

        System.Media.SystemSounds.Beep.Play();
        ShowNotice(UiText.StatusLockedWhileLogging);
        return true;
    }

    /// <summary>Shows a message in place of the status for a few seconds.</summary>
    private void ShowNotice(string text, double seconds = 3)
    {
        _noticeUntil = DateTime.UtcNow.AddSeconds(seconds);
        _display.StatusText = text;
    }

    private void SaveSettings()
    {
        try
        {
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"{UiText.ErrorSaveSettings}\n\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnRangeUpClicked(object? sender, EventArgs e) => StepRange(up: true);

    /// <summary>RANGE: back to autoranging.</summary>
    private void OnRangeAutoClicked(object? sender, EventArgs e)
    {
        if (_session.State != MeterState.Connected || _meter is not { } reading)
        {
            return;
        }

        string? command = MeterFunctions.AutoRangeCommand(reading.Function);
        if (command is not null)
        {
            _session.Enqueue(command);
        }
    }

    private void OnRangeDownClicked(object? sender, EventArgs e) => StepRange(up: false);

    /// <summary>
    /// TRIG: with external trigger on, takes one measurement now, like the
    /// key of the meter. Allowed while logging: it changes no setting.
    /// </summary>
    private void OnTrigClicked(object? sender, EventArgs e)
    {
        if (_session.State != MeterState.Connected || _meter is not { } meter)
        {
            _display.StatusText = "TRIG";
            return;
        }

        if (!meter.ExternalTrigger)
        {
            // The meter measures continuously: there is nothing to trigger.
            ShowNotice(UiText.StatusTrigNeedsExt);
            return;
        }

        _session.Trigger();
    }

    /// <summary>
    /// ZERO: switches the zero (null) function of the meter on or off. When
    /// switched on, the meter takes the next reading as the reference and
    /// reports all following readings relative to it.
    /// </summary>
    private void OnZeroClicked(object? sender, EventArgs e)
    {
        // Zero is set before a measurement series, not during it: switching it
        // while logging would shift the values in the middle of the file.
        if (RefuseWhileLogging())
        {
            return;
        }

        if (_session.State != MeterState.Connected || _meter is not { } reading)
        {
            return;
        }

        if (reading.Zero)
        {
            _session.Enqueue(MeterFunctions.ZeroOffCommand);
        }
        else
        {
            foreach (string command in MeterFunctions.ZeroOnCommands)
            {
                _session.Enqueue(command);
            }
        }
    }

    /// <summary>ANALYZE: opens the Analyze window (logging and plot), or brings it to the front.</summary>
    private void OnAnalyzeClicked(object? sender, EventArgs e)
    {
        if (_plotForm is null || _plotForm.IsDisposed)
        {
            // No owner: the plot is an independent window (second monitor, full screen).
            _plotForm = new PlotForm(_logger, _settings);
            _plotForm.Show();
            return;
        }

        if (_plotForm.WindowState == FormWindowState.Minimized)
        {
            _plotForm.WindowState = FormWindowState.Normal;
        }

        _plotForm.Activate();
    }

    // The settings of the meter itself (interface, system, reset) are used on the meter only.
    private void OnInstrSetupClicked(object? sender, EventArgs e) => ShowMeterOnly("INSTR SETUP");

    /// <summary>Program settings: address of the meter and data folder.</summary>
    private async void OnAppSetupClicked(object? sender, EventArgs e)
    {
        string oldHost = _settings.Host;
        int oldPort = _settings.Port;
        bool oldTrace = _settings.DiagnosticLog;
        bool oldDebug = _settings.Debug;
        ConnectionRequest request;

        using (var dialog = new SettingsForm(_settings, _session.IsActive, _session.InstrumentId))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            request = dialog.Request;
        }

        SaveSettings();
        _display.RangeText = TargetText;
        _history.Capacity = _settings.HistorySize;

        // A changed trace setting also needs a new connection to take effect.
        bool addressChanged = !string.Equals(oldHost, _settings.Host, StringComparison.OrdinalIgnoreCase)
            || oldPort != _settings.Port
            || oldTrace != _settings.DiagnosticLog;
        bool wasActive = _session.IsActive;
        bool shouldRun = request switch
        {
            ConnectionRequest.Connect => true,
            ConnectionRequest.Disconnect => false,
            _ => wasActive,
        };

        if (wasActive && (!shouldRun || addressChanged))
        {
            await _session.StopAsync();
            if (IsDisposed)
            {
                return;
            }
        }

        if (shouldRun)
        {
            StartSession();
        }

        // Debug switched on while the connection stays: empty the error queue
        // of the meter, so that older entries do not show up with the next command.
        if (_settings.Debug && !oldDebug && wasActive && shouldRun && !addressChanged)
        {
            _session.Enqueue("*CLS");
        }
    }

    // ---------------------------------------------------------------------
    // Connection
    // ---------------------------------------------------------------------

    /// <summary>Connects automatically when the window appears.</summary>
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        StartSession();
    }

    private void StartSession()
    {
        _session.ReportErrors = _settings.Debug;
        _session.TracePath = _settings.DiagnosticLog
            ? Path.Combine(_settings.DataFolder, ScpiTrace.FileName)
            : null;
        _session.Start(_settings.Host, _settings.Port);
    }

    /// <summary>
    /// Runs for the X of the window and for the power key: stops the
    /// connection, which also returns the meter to local operation.
    /// </summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel)
        {
            return;
        }

        try
        {
            // Closes the CSV file first, then releases the meter.
            _logger.StopAsync().Wait(TimeSpan.FromSeconds(2));

            // Waits for a running measurement and for the meter to confirm local mode.
            _session.StopAsync().Wait(TimeSpan.FromSeconds(9));
        }
        catch (AggregateException)
        {
            // Closing must not fail because of the connection.
        }
    }

    /// <summary>Runs an action on the UI thread. The session raises its events on a background thread.</summary>
    private void Post(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            BeginInvoke(action);
        }
        catch (InvalidOperationException)
        {
            // Window is closing.
        }
    }

    private void OnMeterStateChanged(MeterState state)
    {
        _history.AddState(state, DateTime.Now);
        if (state != MeterState.Connected)
        {
            _meter = null;
            _zeroKey.Lit = false;
            _measMenu.Close();
            ShowSoftkeys(); // the softkeys of the function go with the connection
        }

        switch (state)
        {
            case MeterState.Connecting:
                ShowPlaceholder();
                SetStatus(UiText.StatusConnecting);
                break;

            case MeterState.Connected:
                SetStatus(UiText.StatusRemote);
                break;

            case MeterState.NoConnection:
                ShowConnectionError(UiText.DisplayNoConnection);
                break;

            case MeterState.ConnectionLost:
                ShowConnectionError(UiText.DisplayConnectionLost);
                break;

            case MeterState.NoReading:
                ShowConnectionError(UiText.DisplayNoReading);
                break;

            default:
                ShowPlaceholder();
                break;
        }
    }

    private void ShowConnectionError(string message)
    {
        _display.IsError = true;
        _display.ValueText = message;
        _display.UnitText = string.Empty;
        _display.SecondaryText = string.Empty;
        _valueFunction = string.Empty;
        _display.RangeText = TargetText;
        SetStatus(UiText.StatusRetrying);
        LightFunctionKey(string.Empty);
    }

    private void OnReadingReceived(Reading reading)
    {
        if (_session.State != MeterState.Connected)
        {
            return; // late reading after the connection ended
        }

        _history.Add(reading);
        (string value, string unit) = ReadingFormatter.Format(reading);
        _display.IsError = false;
        _display.ValueText = value;
        _display.UnitText = unit;
        _display.SecondaryText = SecondaryText(reading);
        _valueFunction = reading.Function;
        ShowMeterSettings(reading);
    }

    /// <summary>
    /// The settings of the meter were read, without a new value. With an
    /// external trigger this is all that arrives until a trigger comes.
    /// </summary>
    private void OnStatusReceived(Reading status)
    {
        if (_session.State != MeterState.Connected)
        {
            return;
        }

        // No reading follows by itself while the meter waits for a trigger. A
        // value of another function, or an error text, must not stay on the display.
        if (status.ExternalTrigger && _valueFunction != status.Function)
        {
            _display.IsError = false;
            _display.ValueText = NoValue;
            _display.UnitText = string.Empty;
            _display.SecondaryText = string.Empty;
            _valueFunction = status.Function;
        }

        ShowMeterSettings(status);
    }

    /// <summary>
    /// Text for the second measurement (2ND MEAS): its value, formatted like
    /// a reading of its function. Empty while it is off.
    /// </summary>
    private static string SecondaryText(Reading reading)
    {
        if (string.IsNullOrEmpty(reading.Secondary))
        {
            return string.Empty;
        }

        if (double.IsNaN(reading.SecondaryValue))
        {
            return "2ND   ---";
        }

        (string value, string unit) = ReadingFormatter.Format(new Reading(reading.Timestamp, reading.SecondaryValue, reading.Secondary));
        return $"2ND   {value} {unit}".TrimEnd();
    }

    /// <summary>Everything on the panel that follows the settings of the meter, not the value.</summary>
    private void ShowMeterSettings(Reading meter)
    {
        _meter = meter;
        if (string.IsNullOrEmpty(meter.Secondary))
        {
            _display.SecondaryText = string.Empty; // switched off: do not keep the last value
        }

        string status = UiText.StatusRemote;
        if (meter.Zero)
        {
            status += "   ZERO";
        }

        if (ReadingFormatter.DecibelUnit(meter.MathFunction) is { } decibel)
        {
            status += "   " + decibel;
        }

        if (meter.ExternalTrigger)
        {
            status += "   EXT TRIG";
        }

        SetStatus(status);
        _zeroKey.Lit = meter.Zero;

        if (_measMenu.IsOpen && meter.Function != _measMenu.Function)
        {
            _measMenu.Close(); // the menu was opened for another function
        }

        // Top right: function and range, e.g. "DCV   AUTO 10 V" or "DIODE".
        string rangeLabel = ReadingFormatter.RangeLabel(meter);
        string functionName = ReadingFormatter.DisplayName(meter.Function);
        _display.RangeText = rangeLabel.Length > 0 ? $"{functionName}   {rangeLabel}" : functionName;
        LightFunctionKey(meter.Function);
        ShowSoftkeys();
    }

    /// <summary>Lights the key that belongs to the function reported by the meter.</summary>
    private void LightFunctionKey(string function)
    {
        if (function == _shownFunction)
        {
            return;
        }

        _shownFunction = function;
        string key = function switch
        {
            "VOLT" or "VOLT:DC" or "VOLT:RAT" or "VOLT:DC:RAT" => "DCV",
            "VOLT:AC" => "ACV",
            "CURR" or "CURR:DC" => "DCI",
            "CURR:AC" => "ACI",
            "RES" or "FRES" => "\u03A9",
            "CONT" or "DIOD" => "CONT\nDIODE",
            "FREQ" or "PER" => "FREQ\nPERIOD",
            "CAP" => "CAP",
            "TEMP" or "TEMP:RTD" or "TEMP:FRTD" => "TEMP",
            _ => string.Empty,
        };

        foreach (KeyValuePair<string, PanelButton> pair in _functionKeys)
        {
            pair.Value.Lit = pair.Key == key;
        }
    }

    /// <summary>
    /// MEAS SETUP: opens the softkey menu with the measurement settings of
    /// the meter, or closes it.
    /// </summary>
    private void OnMeasSetupClicked(object? sender, EventArgs e)
    {
        if (_measMenu.IsOpen)
        {
            _measMenu.Close();
            return;
        }

        // Settings belong before a measurement series, like function and zero.
        if (RefuseWhileLogging())
        {
            return;
        }

        if (_session.State != MeterState.Connected || _meter is not { } reading)
        {
            _display.StatusText = "MEAS SETUP";
            return;
        }

        _functionKeysMenu.Reset(); // the menu takes over the softkeys
        _measMenu.Open(reading.Function);
    }

    /// <summary>Power key: closes the program, like the X of the window.</summary>
    private void OnPowerClicked(object? sender, EventArgs e) => Close();

    // ---------------------------------------------------------------------
    // Fixed aspect ratio while resizing
    // ---------------------------------------------------------------------

    private const int WM_SIZING = 0x0214;
    private const int WMSZ_LEFT = 1;
    private const int WMSZ_RIGHT = 2;
    private const int WMSZ_TOP = 3;
    private const int WMSZ_TOPLEFT = 4;
    private const int WMSZ_TOPRIGHT = 5;
    private const int WMSZ_BOTTOM = 6;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_SIZING)
        {
            KeepAspectRatio(ref m);
        }

        base.WndProc(ref m);
    }

    private void KeepAspectRatio(ref Message m)
    {
        RECT rc = Marshal.PtrToStructure<RECT>(m.LParam);

        // The ratio applies to the client area, so take out title bar and borders.
        int frameWidth = Width - ClientSize.Width;
        int frameHeight = Height - ClientSize.Height;
        int edge = (int)m.WParam;

        if (edge is WMSZ_TOP or WMSZ_BOTTOM)
        {
            // Height was dragged: adjust the width.
            int clientHeight = rc.Bottom - rc.Top - frameHeight;
            rc.Right = rc.Left + (int)Math.Round(clientHeight * AspectRatio) + frameWidth;
        }
        else
        {
            // Width or a corner was dragged: adjust the height.
            int clientWidth = rc.Right - rc.Left - frameWidth;
            int height = (int)Math.Round(clientWidth / AspectRatio) + frameHeight;
            if (edge is WMSZ_TOPLEFT or WMSZ_TOPRIGHT)
            {
                rc.Top = rc.Bottom - height;
            }
            else
            {
                rc.Bottom = rc.Top + height;
            }
        }

        Marshal.StructureToPtr(rc, m.LParam, false);
        m.Result = 1;
    }
}

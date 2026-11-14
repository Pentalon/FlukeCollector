using System.ComponentModel;
using FlukeCollector.Logging;
using FlukeCollector.Resources;
using FlukeCollector.Settings;

namespace FlukeCollector;

/// <summary>What the main window has to do with the connection after the dialog.</summary>
internal enum ConnectionRequest
{
    /// <summary>Leave it as it is (reconnect only if the address changed).</summary>
    None,
    Connect,
    Disconnect,
}

/// <summary>
/// Program settings, opened with the gear key.
/// Built in code. On OK the passed settings object is updated.
/// </summary>
[DesignerCategory("Code")]
internal sealed class SettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly TextBox _host = new() { Width = 200, Anchor = AnchorStyles.Left };
    private readonly NumericUpDown _port = new() { Minimum = 1, Maximum = 65535, Width = 90, Anchor = AnchorStyles.Left };
    private readonly TextBox _folder = new() { Width = 380, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly NumericUpDown _history = new()
    {
        Minimum = ReadingHistory.MinCapacity,
        Maximum = ReadingHistory.MaxCapacity,
        Increment = 100,
        Width = 90,
        Anchor = AnchorStyles.Left,
    };

    private readonly CheckBox _trace = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 8) };
    private readonly CheckBox _debug = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 8) };
    private readonly ErrorProvider _errors = new();

    /// <param name="settings">Settings to edit. Changed only when the dialog is closed with OK.</param>
    /// <param name="connectionActive">True while the program is connected or trying to connect.</param>
    /// <param name="instrumentInfo">Answer of the meter to *IDN?, or null when not connected.</param>
    public SettingsForm(AppSettings settings, bool connectionActive, string? instrumentInfo)
    {
        _settings = settings;

        Text = UiText.SettingsTitle;
        AppIcon.ApplyTo(this);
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

        // Row 0: host
        grid.Controls.Add(CreateLabel(UiText.LabelHost), 0, 0);
        grid.Controls.Add(_host, 1, 0);

        // Row 1: port
        grid.Controls.Add(CreateLabel(UiText.LabelPort), 0, 1);
        grid.Controls.Add(_port, 1, 1);

        // Row 2: data folder
        var browse = new Button { Text = UiText.ButtonBrowse, AutoSize = true, Anchor = AnchorStyles.Left };
        browse.Click += OnBrowseClicked;
        grid.Controls.Add(CreateLabel(UiText.LabelDataFolder), 0, 2);
        grid.Controls.Add(_folder, 1, 2);
        grid.Controls.Add(browse, 2, 2);

        // Row 3: instrument info
        var instrument = new Label
        {
            Text = string.IsNullOrWhiteSpace(instrumentInfo) ? UiText.InstrumentNotConnected : instrumentInfo,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 8, 3, 8),
        };
        grid.Controls.Add(CreateLabel(UiText.LabelInstrument), 0, 3);
        grid.Controls.Add(instrument, 1, 3);
        grid.SetColumnSpan(instrument, 2);

        // Row 4: program version
        var version = new Label
        {
            Text = AppInfo.Title,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 8, 3, 8),
        };
        grid.Controls.Add(CreateLabel(UiText.LabelVersion), 0, 4);
        grid.Controls.Add(version, 1, 4);
        grid.SetColumnSpan(version, 2);

        // Row 5: size of the reading list
        _history.Value = Math.Clamp(settings.HistorySize, ReadingHistory.MinCapacity, ReadingHistory.MaxCapacity);
        grid.Controls.Add(CreateLabel(UiText.LabelHistorySize), 0, 5);
        grid.Controls.Add(_history, 1, 5);

        // Row 6: diagnostics
        _trace.Text = UiText.CheckTrace;
        _trace.Checked = settings.DiagnosticLog;
        grid.Controls.Add(CreateLabel(UiText.LabelDiagnostics), 0, 6);
        grid.Controls.Add(_trace, 1, 6);
        grid.SetColumnSpan(_trace, 2);

        // Row 7: debug
        _debug.Text = UiText.CheckDebug;
        _debug.Checked = settings.Debug;
        grid.Controls.Add(CreateLabel(UiText.LabelDebug), 0, 7);
        grid.Controls.Add(_debug, 1, 7);
        grid.SetColumnSpan(_debug, 2);

        // Row 8: buttons
        var ok = new Button { Text = UiText.ButtonOk, AutoSize = true, MinimumSize = new Size(86, 0) };
        var cancel = new Button { Text = UiText.ButtonCancel, AutoSize = true, MinimumSize = new Size(86, 0), DialogResult = DialogResult.Cancel };
        var defaults = new Button { Text = UiText.ButtonDefaults, AutoSize = true, MinimumSize = new Size(86, 0) };
        ok.Click += (_, _) => Apply(ConnectionRequest.None);
        defaults.Click += OnDefaultsClicked;

        // Saves the entries like OK and connects or disconnects in addition.
        var connection = new Button
        {
            Text = connectionActive ? UiText.ButtonDisconnect : UiText.ButtonConnect,
            AutoSize = true,
            MinimumSize = new Size(86, 0),
        };
        connection.Click += (_, _) => Apply(connectionActive ? ConnectionRequest.Disconnect : ConnectionRequest.Connect);

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 0),
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(defaults);
        buttons.Controls.Add(connection);
        grid.Controls.Add(buttons, 0, 8);
        grid.SetColumnSpan(buttons, 3);

        Controls.Add(grid);
        AcceptButton = ok;
        CancelButton = cancel;

        ShowValues(settings.Host, settings.Port, settings.DataFolder);
    }

    private static Label CreateLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 8, 12, 8),
    };

    private void ShowValues(string host, int port, string folder)
    {
        _host.Text = host;
        _port.Value = Math.Clamp(port, (int)_port.Minimum, (int)_port.Maximum);
        _folder.Text = folder;
    }

    private void OnDefaultsClicked(object? sender, EventArgs e)
    {
        _errors.Clear();
        ShowValues(AppSettings.DefaultHost, AppSettings.DefaultPort, AppSettings.DefaultDataFolder);
        _history.Value = ReadingHistory.DefaultCapacity;
    }

    private void OnBrowseClicked(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = UiText.BrowseDescription,
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };

        string current = _folder.Text.Trim();
        if (Directory.Exists(current))
        {
            dialog.SelectedPath = current;
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _folder.Text = dialog.SelectedPath;
        }
    }

    /// <summary>Connect or Disconnect was pressed. Valid after the dialog closed with OK.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ConnectionRequest Request { get; private set; } = ConnectionRequest.None;

    /// <summary>Checks the entries, writes them to the settings and closes the dialog.</summary>
    private void Apply(ConnectionRequest request)
    {
        _errors.Clear();
        string host = _host.Text.Trim();
        string folder = _folder.Text.Trim();
        bool valid = true;

        if (!AppSettings.IsValidHost(host))
        {
            _errors.SetError(_host, UiText.ErrorHost);
            valid = false;
        }

        if (!AppSettings.IsValidFolder(folder))
        {
            _errors.SetError(_folder, UiText.ErrorFolder);
            valid = false;
        }

        if (!valid)
        {
            return; // keep the dialog open
        }

        _settings.Host = host;
        _settings.Port = (int)_port.Value;
        _settings.DataFolder = folder;
        _settings.DiagnosticLog = _trace.Checked;
        _settings.Debug = _debug.Checked;
        _settings.HistorySize = (int)_history.Value;
        Request = request;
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

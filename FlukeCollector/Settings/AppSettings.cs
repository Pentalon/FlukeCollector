using System.Text.Json;

namespace FlukeCollector.Settings;

/// <summary>
/// User settings, stored per Windows user in
/// %AppData%\Flukecollector\settings.json.
/// </summary>
internal sealed class AppSettings
{
    /// <summary>Factory default IP address of the 8846A.</summary>
    public const string DefaultHost = "169.254.1.1";

    /// <summary>Factory default socket port of the 8846A.</summary>
    public const int DefaultPort = 3490;

    private const string FolderName = "Flukecollector";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string Host { get; set; } = DefaultHost;

    public int Port { get; set; } = DefaultPort;

    /// <summary>Folder for the CSV files.</summary>
    public string DataFolder { get; set; } = DefaultDataFolder;

    /// <summary>Time between two rows in the CSV file.</summary>
    public double LogIntervalSeconds { get; set; } = DefaultLogIntervalSeconds;

    /// <summary>Plot: true = absolute Y axis (from 0), false = relative (only the range of the data).</summary>
    public bool PlotYFromZero { get; set; }

    /// <summary>Plot: true = dark grey plot with light curves, false = white plot.</summary>
    public bool PlotDark { get; set; } = true;

    /// <summary>Plot: true = every reading is marked with a point, on all curves.</summary>
    public bool PlotPoints { get; set; }

    /// <summary>
    /// Plot: where the legend lies, as a part (0 to 1) of the room it has in
    /// the plot, from the left and from the top. Negative: it was never
    /// moved and sits in the upper left corner of the diagram.
    /// </summary>
    public double PlotLegendX { get; set; } = -1;

    public double PlotLegendY { get; set; } = -1;

    /// <summary>Plot: true = the legend is folded to its title.</summary>
    public bool PlotLegendCollapsed { get; set; }

    /// <summary>Writes all commands and answers of the meter to scpi-trace.log in the data folder.</summary>
    public bool DiagnosticLog { get; set; }

    /// <summary>Debug: reads the error queue of the meter after every command and shows the entries in the reading list.</summary>
    public bool Debug { get; set; }

    /// <summary>Number of readings kept in the list of the main window.</summary>
    public int HistorySize { get; set; } = Logging.ReadingHistory.DefaultCapacity;

    public const double DefaultLogIntervalSeconds = 5;

    public const double MinLogIntervalSeconds = 0.25;

    public const double MaxLogIntervalSeconds = 24 * 3600;

    public static bool IsValidLogInterval(double seconds) =>
        seconds is >= MinLogIntervalSeconds and <= MaxLogIntervalSeconds;

    /// <summary>Documents\Flukecollector of the current user.</summary>
    public static string DefaultDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), FolderName);

    public static string SettingsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName, "settings.json");

    public static bool IsValidHost(string? host) =>
        !string.IsNullOrWhiteSpace(host) && Uri.CheckHostName(host.Trim()) != UriHostNameType.Unknown;

    public static bool IsValidPort(int port) => port is >= 1 and <= 65535;

    public static bool IsValidFolder(string? folder) =>
        !string.IsNullOrWhiteSpace(folder)
        && folder.IndexOfAny(Path.GetInvalidPathChars()) < 0
        && Path.IsPathFullyQualified(folder.Trim());

    /// <summary>
    /// Loads the settings. A missing file gives the defaults. An unreadable
    /// file also gives the defaults and reports the reason in <paramref name="error"/>.
    /// </summary>
    public static AppSettings Load(out string? error) => Load(SettingsPath, out error);

    internal static AppSettings Load(string path, out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(path))
            {
                return new AppSettings();
            }

            AppSettings settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions) ?? new AppSettings();
            settings.Normalize();
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            error = ex.Message;
            return new AppSettings();
        }
    }

    /// <summary>Saves the settings. Throws IOException / UnauthorizedAccessException on failure.</summary>
    public void Save() => Save(SettingsPath);

    internal void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
    }

    /// <summary>Replaces invalid values (e.g. from a hand-edited file) by the defaults.</summary>
    private void Normalize()
    {
        Host = IsValidHost(Host) ? Host.Trim() : DefaultHost;
        Port = IsValidPort(Port) ? Port : DefaultPort;
        DataFolder = IsValidFolder(DataFolder) ? DataFolder.Trim() : DefaultDataFolder;
        LogIntervalSeconds = IsValidLogInterval(LogIntervalSeconds) ? LogIntervalSeconds : DefaultLogIntervalSeconds;
        HistorySize = HistorySize is >= Logging.ReadingHistory.MinCapacity and <= Logging.ReadingHistory.MaxCapacity
            ? HistorySize
            : Logging.ReadingHistory.DefaultCapacity;
    }
}

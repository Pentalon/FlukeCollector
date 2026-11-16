using System.Globalization;
using System.Resources;

namespace FlukeCollector.Resources;

/// <summary>
/// All texts of the user interface. They live in Strings.resx (English).
/// A further language is added with a file like Strings.de.resx that
/// contains the same keys. No code change is needed for that.
/// Key labels of the meter (DCV, RANGE ...) are not translated and stay in code.
/// </summary>
internal static class UiText
{
    private static readonly ResourceManager Manager =
        new("FlukeCollector.Resources.Strings", typeof(UiText).Assembly);

    public static string Get(string key) =>
        Manager.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    public static string StatusNotConnected => Get(nameof(StatusNotConnected));
    public static string StatusSettingsUnreadable => Get(nameof(StatusSettingsUnreadable));

    public static string StatusConnecting => Get(nameof(StatusConnecting));
    public static string StatusLockedWhileLogging => Get(nameof(StatusLockedWhileLogging));
    public static string StatusRemote => Get(nameof(StatusRemote));
    public static string StatusNotAnswered => Get(nameof(StatusNotAnswered));
    public static string StatusTrigNeedsExt => Get(nameof(StatusTrigNeedsExt));
    public static string DelayTitle => Get(nameof(DelayTitle));
    public static string LabelDelay => Get(nameof(LabelDelay));
    public static string SamplesTitle => Get(nameof(SamplesTitle));
    public static string R0Title => Get(nameof(R0Title));
    public static string LabelR0 => Get(nameof(LabelR0));
    public static string AlphaTitle => Get(nameof(AlphaTitle));
    public static string LabelAlpha => Get(nameof(LabelAlpha));
    public static string LabelSamples => Get(nameof(LabelSamples));
    public static string StatusRetrying => Get(nameof(StatusRetrying));
    public static string DisplayNoConnection => Get(nameof(DisplayNoConnection));
    public static string DisplayNoReading => Get(nameof(DisplayNoReading));
    public static string DisplayConnectionLost => Get(nameof(DisplayConnectionLost));
    public static string ButtonConnect => Get(nameof(ButtonConnect));
    public static string ButtonDisconnect => Get(nameof(ButtonDisconnect));

    public static string TipAppSetup => Get(nameof(TipAppSetup));
    public static string TipExit => Get(nameof(TipExit));
    public static string TipContinOhms => Get(nameof(TipContinOhms));
    public static string TipDigitalFilter => Get(nameof(TipDigitalFilter));
    public static string TipSecondPending => Get(nameof(TipSecondPending));

    public static string SettingsTitle => Get(nameof(SettingsTitle));
    public static string LabelHost => Get(nameof(LabelHost));
    public static string LabelPort => Get(nameof(LabelPort));
    public static string LabelDataFolder => Get(nameof(LabelDataFolder));
    public static string LabelDiagnostics => Get(nameof(LabelDiagnostics));
    public static string LabelHistorySize => Get(nameof(LabelHistorySize));
    public static string HistorySave => Get(nameof(HistorySave));
    public static string HistoryClear => Get(nameof(HistoryClear));
    public static string HistoryClearConfirm => Get(nameof(HistoryClearConfirm));
    public static string InfoMeterOnly => Get(nameof(InfoMeterOnly));
    public static string ErrorSaveHistory => Get(nameof(ErrorSaveHistory));
    public static string CheckTrace => Get(nameof(CheckTrace));
    public static string LabelDebug => Get(nameof(LabelDebug));
    public static string CheckDebug => Get(nameof(CheckDebug));
    public static string LabelVersion => Get(nameof(LabelVersion));
    public static string LabelInstrument => Get(nameof(LabelInstrument));
    public static string InstrumentNotConnected => Get(nameof(InstrumentNotConnected));
    public static string ButtonBrowse => Get(nameof(ButtonBrowse));
    public static string ButtonDefaults => Get(nameof(ButtonDefaults));
    public static string ButtonOk => Get(nameof(ButtonOk));
    public static string ButtonCancel => Get(nameof(ButtonCancel));
    public static string BrowseDescription => Get(nameof(BrowseDescription));
    public static string LabelInterval => Get(nameof(LabelInterval));
    public static string LabelLogging => Get(nameof(LabelLogging));
    public static string LogRows => Get(nameof(LogRows));
    public static string LogStateRunning => Get(nameof(LogStateRunning));
    public static string LogStateStopped => Get(nameof(LogStateStopped));
    public static string ButtonStart => Get(nameof(ButtonStart));
    public static string ButtonStop => Get(nameof(ButtonStop));
    public static string StatusLog => Get(nameof(StatusLog));
    public static string UnitSeconds => Get(nameof(UnitSeconds));
    public static string UnitMinutes => Get(nameof(UnitMinutes));
    public static string UnitHours => Get(nameof(UnitHours));
    public static string ErrorInterval => Get(nameof(ErrorInterval));
    public static string ErrorLogStart => Get(nameof(ErrorLogStart));
    public static string ErrorLogWrite => Get(nameof(ErrorLogWrite));

    public static string PlotTitle => Get(nameof(PlotTitle));
    public static string PlotFollow => Get(nameof(PlotFollow));
    public static string PlotFit => Get(nameof(PlotFit));
    public static string PlotSavePng => Get(nameof(PlotSavePng));
    public static string PlotNoData => Get(nameof(PlotNoData));
    public static string PlotReadoutHint => Get(nameof(PlotReadoutHint));
    public static string ErrorSavePng => Get(nameof(ErrorSavePng));

    public static string PlotDark => Get(nameof(PlotDark));
    public static string TipPlotDark => Get(nameof(TipPlotDark));
    public static string PlotPoints => Get(nameof(PlotPoints));
    public static string TipPlotPoints => Get(nameof(TipPlotPoints));
    public static string PlotEvery => Get(nameof(PlotEvery));
    public static string PlotLegendTitle => Get(nameof(PlotLegendTitle));
    public static string TipPlotLegend => Get(nameof(TipPlotLegend));
    public static string PlotHelpTitle => Get(nameof(PlotHelpTitle));
    public static string ButtonClose => Get(nameof(ButtonClose));
    public static string PlotTimeAxis => Get(nameof(PlotTimeAxis));
    public static string PlotFirstIsLogging => Get(nameof(PlotFirstIsLogging));
    public static string ErrorCsvOtherQuantity => Get(nameof(ErrorCsvOtherQuantity));
    public static string PlotMismatch => Get(nameof(PlotMismatch));
    public static string PlotLoaded => Get(nameof(PlotLoaded));
    public static string PlotChannelEmpty => Get(nameof(PlotChannelEmpty));
    public static string TipChannel => Get(nameof(TipChannel));
    public static string TipChannelLogging => Get(nameof(TipChannelLogging));
    public static string PlotChannelClear => Get(nameof(PlotChannelClear));
    public static string PlotChannelHide => Get(nameof(PlotChannelHide));
    public static string PlotChannelShow => Get(nameof(PlotChannelShow));
    public static string PlotChannelHidden => Get(nameof(PlotChannelHidden));
    public static string LabelOffset => Get(nameof(LabelOffset));
    public static string TipOffset => Get(nameof(TipOffset));
    public static string TipOffsetZero => Get(nameof(TipOffsetZero));
    public static string PlotHelp => Get(nameof(PlotHelp));
    public static string TipPlotHelp => Get(nameof(TipPlotHelp));
    public static string TipZoomY => Get(nameof(TipZoomY));
    public static string TipZoomTime => Get(nameof(TipZoomTime));
    public static string PlotOpenCsv => Get(nameof(PlotOpenCsv));
    public static string PlotLive => Get(nameof(PlotLive));
    public static string PlotAxisLabel => Get(nameof(PlotAxisLabel));
    public static string PlotAbsolute => Get(nameof(PlotAbsolute));
    public static string PlotRelative => Get(nameof(PlotRelative));
    public static string TipPlotAbsolute => Get(nameof(TipPlotAbsolute));
    public static string TipPlotRelative => Get(nameof(TipPlotRelative));
    public static string ErrorOpenCsv => Get(nameof(ErrorOpenCsv));
    public static string ErrorCsvEmpty => Get(nameof(ErrorCsvEmpty));
    public static string PlotSkippedLines => Get(nameof(PlotSkippedLines));

    public static string ErrorHost => Get(nameof(ErrorHost));
    public static string ErrorFolder => Get(nameof(ErrorFolder));
    public static string ErrorSaveSettings => Get(nameof(ErrorSaveSettings));
}

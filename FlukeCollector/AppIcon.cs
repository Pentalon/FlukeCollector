namespace FlukeCollector;

/// <summary>
/// The program icon (yellow FC on a dark tile) for the windows. The file
/// Resources\app.ico is embedded with all its sizes; the same file is the
/// icon of the exe (ApplicationIcon in the project file).
/// </summary>
internal static class AppIcon
{
    private static readonly Lazy<Icon?> Loaded = new(Load);

    /// <summary>The icon, or null when it cannot be read: the windows keep the default one then.</summary>
    public static Icon? Value => Loaded.Value;

    /// <summary>Gives a window the program icon.</summary>
    public static void ApplyTo(Form form)
    {
        if (Value is { } icon)
        {
            form.Icon = icon;
        }
    }

    private static Icon? Load()
    {
        using Stream? stream = typeof(AppIcon).Assembly.GetManifestResourceStream("FlukeCollector.app.ico");
        return stream is null ? null : new Icon(stream);
    }
}

using System.Reflection;

namespace FlukeCollector;

/// <summary>
/// Name and version of the program. The version number is maintained in one
/// place only: the Version line of FlukeCollector.csproj.
/// </summary>
internal static class AppInfo
{
    public const string Name = "FlukeCollector";

    /// <summary>Version as in the project file, e.g. 0.4.0.</summary>
    public static string Version { get; } = ReadVersion();

    /// <summary>Name and version, e.g. "FlukeCollector 0.4.0".</summary>
    public static string Title => $"{Name} {Version}";

    private static string ReadVersion()
    {
        Assembly assembly = typeof(AppInfo).Assembly;
        string? text = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(text))
        {
            return assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        }

        // The build appends the git commit after a plus sign: 0.4.0+abc123.
        int plus = text.IndexOf('+');
        return plus >= 0 ? text[..plus] : text;
    }
}

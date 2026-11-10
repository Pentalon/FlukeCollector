namespace FlukeCollector;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // High DPI mode and visual styles come from the project file.
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

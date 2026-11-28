using System.IO;

namespace LightMarkdownWriter.Services;

/// <summary>
/// Where the app keeps its own data: settings, session, backups, recent files, crash log and the WebView2 cache.
/// Normally %LOCALAPPDATA%\LightMarkdownWriter. Debug builds can point it elsewhere with the LMW_DATA_DIR environment
/// variable, to run against a throwaway folder (Store screenshots, clean-start checks) without touching real data.
/// </summary>
public static class AppPaths
{
    /// <summary>The app's data folder (not created here; each writer creates what it needs).</summary>
    public static string DataFolder { get; }

    /// <summary>True when a debug build runs on an LMW_DATA_DIR folder. The taskbar jump list is then left alone,
    /// because it belongs to the real installation.</summary>
    public static bool IsOverridden { get; }

    static AppPaths()
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("LMW_DATA_DIR") is { Length: > 0 } custom)
        {
            IsOverridden = true;
            DataFolder = Path.GetFullPath(custom);
            return;
        }
#endif
        DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LightMarkdownWriter");
    }
}

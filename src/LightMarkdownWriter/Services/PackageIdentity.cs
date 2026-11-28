using System.Runtime.InteropServices;

namespace LightMarkdownWriter.Services;

/// <summary>
/// Whether this process runs as an MSIX package (the Microsoft Store build) or unpackaged (portable exe,
/// Inno Setup install). The Store build gets its updates and file associations from Windows, so
/// <see cref="UpdateService"/> and the Files section of Settings change behaviour when packaged.
/// No NuGet dependency: one kernel32 call, made once.
/// </summary>
public static class PackageIdentity
{
    private const int ErrorSuccess = 0;
    private const int ErrorInsufficientBuffer = 122;
    private const int AumidMaxLength = 130; // APPLICATION_USER_MODEL_ID_MAX_LENGTH, including the terminator

    private static readonly Lazy<string?> Aumid = new(ReadAumid);

    /// <summary>True in the MSIX (Store) build.</summary>
    public static bool IsPackaged => ApplicationUserModelId is not null;

    /// <summary>The app's AUMID ("&lt;PackageFamilyName&gt;!App") when packaged; otherwise null.</summary>
    public static string? ApplicationUserModelId => Aumid.Value;

    private static string? ReadAumid()
    {
        try
        {
            var length = (uint)AumidMaxLength;
            var buffer = new char[length];
            var result = GetCurrentApplicationUserModelId(ref length, buffer);
            if (result == ErrorInsufficientBuffer) // never expected (130 is the documented maximum), but be safe
            {
                buffer = new char[length];
                result = GetCurrentApplicationUserModelId(ref length, buffer);
            }
            // Unpackaged processes get APPMODEL_ERROR_NO_APPLICATION (15703).
            return result == ErrorSuccess && length > 1 ? new string(buffer, 0, (int)length - 1) : null;
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            return null; // not on any supported Windows, but never let this check crash the app
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentApplicationUserModelId(ref uint applicationUserModelIdLength, [Out] char[] applicationUserModelId);
}

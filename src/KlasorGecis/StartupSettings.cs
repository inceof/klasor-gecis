using Microsoft.Win32;
using System.Security.Principal;

namespace KlasorGecis;

// Windows starts this program only when the user explicitly checks the tray option.
// Use a per-user Run entry; no service, task scheduler or UAC bypass.
internal static class StartupSettings
{
    internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string ValueName = "KlasorGecis";

    internal static string ExecutablePath =>
        Path.GetFullPath(Environment.ProcessPath ?? Application.ExecutablePath);

    internal static string CommandFor(string path) =>
        CommandFor(path, ProfilePaths.IsExplicit ? ProfilePaths.DirectoryPath : null);

    internal static string CommandFor(string path, string? explicitProfile)
    {
        string command = QuotePath(path);
        return explicitProfile is null ? command : command + " --profile-dir " + QuotePath(explicitProfile);
    }

    private static string QuotePath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || !CoreRules.TryNormalizePath(path, out _))
            throw new ArgumentException(Localizer.T("Geçersiz seçenek. Profil için --profile-dir ve tam bir klasör yolu kullanın."));
        // A Windows path cannot contain quotes. Double terminal backslashes before
        // the closing quote so CommandLineToArgvW retains them, including drive roots.
        int trailing = path.Length - path.TrimEnd('\\').Length;
        return "\"" + path + new string('\\', trailing) + "\"";
    }

    internal static bool IsEnabled(string? command, string path, string? explicitProfile)
    {
        if (!string.Equals(command, CommandFor(path, explicitProfile), StringComparison.OrdinalIgnoreCase))
            return false;
        // ProfilePaths accepts the option case-sensitively; path casing is immaterial.
        return explicitProfile is null || command!.AsSpan(QuotePath(path).Length)
            .StartsWith(" --profile-dir ", StringComparison.Ordinal);
    }

    private static string? ReadCommand(RegistryKey? key) =>
        key?.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;

    internal static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return IsEnabled(ReadCommand(key), ExecutablePath,
            ProfilePaths.IsExplicit ? ProfilePaths.DirectoryPath : null);
    }

    internal static bool SetEnabled(bool enabled, out string error)
    {
        error = "";
        try
        {
            using var key = enabled ? Registry.CurrentUser.CreateSubKey(RunKey, true)
                : Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key is null)
            {
                if (!enabled) return true;
                throw new InvalidOperationException(Localizer.T("Kullanıcı başlangıç anahtarı açılamadı."));
            }
            if (enabled && !File.Exists(ExecutablePath))
                throw new FileNotFoundException(Localizer.T("EXE dosyası bulunamadı."), ExecutablePath);
            return SetEnabled(enabled, ExecutablePath, ProfilePaths.IsExplicit ? ProfilePaths.DirectoryPath : null,
                () => ReadCommand(key), command => key.SetValue(ValueName, command, RegistryValueKind.String),
                () => key.DeleteValue(ValueName, throwOnMissingValue: false), out error);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException or InvalidOperationException)
        {
            error = e.Message;
            return false;
        }
    }

    // The same read/write/delete operations are exercised with an in-memory value
    // by tests. No test needs access to the user's Run key.
    internal static bool SetEnabled(bool enabled, string path, string? explicitProfile,
        Func<string?> read, Action<string> write, Action delete, out string error)
    {
        error = "";
        try
        {
            string command = CommandFor(path, explicitProfile);
            if (enabled) write(command);
            else if (IsEnabled(read(), path, explicitProfile)) delete();
            return IsEnabled(read(), path, explicitProfile) == enabled;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException or InvalidOperationException or ArgumentException)
        {
            error = e.Message;
            return false;
        }
    }

    internal static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}

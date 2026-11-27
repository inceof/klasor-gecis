using System.Runtime.InteropServices;
using KlasorGecis;

internal static class StartupTests
{
    private const string Exe = @"C:\Program Files\Klasör Geçiş\KlasorGecis.exe";
    private const string Profile = @"D:\Özel Profil\Çınar's #1 %20";
    private const string LegacyCommand = "\"" + Exe + "\"";
    private const string ProfileCommand = LegacyCommand + " --profile-dir \"" + Profile + "\"";

    internal static void Run(Action<string, Func<bool>> check)
    {
        check("startup command round-trips the selected explicit profile", () =>
        {
            const string exe = @"C:\Program Files\Klasör Geçiş\KlasorGecis.exe";
            var argv = WindowsArguments(StartupSettings.CommandFor(exe));
            return argv.SequenceEqual(new[] { exe, "--profile-dir", ProfilePaths.DirectoryPath });
        });
        check("startup default profile retains the exact legacy EXE-only command", () =>
            StartupSettings.CommandFor(Exe, null) == LegacyCommand &&
            WindowsArguments(StartupSettings.CommandFor(Exe, null)).SequenceEqual(new[] { Exe }));

        string[] profiles = { Profile, @"C:\", @"D:\Bitiş\", @"D:\Çift son\\",
            @"\\sunucu\paylaşım", @"\\sunucu\paylaşım\İşler #1 %20\", @"D:\%TEMP%\İş", @"C:/Özel Profil/" };
        foreach (string profile in profiles)
            check($"startup Windows argv preserves literal profile {profile}", () =>
            {
                var argv = WindowsArguments(StartupSettings.CommandFor(Exe, profile));
                return argv.SequenceEqual(new[] { Exe, "--profile-dir", profile }) &&
                    ProfilePaths.TryParse(argv[1..], out var selection, out _) &&
                    selection.Explicit && !selection.ReplaceInstance;
            });

        check("startup Windows argv preserves literal EXE paths", () =>
        {
            string[] executables = { Exe, @"C:\O'Mer #1 %20\KlasorGecis.exe",
                @"\\sunucu\paylaşım\Klasör Geçiş\KlasorGecis.exe" };
            return executables.All(exe => WindowsArguments(StartupSettings.CommandFor(exe, Profile))
                .SequenceEqual(new[] { exe, "--profile-dir", Profile }));
        });
        check("startup rejects invalid paths instead of removing quotes or choosing another path", () =>
        {
            string[] invalid = { "", "relative", @"C:relative", @"\rooted", "file:///D:/Profil",
                @"D:\bad""quote", "D:\\bad\npath", @"D:\bad|path", @"\\server", @"\\.\pipe\x", @"\\?\C:\Profil" };
            return invalid.All(path => Rejects(() => StartupSettings.CommandFor(Exe, path)) &&
                Rejects(() => StartupSettings.CommandFor(path, null)));
        });
        check("startup recognizes only the current EXE and explicit profile", () =>
            StartupSettings.IsEnabled(ProfileCommand, Exe, Profile) &&
            StartupSettings.IsEnabled(ProfileCommand.Replace("Program Files", "PROGRAM FILES")
                .Replace("D:\\", "d:\\"), Exe, Profile) &&
            !StartupSettings.IsEnabled(ProfileCommand, Exe, null) &&
            !StartupSettings.IsEnabled(LegacyCommand, Exe, Profile));
        check("startup legacy entry belongs only to the default profile", () =>
            StartupSettings.IsEnabled(LegacyCommand, Exe, null) &&
            !StartupSettings.IsEnabled(LegacyCommand, @"C:\Portable\KlasorGecis.exe", null));

        string?[] foreignCommands = {
            null, "", LegacyCommand,
            "\"C:\\Portable\\KlasorGecis.exe\" --profile-dir \"" + Profile + "\"",
            "\"C:\\Program Files\\Klasör Geçiş-copy\\KlasorGecis.exe\" --profile-dir \"" + Profile + "\"",
            "\"" + Exe + ".other.exe\" --profile-dir \"" + Profile + "\"",
            LegacyCommand + " --profile-dir \"D:\\Başka profil\"",
            LegacyCommand + " --profile-dir",
            LegacyCommand + " --profile-dir \"\"",
            LegacyCommand + " --profile-dir \"D:relative\"",
            LegacyCommand + " --profile-dir \"D:\\Bitiş\\\"",
            LegacyCommand + " --profile-dir \"\\\\server\"",
            ProfileCommand[..^1],
            ProfileCommand + " --replace-instance",
            ProfileCommand + " --profile-dir \"D:\\İkinci\"",
            ProfileCommand.Replace("--profile-dir", "--PROFILE-DIR"),
            LegacyCommand + " --profile-dir " + Profile,
            Exe + " --profile-dir \"" + Profile + "\"",
            " " + ProfileCommand, ProfileCommand + " "
        };
        for (int index = 0; index < foreignCommands.Length; index++)
        {
            string? foreign = foreignCommands[index];
            check($"startup disable preserves foreign or malformed entry #{index}", () =>
            {
                string? stored = foreign;
                int writes = 0, deletes = 0;
                bool saved = StartupSettings.SetEnabled(false, Exe, Profile, () => stored,
                    _ => writes++, () => { deletes++; stored = null; }, out var error);
                return !StartupSettings.IsEnabled(foreign, Exe, Profile) && saved && error == "" &&
                    writes == 0 && deletes == 0 && stored == foreign;
            });
        }
        check("startup default profile cannot disable a different explicit profile", () =>
        {
            int deletes = 0;
            return StartupSettings.SetEnabled(false, Exe, null, () => ProfileCommand,
                _ => throw new Exception("Unexpected write"), () => deletes++, out _) && deletes == 0;
        });
        check("startup disable rechecks ownership after an external value change", () =>
        {
            string? stored = ProfileCommand;
            bool previouslyEnabled = StartupSettings.IsEnabled(stored, Exe, Profile);
            stored = "\"C:\\Portable\\KlasorGecis.exe\"";
            int deletes = 0;
            return previouslyEnabled && StartupSettings.SetEnabled(false, Exe, Profile, () => stored,
                _ => throw new Exception("Unexpected write"), () => deletes++, out _) &&
                deletes == 0 && stored == "\"C:\\Portable\\KlasorGecis.exe\"";
        });
        check("startup enabling writes and verifies exactly one EXE/profile command", () =>
        {
            string? stored = null;
            int writes = 0, deletes = 0;
            bool saved = StartupSettings.SetEnabled(true, Exe, Profile, () => stored,
                command => { writes++; stored = command; }, () => deletes++, out var error);
            return saved && error == "" && writes == 1 && deletes == 0 && stored == ProfileCommand &&
                WindowsArguments(stored!).SequenceEqual(new[] { Exe, "--profile-dir", Profile });
        });
        check("startup explicit enable can replace the single foreign value", () =>
        {
            string? stored = "\"C:\\Portable\\KlasorGecis.exe\"";
            return StartupSettings.SetEnabled(true, Exe, null, () => stored, command => stored = command,
                () => throw new Exception("Unexpected delete"), out _) && stored == LegacyCommand;
        });
        check("startup disable deletes only its exact default or explicit entry", () =>
        {
            foreach (string? profile in new string?[] { null, Profile })
            {
                string? stored = profile is null ? LegacyCommand : ProfileCommand;
                int deletes = 0;
                if (!StartupSettings.SetEnabled(false, Exe, profile, () => stored,
                    _ => throw new Exception("Unexpected write"), () => { deletes++; stored = null; }, out var error) ||
                    error != "" || deletes != 1 || stored is not null) return false;
            }
            return true;
        });
        check("startup write failures report failure without deleting another value", () =>
        {
            foreach (Exception failure in new Exception[] { new UnauthorizedAccessException("synthetic denied"), new IOException("synthetic IO failure") })
            {
                string? stored = LegacyCommand;
                int deletes = 0;
                bool saved = StartupSettings.SetEnabled(true, Exe, Profile, () => stored,
                    _ => throw failure, () => deletes++, out var error);
                if (saved || error != failure.Message || deletes != 0 || stored != LegacyCommand) return false;
            }
            return true;
        });
        check("startup delete failure reports failure and retains the owned entry", () =>
            !StartupSettings.SetEnabled(false, Exe, Profile, () => ProfileCommand,
                _ => throw new Exception("Unexpected write"), () => throw new UnauthorizedAccessException("synthetic denied"),
                out var error) && error == "synthetic denied");
        check("startup does not accept a failed write or a value replaced during verification", () =>
            !StartupSettings.SetEnabled(true, Exe, Profile, () => null, _ => { }, () => { }, out _) &&
            !StartupSettings.SetEnabled(true, Exe, Profile, () => LegacyCommand, _ => { }, () => { }, out _));
        check("startup invalid profile fails before any synthetic store mutation", () =>
        {
            int writes = 0, deletes = 0;
            return !StartupSettings.SetEnabled(true, Exe, "relative", () => null, _ => writes++,
                () => deletes++, out var error) && error.Length > 0 && writes == 0 && deletes == 0;
        });
    }

    private static bool Rejects(Action action)
    {
        try { action(); return false; }
        catch (ArgumentException) { return true; }
    }

    private static string[] WindowsArguments(string command)
    {
        nint block = CommandLineToArgvW(command, out int count);
        if (block == 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            return Enumerable.Range(0, count)
                .Select(index => Marshal.PtrToStringUni(Marshal.ReadIntPtr(block, index * nint.Size))!)
                .ToArray();
        }
        finally { LocalFree(block); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CommandLineToArgvW(string command, out int count);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint memory);
}

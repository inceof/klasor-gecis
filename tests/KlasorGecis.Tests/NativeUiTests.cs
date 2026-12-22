using System.Reflection;
using KlasorGecis;

internal static class NativeUiTests
{
    internal static void Run(Action<string, Func<bool>> check)
    {
        check("native fixture lookup rejects a hidden dialog with matching title", () => InSta(() =>
        {
            string title = "KlasorGecis hidden fixture " + Guid.NewGuid().ToString("N");
            using var fixture = new DialogProbe(title);
            return !Native.IsWindowVisible(fixture.Handle) && LiveHarness.FindOwnDialog(title) == 0;
        }));
        check("native fixture lookup rejects a disabled dialog with matching title", () => InSta(() =>
        {
            string title = "KlasorGecis disabled fixture " + Guid.NewGuid().ToString("N");
            using var fixture = new DialogProbe(title);
            ShowWindow(fixture.Handle, 4);
            EnableWindow(fixture.Handle, false);
            return Native.IsWindowVisible(fixture.Handle) && !Native.IsWindowEnabled(fixture.Handle) && LiveHarness.FindOwnDialog(title) == 0;
        }));
        check("native performance cannot pass without a completed navigation", () =>
            PerformanceHarness.SampleStatus(1, 1, 0, true, 0, null) == "FAIL");
        check("native performance reports interruption separately from a successful navigation", () =>
            PerformanceHarness.SampleStatus(1, 1, 1, true, 1, null) == "BLOCKED" &&
            PerformanceHarness.SampleStatus(1, 1, 0, true, 1, null) == "PASS" &&
            PerformanceHarness.SampleStatus(1, 1, 0, true, 1, "cancelled") == "FAIL" &&
            PerformanceHarness.SampleStatus(0, 1, 0, false, 0, null) == "FAIL");
        check("successful startup persistence produces no error message", () =>
        {
            bool current = false;
            var action = new StartupSettingAction(() => current, value => { current = value; return (true, ""); });
            return action.Apply(true) is null && current;
        });
        check("failed startup verification produces an actionable nonempty error", () =>
        {
            var action = new StartupSettingAction(() => false, _ => (false, ""));
            return !string.IsNullOrWhiteSpace(action.Apply(true));
        });
        check("folder tabs change the visible origin without navigating", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            var preferences = new PreferencesStore(path);
            preferences.AddFavorite(@"D:\Favori Çınar", "Çınar", out _);
            using var menu = new ContextMenuStrip();
            FolderRequest? selected = null;
            FolderMenu.Populate(menu, [new(11, 22, @"D:\Kaynak", "Kaynak")], preferences, null, null,
                request => selected = request, _ => { }, 420);
            var tabs = menu.Items.OfType<ToolStripControlHost>().Select(h => h.Control).OfType<ToolStrip>().SingleOrDefault();
            if (tabs?.Items["FavoriteFoldersTab"] is not ToolStripButton favoriteTab) return false;
            favoriteTab.PerformClick();
            var choices = menu.Items.Cast<ToolStripItem>().Where(i => i.Available && i.Tag is FolderRequest).ToArray();
            if (selected is not null || choices.Length != 1 || choices[0].Tag is not FolderRequest { Origin: FolderOrigin.Favorite }) return false;
            choices[0].PerformClick();
            return selected is { Origin: FolderOrigin.Favorite, ExplorerSource: null, Path: @"D:\Favori Çınar" };
        })));
        check("saved folder tab is initially usable with no open Explorer", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            var preferences = new PreferencesStore(path);
            preferences.AddFavorite(@"D:\Favori", "Favori", out _);
            using var menu = new ContextMenuStrip();
            FolderMenu.Populate(menu, [], preferences, null, null, _ => { }, _ => { }, 300);
            var tabs = menu.Items.OfType<ToolStripControlHost>().Select(h => h.Control).OfType<ToolStrip>().SingleOrDefault();
            return tabs?.Items["FavoriteFoldersTab"] is ToolStripButton { Checked: true } &&
                menu.Items.Cast<ToolStripItem>().Any(i => i.Available && i.Tag is FolderRequest { Origin: FolderOrigin.Favorite });
        })));
        check("Ctrl Tab cycles folder origins without invoking a navigation request", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            var preferences = new PreferencesStore(path);
            preferences.AddFavorite(@"D:\Favori", "Favori", out _);
            using var menu = new FolderPickerMenu();
            int requests = 0;
            FolderMenu.Populate(menu, [new(11, 22, @"D:\Kaynak", "Kaynak")], preferences, null, null, _ => requests++, _ => { }, 420);
            var method = typeof(FolderPickerMenu).GetMethod("ProcessDialogKey", BindingFlags.Instance | BindingFlags.NonPublic)!;
            bool handled = (bool)method.Invoke(menu, [Keys.Control | Keys.Tab])!;
            var tabs = menu.Items.OfType<ToolStripControlHost>().Select(h => h.Control).OfType<ToolStrip>().Single();
            return handled && requests == 0 && tabs.Items["FavoriteFoldersTab"] is ToolStripButton { Checked: true };
        })));
        check("tray exposes the unified settings entry without writing preferences", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            using var context = new FolderAppContext(Path.Combine(Path.GetDirectoryName(path)!, "shortcut.json"), new EmptySource());
            var tray = (NotifyIcon)typeof(FolderAppContext).GetField("_tray", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(context)!;
            return tray.ContextMenuStrip?.Items["AppSettings"] is ToolStripMenuItem && !File.Exists(path);
        })));
        check("leaving favorites releases tooltips of disposed page controls", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            var preferences = new PreferencesStore(path);
            preferences.AddFavorite(@"D:\Favori Çınar", "Çınar", out _);
            using var context = new FolderAppContext(Path.Combine(Path.GetDirectoryName(path)!, "shortcut.json"), new EmptySource());
            using var window = new SettingsWindow(context);
            window.SelectPage("favorites");
            var label = DataLabels(window).First();
            var tips = (ToolTip)typeof(SettingsWindow).GetField("tips", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
            if (string.IsNullOrEmpty(tips.GetToolTip(label))) return false;
            window.SelectPage("general");
            return label.IsDisposed && string.IsNullOrEmpty(tips.GetToolTip(label));
        })));
        check("refreshing favorites releases old tooltips and preserves current labels", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            var preferences = new PreferencesStore(path);
            preferences.AddFavorite(@"D:\Favori Çınar", "Çınar", out _);
            preferences.AddFavorite(@"D:\Diğer", "Diğer", out _);
            using var context = new FolderAppContext(Path.Combine(Path.GetDirectoryName(path)!, "shortcut.json"), new EmptySource());
            using var window = new SettingsWindow(context);
            window.SelectPage("favorites");
            var oldLabels = DataLabels(window).ToArray();
            var tips = (ToolTip)typeof(SettingsWindow).GetField("tips", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
            if (context.RemoveFavorite(@"D:\Favori Çınar") is not null) return false;
            typeof(SettingsWindow).GetMethod("RefreshState", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, null);
            return oldLabels.All(label => label.IsDisposed && string.IsNullOrEmpty(tips.GetToolTip(label))) &&
                DataLabels(window).Count() == 2 && DataLabels(window).All(label => tips.GetToolTip(label) == label.Text);
        })));
        check("large favorite menu batches layout and disposes replaced choices", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            File.WriteAllBytes(path, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new FolderPreferences
            {
                Favorites = Enumerable.Range(0, 80).Select(i => new FavoriteFolder(@"D:\Sentetik Çınar\" + i, "Proje " + i)).ToArray()
            }));
            var preferences = new PreferencesStore(path);
            using var menu = new LayoutCountingMenu();
            _ = menu.Handle;
            menu.LayoutCount = 0;
            FolderRequest? selected = null;
            FolderMenu.Populate(menu, [], preferences, null, null, request => selected = request, _ => { }, 420);
            var previous = menu.Items.Cast<ToolStripItem>().Where(i => i.Tag is FolderRequest).ToArray();
            if (menu.LayoutCount > 8 || previous.Length != 80 || previous.Any(i => !i.Available)) return false;
            previous[^1].PerformClick();
            if (selected?.Path != @"D:\Sentetik Çınar\79") return false;
            menu.LayoutCount = 0;
            FolderMenu.Populate(menu, [], preferences, null, null, _ => { }, _ => { }, 420);
            return menu.LayoutCount <= 8 && previous.All(i => i.IsDisposed) &&
                menu.Items.Cast<ToolStripItem>().Count(i => i.Available && i.Tag is FolderRequest) == 80;
        })));
        check("history clear button follows the application language", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            string previous = Localizer.Current;
            try
            {
                // The context applies the stored profile language when it starts.
                using var context = new FolderAppContext(Path.Combine(Path.GetDirectoryName(path)!, "shortcut.json"), new EmptySource());
                if (context.SetLanguage("en") is not null) return false;
                using var window = new SettingsWindow(context);
                window.SelectPage("privacy");
                return window.Controls.Find("ClearHistory", true).Single().Text == "Clear";
            }
            finally { Localizer.SetCurrent(previous); }
        })));
        check("pressing only a modifier in the shortcut dialog is not reported as an invalid shortcut", () => InSta(() =>
        {
            using var dialog = new ShortcutDialog(ShortcutBinding.Default, _ => null);
            var entry = (TextBox)dialog.Controls.Find("ShortcutEntry", true).Single();
            var keyDown = typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!;
            bool Rejected() => dialog.Controls.OfType<Label>().Any(label => label.ForeColor == AppTheme.Danger);
            foreach (var modifier in new[] { Keys.ControlKey | Keys.Control, Keys.Menu | Keys.Alt, Keys.ShiftKey | Keys.Shift, Keys.Control | Keys.Shift | Keys.ShiftKey })
            {
                keyDown.Invoke(entry, [new KeyEventArgs(modifier)]);
                if (Rejected() || entry.Text != ShortcutBinding.Default.DisplayText) return false;
            }
            keyDown.Invoke(entry, [new KeyEventArgs(Keys.G)]);
            if (!Rejected()) return false;
            keyDown.Invoke(entry, [new KeyEventArgs(Keys.Control | Keys.Shift | Keys.K)]);
            return !Rejected() && entry.Text == "Ctrl+Shift+K";
        }));
        check("settings write failure retains the stored value and switch while showing the error", () => InSta(() => PreferencesTests.WithFile(path =>
        {
            using var context = new FolderAppContext(Path.Combine(Path.GetDirectoryName(path)!, "shortcut.json"), new EmptySource());
            if (context.SetAutomatic(true) is not null) return false;
            string before = File.ReadAllText(path);
            using var window = new SettingsWindow(context);
            var toggle = (CheckBox)window.Controls.Find("Setting_automatic", true).Single();
            using var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(toggle, [EventArgs.Empty]);
            var warning = window.Controls.Find("SettingsError", true).OfType<Label>().Single();
            return toggle.Checked && context.ReadSettings().Automatic && warning.Text.Length > 0 && File.ReadAllText(path) == before;
        })));
    }

    private static IEnumerable<Label> DataLabels(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            if (control is Label label && label.Name.StartsWith("Data_", StringComparison.Ordinal)) yield return label;
            foreach (var child in DataLabels(control)) yield return child;
        }
    }

    private sealed class LayoutCountingMenu : ContextMenuStrip
    {
        internal int LayoutCount;
        protected override void OnLayout(LayoutEventArgs e) { LayoutCount++; base.OnLayout(e); }
    }

    private sealed class DialogProbe : IDisposable
    {
        internal nint Handle { get; }
        internal DialogProbe(string title)
        {
            Handle = CreateWindowEx(0, "#32770", title, 0x80C80000, 20, 20, 180, 100, 0, 0, 0, 0);
            if (Handle == 0 || Native.Class(Handle) != "#32770") throw new InvalidOperationException("Native dialog probe creation failed.");
        }
        public void Dispose() { if (Handle != 0) DestroyWindow(Handle); }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true, EntryPoint = "CreateWindowExW")]
    private static extern nint CreateWindowEx(uint exStyle, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool EnableWindow(nint window, bool enabled);

    private sealed class EmptySource : IExplorerSource
    {
        public Task<IReadOnlyList<FolderLocation>> GetFoldersAsync(CancellationToken token) => Task.FromResult<IReadOnlyList<FolderLocation>>([]);
        public Task<IReadOnlyList<FolderLocation>> GetFreshFoldersAsync(CancellationToken token) => GetFoldersAsync(token);
        public void Dispose() { }
    }
    private static bool InSta(Func<bool> action)
    {
        bool result = false; Exception? error = null;
        var thread = new Thread(() => { try { result = action(); } catch (Exception e) { error = e; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (error is not null) throw error;
        return result;
    }
}

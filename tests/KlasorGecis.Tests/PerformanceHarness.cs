using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using KlasorGecis;

internal static class PerformanceHarness
{
    private static readonly List<object> samples = [];
    private static string output = "";
    private static int failures, blocked;
    private static readonly int[] sourceCounts = [1, 10];

    // Real WinForms layout, with deterministic synthetic preferences. No fake
    // source, cached result, timer-based pass threshold or percentile estimate.
    internal static int RunMenu(string[] args)
    {
        string Option(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 ? args[i + 1] : fallback; }
        string output = Path.GetFullPath(Option("--out", "menu-performance.json"));
        int repetitions = int.Parse(Option("--repetitions", "10"));
        int[] counts = Option("--counts", "10,100,1000").Split(',').Select(int.Parse).ToArray();
        string root = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(output)!, "MenuFixtures", Guid.NewGuid().ToString("N"))).FullName;
        var results = new List<object>();
        foreach (int count in counts)
        {
            string path = Path.Combine(root, count + ".json");
            byte[] data = JsonSerializer.SerializeToUtf8Bytes(new FolderPreferences
            {
                Favorites = Enumerable.Range(0, count).Select(i => new FavoriteFolder(@"D:\Sentetik Çınar\Proje " + i, "Proje " + i)).ToArray()
            });
            File.WriteAllBytes(path, data);
            var preferences = new PreferencesStore(path);
            if (preferences.Error is not null || preferences.Current.Favorites.Length != count) throw new Exception("Invalid performance fixture");
            for (int repetition = 0; repetition <= repetitions; repetition++)
            {
                using var menu = new ProfiledMenu { MaximumSize = new Size(700, 900) };
                _ = menu.Handle;
                Measure("populate-first");
                Measure("populate-reopen");
                var tabs = menu.Items.OfType<ToolStripControlHost>().Select(h => h.Control).OfType<ToolStrip>().Single();
                menu.ResetProfile();
                long tabStarted = Stopwatch.GetTimestamp();
                ((ToolStripButton)tabs.Items["OpenFoldersTab"]!).PerformClick();
                ((ToolStripButton)tabs.Items["FavoriteFoldersTab"]!).PerformClick();
                results.Add(new { Favorites = count, JsonBytes = data.Length, Repetition = repetition, Phase = "tab-roundtrip", Milliseconds = Stopwatch.GetElapsedTime(tabStarted).TotalMilliseconds, menu.LayoutCount, menu.LayoutMilliseconds });
                SaveMenu();

                void Measure(string phase)
                {
                    using var process = Process.GetCurrentProcess();
                    process.Refresh();
                    var cpu = process.TotalProcessorTime;
                    long allocated = GC.GetAllocatedBytesForCurrentThread();
                    menu.ResetProfile();
                    long started = Stopwatch.GetTimestamp();
                    FolderMenu.Populate(menu, [], preferences, null, null, _ => { }, _ => { }, 700);
                    double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                    long allocations = GC.GetAllocatedBytesForCurrentThread() - allocated;
                    process.Refresh();
                    results.Add(new { Favorites = count, JsonBytes = data.Length, Repetition = repetition, Phase = phase, Milliseconds = elapsed,
                        CpuMilliseconds = (process.TotalProcessorTime - cpu).TotalMilliseconds, AllocatedBytes = allocations,
                        PrivateBytes = process.PrivateMemorySize64, menu.LayoutCount, menu.LayoutMilliseconds,
                        VisibleChoices = menu.Items.Cast<ToolStripItem>().Count(i => i.Available && i.Tag is FolderRequest) });
                    SaveMenu();
                }
            }
            // Stack capture is a separate tracing pass, outside the timing samples.
            using var trace = new ProfiledMenu { MaximumSize = new Size(700, 900), CaptureStacks = true };
            _ = trace.Handle;
            trace.ResetProfile();
            FolderMenu.Populate(trace, [], preferences, null, null, _ => { }, _ => { }, 700);
            results.Add(new { Favorites = count, Phase = "layout-trace-only", trace.LayoutCount, trace.LayoutMilliseconds, Stacks = trace.Stacks.ToArray() });
        }
        SaveMenu();
        return 0;

        void SaveMenu() => File.WriteAllText(output, JsonSerializer.Serialize(new
        {
            Utc = DateTimeOffset.UtcNow, OS = Environment.OSVersion.VersionString, Runtime = Environment.Version.ToString(),
            Build = "Release self-contained win-x64; real WinForms controls; no debugger",
            ColdDefinition = "Repetition 0 is first call at this data size; OS caches are not flushed. Repetitions 1..N are warmed. Reopen includes disposing previous menu items.",
            Boundaries = "Populate entry through return including final synchronous layout; tab roundtrip measured separately; no disk I/O inside measured region",
            Repetitions = repetitions, ProductAssemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(ExplorerSource).Assembly.Location))),
            HarnessSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PerformanceHarness).Assembly.Location))), Samples = results
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private sealed class ProfiledMenu : ContextMenuStrip
    {
        internal int LayoutCount { get; private set; }
        internal double LayoutMilliseconds => layoutTicks * 1000d / Stopwatch.Frequency;
        internal bool CaptureStacks;
        internal HashSet<string> Stacks { get; } = [];
        private long layoutTicks;
        private int layoutDepth;
        private int capturedLayouts;
        internal void ResetProfile() { LayoutCount = 0; layoutTicks = 0; }
        protected override void OnLayout(LayoutEventArgs e)
        {
            // The base constructor may dispatch here before field initialization.
            if (CaptureStacks && Stacks is not null && capturedLayouts++ < 6) Stacks.Add(new StackTrace(1, false).ToString());
            bool outermost = layoutDepth++ == 0;
            long started = Stopwatch.GetTimestamp();
            try { LayoutCount++; base.OnLayout(e); }
            finally { layoutDepth--; if (outermost) layoutTicks += Stopwatch.GetTimestamp() - started; }
        }
    }

    internal static int RunStartup(string[] args)
    {
        string Option(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 ? args[i + 1] : fallback; }
        string output = Path.GetFullPath(Option("--out", "startup-performance.json"));
        string executable = Path.GetFullPath(Option("--app", "KlasorGecis.exe"));
        int repetitions = int.Parse(Option("--repetitions", "10"));
        string root = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(output)!, "StartupFixtures", Guid.NewGuid().ToString("N"))).FullName;
        var results = new List<object>();
        if (Process.GetProcessesByName("KlasorGecis").Length != 0) throw new Exception("Existing product instance was left untouched.");
        for (int repetition = 0; repetition <= repetitions; repetition++)
        {
            string profile = Directory.CreateDirectory(Path.Combine(root, repetition.ToString())).FullName;
            var start = new ProcessStartInfo(executable) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(executable)! };
            start.ArgumentList.Add("--profile-dir"); start.ArgumentList.Add(profile);
            long started = Stopwatch.GetTimestamp();
            using var product = Process.Start(start) ?? throw new Exception("Could not start candidate");
            uint uiThread = 0;
            try
            {
                bool ready = false;
                while (Stopwatch.GetElapsedTime(started).TotalSeconds < 10 && !product.HasExited)
                {
                    Native.EnumWindows((window, _) =>
                    {
                        uint thread = Native.GetWindowThreadProcessId(window, out uint pid);
                        if (pid == product.Id && Native.Title(window) == "Klasör Geçiş") { uiThread = thread; return false; }
                        return true;
                    }, 0);
                    if (uiThread != 0 && File.Exists(Path.Combine(profile, "activity.log")))
                    {
                        if (product.WaitForInputIdle(1000)) { ready = true; break; }
                    }
                    Thread.Sleep(5);
                }
                if (!ready) throw new Exception("Candidate startup did not become ready");
                double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                product.Refresh();
                results.Add(new { Repetition = repetition, Milliseconds = elapsed, CpuMilliseconds = product.TotalProcessorTime.TotalMilliseconds, PrivateBytes = product.PrivateMemorySize64 });
            }
            finally
            {
                if (!product.HasExited && uiThread != 0) PostThreadMessage(uiThread, 0x12, 0, 0);
                if (!product.WaitForExit(3000)) product.Kill();
            }
        }
        File.WriteAllText(output, JsonSerializer.Serialize(new
        {
            Utc = DateTimeOffset.UtcNow, Runtime = Environment.Version.ToString(), ExeSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(executable))),
            Boundaries = "Process.Start -> startup log exists and native folder bar exists and WaitForInputIdle completed; 5ms polling; includes launch/OS overhead",
            ColdDefinition = "Repetition 0 first observed process launch; no reboot/cache flush. Repetitions 1..N warm OS caches, fresh process/JIT/profile each time.",
            Favorites = 0, Repetitions = repetitions, Samples = results
        }, new JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }

    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint message, nint w, nint l);

    internal static int RunLifecycle(string[] args)
    {
        string Option(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 ? args[i + 1] : fallback; }
        string output = Path.GetFullPath(Option("--out", "resource-lifecycle.json"));
        int blocks = int.Parse(Option("--blocks", "5")), cycles = int.Parse(Option("--cycles", "10"));
        string root = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(output)!, "LifecycleFixtures", Guid.NewGuid().ToString("N"))).FullName;
        if (!ProfilePaths.Select(new(root, true, false), out var error)) throw new Exception(error);
        File.WriteAllBytes(Path.Combine(root, "folders.json"), JsonSerializer.SerializeToUtf8Bytes(new FolderPreferences
        {
            Favorites = Enumerable.Range(0, 20).Select(i => new FavoriteFolder(@"D:\Sentetik Çınar\Proje " + i, "Proje " + i)).ToArray()
        }));
        var results = new List<object>();
        var weak = new List<WeakReference>();
        using (var context = new FolderAppContext(Path.Combine(root, "shortcut.json")))
        {
            using (var window = new SettingsWindow(context))
            {
                window.Show(); Pump(100);
                for (int block = 0; block <= blocks; block++)
                {
                    for (int cycle = 0; cycle < cycles; cycle++) RotateSettings(window, weak);
                    Snapshot("settings-page-rotation", block, weak, window);
                }
                window.Close();
            }
            Snapshot("settings-window-disposed", 0, weak, null);
            weak.Clear();
            for (int block = 0; block <= blocks; block++)
            {
                for (int cycle = 0; cycle < cycles; cycle++) OpenCloseSettings(context, weak);
                Snapshot("settings-open-close", block, weak, null);
            }
            weak.Clear();
            for (int block = 0; block <= blocks; block++)
            {
                for (int cycle = 0; cycle < cycles; cycle++) OpenCloseMenu(new PreferencesStore(Path.Combine(root, "folders.json")), weak);
                Snapshot("menu-open-close", block, weak, null);
            }
        }
        weak.Clear();
        for (int block = 0; block <= blocks; block++)
        {
            for (int cycle = 0; cycle < cycles; cycle++) StartStopContext(Path.Combine(root, "shortcut.json"), weak);
            Pump(200);
            Snapshot("context-start-stop", block, weak, null);
        }
        SaveLifecycle();
        return 0;

        void Snapshot(string scenario, int block, List<WeakReference> tracked, SettingsWindow? window)
        {
            long heapBefore = GC.GetTotalMemory(false);
            // Diagnostic checkpoints only: make unreachable objects/finalizers
            // distinguishable from rooted objects. Never used in product code.
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            using var process = Process.GetCurrentProcess(); process.Refresh();
            var tooltip = window is null ? null : (ToolTip)typeof(SettingsWindow).GetField("tips", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
            var tooltipTables = tooltip is null ? [] : typeof(ToolTip).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Where(f => f.GetValue(tooltip) is System.Collections.IDictionary)
                .Select(f => new { Field = f.Name, Count = ((System.Collections.IDictionary)f.GetValue(tooltip)!).Count }).ToArray();
            results.Add(new { Scenario = scenario, Block = block, CyclesCompleted = (block + 1) * cycles, Warmup = block == 0,
                HeapBytesBeforeDiagnosticCollection = heapBefore, LiveManagedBytes = GC.GetTotalMemory(false),
                TrackedObjects = tracked.Count, TrackedAliveAfterCollection = tracked.Count(w => w.IsAlive),
                PrivateBytes = process.PrivateMemorySize64, Handles = process.HandleCount, Threads = process.Threads.Count,
                GdiObjects = GetGuiResources(process.Handle, 0), UserObjects = GetGuiResources(process.Handle, 1),
                LocalizerSubscribers = (typeof(Localizer).GetField("Changed", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null) as Delegate)?.GetInvocationList().Length ?? 0,
                SharedFonts = ((System.Collections.IDictionary)typeof(AppTheme).GetField("fonts", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!).Count,
                SharedImages = ((System.Collections.IDictionary)typeof(UiIcons).GetField("images", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!).Count,
                TooltipTables = tooltipTables });
            SaveLifecycle();
        }
        void SaveLifecycle() => File.WriteAllText(output, JsonSerializer.Serialize(new
        {
            Utc = DateTimeOffset.UtcNow, Runtime = Environment.Version.ToString(), OS = Environment.OSVersion.VersionString,
            ProductAssemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(ExplorerSource).Assembly.Location))),
            Conditions = "Release self-contained x64; real WinForms and Shell STA; isolated 20-favorite profile; block 0 warmup; explicit full GC/finalizers only at diagnostic checkpoints; no debugger; no WebView/JS/Chromium component",
            Blocks = blocks, CyclesPerBlock = cycles, Samples = results
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void RotateSettings(SettingsWindow window, List<WeakReference> tracked)
    {
        window.SelectPage("favorites");
        TrackLabels(window);
        window.SelectPage("general"); Application.DoEvents();
        void TrackLabels(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is Label && control.Name.StartsWith("Data_", StringComparison.Ordinal)) tracked.Add(new WeakReference(control));
                TrackLabels(control);
            }
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void OpenCloseSettings(FolderAppContext context, List<WeakReference> tracked)
    {
        context.ShowSettings("favorites");
        var window = (SettingsWindow)typeof(FolderAppContext).GetField("_settingsWindow", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(context)!;
        tracked.Add(new WeakReference(window));
        Application.DoEvents(); window.Close(); Application.DoEvents();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void OpenCloseMenu(PreferencesStore preferences, List<WeakReference> tracked)
    {
        using var menu = new FolderPickerMenu { MaximumSize = new Size(700, 900) };
        FolderMenu.Populate(menu, [], preferences, null, null, _ => { }, _ => { }, 700);
        tracked.Add(new WeakReference(menu));
        foreach (ToolStripItem item in menu.Items) tracked.Add(new WeakReference(item));
        menu.Show(new Point(30, 30)); Application.DoEvents(); menu.Close();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void StartStopContext(string settings, List<WeakReference> tracked)
    {
        using var context = new FolderAppContext(settings);
        tracked.Add(new WeakReference(context)); Application.DoEvents();
        using var input = new InputMonitor();
        tracked.Add(new WeakReference(input));
    }

    [DllImport("user32.dll")] private static extern uint GetGuiResources(nint process, uint flag);

    internal static int Run(string[] args)
    {
        string Option(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 ? args[i + 1] : fallback; }
        output = Path.GetFullPath(Option("--out", "performance.json"));
        int seconds = int.Parse(Option("--seconds", "60")), repetitions = int.Parse(Option("--repetitions", "3"));
        string root = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(output)!, "PerformanceFixtures", Guid.NewGuid().ToString("N"))).FullName;
        if (!ProfilePaths.Select(new(root, true, false), out var profileError)) throw new Exception(profileError);
        var windows = new List<nint>();
        try
        {
            foreach (int count in sourceCounts)
            {
                while (windows.Count < count)
                    windows.Add(SourceHarness.Open(Directory.CreateDirectory(Path.Combine(root, "Kaynak Çınar " + windows.Count)).FullName));
                SourceHarness.FocusOwned(windows[0]);
                using var context = new FolderAppContext(Path.Combine(root, "shortcut.json"));
                var source = (ExplorerSource)typeof(FolderAppContext).GetField("_source", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(context)!;
                using var owner = new Form { Text = "KlasorGecis controlled performance", Size = new Size(320, 180), StartPosition = FormStartPosition.CenterScreen };
                owner.Show();
                for (int repetition = 0; repetition < repetitions; repetition++)
                {
                    LiveHarness.FocusTestWindow(owner.Handle);
                    Pump(700);
                    var idle = Measure(context, source, owner.Handle, count, repetition, "idle", seconds, null, windows, CancellationToken.None);
                    while (!idle.IsCompleted) Pump(100);
                    idle.GetAwaiter().GetResult();
                    using FileDialog dialog = repetition % 2 == 0 ? new OpenFileDialog() : new SaveFileDialog();
                    string initial = Directory.CreateDirectory(Path.Combine(root, "Başlangıç")).FullName;
                    string destination = Directory.CreateDirectory(Path.Combine(root, "Hedef %25")).FullName;
                    dialog.Title = "KlasorGecis performance " + Guid.NewGuid().ToString("N");
                    dialog.InitialDirectory = initial; dialog.FileName = "sentetik-Çınar.txt";
                    dialog.Filter = "Text|*.txt|All|*.*"; dialog.FilterIndex = 2;
                    using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                    using var cancellation = new CancellationTokenSource();
                    var readyClock = Stopwatch.StartNew();
                    bool started = false, finished = false;
                    string mode = repetition % 2 == 0 ? "open" : "save";
                    timer.Tick += async (_, _) =>
                    {
                        if (started) return;
                        nint window = LiveHarness.FindOwnDialog(dialog.Title);
                        var target = LiveHarness.ReadyOwnDialog(dialog.Title, initial);
                        if (target is null && readyClock.ElapsedMilliseconds < 5000) return;
                        started = true; timer.Stop();
                        string stage = "native-dialog-readiness";
                        try
                        {
                            if (target is null)
                            {
                                window = LiveHarness.FindOwnDialog(dialog.Title, interactive: false);
                                throw new TimeoutException("Controlled dialog did not reach the required visible/enabled/foreground/folder/input state.");
                            }
                            stage = "native-dialog-measurement";
                            await Measure(context, source, window, count, repetition, mode, seconds,
                                async index => await DialogNavigator.NavigateAsync(target, index % 2 == 0 ? destination : initial, cancellation.Token), windows, cancellation.Token);
                        }
                        catch (Exception e) { RecordFailure(e, stage, count, repetition, mode, window); }
                        finally
                        {
                            finished = true;
                            window = LiveHarness.FindOwnDialog(dialog.Title, interactive: false);
                            if (window != 0) PostMessage(window, 0x10, 0, 0);
                        }
                    };
                    timer.Start(); dialog.ShowDialog(owner); timer.Stop();
                    cancellation.Cancel();
                    while (started && !finished) Pump(20);
                    if (!started) RecordFailure(new OperationCanceledException("Controlled dialog closed before any measurement started."),
                        "native-dialog-incomplete", count, repetition, mode, 0);
                }
            }
        }
        catch (Exception e) { failures++; samples.Add(new { Status = "FAIL", Error = e.GetType().Name, e.Message, Stack = e.StackTrace }); }
        finally { foreach (nint window in windows) SourceHarness.CloseOwned(window); Save(); }
        return failures > 0 ? 1 : blocked > 0 ? 2 : 0;
    }

    private static void RecordFailure(Exception error, string stage, int count, int repetition, string mode, nint window)
    {
        failures++;
        samples.Add(new { Status = "FAIL", Stage = stage, SourcesCreated = count, Repetition = repetition + 1, Mode = mode,
            Error = error.GetType().FullName, error.Message, Stack = error.StackTrace, Window = LiveHarness.DescribeOwnDialog(window) });
        Save();
    }

    private static async Task Measure(FolderAppContext context, ExplorerSource source, nint foreground,
        int count, int repetition, string mode, int seconds, Func<int, Task<NavigationResult>>? navigate,
        IReadOnlyList<nint> ownedWindows, CancellationToken token)
    {
        var snapshot = await source.GetFreshFoldersAsync(token);
        int observedSources = snapshot.Count;
        int observedOwnedSources = snapshot.Count(f => ownedWindows.Contains(f.WindowHandle));
        var process = Process.GetCurrentProcess(); process.Refresh();
        TimeSpan cpu = process.TotalProcessorTime;
        long memory = process.PrivateMemorySize64;
        var before = source.Statistics;
        int lost = 0, navCount = 0;
        string? navigationFailure = null;
        var latencies = new List<double>();
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            token.ThrowIfCancellationRequested();
            if (Native.GetForegroundWindow() != foreground) lost++;
            if (navigate is not null && navCount < 10 && clock.Elapsed.TotalSeconds >= navCount * 2)
            {
                if (Native.GetForegroundWindow() != foreground) break;
                var navClock = Stopwatch.StartNew();
                await source.GetFreshFoldersAsync(token);
                var result = await navigate(navCount);
                if (!result.Success) { navigationFailure = result.Code; break; }
                latencies.Add(navClock.Elapsed.TotalMilliseconds); navCount++;
            }
            if (navigate is null) Pump(100);
            else await Task.Delay(100, token);
        }
        process.Refresh(); var after = source.Statistics;
        string status = SampleStatus(observedOwnedSources, count, lost, navigate is not null, navCount, navigationFailure);
        if (status == "BLOCKED") blocked++;
        if (status == "FAIL") failures++;
        latencies.Sort();
        samples.Add(new
        {
            Status = status, SourcesCreated = count, ObservedOwnedSources = observedOwnedSources,
            ObservedFileSystemSources = observedSources, ExistingSources = observedSources - observedOwnedSources, Repetition = repetition + 1, Mode = mode,
            NavigationFailure = navigationFailure,
            WallSeconds = clock.Elapsed.TotalSeconds, CpuMilliseconds = (process.TotalProcessorTime - cpu).TotalMilliseconds,
            PrivateBytesBefore = memory, PrivateBytesAfter = process.PrivateMemorySize64,
            Scans = after.ScanCount - before.ScanCount, ScanMilliseconds = after.ScanMilliseconds - before.ScanMilliseconds,
            after.MaximumConcurrentScans, after.WorkerCount, LostForegroundObservations = lost,
            NavigationSamples = latencies.Count,
            NavigationMilliseconds = latencies.ToArray(),
            NavigationMedianMs = latencies.Count == 0 ? (double?)null : latencies.Count % 2 == 0
                ? (latencies[latencies.Count / 2 - 1] + latencies[latencies.Count / 2]) / 2 : latencies[latencies.Count / 2],
            NavigationMinimumMs = latencies.Count == 0 ? (double?)null : latencies[0],
            NavigationMaximumMs = latencies.Count == 0 ? (double?)null : latencies[^1]
        });
        Save();
    }

    internal static string SampleStatus(int observedSources, int requiredSources, int lostForeground,
        bool navigationRequested, int successfulNavigations, string? navigationFailure) =>
        navigationFailure is not null || observedSources < requiredSources || (navigationRequested && successfulNavigations == 0)
            ? "FAIL" : lostForeground == 0 ? "PASS" : "BLOCKED";

    private static void Pump(int milliseconds)
    {
        var clock = Stopwatch.StartNew();
        do { Application.DoEvents(); Thread.Sleep(10); } while (clock.ElapsedMilliseconds < milliseconds);
    }

    private static void Save() => File.WriteAllText(output, JsonSerializer.Serialize(new
    {
        Utc = DateTimeOffset.UtcNow, OS = Environment.OSVersion.VersionString, LogicalProcessors = Environment.ProcessorCount,
        Runtime = Environment.Version.ToString(), SettingsProfile = new { AutoSwitchEnabled = false, HistoryEnabled = false, Favorites = 0, Isolated = true },
        AssemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(ExplorerSource).Assembly.Location))),
        HarnessSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PerformanceHarness).Assembly.Location))),
        Failures = failures, Blocked = blocked, Samples = samples
    }, new JsonSerializerOptions { WriteIndented = true }));

    [DllImport("user32.dll")] private static extern bool PostMessage(nint window, uint message, nint w, nint l);
}

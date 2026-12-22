using System.Reflection;
using System.Runtime.InteropServices;
using KlasorGecis;

internal static class FeatureTests
{
    internal static void Run(Action<string, Func<bool>> check)
    {
        check("MRU real destroy path releases closed Explorer records", () =>
        {
            var fixture = new MruContext();
            fixture.Seed(11, 8); fixture.Seed(22, 12);
            fixture.Event(0x8001, 22);
            return fixture.Recency.Count == 1 && fixture.Recency.ContainsKey(11) && !fixture.Recency.ContainsKey(22);
        });
        check("MRU repeated open-close cycle retains only live Explorer records", () =>
        {
            var fixture = new MruContext();
            fixture.Seed(11, 8); fixture.Seed(22, 12);
            int peak = fixture.Recency.Count;
            for (int index = 0; index < 64; index++)
            {
                nint handle = 1000 + index;
                fixture.Seed(handle, 20 + index);
                peak = Math.Max(peak, fixture.Recency.Count);
                fixture.Event(0x8001, handle);
            }
            Console.WriteLine($"MRU lifecycle opened=66 closed=64 live=2 retained={fixture.Recency.Count} stale={fixture.Recency.Count - 2} peak={peak}");
            return fixture.Recency.Count == 2 && fixture.Recency.ContainsKey(11) && fixture.Recency.ContainsKey(22);
        });
        check("MRU repeated and unknown destroy events are idempotent", () =>
        {
            var fixture = new MruContext(); fixture.Seed(11, 8); fixture.Seed(22, 12);
            fixture.Event(0x8001, 22); fixture.Event(0x8001, 22);
            fixture.Event(0x8001, 9999); fixture.Event(0x8001, 0);
            return fixture.Recency.Count == 1 && fixture.Recency[11].Order == 8;
        });
        check("MRU child and non-window object destruction cannot remove the parent", () =>
        {
            var fixture = new MruContext(); fixture.Seed(11, 8);
            fixture.Event(0x8001, 11, objectId: -4);
            fixture.Event(0x8001, 11, childId: 1);
            fixture.Event(0x8001, 99);
            return fixture.Recency.Count == 1 && fixture.Recency[11].Order == 8;
        });
        check("MRU startup z-order and foreground rank survive an unrelated close", () =>
        {
            var fixture = new MruContext();
            fixture.Seed(11, -1); fixture.Seed(22, -2); fixture.Seed(33, -3);
            var a = new FolderLocation(11, 101, @"D:\A", "A");
            var b = new FolderLocation(22, 202, @"D:\B", "B");
            var c = new FolderLocation(33, 303, @"D:\C", "C");
            var folders = new[] { c, b, a };
            if (!SourceSelection.Order(folders, fixture.Recency, _ => true).SequenceEqual(new[] { a, b, c })) return false;
            fixture.Seed(22, 1, Environment.TickCount64 - 1000);
            fixture.Event(0x8001, 33);
            return SourceSelection.Order(new[] { a, b }, fixture.Recency, _ => true).SequenceEqual(new[] { b, a }) &&
                fixture.Recency[11].Order == -1 && fixture.Recency[22].Order == 1;
        });
        check("MRU timestamps cannot change equal-rank source ordering", () =>
        {
            var fixture = new MruContext(); fixture.Seed(11, 8, 50); fixture.Seed(22, 8, 100);
            var a = new FolderLocation(11, 101, @"D:\A", "A");
            var b = new FolderLocation(22, 202, @"D:\B", "B");
            return SourceSelection.Order(new[] { a, b }, fixture.Recency, _ => true).SequenceEqual(new[] { a, b });
        });
        check("MRU hide minimize and absent Shell snapshot retain live preference", () =>
        {
            var fixture = new MruContext(); fixture.Seed(11, 8); fixture.Seed(22, 12);
            fixture.ExistingWindows.UnionWith(new nint[] { 11, 22 });
            fixture.Event(0x8003, 22); fixture.Event(0x16, 22);
            if (SourceSelection.Order(Array.Empty<FolderLocation>(), fixture.Recency, _ => true).Count != 0) return false;
            fixture.Event(0x8002, 22); fixture.Event(0x17, 22);
            var a = new FolderLocation(11, 101, @"D:\A", "A");
            var b = new FolderLocation(22, 202, @"D:\B", "B");
            return fixture.Recency.Count == 2 && SourceSelection.Order(new[] { a, b }, fixture.Recency, _ => true)[0] == b;
        });
        check("MRU reused HWND cannot inherit a destroyed window's rank", () =>
        {
            long time = Environment.TickCount64 - 1000;
            var fixture = new MruContext(); fixture.Seed(11, 80, time - 100); fixture.Seed(22, 12, time - 100);
            fixture.ExistingWindows.Add(11); // A new owner exists before the old destroy is delivered.
            fixture.Event(0x8001, 11, time: unchecked((uint)time));
            var old = new FolderLocation(11, 101, @"D:\Old", "Old");
            var reused = new FolderLocation(11, 202, @"D:\New", "New");
            var other = new FolderLocation(22, 303, @"D:\Other", "Other");
            if (fixture.Recency.ContainsKey(11) || SourceSelection.Resolve(old, new[] { reused }) is not null ||
                SourceSelection.Order(new[] { reused, other }, fixture.Recency, _ => true)[0] != other) return false;
            fixture.Seed(11, 81, time + 100);
            return SourceSelection.Order(new[] { other, reused }, fixture.Recency, _ => true)[0] == reused;
        });
        check("MRU delayed destroy preserves a newer live observation of the same HWND", () =>
        {
            long time = Environment.TickCount64 - 1000;
            var fixture = new MruContext(); fixture.Seed(11, 81, time + 100);
            fixture.ExistingWindows.Add(11);
            fixture.Event(0x8001, 11, time: unchecked((uint)time));
            return fixture.Recency.Count == 1 && fixture.Recency[11] == (81, time + 100);
        });
        check("MRU ambiguous same-tick live observation is kept until the handle is dead", () =>
        {
            long time = Environment.TickCount64 - 1000;
            var fixture = new MruContext(); fixture.Seed(11, 81, time);
            fixture.ExistingWindows.Add(11);
            fixture.Event(0x8001, 11, time: unchecked((uint)time));
            if (fixture.Recency.Count != 1) return false;
            fixture.ExistingWindows.Remove(11);
            fixture.Event(0x8001, 11, time: unchecked((uint)(time - 50)));
            return fixture.Recency.Count == 0;
        });
        check("MRU WinEvent timestamp expands across the DWORD uptime wrap", () =>
        {
            var method = typeof(FolderAppContext).GetMethod("WindowEventMilliseconds", BindingFlags.Static | BindingFlags.NonPublic)!;
            long expanded = (long)method.Invoke(null, new object[] { 0xFFFFFFF0u, 0x100000020L })!;
            long current = (long)method.Invoke(null, new object[] { 0x10u, 0x100000020L })!;
            return expanded == 0xFFFFFFF0L && current == 0x100000010L;
        });
        check("queued source update survives native folder bar destruction", () => InSta(() => WithSettings(path =>
        {
            using var source = new CountingEmptySource();
            using var context = new FolderAppContext(path, source);
            ((System.Windows.Forms.Timer)typeof(FolderAppContext).GetField("_timer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(context)!).Stop();
            var bar = (Form)typeof(FolderAppContext).GetField("_bar", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(context)!;
            nint old = bar.Handle;
            if (!DestroyWindow(old) || Native.IsWindow(old)) return false;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (source.Reads == 0 && clock.ElapsedMilliseconds < 500) { Application.DoEvents(); Thread.Sleep(10); }
            return source.Reads > 0;
        })));
        var a = new FolderLocation(11, 101, @"D:\Kaynak A", "Kaynak A");
        var b = new FolderLocation(22, 202, @"D:\Kaynak B", "Kaynak B");
        var recent = new Dictionary<nint, (long Order, long ObservedAt)> { [11] = (8, 0), [22] = (12, 0) };
        check("source order prefers most recently used valid window", () =>
            SourceSelection.Order(new[] { a, b }, recent, _ => true)[0] == b);
        check("closed or identity-changed sources are excluded", () =>
            SourceSelection.Order(new[] { a, b }, recent, f => f.ProcessId == 101).Single() == a);
        check("explicit menu selection cannot fall back to a different source", () =>
            SourceSelection.Resolve(a, new[] { b }) is null);
        check("menu selection rejects changed path in same Explorer window", () =>
            SourceSelection.Resolve(a, new[] { a with { Path = @"D:\Yeni klasör" } }) is null);
        check("menu selection rejects reused window from another process", () =>
            SourceSelection.Resolve(a, new[] { a with { ProcessId = 303 } }) is null);
        check("menu selection accepts fresh matching source", () =>
            SourceSelection.Resolve(a, new[] { a, b }) == a);
        check("shortcut parser accepts Ctrl Shift K", () =>
            ShortcutBinding.FromKeys(Keys.Control | Keys.Shift | Keys.K)?.DisplayText == "Ctrl+Shift+K");
        check("shortcut parser rejects unmodified letters", () =>
            ShortcutBinding.FromKeys(Keys.G) is null);
        check("shortcut parser rejects reserved Alt Tab", () =>
            ShortcutBinding.FromKeys(Keys.Alt | Keys.Tab) is null);
        check("Explorer timeout is distinct from no open folders", () =>
        {
            var pending = new TaskCompletionSource<IReadOnlyList<FolderLocation>>();
            var method = typeof(ExplorerSource).GetMethod("WaitForSnapshotAsync", BindingFlags.Static | BindingFlags.NonPublic)!;
            var task = (Task<IReadOnlyList<FolderLocation>>)method.Invoke(null, new object[] { pending.Task })!;
            try { task.GetAwaiter().GetResult(); return false; }
            catch (TimeoutException) { return true; }
        });
        check("empty Explorer snapshot remains a successful empty list", () =>
        {
            var method = typeof(ExplorerSource).GetMethod("WaitForSnapshotAsync", BindingFlags.Static | BindingFlags.NonPublic)!;
            var task = (Task<IReadOnlyList<FolderLocation>>)method.Invoke(null,
                new object[] { Task.FromResult<IReadOnlyList<FolderLocation>>(Array.Empty<FolderLocation>()) })!;
            return task.GetAwaiter().GetResult().Count == 0;
        });
        check("source MRU changes immediately and closed source cannot remain preferred", () =>
        {
            recent[11] = (20, 0);
            return SourceSelection.Order(new[] { a, b }, recent, _ => true)[0] == a &&
                SourceSelection.Order(new[] { a, b }, recent, f => f != a)[0] == b;
        });
        check("shortcut settings round trip in Turkish spaced directory", () => WithSettings(path =>
        {
            var binding = ShortcutBinding.FromKeys(Keys.Control | Keys.Shift | Keys.K)!;
            return ShortcutSettings.Save(path, binding, out _) && ShortcutSettings.Load(path, out var error) == binding && error is null;
        }));
        check("corrupt shortcut file is reported and never overwritten on load", () => WithSettings(path =>
        {
            File.WriteAllText(path, "{broken-json");
            return ShortcutSettings.Load(path, out var error) == ShortcutBinding.Default && error is not null &&
                File.ReadAllText(path) == "{broken-json";
        }));
        check("invalid stored modifiers are rejected without overwriting settings", () => WithSettings(path =>
        {
            File.WriteAllText(path, "{\"Modifiers\":8,\"Key\":71}");
            return ShortcutSettings.Load(path, out var error) == ShortcutBinding.Default && error is not null &&
                File.ReadAllText(path) == "{\"Modifiers\":8,\"Key\":71}";
        }));
        check("shortcut conflict retains registered old key and saved value", () => InSta(() => WithSettings(path =>
        {
            using var first = new Form(); using var other = new Form();
            var old = ShortcutBinding.FromKeys(Keys.Control | Keys.Alt | Keys.Shift | Keys.F21)!;
            var candidate = ShortcutBinding.FromKeys(Keys.Control | Keys.Alt | Keys.Shift | Keys.F22)!;
            using var registration = new ShortcutRegistration(first.Handle, old);
            using var conflict = new ShortcutRegistration(other.Handle, candidate);
            if (!registration.Register() || !conflict.Register()) throw new Exception("Synthetic test shortcut is already occupied.");
            ShortcutSettings.Save(path, old, out _);
            return registration.Apply(candidate, path) is not null && registration.Active && registration.Binding == old &&
                ShortcutSettings.Load(path, out _) == old;
        })));
        check("failed shortcut write retains old registration and releases candidate", () => InSta(() => WithSettings(path =>
        {
            using var first = new Form(); using var other = new Form();
            var old = ShortcutBinding.FromKeys(Keys.Control | Keys.Alt | Keys.Shift | Keys.F21)!;
            var candidate = ShortcutBinding.FromKeys(Keys.Control | Keys.Alt | Keys.Shift | Keys.F22)!;
            using var registration = new ShortcutRegistration(first.Handle, old);
            using var probe = new ShortcutRegistration(other.Handle, candidate);
            if (!registration.Register()) throw new Exception("Synthetic test shortcut is already occupied.");
            bool rejected = registration.Apply(candidate, Path.GetDirectoryName(path)!) is not null;
            return rejected && registration.Active && registration.Binding == old && probe.Register();
        })));
        check("successful shortcut replacement frees old key and persists new key", () => InSta(() => WithSettings(path =>
        {
            using var first = new Form(); using var other = new Form();
            var old = ShortcutBinding.FromKeys(Keys.Control | Keys.Alt | Keys.Shift | Keys.F21)!;
            var candidate = ShortcutBinding.FromKeys(Keys.Control | Keys.Alt | Keys.Shift | Keys.F22)!;
            using var registration = new ShortcutRegistration(first.Handle, old);
            using var probe = new ShortcutRegistration(other.Handle, old);
            if (!registration.Register()) throw new Exception("Synthetic test shortcut is already occupied.");
            return registration.Apply(candidate, path) is null && registration.Active && registration.Binding == candidate &&
                ShortcutSettings.Load(path, out _) == candidate && probe.Register();
        })));
        check("one incomplete Explorer scan is reread without a restart warning", () => InSta(() => WithSettings(path =>
        {
            using var source = new IncompleteSource(failures: 1);
            using var context = new FolderAppContext(path, source);
            var sourceMenu = (ToolStripMenuItem)typeof(FolderAppContext).GetField("_sourceMenu", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(context)!;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 1500 && (source.Reads < 2 || watch.ElapsedMilliseconds < 400))
            {
                Application.DoEvents();
                if (sourceMenu.Text?.Contains("okunamadı", StringComparison.Ordinal) == true) return false;
                Thread.Sleep(10);
            }
            return source.Reads >= 2;
        })));
        check("repeated incomplete Explorer scans are still reported in the tray", () => InSta(() => WithSettings(path =>
        {
            using var source = new IncompleteSource(failures: int.MaxValue);
            using var context = new FolderAppContext(path, source);
            var sourceMenu = (ToolStripMenuItem)typeof(FolderAppContext).GetField("_sourceMenu", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(context)!;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                Application.DoEvents();
                if (sourceMenu.Text?.Contains("okunamadı", StringComparison.Ordinal) == true) return source.Reads >= 3;
                Thread.Sleep(10);
            } while (watch.ElapsedMilliseconds < 3000);
            return false;
        })));
        check("Explorer reader failure is shown in tray instead of empty-folder status", () => InSta(() => WithSettings(path =>
        {
            using var context = new FolderAppContext(path);
            var fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var reader = (ExplorerSource)typeof(FolderAppContext).GetField("_source", fields)!.GetValue(context)!;
            // Controlled COM-reader failure; no real Explorer process is stalled or killed.
            typeof(ExplorerSource).GetField("unavailable", fields)!.SetValue(reader, true);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var sourceMenu = (ToolStripMenuItem)typeof(FolderAppContext).GetField("_sourceMenu", fields)!.GetValue(context)!;
            do
            {
                Application.DoEvents();
                if (sourceMenu.Text?.Contains("okunamadı", StringComparison.Ordinal) == true) return true;
                Thread.Sleep(10);
            } while (watch.ElapsedMilliseconds < 1500);
            return false;
        })));
    }

    private sealed class MruContext
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly FolderAppContext context = (FolderAppContext)
            System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FolderAppContext));
        internal readonly Dictionary<nint, (long Order, long ObservedAt)> Recency = [];
        internal readonly HashSet<nint> ExistingWindows = [];
        internal MruContext()
        {
            // Exercise the actual event method without constructing tray windows,
            // hooks, Shell readers, settings stores or shortcut registrations.
            typeof(FolderAppContext).GetField("_recency", Fields)!.SetValue(context, Recency);
            typeof(FolderAppContext).GetField("_autoPolicy", Fields)!.SetValue(context, new AutoSwitchPolicy());
            typeof(FolderAppContext).GetField("_windowExists", Fields)!.SetValue(context, new Func<nint, bool>(ExistingWindows.Contains));
            typeof(FolderAppContext).GetField("_queued", Fields)!.SetValue(context, true);
            GC.SuppressFinalize(context);
        }
        internal void Seed(nint handle, long order, long observedAt = 0) => Recency[handle] = (order, observedAt);
        internal void Event(uint ev, nint handle, int objectId = 0, int childId = 0, uint time = 0) =>
            typeof(FolderAppContext).GetMethod("OnWindowEvent", Fields)!.Invoke(context,
                new object[] { (nint)0, ev, handle, objectId, childId, (uint)7, time });
    }

    private sealed class IncompleteSource(int failures) : IExplorerSource
    {
        internal int Reads;
        public Task<IReadOnlyList<FolderLocation>> GetFoldersAsync(CancellationToken token) => ++Reads <= failures
            ? Task.FromException<IReadOnlyList<FolderLocation>>(new ExplorerScanIncompleteException("Sentetik eksik tarama"))
            : Task.FromResult<IReadOnlyList<FolderLocation>>([]);
        public Task<IReadOnlyList<FolderLocation>> GetFreshFoldersAsync(CancellationToken token) => GetFoldersAsync(token);
        public void Dispose() { }
    }

    private sealed class CountingEmptySource : IExplorerSource
    {
        internal int Reads;
        public Task<IReadOnlyList<FolderLocation>> GetFoldersAsync(CancellationToken token) { Reads++; return Task.FromResult<IReadOnlyList<FolderLocation>>([]); }
        public Task<IReadOnlyList<FolderLocation>> GetFreshFoldersAsync(CancellationToken token) => GetFoldersAsync(token);
        public void Dispose() { }
    }
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);

    private static bool WithSettings(Func<string, bool> test)
    {
        string directory = Path.Combine(Path.GetTempPath(), "KlasorGecis-test-Çınar " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try { return test(Path.Combine(directory, "shortcut.json")); }
        finally { Directory.Delete(directory, true); }
    }

    private static bool InSta(Func<bool> test)
    {
        bool result = false; Exception? error = null;
        var thread = new Thread(() => { try { result = test(); } catch (Exception e) { error = e; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (error is not null) throw error;
        return result;
    }
}

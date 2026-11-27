using System.Reflection;
using KlasorGecis;

internal static class InteractionTests
{
    internal static void Run(Action<string, Func<bool>> check)
    {
        check("manual navigation tolerates plain pointer motion while waiting for the address field", () =>
        {
            using var input = new InputMonitor(allowPointerMotion: true, installHooks: false);
            long start = input.Epoch;
            for (int index = 0; index < 128; index++) input.ObserveMouse(0x200, 0, buttonsHeld: false);
            Console.WriteLine($"INPUT plain pointer moves=128 before={start} after={input.Epoch}");
            return input.Epoch == start;
        });
        check("automatic input monitor remains strict about pointer motion", () =>
        {
            using var input = new InputMonitor(installHooks: false);
            for (int index = 0; index < 128; index++) input.ObserveMouse(0x200, 0, buttonsHeld: false);
            return input.Epoch == 128;
        });
        check("manual input monitor still cancels a drag already in progress", () =>
        {
            using var input = new InputMonitor(allowPointerMotion: true, installHooks: false);
            input.ObserveMouse(0x200, 0, buttonsHeld: true);
            input.ObserveMouse(0x200, 0, buttonsHeld: false);
            return input.Epoch == 1;
        });
        foreach (int message in new[] { 0x201, 0x202, 0x204, 0x205, 0x207, 0x208, 0x20B, 0x20C, 0x20A, 0x20E })
            check($"manual input monitor rejects mouse action 0x{message:X}", () =>
            {
                using var input = new InputMonitor(allowPointerMotion: true, installHooks: false);
                input.ObserveMouse(message, 0, buttonsHeld: false);
                return input.Epoch == 1;
            });
        check("manual pointer tolerance cannot suppress keyboard interaction", () =>
        {
            using var input = new InputMonitor(allowPointerMotion: true, installHooks: false);
            input.ObserveMouse(0x200, 0, buttonsHeld: false);
            input.ObserveKeyboard(0);
            input.ObserveMouse(0x200, 0, buttonsHeld: false);
            input.ObserveKeyboard(0);
            return input.Epoch == 2;
        });
        check("own marked input remains acknowledged without counting as user input", () =>
        {
            using var input = new InputMonitor(allowPointerMotion: true, installHooks: false);
            var fields = BindingFlags.NonPublic | BindingFlags.Instance;
            nuint prefix = (nuint)typeof(Native).GetField("InputPrefix", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
            nuint marked = prefix | 23u;
            input.ObserveKeyboard(marked);
            input.ObserveMouse(0x201, marked, buttonsHeld: true);
            return input.Epoch == 0 && (uint)typeof(InputMonitor).GetField("lastBatch", fields)!.GetValue(input)! == 23 &&
                (bool)typeof(InputMonitor).GetField("received", fields)!.GetValue(input)!;
        });
        check("synthetic observation mode never claims native monitoring is available", () =>
        {
            using var input = new InputMonitor(allowPointerMotion: true, installHooks: false);
            return !input.Available && !input.Unchanged(input.Epoch) && !input.Received(0);
        });
        check("unknown foreign mouse messages still invalidate manual navigation", () =>
        {
            using var input = new InputMonitor(allowPointerMotion: true, installHooks: false);
            input.ObserveMouse(0x999, 0, buttonsHeld: false);
            return input.Epoch == 1;
        });
        check("input monitor cannot acknowledge an unobserved zero batch", () => OnSta(() =>
        {
            using var input = new InputMonitor();
            return input.Available && !input.Received(0);
        }));
        check("selection capture retains 32-bit offsets above 65535", () => OnSta(() =>
        {
            using var box = new TextBox { Multiline = true, MaxLength = 200000, Text = new string('x', 100000) };
            _ = box.Handle; box.Select(70000, 17000);
            var method = typeof(Native).GetMethod("TryReadSelection", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new Exception("Missing 32-bit selection capture.");
            object?[] values = [box.Handle, 0, 0];
            return (bool)method.Invoke(null, values)! && (int)values[1]! == 70000 && (int)values[2]! == 87000;
        }));
        check("selection capture leaves Turkish and emoji text untouched", () => OnSta(() =>
        {
            using var box = new TextBox { Text = "Çınar 🌳 İğde" };
            _ = box.Handle; box.Select(6, 2);
            var method = typeof(Native).GetMethod("TryReadSelection", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new Exception("Missing selection capture.");
            object?[] values = [box.Handle, 0, 0];
            return (bool)method.Invoke(null, values)! && (int)values[1]! == 6 && (int)values[2]! == 8 && box.Text == "Çınar 🌳 İğde";
        }));
    }

    internal static bool OnSta(Func<bool> action)
    {
        bool result = false; Exception? error = null;
        var thread = new Thread(() => { try { result = action(); } catch (Exception e) { error = e; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (error is not null) throw error;
        return result;
    }
}

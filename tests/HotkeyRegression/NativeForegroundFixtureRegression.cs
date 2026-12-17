using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static partial class Program
{
    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint processId);

    private static int ForegroundFixture(string[] args)
    {
        using var form = new Form { Text = "EVE-O 自有切屏测试（非游戏）", StartPosition = FormStartPosition.Manual,
            Location = new Point(-10000, -10000), Size = new Size(300, 150) };
        using var lifetime = new System.Windows.Forms.Timer { Interval = 20000 };
        lifetime.Tick += (_, _) => form.Close();
        form.Shown += async (_, _) =>
        {
            Console.WriteLine("FIXTURE_HANDLE=" + form.Handle.ToInt64());
            Console.Out.Flush();
            lifetime.Start();
            if (uint.TryParse(args.Last(), out uint controller) && await Task.Run(Console.ReadLine) == "allow")
            {
                Console.WriteLine("GRANTED=" + AllowSetForegroundWindow(controller));
                Console.Out.Flush();
            }
        };
        Application.Run(form);
        return 0;
    }

    private static void NativeForegroundFixtureTests(bool cooperative)
    {
        using Process a = StartForegroundFixture("a", out IntPtr first, cooperative);
        using Process b = StartForegroundFixture("b", out IntPtr second);
        try
        {
            object native = T("EveOPreview.Services.Implementation.ForegroundActivationNativeCalls")
                .GetMethod("CreateWindows", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null)!;
            object NativeField(string name) => native.GetType().GetField(name, Any)!.GetValue(native)!;
            var foreground = (Func<IntPtr>)NativeField("GetForegroundWindow");
            var setForeground = (Func<IntPtr, bool>)NativeField("SetForegroundWindow");
            var threadId = (Func<IntPtr, uint>)NativeField("GetWindowThreadId");
            var attach = (Func<uint, uint, bool, bool>)NativeField("AttachThreadInput");
            // Never attach to the player's game, Codex, or any window outside
            // the two processes that this test has just created.
            setForeground(first);
            var waiting = Stopwatch.StartNew();
            while (foreground() != first && waiting.ElapsedMilliseconds < 250) Thread.Sleep(5);
            if (foreground() != first)
            {
                Console.WriteLine("NOT RUN native fixture: Windows did not allow the isolated first window to obtain foreground; no foreign thread attached.");
                return;
            }
            uint firstThread = threadId(first), secondThread = threadId(second);
            if (cooperative)
            {
                a.StandardInput.WriteLine("allow");
                a.StandardInput.Flush();
                string? grant = a.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                Console.WriteLine("COOPERATING FOREGROUND FIXTURE ONLY: " + grant);
                if (grant != "GRANTED=True") throw new Exception("Fixture foreground permission was not granted.");
            }
            string Active()
            {
                IntPtr h = foreground();
                return h == first ? "first" : h == second ? "second" : h == IntPtr.Zero ? "none" : "other";
            }
            int attempts = 0;
            var attachments = new List<bool>();
            bool injectRefusal = true;
            bool ScopedSet(IntPtr target)
            {
                if (target != second) throw new Exception("Activation escaped fixture target.");
                if (Interlocked.Increment(ref attempts) == 1 && injectRefusal) return false;
                bool result = setForeground(target);
                Console.WriteLine($"USER32 SetForegroundWindow: accepted={result}, foreground={Active()}");
                return result;
            }
            bool ScopedAttach(uint from, uint to, bool enabled)
            {
                if (to != firstThread && to != secondThread) throw new Exception("Attachment escaped fixture processes.");
                attachments.Add(enabled);
                return attach(from, to, enabled);
            }
            object scopedNative = New("EveOPreview.Services.Implementation.ForegroundActivationNativeCalls",
                NativeField("IsWindow"), NativeField("GetForegroundWindow"), NativeField("GetWindowThreadId"),
                NativeField("GetCurrentThreadId"), NativeField("EnsureMessageQueue"), NativeField("PingWindow"),
                (Func<IntPtr, bool>)ScopedSet, (Func<uint, uint, bool, bool>)ScopedAttach, NativeField("IsOwnProcessWindow"));
            using var worker = (IDisposable)New("EveOPreview.Services.Implementation.ForegroundActivationWorker", scopedNative, 400, 320);
            bool success = ActivateFixture(worker, second, out string reason);
            Check(success && foreground() == second, "real Windows fixture fallback confirms foreground on the second independent process: " + reason);
            Check(attempts == 2 && attachments.SequenceEqual(new[] { true, false }),
                "fault-injected first refusal exercises real native attach, one retry and detach only on fixture threads");
            if (!success)
            {
                Thread.Sleep(80);
                Console.WriteLine("At +80ms: " + Active());
                Thread.Sleep(220);
                Console.WriteLine("At +300ms: " + Active());
            }
            if (foreground() == second) setForeground(first);
            waiting.Restart();
            while (foreground() != first && waiting.ElapsedMilliseconds < 250) Thread.Sleep(5);
            if (foreground() == first)
            {
                injectRefusal = false;
                attempts = 0;
                attachments.Clear();
                success = ActivateFixture(worker, second, out reason);
                Check(success && foreground() == second, $"real Windows fixture normal activation, attempts={attempts}, foreground={Active()}: {reason}");
                if (!success)
                {
                    Thread.Sleep(80);
                    Console.WriteLine("Normal at +80ms: " + Active());
                }
                if (!success && foreground() == first)
                {
                    bool direct = setForeground(second);
                    Thread.Sleep(80);
                    Console.WriteLine($"Direct test from creator thread: accepted={direct}, foreground={Active()}, targets distinct={first != second}, live={!a.HasExited && !b.HasExited}");
                }
            }
            else Console.WriteLine("NOT RUN native normal activation: first window not in foreground.");
            Console.WriteLine("NATIVE FIXTURE: first refusal injected; subsequent USER32 calls real; no physical-input or EVE acceptance claimed.");
        }
        finally
        {
            CloseForegroundFixture(a);
            CloseForegroundFixture(b);
        }
    }

    private static Process StartForegroundFixture(string name, out IntPtr handle, bool cooperative = false)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, RedirectStandardOutput = true,
            RedirectStandardError = true, RedirectStandardInput = true, CreateNoWindow = true };
        start.ArgumentList.Add(Path.Combine(scratch, "foreground-fixture-" + name));
        start.ArgumentList.Add("--foreground-fixture");
        if (cooperative) start.ArgumentList.Add(Environment.ProcessId.ToString());
        Process process = Process.Start(start)!;
        try
        {
            string? line = process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            if (line == null || !line.StartsWith("FIXTURE_HANDLE=")) throw new Exception("Fixture failed to announce its own window.");
            handle = new IntPtr(long.Parse(line[15..]));
            return process;
        }
        catch { CloseForegroundFixture(process); process.Dispose(); throw; }
    }

    private static void CloseForegroundFixture(Process process)
    {
        if (process.HasExited) return;
        process.Refresh();
        process.CloseMainWindow();
        if (!process.WaitForExit(1000)) { process.Kill(entireProcessTree: false); process.WaitForExit(1000); }
    }
}

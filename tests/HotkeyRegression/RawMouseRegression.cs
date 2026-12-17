using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static partial class Program
{
    private static void RawMouseTests()
    {
        const string name = "EveOPreview.UI.Hotkeys.RawMouseInput";
        Type type = T(name);
        Type packet = type.GetNestedType("MousePacket", BindingFlags.NonPublic)!;
        Type mouse = type.GetNestedType("MouseData", BindingFlags.NonPublic)!;
        int headerSize = IntPtr.Size == 8 ? 24 : 16;
        Check(Marshal.OffsetOf(packet, "Mouse").ToInt32() == headerSize
            && Marshal.OffsetOf(mouse, "ButtonFlags").ToInt32() == 4
            && Marshal.SizeOf(packet) == headerSize + 24, "raw mouse packet matches native header, union and payload size");

        var events = new List<Keys>();
        using var source = (IDisposable)New(name, (Func<Keys, bool>)(k =>
            k == Keys.MButton || k == Keys.XButton1 || k == (Keys.Control | Keys.XButton2)), (Action<Keys>)events.Add);
        // Inject only the post-decode bitmask, never send system or game input.
        void Buttons(ushort flags, Keys mods = Keys.None, bool win = false) =>
            Call(source, "ProcessButtons", flags, mods, win);
        Buttons(0x0C0F); // left, right, vertical and horizontal wheel
        Buttons(0x0300); // wrong modifiers
        Buttons(0x00C0, Keys.Shift);
        Buttons(0x0030, win: true);
        Application.DoEvents();
        Check(events.Count == 0, "raw path ignores unrelated buttons, scrolling, Win and unbound combinations");
        Buttons(0x0040);
        Buttons(0x0040);
        Buttons(0x0100, Keys.Control);
        Buttons(0x0280); // simultaneous release, modifiers have changed
        Check(events.Count == 0, "raw path never activates synchronously in WM_INPUT");
        Application.DoEvents();
        Check(events.SequenceEqual(new[] { Keys.XButton1, Keys.Control | Keys.XButton2 }),
            "raw side buttons track independent holds and ignore repeat down");
        Buttons(0x0050); // simultaneous middle and X1
        Buttons(0x00A0);
        Application.DoEvents();
        Check(events.Count == 4 && events.Skip(2).ToHashSet().SetEquals(new[] { Keys.MButton, Keys.XButton1 }),
            "raw multi-button packet preserves each separate press");
        Buttons(0x00C0);
        bool published = false;
        Call(source, "InvalidatePending", (Action)(() => published = true));
        Application.DoEvents();
        Check(published && events.Count == 4, "raw binding replacement cancels old queued actions");
        Buttons(0x00C0);
        source.Dispose();
        Buttons(0x0030);
        Application.DoEvents();
        Check(events.Count == 4, "raw disposal drops pending and subsequent actions");

        bool Start(object receiver, out int error)
        {
            object?[] args = { 0 };
            bool started = (bool)receiver.GetType().GetMethod("Start", Any)!.Invoke(receiver, args)!;
            error = (int)args[0]!;
            return started;
        }
        Check(!Start(source, out int disposedError) && disposedError != 0, "disposed raw source cannot be restarted");
        using var native = (IDisposable)New(name, (Func<Keys, bool>)(_ => false), (Action<Keys>)(_ => { }));
        Check(!RegisteredRawMice().Any(), "isolated mouse test starts without a registered raw receiver");
        if (!Start(native, out int error)) { Fail("raw mouse receive window startup error " + error); return; }
        RawTestDevice device = RegisteredRawMice().Single();
        Check(device.Target != IntPtr.Zero && device.Flags == 0x0100,
            "raw runtime registers an INPUTSINK mouse window without suppressing default clicks");
        Check(Start(native, out error) && error == 0 && RegisteredRawMice().Single().Target == device.Target,
            "restarting live raw source keeps its single receiver");
        native.Dispose();
        Check(!RegisteredRawMice().Any(), "raw source teardown removes the process mouse registration");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawTestDevice
    {
        public ushort Page, Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRegisteredRawInputDevices([Out] RawTestDevice[]? devices, ref uint count, uint size);

    private static IEnumerable<RawTestDevice> RegisteredRawMice()
    {
        uint count = 0, size = (uint)Marshal.SizeOf<RawTestDevice>();
        const int ErrorInsufficientBuffer = 122;
        if (GetRegisteredRawInputDevices(null, ref count, size) == uint.MaxValue
            && Marshal.GetLastWin32Error() != ErrorInsufficientBuffer)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        if (count == 0) return Array.Empty<RawTestDevice>();
        var devices = new RawTestDevice[count];
        uint copied = GetRegisteredRawInputDevices(devices, ref count, size);
        if (copied == uint.MaxValue) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return devices.Take((int)copied).Where(d => d.Page == 1 && d.Usage == 2);
    }
}

using System.Reflection;
using System.Windows.Forms;
using EveOPreview.View;
using System.Drawing;
using System.IO;
using EveOPreview.Configuration.Implementation;

internal static partial class Program
{
    private static void InputDiagnosticsTests()
    {
        Type? diagnostics = App.GetType("EveOPreview.UI.Hotkeys.HotkeyInputDiagnostics");
        Check(diagnostics != null, "local preview provides opt-in input diagnostics");
        if (diagnostics == null) return;
        object? Invoke(string name, params object[] args) => diagnostics.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, args);
        string[] Snapshot() => (string[])Invoke("Snapshot")!;
        bool Active() => (bool)diagnostics.GetProperty("IsActive", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        try
        {
            string alreadyRunning = (string)T("EveOPreview.Program").GetProperty("AlreadyRunningMessage", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            Check(alreadyRunning.Contains("8.2.0.0") && alreadyRunning.Contains("未启动") && alreadyRunning.Contains("无需关闭 EVE"),
                "duplicate-instance notice identifies the unstarted candidate without asking to close the game");
            Invoke("Stop");
            Invoke("Report", "Mouse input", Keys.XButton1);
            Check(!Active() && Snapshot().Length == 0, "diagnostics are off by default and never retain idle input");
            Invoke("Start", 30000);
            Invoke("Report", "Mouse input", Keys.Control | Keys.XButton2);
            Invoke("Report", "Mouse queued", Keys.Control | Keys.XButton2);
            Invoke("ReportOutcome", "Activation failed");
            string[] first = Snapshot();
            Check(Active() && first.Length == 3 && first[0].Contains("XButton2") && first[0].Contains("Ctrl"),
                "diagnostics expose actual mouse gesture without coordinates or account data");
            Check(first[2].Contains("Activation failed"), "diagnostics distinguish an activation refusal from missing input");
            Invoke("Report", "Mouse input", Keys.LButton);
            Invoke("Report", "Mouse input", Keys.A);
            Check(Snapshot().Length == 3, "raw observation excludes left right clicks and unrelated keyboard input");
            Invoke("Report", "Hotkey dispatched", Keys.Control | Keys.K);
            Check(Snapshot().Length == 4, "only a dispatched registered keyboard hotkey is included");
            Invoke("ReportActivationFailure", "foreground-access-denied");
            Invoke("ReportActivationFailure", "activation-timeout");
            Invoke("ReportActivationFailure", "unknown window: private data");
            Check(Snapshot().Length == 6 && Snapshot()[4].Contains("Foreground denied") && Snapshot()[5].Contains("Foreground timeout"),
                "diagnostics distinguish foreground refusal from timeouts and discard unknown details");
            for (int i = 0; i < 100; i++) Invoke("Report", "Mouse input", Keys.XButton1);
            Check(Snapshot().Length == 64, "diagnostic memory is bounded to the latest 64 stages");
            Invoke("Stop");
            string[] stopped = Snapshot();
            Invoke("Report", "Mouse input", Keys.XButton2);
            Check(!Active() && Snapshot().SequenceEqual(stopped), "stopping diagnostic collection leaves results readable and accepts no more input");
            Invoke("Start", 1);
            Thread.Sleep(30);
            Invoke("Report", "Mouse input", Keys.XButton1);
            Check(!Active() && Snapshot().Length == 0, "diagnostic session expires without relying on an active UI timer");
            Invoke("Start", int.MaxValue);
            Check(Active(), "diagnostic duration is clamped to its maximum rather than overflowing");
            Invoke("Stop");
            DiagnosticsUiTests(diagnostics);
        }
        finally { Invoke("Stop"); }
    }

    private static void DiagnosticsUiTests(Type diagnostics)
    {
        LocalizationExtensions.SetLanguage("zh-CN");
        using var context = new ApplicationContext();
        using var main = new MainForm(context);
        main.InitializeLanguageControls();
        Check(main.Controls.Find("InputDiagnosticsButton", true).Length == 1, "quick actions exposes one input diagnostic entry");
        using var dialog = (Form)New("EveOPreview.View.HotkeyDiagnosticsForm", false);
        dialog.StartPosition = FormStartPosition.Manual;
        dialog.Location = new Point(-10000, -10000);
        main.GetType().GetField("_inputDiagnosticsForm", Any)!.SetValue(main, dialog);
        int captureChanges = 0;
        main.HotkeyCaptureStateChanged = _ => captureChanges++;
        Call(main, "ShowInputDiagnostics");
        Application.DoEvents();
        Check(dialog.Visible && !dialog.Modal && captureChanges == 0
            && (int)main.GetType().GetField("_settingsDialogDepth", Any)!.GetValue(main)! == 0,
            "real diagnostic entry is modeless and never pauses runtime hotkeys");
        Check(dialog.Text.Contains("8.2.0.0"), "diagnostic results identify the actual test version");
        Call(dialog, "StartDiagnostic");
        Check((bool)diagnostics.GetProperty("IsActive", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!
            && captureChanges == 0, "starting isolated diagnostics begins a bounded session without a settings capture modal");
        diagnostics.GetMethod("Report", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { "Mouse input", Keys.XButton1 });
        diagnostics.GetMethod("ReportOutcome", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { "Activation failed" });
        Call(dialog, "RefreshDiagnostic");
        string report = (string)Call(dialog, "BuildReport")!;
        Check(report.Contains("XButton1") && report.Contains("Activation failed"), "diagnostic UI displays input and activation stages in copyable results");
        using (var bitmap = new Bitmap(dialog.Width, dialog.Height))
        {
            dialog.DrawToBitmap(bitmap, new Rectangle(Point.Empty, dialog.Size));
            string path = Path.Combine(screenshots, "input-diagnostics.png");
            bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            Console.WriteLine("SCREENSHOT " + path);
        }
        Call(dialog, "StopDiagnostic");
        Check(!(bool)diagnostics.GetProperty("IsActive", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!
            && dialog.Controls.Find("InputDiagnosticsStart", true).Single().Enabled, "stopping diagnostics leaves the session restartable");
        Call(dialog, "StartDiagnostic");
        dialog.Dispose();
        Check(!(bool)diagnostics.GetProperty("IsActive", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!,
            "disposing a running diagnostic dialog always stops collection");
        using var nativeDialog = (Form)New("EveOPreview.View.HotkeyDiagnosticsForm", true);
        Call(nativeDialog, "StartDiagnostic");
        object? probe = nativeDialog.GetType().GetField("_probe", Any)!.GetValue(nativeDialog);
        Check(probe != null && (bool)nativeDialog.GetType().GetField("_collecting", Any)!.GetValue(nativeDialog)!,
            "explicit diagnostic Start installs a real observation-only mouse probe");
        diagnostics.GetMethod("Stop", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
        Call(nativeDialog, "RefreshDiagnostic");
        Check(nativeDialog.GetType().GetField("_probe", Any)!.GetValue(nativeDialog) == null,
            "expired diagnostic refresh releases the native probe");
        if (probe != null)
            Check((IntPtr)probe.GetType().GetField("_hook", Any)!.GetValue(probe)! == IntPtr.Zero,
                "stopped diagnostic probe no longer holds a global hook");
    }
}

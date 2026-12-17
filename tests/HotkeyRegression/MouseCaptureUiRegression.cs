using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

internal static partial class Program
{
    // Run in the dedicated watchdog child. Every input below calls this
    // dialog's own controls/handlers; no physical mouse or global input is used.
    private static void MouseCaptureUiTests()
    {
        Type captureType = T("EveOPreview.View.HotkeyCaptureDialog");
        bool hasIsolatedConstructor = captureType.GetConstructor(Any, null, new[] { typeof(string), typeof(bool) }, null) != null;
        Check(hasIsolatedConstructor, "mouse capture has an isolated UI constructor without a native hook");
        if (!hasIsolatedConstructor) return; // Original keyboard-only dialog fails here.

        LocalizationExtensions.SetLanguage("zh-CN");
        using var owner = new Form { Name = "MouseCaptureUiOwner", Text = "Isolated mouse capture owner", TopMost = true,
            StartPosition = FormStartPosition.Manual, Location = new Point(-10000, -10000) };
        owner.Show();
        Application.DoEvents();
        try
        {
            using (var dialog = NewMouseCapture(false))
            {
                ShowMouseCapture(owner, dialog, () =>
                {
                    var presets = (ComboBox)dialog.Controls.Find("MouseHotkeyPresetCombo", true).Single();
                    Check(presets.Items.Count == 5, "mouse capture offers native side buttons, wheel press and optional keyboard mapping examples");
                    Check(presets.Items[3]!.ToString()!.Contains("F13") && presets.Items[4]!.ToString()!.Contains("F14")
                        && !presets.Items[3]!.ToString()!.Contains("侧键 3") && !presets.Items[4]!.ToString()!.Contains("侧键 4"),
                        "F13/F14 are optional examples rather than fixed physical side-button assignments");
                    Check(dialog.Owner == owner && dialog.TopMost && !MouseUiIsWindowEnabled(owner.Handle), "mouse capture modal owns and natively disables its topmost owner");
                    Check(MouseCaptureListener(dialog) == null, "isolated mouse capture never installs a native listener");
                    for (int index = 0; index < presets.Items.Count; index++)
                    {
                        presets.SelectedIndex = index;
                        Check(dialog.DialogResult == DialogResult.None && Get(dialog, "CapturedHotkey") == null, "selecting mouse preset " + index + " does not submit a gesture");
                    }
                    presets.SelectedIndex = 0;
                    ((CheckBox)dialog.Controls.Find("MouseHotkeyControlCheckBox", true).Single()).Checked = true;
                    ((CheckBox)dialog.Controls.Find("MouseHotkeyShiftCheckBox", true).Single()).Checked = true;
                    Check(dialog.Controls.Find("MouseHotkeyPreviewLabel", true).Single().Text.Contains("XButton1"), "mouse preset preview uses a recognizable native button name");
                    Click(dialog, "MouseHotkeyConfirmButton");
                });
                Check(dialog.DialogResult == DialogResult.OK && Parse((string)Get(dialog, "CapturedHotkey")!).Key == (Keys.Control | Keys.Shift | Keys.XButton1), "explicit confirmation records Ctrl+Shift+side button one");
            }

            foreach (var item in new[] { (1, Keys.XButton2), (2, Keys.MButton), (3, Keys.F13), (4, Keys.F14) })
            {
                using var dialog = NewMouseCapture(false);
                ShowMouseCapture(owner, dialog, () =>
                {
                    ((ComboBox)dialog.Controls.Find("MouseHotkeyPresetCombo", true).Single()).SelectedIndex = item.Item1;
                    ((CheckBox)dialog.Controls.Find("MouseHotkeyAltCheckBox", true).Single()).Checked = true;
                    Click(dialog, "MouseHotkeyConfirmButton");
                });
                Check(dialog.DialogResult == DialogResult.OK && Parse((string)Get(dialog, "CapturedHotkey")!).Key == (Keys.Alt | item.Item2), "mouse preset confirms the exact native/driver gesture " + item.Item2);
            }

            using (var dialog = NewMouseCapture(false))
            {
                ShowMouseCapture(owner, dialog, () =>
                {
                    Call(dialog, "RecordMouseGesture", Keys.Control | Keys.MButton);
                    Check(dialog.DialogResult == DialogResult.None && Get(dialog, "CapturedHotkey") == null, "direct mouse recording waits for explicit confirmation");
                    Check(dialog.Controls.Find("MouseHotkeyPreviewLabel", true).Single().Text.Contains("MButton"), "direct wheel press updates the candidate preview");
                    PressDialogKey(dialog, Keys.Escape);
                });
                Check(dialog.DialogResult == DialogResult.Cancel && Get(dialog, "CapturedHotkey") == null, "cancelling a recorded mouse candidate preserves the prior binding");
            }

            MouseCaptureListenerDispatchTests(owner);

            using (var dialog = NewMouseCapture(false))
            {
                ShowMouseCapture(owner, dialog, () =>
                {
                    Call(dialog, "ReportMouseCaptureFailure", 5);
                    string failure = dialog.Controls.Find("MouseCaptureStatusLabel", true).Single().Text;
                    Check(failure.Contains("5") && failure.Contains("键盘"), "native capture failure shows its error code and keyboard fallback");
                    PressDialogKey(dialog, Keys.F12);
                    Check(dialog.DialogResult == DialogResult.None && Get(dialog, "CapturedHotkey") == null, "F12 remains reserved after mouse capture failure");
                    PressDialogKey(dialog, Keys.Control | Keys.K);
                });
                Check(dialog.DialogResult == DialogResult.OK && Parse((string)Get(dialog, "CapturedHotkey")!).Key == (Keys.Control | Keys.K), "keyboard recording remains usable after native mouse failure");
            }

            using (var dialog = NewMouseCapture(false))
            {
                ShowMouseCapture(owner, dialog, () =>
                {
                    foreach (Keys invalid in new[] { Keys.LButton, Keys.RButton, Keys.F13, Keys.None }) Call(dialog, "RecordMouseGesture", invalid);
                    Check(Get(dialog, "CapturedHotkey") == null && dialog.DialogResult == DialogResult.None, "direct recording rejects left/right mouse and non-mouse inputs");
                    Click(dialog, "MouseCaptureCancelButton");
                });
                Check(dialog.DialogResult == DialogResult.Cancel && Get(dialog, "CapturedHotkey") == null, "Cancel button never commits a mouse preset");
            }

            foreach (string language in new[] { "zh-CN", "en-US" })
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                LocalizationExtensions.SetLanguage(language);
                using var dialog = NewMouseCapture(false);
                dialog.Scale(new SizeF(scale, scale));
                ShowMouseCapture(owner, dialog, () =>
                {
                    foreach (string name in new[] { "MouseHotkeyPresetCombo", "MouseHotkeyConfirmButton", "MouseCaptureCancelButton", "MouseCaptureStatusLabel" })
                    {
                        Control control = dialog.Controls.Find(name, true).Single();
                        Point origin = dialog.PointToClient(control.PointToScreen(Point.Empty));
                        Check(origin.X >= 0 && origin.Y >= 0 && origin.X + control.Width <= dialog.ClientSize.Width && origin.Y + control.Height <= dialog.ClientSize.Height,
                            $"{language} mouse capture {name} fits at {scale * 100:0}% layout simulation");
                    }
                    using var bitmap = new Bitmap(dialog.Width, dialog.Height);
                    dialog.DrawToBitmap(bitmap, new Rectangle(Point.Empty, dialog.Size));
                    string path = Path.Combine(screenshots, $"mouse-capture-{language}-{scale * 100:0}pct.png");
                    bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    Console.WriteLine("SCREENSHOT " + path);
                    PressDialogKey(dialog, Keys.Escape);
                });
            }

            // This one uses the actual default constructor and briefly starts
            // the real hook. It dispatches no input and verifies close cleanup.
            using (var dialog = (Form)New("EveOPreview.View.HotkeyCaptureDialog", "Control+Alt+Right"))
            {
                ShowMouseCapture(owner, dialog, () =>
                {
                    string status = dialog.Controls.Find("MouseCaptureStatusLabel", true).Single().Text;
                    Check(MouseCaptureListener(dialog) != null || status.Contains("error", StringComparison.OrdinalIgnoreCase) || status.Contains("错误"), "default modal starts the listener or reports an actionable install failure");
                    // Reproduce the event ordering, without SendInput or touching
                    // another process: activation has been published while the
                    // HWND focus query is still false. Shown must not overwrite
                    // the lifecycle snapshot with that transient focus query.
                    Call(dialog, "StopMouseCapture");
                    dialog.Enabled = false;
                    MouseUiSetFocus(IntPtr.Zero); // Only this test thread's own focus, never another process.
                    Call(dialog, "OnDeactivate", EventArgs.Empty);
                    Check(!dialog.ContainsFocus, "activation ordering fixture has no native child focus");
                    Call(dialog, "OnActivated", EventArgs.Empty);
                    Check((bool)Call(dialog, "AcceptsMouseGesture", Keys.XButton1)!, "activation publishes recording before Shown");
                    Call(dialog, "OnShown", EventArgs.Empty);
                    Check((bool)Call(dialog, "AcceptsMouseGesture", Keys.XButton1)!, "Shown preserves an activation already published despite transient ContainsFocus=false");
                    Call(dialog, "OnDeactivate", EventArgs.Empty);
                    Call(dialog, "OnShown", EventArgs.Empty);
                    Check(!(bool)Call(dialog, "AcceptsMouseGesture", Keys.XButton1)!, "Shown cannot reactivate recording after deactivation");
                    dialog.Enabled = true;
                    Call(dialog, "OnActivated", EventArgs.Empty);
                    Check((bool)Call(dialog, "AcceptsMouseGesture", Keys.XButton1)!, "capture can reactivate after Shown and deactivation");
                    PressDialogKey(dialog, Keys.Escape);
                });
                Check(MouseCaptureListener(dialog) == null, "closing default capture releases the native mouse listener");
            }
            Check(MouseUiIsWindowEnabled(owner.Handle), "closing mouse capture restores its native owner input state");
        }
        finally { owner.Close(); }
    }

    private static Form NewMouseCapture(bool enableNativeMouseCapture) =>
        (Form)Activator.CreateInstance(T("EveOPreview.View.HotkeyCaptureDialog"), Any, null, new object[] { "Control+Alt+Right", enableNativeMouseCapture }, null)!;

    private static object? MouseCaptureListener(Form dialog) => dialog.GetType().GetField("_mouseListener", Any)!.GetValue(dialog);

    private static void MouseCaptureListenerDispatchTests(Form owner)
    {
        using var dialog = NewMouseCapture(false);
        ShowMouseCapture(owner, dialog, () =>
        {
            Type listenerType = T("EveOPreview.UI.Hotkeys.MouseInputListener");
            var accepts = (Func<Keys, bool>)Delegate.CreateDelegate(typeof(Func<Keys, bool>), dialog, dialog.GetType().GetMethod("AcceptsMouseGesture", Any)!);
            var pressed = (Action<Keys>)Delegate.CreateDelegate(typeof(Action<Keys>), dialog, dialog.GetType().GetMethod("RecordMouseGesture", Any)!);
            object listener = Activator.CreateInstance(listenerType, Any, null, new object[] { accepts, pressed }, null)!;
            dialog.GetType().GetField("_mouseListener", Any)!.SetValue(dialog, listener);
            Check(listenerType.GetField("_thread", Any)!.GetValue(listener) == null,
                "isolated listener dispatch does not start a native hook thread");

            Call(dialog, "OnActivated", EventArgs.Empty);
            Check((bool)Call(listener, "ProcessInput", Keys.XButton2, true, Keys.Control, false)!,
                "active capture accepts a real listener input-state transition");
            Application.DoEvents();
            string preview = dialog.Controls.Find("MouseHotkeyPreviewLabel", true).Single().Text;
            string status = dialog.Controls.Find("MouseCaptureStatusLabel", true).Single().Text;
            Check(preview.Contains("XButton2") && preview.Contains("Ctrl"), "listener dispatch delivers the actual mouse candidate to the dialog UI");
            Check(status.Contains("XButton2") && status.Contains("已识别"), "listener dispatch identifies the received input separately from preset selection");
            Call(listener, "ProcessInput", Keys.XButton2, false, Keys.None, false);

            Call(dialog, "OnDeactivate", EventArgs.Empty);
            Check(!accepts(Keys.XButton1), "deactivated dialog refuses global mouse capture");
            Check(!(bool)Call(listener, "ProcessInput", Keys.XButton1, true, Keys.None, false)!,
                "deactivated listener input is not suppressed");
            Call(listener, "ProcessInput", Keys.XButton1, false, Keys.None, false);

            Call(dialog, "OnActivated", EventArgs.Empty);
            Check((bool)Call(listener, "ProcessInput", Keys.MButton, true, Keys.Shift, false)!,
                "reactivated dialog accepts input without reopening the capture window");
            Call(dialog, "OnDeactivate", EventArgs.Empty);
            Application.DoEvents();
            Check(dialog.Controls.Find("MouseHotkeyPreviewLabel", true).Single().Text == preview,
                "deactivation invalidates an already queued mouse candidate before it reaches the UI");
            Call(listener, "ProcessInput", Keys.MButton, false, Keys.None, false);

            Call(dialog, "OnActivated", EventArgs.Empty);
            Call(listener, "ProcessInput", Keys.MButton, true, Keys.Shift, false);
            Application.DoEvents();
            Check(dialog.Controls.Find("MouseHotkeyPreviewLabel", true).Single().Text.Contains("MButton"),
                "reactivated listener resumes candidate delivery after invalidating stale input");
            Call(listener, "ProcessInput", Keys.MButton, false, Keys.None, false);
            Check(dialog.DialogResult == DialogResult.None && Get(dialog, "CapturedHotkey") == null,
                "listener-delivered candidate still requires explicit confirmation");
            Click(dialog, "MouseHotkeyConfirmButton");
        });
        Check(dialog.DialogResult == DialogResult.OK && Parse((string)Get(dialog, "CapturedHotkey")!).Key == (Keys.Shift | Keys.MButton),
            "confirmation records the exact listener-delivered input");
        Check(MouseCaptureListener(dialog) == null, "listener dispatch fixture releases its dispatcher on modal close");
    }

    private static void ShowMouseCapture(Form owner, Form dialog, Action action)
    {
        Exception? error = null;
        bool actionScheduled = false;
        dialog.StartPosition = FormStartPosition.Manual;
        dialog.Location = new Point(-10000, -10000);
        dialog.Shown += (_, _) =>
        {
            if (actionScheduled) return;
            actionScheduled = true;
            dialog.BeginInvoke((Action)(() =>
            {
                try { action(); }
                catch (Exception exception) { error = exception; }
                finally
                {
                    // ShowDialog consumes a non-None result when control returns
                    // to its message loop; Close need not make Visible false here.
                    // Never turn a correctly accepted OK into test-cleanup Cancel.
                    Console.WriteLine($"MOUSE MODAL action completed: result={dialog.DialogResult}, visible={dialog.Visible}, captured={Get(dialog, "CapturedHotkey") ?? "null"}");
                    if (dialog.Visible && dialog.DialogResult == DialogResult.None)
                    {
                        dialog.DialogResult = DialogResult.Cancel;
                        dialog.Close();
                    }
                }
            }));
        };
        dialog.ShowDialog(owner);
        if (error != null) throw error;
    }

    [DllImport("user32.dll", EntryPoint = "IsWindowEnabled")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MouseUiIsWindowEnabled(IntPtr window);

    [DllImport("user32.dll", EntryPoint = "SetFocus")]
    private static extern IntPtr MouseUiSetFocus(IntPtr window);
}

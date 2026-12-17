using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EveOPreview.View
{
	/// <summary>Modeless: runtime switching stays enabled while the player tests in a game.</summary>
	internal sealed class HotkeyDiagnosticsForm : Form
	{
		private readonly TextBox _results;
		private readonly Label _status;
		private readonly Button _start;
		private readonly Timer _timer;
		private readonly bool _chinese;
		private readonly bool _enableNativeProbe;
		private MouseInputListener _probe;
		private bool _collecting;

		internal HotkeyDiagnosticsForm() : this(true) { }
		internal HotkeyDiagnosticsForm(bool enableNativeProbe)
		{
			this._enableNativeProbe = enableNativeProbe;
			this._chinese = LocalizationExtensions.GetString("Messages.Cancel", "Cancel") == "取消";
			this.Name = "HotkeyDiagnosticsForm";
			this.Text = Local("按键诊断", "Input diagnostics") + " — " + EveOPreview.Program.PreviewVersion;
			this.StartPosition = FormStartPosition.CenterParent;
			this.ClientSize = new Size(700, 460);
			this.MinimumSize = new Size(580, 360);
			this.AutoScaleMode = AutoScaleMode.Dpi;
			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
			layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			layout.Controls.Add(new Label { Name = "InputDiagnosticsHint", AutoSize = true, Dock = DockStyle.Fill,
				Text = Local("先应用快捷键，再开始检测。切回游戏，直接按侧键，不必点预览。\r\n仅显示侧键/中键和已绑定快捷键的处理阶段；不记录其他键盘输入、不保存文件。30 秒自动停止。",
					"Apply hotkeys first, then start. Return to the game and press the side button without clicking a preview.\r\nShows side/middle buttons and registered hotkey stages only. No other typing or file logging. Stops after 30 seconds.") }, 0, 0);
			this._status = new Label { Name = "InputDiagnosticsStatus", AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 8),
				Text = Local("未开始。检测不会暂停切屏，也不会更改鼠标配置。", "Not started. Testing does not suspend switching or change mouse settings.") };
			layout.Controls.Add(this._status, 0, 1);
			this._results = new TextBox { Name = "InputDiagnosticsResults", Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
				WordWrap = false, Dock = DockStyle.Fill, Font = new Font(FontFamily.GenericMonospace, 9) };
			layout.Controls.Add(this._results, 0, 2);
			var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0), WrapContents = true };
			this._start = new SettingsButton { Name = "InputDiagnosticsStart", AutoSize = true, Text = Local("开始 30 秒检测", "Start 30-second test") };
			this._start.Click += (_, _) => this.StartDiagnostic();
			var stop = new SettingsButton { Name = "InputDiagnosticsStop", AutoSize = true, Text = Local("停止", "Stop") };
			stop.Click += (_, _) => this.StopDiagnostic();
			var copy = new SettingsButton { Name = "InputDiagnosticsCopy", AutoSize = true, Text = Local("复制结果", "Copy results") };
			copy.Click += (_, _) =>
			{
				try { Clipboard.SetText(this.BuildReport()); }
				catch (ExternalException) { this._status.Text = Local("剪贴板暂时不可用，可截图结果。", "Clipboard unavailable; take a screenshot instead."); }
			};
			buttons.Controls.AddRange(new Control[] { this._start, stop, copy });
			layout.Controls.Add(buttons, 0, 3);
			this.Controls.Add(layout);
			this._timer = new Timer { Interval = 200 };
			this._timer.Tick += (_, _) => this.RefreshDiagnostic();
			SettingsStyle.StyleDialog(this);
			((SettingsButton)this._start).Primary = true;
		}

		private string Local(string chinese, string english) => this._chinese ? chinese : english;

		private void StartDiagnostic()
		{
			this.StopDiagnostic();
			HotkeyInputDiagnostics.Start(30000);
			this._collecting = true;
			this._start.Enabled = false;
			this._results.Clear();
			if (this._enableNativeProbe)
			{
				try
				{
					this._probe = new MouseInputListener(_ => false, _ => { }, true);
					if (!this._probe.Start(out int error))
					{
						this.StopDiagnostic();
						this._status.Text = Local($"无法启动鼠标检测（错误 {error}）。", $"Cannot start mouse test (error {error}).");
						return;
					}
				}
				catch (Exception exception) when (exception is System.ComponentModel.Win32Exception || exception is InvalidOperationException || exception is ExternalException)
				{
					this.StopDiagnostic();
					this._status.Text = Local("鼠标检测启动失败：", "Mouse test could not start: ") + exception.GetType().Name;
					return;
				}
			}
			this._timer.Start();
			this.RefreshDiagnostic();
		}

		private void RefreshDiagnostic()
		{
			this._results.Lines = HotkeyInputDiagnostics.Snapshot();
			if (!this._collecting) return;
			if (!HotkeyInputDiagnostics.IsActive) { this.StopDiagnostic(); return; }
			this._status.Text = Local($"检测中，还剩 {HotkeyInputDiagnostics.RemainingSeconds} 秒。现在可切回游戏测试。",
				$"Testing: {HotkeyInputDiagnostics.RemainingSeconds} seconds left. Return to the game now.");
		}

		private void StopDiagnostic()
		{
			bool wasCollecting = this._collecting;
			this._collecting = false;
			this._timer?.Stop();
			this._probe?.Dispose();
			this._probe = null;
			if (!wasCollecting) return;
			HotkeyInputDiagnostics.Stop();
			this._start.Enabled = true;
			this._results.Lines = HotkeyInputDiagnostics.Snapshot();
			this._status.Text = Local("检测已停止。可复制结果；有输入但没有激活成功，需要继续查切屏阶段。",
				"Test stopped. Copy the results. Input without activation confirmation needs further switching investigation.");
		}

		private string BuildReport() => this.Text + Environment.NewLine + this._status.Text + Environment.NewLine + this._results.Text;

		protected override void Dispose(bool disposing)
		{
			if (disposing) { this.StopDiagnostic(); this._timer?.Dispose(); }
			base.Dispose(disposing);
		}
	}
}

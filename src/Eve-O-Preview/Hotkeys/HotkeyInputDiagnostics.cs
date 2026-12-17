using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	/// <summary>Opt-in, memory-only stage trace. No keyboard hook, coordinates, text, or files.</summary>
	internal static class HotkeyInputDiagnostics
	{
		private static readonly object Gate = new object();
		private static readonly Queue<string> Entries = new Queue<string>();
		private static long _deadline;

		internal static bool IsActive => Environment.TickCount64 < Interlocked.Read(ref _deadline);
		internal static int RemainingSeconds => IsActive ? (int)Math.Max(0, (Interlocked.Read(ref _deadline) - Environment.TickCount64 + 999) / 1000) : 0;

		internal static void Start(int durationMilliseconds)
		{
			lock (Gate)
			{
				Entries.Clear();
				Interlocked.Exchange(ref _deadline, Environment.TickCount64 + Math.Clamp(durationMilliseconds, 1, 30000));
			}
		}

		internal static void Stop() => Interlocked.Exchange(ref _deadline, 0);

		internal static void Report(string stage, Keys gesture)
		{
			if (!IsActive) return;
			// Observers see only supported mouse buttons. Keyboard entries originate
			// exclusively from an already registered HotkeyHandler, never general typing.
			if (stage != "Hotkey dispatched" && !HotkeyGesture.IsMouseGesture(gesture)) return;
			if (!HotkeyGesture.IsValid(gesture) || gesture == Keys.None) return;
			Append(stage, HotkeyGesture.Format(gesture).Replace("Control", "Ctrl"));
		}

		internal static void ReportOutcome(string stage)
		{
			if (stage == "Activation confirmed" || stage == "Activation failed" || stage == "No available target"
				|| stage == "Action handled" || stage == "Action ignored") Append(stage, null);
		}

		internal static void ReportActivationFailure(string reason)
		{
			if (!IsActive) return;
			string stage = reason switch
			{
				"foreground-access-denied" or "input-attach-denied" or "own-process-input-not-attached" => "Foreground denied",
				"foreground-changed" => "Foreground changed",
				"activation-not-confirmed" or "activation-timeout" or "foreground-not-responding" => "Foreground timeout",
				"invalid-target" => "Target closed",
				"activation-worker-busy" => "Activation busy",
				_ => null
			};
			if (stage != null) Append(stage, null);
		}

		private static void Append(string stage, string gesture)
		{
			// A native hook must never wait behind UI snapshot/formatting work.
			if (!IsActive || !Monitor.TryEnter(Gate)) return;
			try
			{
				if (!IsActive) return;
				while (Entries.Count >= 64) Entries.Dequeue();
				string label = stage switch
				{
					"Probe mouse input" => "检测到原生鼠标键",
					"Mouse input" => "运行监听收到鼠标键",
					"Raw mouse input" => "后台兼容模式收到鼠标键",
					"Mouse accepted" => "鼠标组合已匹配",
					"Mouse queued" => "已投递到界面线程",
					"Mouse queue failed" => "投递到界面失败",
					"Hotkey dispatched" => "快捷键动作已收到",
					"Activation confirmed" => "目标窗口已激活",
					"Activation failed" => "窗口激活未成功",
					"Foreground denied" => "未获前台切换许可，可试用键盘快捷键",
					"Foreground changed" => "切换期间前台窗口发生了变化",
					"Foreground timeout" => "等待窗口响应或激活超时",
					"Target closed" => "目标窗口已失效",
					"Activation busy" => "上一次切换尚未结束",
					"No available target" => "没有可切换的在线窗口",
					"Action handled" => "快捷键动作处理完成",
					"Action ignored" => "快捷键动作未执行",
					_ => stage
				};
				Entries.Enqueue($"{DateTime.Now:HH:mm:ss.fff}  {label} [{stage}]" + (gesture == null ? string.Empty : $"  {gesture}"));
			}
			finally { Monitor.Exit(Gate); }
		}

		internal static string[] Snapshot()
		{
			lock (Gate) return Entries.ToArray();
		}
	}
}

using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	/// <summary>
	/// Optional alternative to the runtime mouse hook. The registry owns one
	/// receiver for the process; INPUTSINK does not consume the original click.
	/// </summary>
	internal sealed class RawMouseInput : IMouseHotkeySource
	{
		private const int WM_INPUT = 0x00FF;
		private const uint RID_INPUT = 0x10000003;
		private const uint RIDEV_INPUTSINK = 0x0100;
		private const uint RIDEV_REMOVE = 1;
		private const int SupportedFlags = 0x03F0;
		private static readonly uint HeaderSize = (uint)Marshal.SizeOf<InputHeader>();
		private static readonly uint PacketSize = (uint)Marshal.SizeOf<MousePacket>();
		private readonly MouseInputState _state = new MouseInputState();
		private readonly Func<Keys, bool> _accepts;
		private readonly Action<Keys> _pressed;
		private readonly Receiver _receiver;
		private bool _registered;
		private int _disposed;
		private long _generation;

		internal RawMouseInput(Func<Keys, bool> accepts, Action<Keys> pressed)
		{
			this._accepts = accepts ?? throw new ArgumentNullException(nameof(accepts));
			this._pressed = pressed ?? throw new ArgumentNullException(nameof(pressed));
			this._receiver = new Receiver(this);
			_ = this._receiver.Handle; // bind the message queue to the creating UI thread
		}

		public bool Start(out int error)
		{
			error = 0;
			if (Volatile.Read(ref this._disposed) != 0)
			{
				error = MouseInputNativeMethods.ERROR_INVALID_HANDLE;
				return false;
			}
			if (this._registered) return true;
			this._registered = RegisterMouse(RIDEV_INPUTSINK, this._receiver.Handle);
			if (!this._registered)
			{
				error = Marshal.GetLastWin32Error();
				if (error == 0) error = MouseInputNativeMethods.ERROR_GEN_FAILURE;
			}
			return this._registered;
		}

		private static bool RegisterMouse(uint flags, IntPtr target)
		{
			var mouse = new InputDevice { Page = 1, Usage = 2, Flags = flags, Target = target };
			return RegisterRawInputDevices(ref mouse, 1, (uint)Marshal.SizeOf<InputDevice>());
		}

		private void ReadMouse(IntPtr handle)
		{
			if (!this._registered || Volatile.Read(ref this._disposed) != 0) return;
			uint size = PacketSize;
			// Fixed-size RAWMOUSE only, without a heap allocation on every movement.
			if (GetRawInputData(handle, RID_INPUT, out MousePacket packet, ref size, HeaderSize) != PacketSize
				|| packet.Header.Type != 0 || packet.Header.Size != PacketSize
				|| (packet.Mouse.ButtonFlags & SupportedFlags) == 0) return;
			this.ProcessButtons(packet.Mouse.ButtonFlags, MouseInputNativeMethods.CurrentModifiers(),
				MouseInputNativeMethods.IsDown(Keys.LWin) || MouseInputNativeMethods.IsDown(Keys.RWin));
		}

		internal void ProcessButtons(ushort flags, Keys modifiers, bool windowsDown)
		{
			if (Volatile.Read(ref this._disposed) != 0) return;
			ProcessPair(Keys.MButton, 0x0010, 0x0020);
			ProcessPair(Keys.XButton1, 0x0040, 0x0080);
			ProcessPair(Keys.XButton2, 0x0100, 0x0200);

			void ProcessPair(Keys button, int down, int up)
			{
				if ((flags & down) != 0)
				{
					HotkeyInputDiagnostics.Report("Raw mouse input", button | modifiers);
					// Share hold/combination semantics, never the hook's suppression result.
					this._state.Process(button, true, modifiers, windowsDown, this._accepts, out Keys gesture);
					if (gesture != Keys.None) this.QueuePressed(gesture);
				}
				if ((flags & up) != 0)
					this._state.Process(button, false, modifiers, windowsDown, this._accepts, out _);
			}
		}

		private void QueuePressed(Keys gesture)
		{
			HotkeyInputDiagnostics.Report("Mouse accepted", gesture);
			long generation = Interlocked.Read(ref this._generation);
			try
			{
				this._receiver.BeginInvoke((MethodInvoker)(() =>
				{
					if (Volatile.Read(ref this._disposed) == 0 && Interlocked.Read(ref this._generation) == generation)
						this._pressed(gesture);
				}));
				HotkeyInputDiagnostics.Report("Mouse queued", gesture);
			}
			catch (InvalidOperationException) { HotkeyInputDiagnostics.Report("Mouse queue failed", gesture); }
		}

		public void InvalidatePending(Action publish = null)
		{
			Interlocked.Increment(ref this._generation);
			publish?.Invoke();
		}

		public void Dispose()
		{
			if (Interlocked.Exchange(ref this._disposed, 1) != 0) return;
			this.InvalidatePending();
			if (this._registered)
			{
				this._registered = false;
				RegisterMouse(RIDEV_REMOVE, IntPtr.Zero);
			}
			if (!this._receiver.InvokeRequired) this._receiver.Dispose();
			else
			{
				try { this._receiver.BeginInvoke((MethodInvoker)this._receiver.Dispose); }
				catch (InvalidOperationException) { /* The UI thread has already exited. */ }
			}
		}

		private sealed class Receiver : Control
		{
			private readonly RawMouseInput _owner;
			internal Receiver(RawMouseInput owner) => this._owner = owner;

			protected override void WndProc(ref Message message)
			{
				if (message.Msg == WM_INPUT) this._owner.ReadMouse(message.LParam);
				// Foreground WM_INPUT requires DefWindowProc cleanup.
				base.WndProc(ref message);
			}
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct InputDevice
		{
			internal ushort Page, Usage;
			internal uint Flags;
			internal IntPtr Target;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct InputHeader
		{
			internal uint Type, Size;
			internal IntPtr Device, WParam;
		}

		// RAWMOUSE has a DWORD-aligned union following usFlags, not a
		// tightly packed second WORD. Do not expose movement or wheel data.
		[StructLayout(LayoutKind.Explicit, Size = 24)]
		private struct MouseData
		{
			[FieldOffset(4)] internal ushort ButtonFlags;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct MousePacket
		{
			internal InputHeader Header;
			internal MouseData Mouse;
		}

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool RegisterRawInputDevices(ref InputDevice device, uint count, uint size);

		[DllImport("user32.dll")]
		private static extern uint GetRawInputData(IntPtr input, uint command, out MousePacket packet, ref uint size, uint headerSize);
	}
}

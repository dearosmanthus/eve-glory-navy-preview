using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EveOPreview.View
{
	internal static class SettingsStyle
	{
		internal static readonly Color Canvas = Color.FromArgb(247, 248, 251);
		internal static readonly Color Sidebar = Color.FromArgb(232, 236, 243);
		internal static readonly Color Ink = Color.FromArgb(32, 37, 48);
		internal static readonly Color Muted = Color.FromArgb(95, 104, 120);
		internal static readonly Color Rule = Color.FromArgb(223, 227, 234);
		internal static readonly Color Blue = Color.FromArgb(0, 106, 232);

		internal static void Round(Graphics g, RectangleF r, float radius, Color fill, Color? edge = null)
		{
			if (r.Width < 1 || r.Height < 1) return;
			float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
			using var path = new GraphicsPath();
			path.AddArc(r.Left, r.Top, d, d, 180, 90);
			path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
			path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
			path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
			path.CloseFigure();
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using var brush = new SolidBrush(fill);
			g.FillPath(brush, path);
			if (edge.HasValue)
			{
				using var pen = new Pen(edge.Value);
				g.DrawPath(pen, path);
			}
		}
		internal static void StyleDialog(Form form)
		{
			form.BackColor = Canvas;
			form.ForeColor = Ink;
			form.Font = new Font("Microsoft YaHei UI", 9.5f);
		}
	}

	// Keep native Button/CheckBox behaviour for keyboard navigation, accessibility
	// and the existing presenter events. Only the surface is drawn here.
	internal class SettingsButton : Button
	{
		protected bool Hovered;
		internal bool Primary { get; set; }
		internal SettingsButton()
		{
			FlatStyle = FlatStyle.Flat;
			FlatAppearance.BorderSize = 0;
			UseVisualStyleBackColor = false;
			DoubleBuffered = true;
			Padding = new Padding(5, 2, 5, 2);
		}
		protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hovered = true; Invalidate(); }
		protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hovered = false; Invalidate(); }
		protected override void OnPaint(PaintEventArgs e)
		{
			if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
			var g = e.Graphics;
			g.Clear(Parent.BackColor);
			bool primary = Primary && Enabled;
			bool hover = Enabled && Hovered;
			Color fill = primary ? (hover ? Color.FromArgb(0, 86, 196) : SettingsStyle.Blue)
				: hover ? Color.FromArgb(233, 241, 255) : Color.White;
			bool focus = Focused && ShowFocusCues;
			SettingsStyle.Round(g, new Rectangle(1, 1, Width - 3, Height - 3), DeviceDpi / 13f,
				fill, focus ? SettingsStyle.Blue : primary ? fill : Color.FromArgb(210, 215, 224));
			TextRenderer.DrawText(g, Text, Font, ClientRectangle,
				!Enabled ? Color.FromArgb(153, 159, 171) : primary ? Color.White : SettingsStyle.Ink,
				TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine |
				TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			if (focus) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -5, -5));
		}
	}

	internal sealed class SettingsSwitch : CheckBox
	{
		internal SettingsSwitch()
		{
			DoubleBuffered = true;
			Appearance = Appearance.Button;
			FlatStyle = FlatStyle.Flat;
			FlatAppearance.BorderSize = 0;
			TextAlign = ContentAlignment.MiddleLeft;
		}
		public override Size GetPreferredSize(Size proposedSize)
		{
			var label = TextRenderer.MeasureText(Text, Font);
			return new Size(label.Width + 58 * DeviceDpi / 96, Math.Max(label.Height + 8, 30 * DeviceDpi / 96));
		}
		protected override void OnPaint(PaintEventArgs e)
		{
			if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
			var g = e.Graphics;
			g.Clear(Parent.BackColor);
			int h = Math.Min(Height - 4, 20 * DeviceDpi / 96);
			int w = h * 7 / 4;
			if (h <= 0) return;
			var track = new Rectangle(Width - w - 4, (Height - h) / 2, w, h);
			SettingsStyle.Round(g, track, h / 2f, Enabled && Checked ? SettingsStyle.Blue : Color.FromArgb(195, 201, 211));
			g.FillEllipse(Brushes.White, Checked ? track.Right - h + 2 : track.Left + 2, track.Top + 2, h - 4, h - 4);
			TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Math.Max(0, track.Left - 8), Height),
				Enabled ? SettingsStyle.Ink : SettingsStyle.Muted,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -1, -1));
		}
	}

	internal sealed class SettingsNavButton : SettingsButton
	{
		internal bool Selected { get; set; }
		internal Color Tile { get; init; }
		internal string Glyph { get; init; }

		protected override void OnPaint(PaintEventArgs e)
		{
			if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
			Graphics g = e.Graphics;
			g.Clear(SettingsStyle.Sidebar);
			int unit = Math.Min(Height, 42 * DeviceDpi / 96);
			int side = unit * 3 / 5;
			var area = new Rectangle(1, 1, Width - 3, Height - 3);
			if (Selected || Hovered)
				SettingsStyle.Round(g, area, unit / 4f, Selected ? SettingsStyle.Blue : Color.FromArgb(216, 223, 234));
			var icon = new Rectangle(unit / 4, (Height - side) / 2, side, side);
			SettingsStyle.Round(g, icon, side / 4f, Tile);
			using var symbol = new Font("Segoe MDL2 Assets", Math.Max(9, side * .66f), GraphicsUnit.Pixel);
			const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
			TextRenderer.DrawText(g, Glyph, symbol, icon, Color.White, flags | TextFormatFlags.HorizontalCenter);
			int x = icon.Right + unit / 4;
			TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Width - x - 4, Height),
				Selected ? Color.White : SettingsStyle.Ink, flags | TextFormatFlags.EndEllipsis);
			if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(area, -4, -4));
		}
	}

	internal sealed class WindowDot : SettingsButton
	{
		internal Color Dot { get; init; }
		internal string Symbol { get; init; }
		protected override void OnPaint(PaintEventArgs e)
		{
			var g = e.Graphics;
			g.Clear(SettingsStyle.Sidebar);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			int d = Math.Min(Width, Height) * 2 / 3;
			var bounds = new Rectangle((Width - d) / 2, (Height - d) / 2, d, d);
			using var brush = new SolidBrush(Dot);
			g.FillEllipse(brush, bounds);
			if (Hovered || Focused || SystemInformation.HighContrast)
				TextRenderer.DrawText(g, Symbol, Font, bounds, Color.FromArgb(60, 37, 24),
					TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
		}
	}

	internal sealed class SettingsTabs : TabControl
	{
		// Keep the real TabPages, locale keys and Ctrl+Tab navigation; replace
		// only the tab strip with the sidebar.
		public override Rectangle DisplayRectangle => ClientRectangle;
		protected override void WndProc(ref Message m)
		{
			if (m.Msg == 0x1328 && !DesignMode) { m.Result = IntPtr.Zero; return; } // TCM_ADJUSTRECT
			base.WndProc(ref m);
		}
	}
}

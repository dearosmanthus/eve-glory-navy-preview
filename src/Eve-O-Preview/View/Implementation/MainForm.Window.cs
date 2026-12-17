using EveOPreview.Configuration.Implementation;
using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private TabControl _pages;
		private Label _sectionTitle;
		private Panel _sidebar, _navigation;
		private SettingsNavButton[] _links;
		private WindowDot[] _dots;
		private static bool Chinese => LocalizationExtensions.GetString("Messages.Cancel", "Cancel") == "取消";
		private int Px(int units) => (int)Math.Round(units * DeviceDpi / 96d);

		[DllImport("user32.dll")]
		private static extern bool ReleaseCapture();
		[DllImport("user32.dll")]
		private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wparam, IntPtr lparam);
		[DllImport("dwmapi.dll")]
		private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
			{
				int round = 2;
				DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
			}
		}

		private void ToggleWindowSize()
		{
			MaximizedBounds = Screen.FromControl(this).WorkingArea;
			WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
		}

		private void TitleDrag(object sender, MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left) return;
			if (e.Clicks == 2) { ToggleWindowSize(); return; }
			if (WindowState != FormWindowState.Normal) return;
			ReleaseCapture();
			SendMessage(Handle, 0x00A1, (IntPtr)2, IntPtr.Zero); // move this window by its title
		}

		private void InitializeSettingsWindow()
		{
			SuspendLayout();
			_pages = (TabControl)Controls.Find("ContentTabControl", false).Single();
			AutoScaleMode = AutoScaleMode.Dpi;
			AutoScaleDimensions = new SizeF(DeviceDpi, DeviceDpi);
			FormBorderStyle = FormBorderStyle.None;
			MaximizeBox = true;
			BackColor = Color.FromArgb(195, 202, 214);
			ForeColor = SettingsStyle.Ink;
			Font = new Font("Microsoft YaHei UI", 10f);
			Padding = new Padding(1);
			var area = Screen.FromControl(this).WorkingArea;
			ClientSize = new Size(Math.Min(Px(854), area.Width), Math.Min(Px(634), area.Height));
			StartPosition = FormStartPosition.CenterScreen;
			var body = new Panel { Dock = DockStyle.Fill, BackColor = SettingsStyle.Canvas };
			Controls.Add(body);
			body.Controls.Add(_pages);
			_sectionTitle = new Label { Name = "SectionTitle", Dock = DockStyle.Top, Height = Px(64),
				Padding = new Padding(Px(25), 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft,
				Font = new Font(Font.FontFamily, 15f, FontStyle.Bold) };
			_sectionTitle.MouseDown += TitleDrag;
			body.Controls.Add(_sectionTitle);
			_sidebar = new Panel { Name = "SettingsSidebar", Dock = DockStyle.Left, Width = Px(206), BackColor = SettingsStyle.Sidebar };
			Controls.Add(_sidebar);
			var brand = new Panel { Name = "GloryNavyHeader", Dock = DockStyle.Top, Height = Px(111) };
			brand.MouseDown += TitleDrag;
			_dots = new WindowDot[3];
			var colors = new[] { Color.FromArgb(255, 95, 87), Color.FromArgb(255, 189, 46), Color.FromArgb(39, 196, 65) };
			for (int i = 0; i < 3; ++i)
			{
				var dot = new WindowDot { Name = new[] { "WindowClose", "WindowMinimize", "WindowZoom" }[i],
					Dot = colors[i], Symbol = new[] { "×", "−", "+" }[i], Size = new Size(Px(21), Px(21)),
					Location = new Point(Px(14 + i * 23), Px(12)), Font = new Font("Segoe UI", 8f, FontStyle.Bold) };
				brand.Controls.Add(dot);
				_dots[i] = dot;
			}
			_dots[0].Click += (_, _) => Close();
			_dots[1].Click += (_, _) => Minimize();
			_dots[2].Click += (_, _) => ToggleWindowSize();
			var badge = new PictureBox { Image = _gloryNavyLogo, SizeMode = PictureBoxSizeMode.Zoom,
				Location = new Point(Px(18), Px(51)), Size = new Size(Px(40), Px(40)) };
			badge.Paint += (_, e) =>
			{
				using var outline = new System.Drawing.Drawing2D.GraphicsPath();
				outline.AddRectangle(Rectangle.Inflate(badge.ClientRectangle, 2, 2));
				var r = new Rectangle(0, 0, badge.Width - 1, badge.Height - 1);
				int d = badge.Width / 2;
				outline.StartFigure();
				outline.AddArc(0, 0, d, d, 180, 90);
				outline.AddArc(r.Right - d, 0, d, d, 270, 90);
				outline.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
				outline.AddArc(0, r.Bottom - d, d, d, 90, 90);
				outline.CloseFigure();
				using var brush = new SolidBrush(SettingsStyle.Sidebar);
				e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
				e.Graphics.FillPath(brush, outline);
			};
			brand.Controls.Add(badge);
			brand.Controls.Add(new Label { Text = "EVE-O Preview", AutoSize = true, Font = new Font("Segoe UI", 11, FontStyle.Bold),
				Location = new Point(Px(64), Px(47)) });
			brand.Controls.Add(new Label { Text = "荣耀海军定制版", ForeColor = SettingsStyle.Muted,
				Font = new Font(Font.FontFamily, 9), AutoSize = true, Location = new Point(Px(65), Px(72)) });
			foreach (Control c in brand.Controls) if (c is not Button) c.MouseDown += TitleDrag;
			_navigation = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
			_sidebar.Controls.Add(_navigation);
			_sidebar.Controls.Add(brand);
			var version = new Label { Name = "PreviewVersion", Text = "Glory Navy    ·    " + Program.PreviewVersion,
				Dock = DockStyle.Bottom, Height = Px(42), TextAlign = ContentAlignment.MiddleCenter,
				ForeColor = SettingsStyle.Muted, Font = new Font("Segoe UI", 9) };
			_sidebar.Controls.Add(version);
			_links = new SettingsNavButton[_pages.TabCount];
			var icons = new[] { "\uE713", "\uE765", "\uE740", "\uE71E", "\uE790", "\uE902", "\uE77B", "\uE8B7", "\uE774", "\uE946" };
			var tiles = new[] { 0x778291, 0xEF9421, 0x327BE5, 0x29A497, 0x9061D7, 0x5066D8, 0x258EDD, 0xEAA31B, 0x16A7C4, 0x828B9B };
			for (int i = 0; i < _pages.TabCount; ++i)
			{
				TabPage page = _pages.TabPages[i];
				page.UseVisualStyleBackColor = false;
				page.BackColor = SettingsStyle.Canvas;
				page.Padding = new Padding(Px(22), 0, Px(22), Px(20));
				foreach (var panel in page.Controls.OfType<Panel>())
				{
					panel.BorderStyle = BorderStyle.None;
					panel.BackColor = SettingsStyle.Canvas;
				}
				var nav = new SettingsNavButton { Name = "Nav" + page.Name, Glyph = icons[i],
					Tile = Color.FromArgb(tiles[i] | unchecked((int)0xFF000000)), TabIndex = i,
					Location = new Point(Px(10), Px(i * 41 + (i >= 5 ? 12 : 0) + (i >= 8 ? 12 : 0))),
					Size = new Size(Px(186), Px(39)) };
				nav.Click += (_, _) => _pages.SelectedTab = page;
				_navigation.Controls.Add(nav);
				_links[i] = nav;
			}
			_pages.SelectedIndexChanged += (_, _) => RefreshNavigation(false);
			_navigation.ClientSizeChanged += (_, _) => ResizeNavigation();
			bool? lastCompact = null;
			void UpdateLayoutSize()
			{
				if (WindowState == FormWindowState.Minimized) return;
				bool compact = ClientSize.Width < Px(700);
				if (lastCompact == compact) return;
				lastCompact = compact;
				_sidebar.Width = compact ? Px(142) : Px(206);
				brand.Height = compact ? Px(44) : Px(111);
				version.Visible = !compact;
				_sectionTitle.Height = compact ? Px(43) : Px(64);
				foreach (TabPage page in _pages.TabPages)
					page.Padding = compact ? new Padding(5) : new Padding(Px(22), 0, Px(22), Px(20));
			}
			SizeChanged += (_, _) => UpdateLayoutSize();
			UpdateLayoutSize();
			BuildSettingsPages();
			RefreshNavigation();
			ResumeLayout(true);
			ResizeNavigation();
		}

		private void ResizeNavigation()
		{
			if (_links == null || _navigation.ClientSize.Width <= 0) return;
			foreach (var nav in _links) nav.Width = Math.Max(1, _navigation.ClientSize.Width - nav.Left * 2);
		}

		private void RefreshNavigation(bool refreshOptions = true)
		{
			if (_links == null) return;
			_sectionTitle.Text = _pages.SelectedTab?.Text;
			for (int i = 0; i < _links.Length; ++i)
			{
				_links[i].Text = _pages.TabPages[i].Text;
				_links[i].Selected = i == _pages.SelectedIndex;
				_links[i].Invalidate();
			}
			if (!refreshOptions) return;
			var commands = Chinese ? new[] { "关闭", "最小化", "放大或还原" } : new[] { "Close", "Minimize", "Zoom or restore" };
			for (int i = 0; i < _dots.Length; ++i) _dots[i].AccessibleName = commands[i];
			// Reformat the selected entries when the language changes, without
			// committing a new choice to the presenter.
			bool suppressed = _suppressEvents;
			_suppressEvents = true;
			try
			{
				AnimationStyleCombo.Format -= FormatWindowOption;
				AnimationStyleCombo.Format += FormatWindowOption;
				CaptionOnClientsStyleCombo.Format -= FormatWindowOption;
				CaptionOnClientsStyleCombo.Format += FormatWindowOption;
			}
			finally { _suppressEvents = suppressed; }
		}
	}
}

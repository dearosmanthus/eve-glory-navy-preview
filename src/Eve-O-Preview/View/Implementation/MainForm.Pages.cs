using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// Reuse the original controls, controls' names and presenter events.
		// Each group lays out by content so locale changes do not overlap rows.
		private sealed class SettingsGroup : TableLayoutPanel
		{
			public SettingsGroup()
			{
				DoubleBuffered = true;
				Dock = DockStyle.Top;
				BackColor = Color.White;
				ColumnCount = 1;
				ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
				AutoSize = true;
				AutoSizeMode = AutoSizeMode.GrowAndShrink;
				Padding = new Padding(16, 6, 16, 6);
				Margin = new Padding(0, 0, 0, 14);
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				base.OnPaint(e);
				if (Parent == null) return;
				e.Graphics.Clear(Parent.BackColor);
				SettingsStyle.Round(e.Graphics, new Rectangle(1, 1, Width - 3, Height - 3), DeviceDpi / 8f,
					Color.White, SettingsStyle.Rule);
				using var line = new Pen(Color.FromArgb(233, 236, 240));
				int top = Padding.Top;
				foreach (int height in GetRowHeights())
				{
					if (top != Padding.Top) e.Graphics.DrawLine(line, Padding.Left, top, Width - Padding.Right, top);
					top += height;
				}
			}
		}

		private static TableLayoutPanel SettingsStack(Control host)
		{
			if (host is ScrollableControl scroll) scroll.AutoScroll = true;
			host.BackColor = SettingsStyle.Canvas;
			var layout = HotkeyVerticalLayout();
			layout.Padding = Padding.Empty;
			host.Controls.Add(layout);
			return layout;
		}

		private void Group(TableLayoutPanel stack, params Control[] items)
		{
			var group = new SettingsGroup();
			bool includesFlow = items.Any(item => item is FlowLayoutPanel);
			if (includesFlow) group.AutoSize = false;
			foreach (Control item in items)
			{
				item.Margin = new Padding(0, Px(6), 0, Px(6));
				item.Dock = DockStyle.Fill;
				if (item is FlowLayoutPanel flow)
				{
					flow.Size = Size.Empty;
					flow.Dock = DockStyle.Top;
				}
				if (item is Label label)
				{
					label.Padding = Padding.Empty;
					label.AutoSize = true;
				}
				if (item is SettingsSwitch toggle)
				{
					toggle.AutoSize = false;
					toggle.Height = Px(32);
				}
				AddHotkeyLayoutRow(group, item);
			}
			if (includesFlow)
			{
				// A wrapping FlowLayoutPanel measured before the group has its
				// column width otherwise reserves space for one button per line.
				group.Layout += (_, _) =>
				{
					if (group.Width <= group.Padding.Horizontal) return;
					int height = group.Padding.Vertical;
					foreach (var item in items)
					{
						int width = Math.Max(1, group.ClientSize.Width - group.Padding.Horizontal - item.Margin.Horizontal);
						height += item.GetPreferredSize(new Size(width, 0)).Height + item.Margin.Vertical;
					}
					if (group.Height != height) group.Height = height;
				};
			}
			AddHotkeyLayoutRow(stack, group);
		}

		private Control Pair(Control caption, params Control[] inputs)
		{
			var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, MinimumSize = new Size(0, Px(33)) };
			row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			caption.Dock = DockStyle.Fill;
			caption.Margin = Padding.Empty;
			if (caption is Label label) { label.AutoSize = true; label.TextAlign = ContentAlignment.MiddleLeft; }
			row.Controls.Add(caption, 0, 0);
			var flow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
			foreach (Control input in inputs)
			{
				input.Margin = new Padding(Px(7), 2, 3, 2);
				input.Anchor = AnchorStyles.None;
				if (input is NumericUpDown number) { number.Width = Px(90); number.TextAlign = HorizontalAlignment.Center; }
				if (input is ComboBox) input.Width = Px(194);
				if (input is Button button) { button.AutoSize = true; button.MinimumSize = new Size(Px(74), Px(30)); }
				if (input is Panel palette && !palette.HasChildren) { palette.Size = new Size(Px(48), Px(23)); palette.Cursor = Cursors.Hand; }
				flow.Controls.Add(input);
			}
			row.Controls.Add(flow, 1, 0);
			return row;
		}

		private void BuildSettingsPages()
		{
			Control Find(string name) => _pages.Controls.Find(name, true).Single();
			var general = SettingsStack(Find("GeneralSettingsPanel"));
			Group(general, MinimizeToTrayCheckBox, ShowThumbnailsAlwaysOnTopCheckBox,
				HideThumbnailsOnLostFocusCheckBox, HideActiveClientThumbnailCheckBox);
			Group(general, MinimizeInactiveClientsCheckBox, EnableClientLayoutTrackingCheckBox,
				EnablePerClientThumbnailsLayoutsCheckBox);
			Group(general, Pair(Find("animationStyleLabel"), AnimationStyleCombo), Pair(Find("captionBarStyleLabel"), CaptionOnClientsStyleCombo));

			var sizing = SettingsStack(Find("ThumbnailSettingsPanel"));
			var percent = new Label { Text = ThumbnailOpacityTrackBar.Value + "%", AutoSize = true };
			ThumbnailOpacityTrackBar.ValueChanged += (_, _) => percent.Text = ThumbnailOpacityTrackBar.Value + "%";
			ThumbnailOpacityTrackBar.TickStyle = TickStyle.None;
			ThumbnailOpacityTrackBar.Size = new Size(Px(190), Px(26));
			Group(sizing, Pair(Find("OpacityLabel"), ThumbnailOpacityTrackBar, percent),
				Pair(Find("WidthLabel"), ThumbnailsWidthNumericEdit), Pair(Find("HeigthLabel"), ThumbnailsHeightNumericEdit),
				Pair(Find("ThumbnailPresetLabel"), ThumbnailPresetTinyButton, ThumbnailPresetCompactButton, ThumbnailPresetStandardButton));
			Group(sizing, LockThumbnailLocationCheckbox, ThumbnailSnapToGridCheckBox,
				Pair(SnapXLabel, ThumbnailSnapToGridSizeXNumericEdit, SnapYLabel, ThumbnailSnapToGridSizeYNumericEdit));
			Group(sizing, PreventPreviewsCheckBox, Pair(DoNotDisplayPreviewColour, PreventPreviewColorButton));

			void AnchorPicker(Panel picker, System.Collections.Generic.Dictionary<ViewZoomAnchor, RadioButton> anchors)
			{
				picker.Size = new Size(Px(95), Px(85));
				picker.BorderStyle = BorderStyle.None;
				int index = 0;
				foreach (var entry in anchors)
				{
					entry.Value.Location = new Point(Px(8 + index % 3 * 32), Px(7 + index / 3 * 28));
					entry.Value.AccessibleName = entry.Key.ToString();
					index++;
				}
			}
			AnchorPicker(ZoomAnchorPanel, _zoomAnchorMap);
			AnchorPicker(panel1, _overlayLabelMap);
			AnchorPicker(panel2, _cycleGroupIndicatorMap);
			var zoom = SettingsStack(Find("ZoomSettingsPanel"));
			Group(zoom, EnableThumbnailZoomCheckBox, Pair(Find("ZoomFactorLabel"), ThumbnailZoomFactorNumericEdit),
				Pair(Find("ZoomAnchorLabel"), ZoomAnchorPanel));

			var overlay = SettingsStack(Find("OverlaySettingsPanel"));
			Group(overlay, ShowThumbnailFramesCheckBox, EnableActiveClientHighlightCheckBox, Pair(HighlightColorLabel, ActiveClientHighlightColorButton));
			Group(overlay, ShowThumbnailOverlaysCheckBox, Pair(LabelOverlayLabelFont, btnLabelFont),
				Pair(OverlayLabelColourLabel, OverlayLabelColorButton), Pair(OverlayPositionLabel, panel1),
				Pair(CycleGroupIndicatorPositionLabel, panel2));

			var profiles = SettingsStack(Find("ProfilesPanel"));
			((SettingsButton)Find("ProfileSaveButton")).Primary = true;
			Group(profiles, Find("ProfileListLabel"), Pair(ProfilesComboBox, Find("ProfileLoadButton")));
			Group(profiles, Find("ProfileSaveAsLabel"), Pair(ProfileNameTextBox, Find("ProfileSaveButton")));
			AddHotkeyLayoutRow(profiles, Find("ProfileHintLabel"));
			AddHotkeyLayoutRow(profiles, ProfileStatusLabel);
			Group(SettingsStack(LanguageTabPage), Pair(LanguageLabel, LanguageCombo));

			var about = SettingsStack(Find("AboutPanel"));
			var logo = Find("GloryNavyLogoPictureBox");
			logo.Dock = DockStyle.None;
			logo.Anchor = AnchorStyles.None;
			var identity = HotkeyVerticalLayout();
			identity.Padding = Padding.Empty;
			AddHotkeyLayoutRow(identity, Find("NameLabel"));
			AddHotkeyLayoutRow(identity, Find("GloryNavyCorporationLabel"));
			AddHotkeyLayoutRow(identity, VersionLabel);
			Group(about, Pair(identity, logo), Find("DescriptionLabel"));
			Group(about, Find("CreditMaintLabel"), Find("DocumentationLinkLabel"), DocumentationLink);
			_dynamicCycleGroupsPanel.BackColor = Color.White;
		}

		private void FormatWindowOption(object sender, ListControlConvertEventArgs e)
		{
			e.Value = e.ListItem?.ToString() switch
			{
				"OriginalAnimation" => Chinese ? "系统默认" : "System default",
				"NoAnimation" => Chinese ? "无动画" : "No animation",
				"DoNothing" => Chinese ? "保持原样" : "Keep current",
				"ForceCaptionBar" => Chinese ? "显示标题栏" : "Show title bar",
				"ForceNoCaptionBar" => Chinese ? "隐藏标题栏" : "Hide title bar",
				_ => e.Value
			};
		}
	}
}

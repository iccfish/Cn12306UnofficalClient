using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

using TobaNext.Core;
using TobaNext.UI.Controls;

namespace TobaNext.UI.Pages
{
	/// <summary>
	/// 设置页
	/// </summary>
	class SettingsPage : PageBase
	{
		class Row
		{
			public Label Title;
			public Label Desc;
			public Control Control;
			public float Height = 56f;
		}

		class Section
		{
			public RoundedPanel Panel;
			public Label Title;
			public List<Row> Rows = new List<Row>();
			public string Kind;
		}

		readonly List<Section> _sections = new List<Section>();

		// 查询
		readonly ToggleSwitch _autoSwitch, _studentSwitch, _darkSwitch, _topSwitch;
		readonly GlyphButton _minusBtn, _plusBtn;
		readonly ModernButton _refreshApiBtn, _logoutBtn, _openDirBtn, _clearBtn, _aboutBtn;
		readonly Label _intervalLabel, _apiLabel, _loginLabel, _versionLabel;

		public SettingsPage()
		{
			PageTitle = "设置";
			PageSubtitle = "查询、外观与本地数据";

			var s = AppSession.Current.Settings;
			var t = Theme.Current;

			// ---------------- 查询设置 ----------------
			_autoSwitch = new ToggleSwitch { Checked = s.AutoRefresh };
			_autoSwitch.CheckedChanged += (o, e) =>
			{
				s.AutoRefresh = _autoSwitch.Checked;
				s.Save();
			};

			_minusBtn = new GlyphButton { Glyph = "\uE738", GlyphPx = 11f, Radius = 8f };
			_plusBtn = new GlyphButton { Glyph = "\uE710", GlyphPx = 11f, Radius = 8f };
			_intervalLabel = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = Ui.FontDevice(13f, FontStyle.Bold) };
			_minusBtn.Click += (o, e) => ChangeInterval(-1);
			_plusBtn.Click += (o, e) => ChangeInterval(1);

			_studentSwitch = new ToggleSwitch { Checked = s.StudentDefault };
			_studentSwitch.CheckedChanged += (o, e) =>
			{
				s.StudentDefault = _studentSwitch.Checked;
				s.Save();
			};

			// ---------------- 外观 ----------------
			_darkSwitch = new ToggleSwitch { Checked = Theme.Current.IsDark };
			_darkSwitch.CheckedChanged += (o, e) =>
			{
				Theme.Set(_darkSwitch.Checked);
				var st = AppSession.Current.Settings;
				st.DarkMode = _darkSwitch.Checked;
				st.Save();
				Host?.ApplyTheme();
			};

			_topSwitch = new ToggleSwitch { Checked = s.TopMost };
			_topSwitch.CheckedChanged += (o, e) =>
			{
				s.TopMost = _topSwitch.Checked;
				s.Save();
				var host = Host;
				if (host != null) host.TopMost = _topSwitch.Checked;
			};

			// ---------------- 数据与会话 ----------------
			_apiLabel = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Font = Ui.FontDevice(11.5f) };
			_refreshApiBtn = new ModernButton { Text = "刷新", Kind = ButtonKind.Secondary, FontPx = 12.5f, Bold = false, Radius = 8f, Tag = new SizeF(72f, 32f) };
			_refreshApiBtn.Click += async (o, e) => await RefreshApiAsync();

			_loginLabel = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Font = Ui.FontDevice(11.5f) };
			_logoutBtn = new ModernButton { Text = "退出登录", Kind = ButtonKind.Danger, FontPx = 12.5f, Bold = false, Radius = 8f, Tag = new SizeF(90f, 32f) };
			_logoutBtn.Click += async (o, e) => await LogoutAsync();

			_openDirBtn = new ModernButton { Text = "打开目录", Kind = ButtonKind.Secondary, FontPx = 12.5f, Bold = false, Radius = 8f, Tag = new SizeF(90f, 32f) };
			_openDirBtn.Click += (o, e) =>
			{
				try { Process.Start("explorer.exe", "\"" + AppPaths.DataDir + "\""); }
				catch (Exception ex) { Host?.ShowToast("无法打开目录：" + ex.Message, true); }
			};

			_clearBtn = new ModernButton { Text = "清除缓存", Kind = ButtonKind.Secondary, FontPx = 12.5f, Bold = false, Radius = 8f, Tag = new SizeF(90f, 32f) };
			_clearBtn.Click += (o, e) =>
			{
				try
				{
					if (File.Exists(AppPaths.StationsFile)) File.Delete(AppPaths.StationsFile);
					Host?.ShowToast("本地缓存已清除，下次启动将重新获取车站数据");
				}
				catch (Exception ex)
				{
					Host?.ShowToast("清除失败：" + ex.Message, true);
				}
			};

			// ---------------- 关于 ----------------
			_versionLabel = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleRight, Font = Ui.FontDevice(12.5f, FontStyle.Bold, Ui.FontLatin) };
			_aboutBtn = new ModernButton { Text = "查看", Kind = ButtonKind.Ghost, FontPx = 12.5f, Bold = false, Radius = 8f, Tag = new SizeF(72f, 32f) };
			_aboutBtn.Click += (o, e) => Host?.NavigateToAbout();

			BuildLayout();
			UpdateDynamicTexts();

			AppSession.Current.LoginStateChanged += OnSessionChanged;
			AppSession.Current.PassengersChanged += OnSessionChanged;
		}

		void BuildLayout()
		{
			AddSection("查询设置", "query", new[]
			{
				MakeRow("自动刷新", "进入查询页后，按设定间隔自动刷新余票", _autoSwitch),
				MakeRow("刷新间隔", "每次查询之间的等待时间", MakeIntervalControl()),
				MakeRow("学生票默认", "查询时默认按学生票（0X00）查询", _studentSwitch),
			});
			AddSection("外观", "look", new[]
			{
				MakeRow("深色模式", "在浅色与深色界面之间切换", _darkSwitch),
				MakeRow("窗口置顶", "让订票助手始终显示在其他窗口之上", _topSwitch),
			});
			AddSection("数据与会话", "data", new[]
			{
				MakeRow("查询接口", _apiLabel, _refreshApiBtn),
				MakeRow("登录状态", _loginLabel, _logoutBtn),
				MakeRow("本地数据", "设置、日志、会话与车站缓存所在目录", _openDirBtn),
				MakeRow("本地缓存", "清除车站缓存文件，下次启动重新下载", _clearBtn),
			});
			AddSection("关于", "about", new[]
			{
				MakeRow("版本", "", _versionLabel),
				MakeRow("开源与致谢", "原版作者：木鱼 · GPL-3.0", _aboutBtn),
			});
		}

		Control MakeIntervalControl()
		{
			var panel = new Panel { BackColor = Theme.Current.CardBg, Size = new Size(Ui.Px(130), Ui.Px(36)) };
			panel.Controls.Add(_minusBtn);
			panel.Controls.Add(_intervalLabel);
			panel.Controls.Add(_plusBtn);
			_minusBtn.Bounds = Ui.R(0, 2, 34, 32);
			_intervalLabel.Bounds = Ui.R(34, 2, 58, 32);
			_plusBtn.Bounds = Ui.R(92, 2, 34, 32);
			_intervalLabel.BackColor = Theme.Current.CardBg;
			_intervalLabel.ForeColor = Theme.Current.Text;
			_minusBtn.BackColor = Theme.Current.CardBg;
			_plusBtn.BackColor = Theme.Current.CardBg;
			return panel;
		}

		void AddSection(string title, string kind, Row[] rows)
		{
			var t = Theme.Current;
			var sec = new Section { Kind = kind };
			sec.Panel = new RoundedPanel { Radius = 16f, BackColor = t.WindowBg };
			sec.Title = new Label
			{
				Text = title,
				AutoSize = false,
				BackColor = t.CardBg,
				ForeColor = t.Text,
				Font = Ui.FontDevice(14.5f, FontStyle.Bold),
				TextAlign = ContentAlignment.MiddleLeft,
			};
			sec.Panel.Controls.Add(sec.Title);
			foreach (var r in rows)
			{
				r.Title.BackColor = t.CardBg;
				r.Title.ForeColor = t.Text;
				r.Desc.BackColor = t.CardBg;
				r.Desc.ForeColor = t.Muted;
				r.Control.BackColor = t.CardBg;
				sec.Panel.Controls.Add(r.Title);
				sec.Panel.Controls.Add(r.Desc);
				sec.Panel.Controls.Add(r.Control);
				sec.Rows.Add(r);
			}
			_sections.Add(sec);
			Controls.Add(sec.Panel);
		}

		Row MakeRow(string title, string desc, Control control)
		{
			if (control is ToggleSwitch && control.Tag == null)
				control.Tag = new SizeF(42f, 24f);
			if (control.Tag == null)
				control.Tag = new SizeF(88f, 32f);
			return new Row
			{
				Title = new Label { Text = title, AutoSize = false, Font = Ui.FontDevice(13f), TextAlign = ContentAlignment.MiddleLeft },
				Desc = new Label { Text = desc ?? "", AutoSize = false, Font = Ui.FontDevice(11.5f), TextAlign = ContentAlignment.MiddleLeft },
				Control = control,
			};
		}

		Row MakeRow(string title, Label descLabel, Control control)
		{
			var r = MakeRow(title, "", control);
			r.Desc = descLabel;
			return r;
		}

		void UpdateDynamicTexts()
		{
			var s = AppSession.Current.Settings;
			_intervalLabel.Text = s.QueryIntervalSeconds + " 秒";
			_versionLabel.Text = "v" + Program.AppVersion;
			UpdateStatusTexts();
		}

		void UpdateStatusTexts()
		{
			var session = AppSession.Current;
			var api = session.Tickets.LastQueryUrl;
			_apiLabel.Text = string.IsNullOrEmpty(api) ? "尚未初始化（首次查询时自动获取）" : "/otn/" + (api.Contains("/otn/") ? api.Substring(api.IndexOf("/otn/") + 5).Split('?')[0] : api);
			_apiLabel.ForeColor = Theme.Current.Muted;

			_loginLabel.Text = session.IsLoggedIn
				? "已登录：" + (session.User.DisplayName ?? session.User.UserName) + "（" + session.Passengers.Count + " 位联系人）"
				: "未登录";
			_loginLabel.ForeColor = session.IsLoggedIn ? Theme.Current.Success : Theme.Current.Muted;
			_logoutBtn.Visible = session.IsLoggedIn;
		}

		void ChangeInterval(int delta)
		{
			var s = AppSession.Current.Settings;
			s.QueryIntervalSeconds = Math.Max(1, Math.Min(30, s.QueryIntervalSeconds + delta));
			s.Save();
			_intervalLabel.Text = s.QueryIntervalSeconds + " 秒";
		}

		async Task RefreshApiAsync()
		{
			_refreshApiBtn.SetState("刷新中…", true, null);
			await AppSession.Current.Tickets.InitAsync(true);
			if (IsDisposed) return;
			_refreshApiBtn.SetState("刷新", false, null);
			UpdateStatusTexts();
			Host?.ShowToast("查询接口已刷新");
		}

		async Task LogoutAsync()
		{
			await AppSession.Current.LogoutAsync();
			if (IsDisposed) return;
			UpdateStatusTexts();
			Host?.ShowToast("已退出登录");
		}

		void OnSessionChanged()
		{
			if (IsDisposed) return;
			BeginInvoke(new Action(() =>
			{
				UpdateStatusTexts();
				if (IsHandleCreated) UpdateStatusTexts();
			}));
		}

		public override void OnActivated()
		{
			UpdateStatusTexts();
			_darkSwitch.Checked = Theme.Current.IsDark;
			_autoSwitch.Checked = AppSession.Current.Settings.AutoRefresh;
			_studentSwitch.Checked = AppSession.Current.Settings.StudentDefault;
			_topSwitch.Checked = AppSession.Current.Settings.TopMost;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				AppSession.Current.LoginStateChanged -= OnSessionChanged;
				AppSession.Current.PassengersChanged -= OnSessionChanged;
			}
			base.Dispose(disposing);
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			LayoutChildren();
		}

		void LayoutChildren()
		{
			var W = LW;
			var H = LH;
			if (W < 100) return;

			var colW = (W - 16f) / 2f;
			var leftY = 0f;
			var rightY = 0f;
			foreach (var sec in _sections)
			{
				var rowH = 54f;
				var h = 14f + 34f + sec.Rows.Count * rowH + 10f;
				var left = sec.Kind == "query" || sec.Kind == "look";
				var x = left ? 0 : colW + 16f;
				var y = left ? leftY : rightY;
				if (left) leftY += h + 16f; else rightY += h + 16f;

				sec.Panel.Bounds = Ui.R(x, y, colW, h);
				var pw = colW;
				sec.Title.Bounds = Ui.R(20, 12, pw - 40, 34);

				var ry = 14f + 34f;
				foreach (var row in sec.Rows)
				{
					row.Title.Bounds = Ui.R(20, ry, pw - 150, 22);
					row.Desc.Bounds = Ui.R(20, ry + 22, pw - 150, 20);
					var size = row.Control.Tag is SizeF ? (SizeF)row.Control.Tag : new SizeF(88f, 32f);
					var ctrlW = size.Width;
					var ctrlH = size.Height;
					var cx = pw - 20f - ctrlW;
					var cy = ry + (rowH - 8f - ctrlH) / 2f;
					if (row.Control is Label)
					{
						row.Control.Bounds = Ui.R(pw - 20 - Math.Max(ctrlW, 110), ry + 9, Math.Max(ctrlW, 110), 30);
					}
					else
					{
						row.Control.Bounds = Ui.R(cx, cy, ctrlW, ctrlH);
					}
					ry += rowH;
				}
			}
		}

		public override void ApplyTheme()
		{
			var t = Theme.Current;
			foreach (var sec in _sections)
			{
				sec.Panel.BackColor = t.WindowBg;
				sec.Panel.FillColor = Color.Empty;
				sec.Panel.BorderColor = Color.Empty;
				sec.Title.BackColor = t.CardBg;
				sec.Title.ForeColor = t.Text;
				foreach (var row in sec.Rows)
				{
					row.Title.BackColor = t.CardBg;
					row.Title.ForeColor = t.Text;
					row.Desc.BackColor = t.CardBg;
					row.Desc.ForeColor = t.Muted;
					if (row.Control is Panel)
					{
						row.Control.BackColor = t.CardBg;
						foreach (Control c in row.Control.Controls)
							c.BackColor = t.CardBg;
					}
					else if (!(row.Control is Label))
						row.Control.BackColor = t.CardBg;
				}
			}
			_intervalLabel.ForeColor = t.Text;
			_apiLabel.BackColor = t.CardBg;
			_loginLabel.BackColor = t.CardBg;
			_versionLabel.BackColor = t.CardBg;
			_versionLabel.ForeColor = t.Text;
			UpdateStatusTexts();
			base.ApplyTheme();
		}
	}
}

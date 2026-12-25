using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

using TobaNext.Core;
using TobaNext.UI.Controls;
using TobaNext.UI.Dialogs;
using TobaNext.UI.Pages;

namespace TobaNext.UI
{
	/// <summary>标题栏主题切换按钮（自绘太阳 / 月亮）</summary>
	class ThemeToggleButton : LogicalControl
	{
		bool _hover, _pressed;

		public ThemeToggleButton()
		{
			Cursor = Cursors.Hand;
		}

		protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
		protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
		protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			if (_hover || _pressed)
				Gfx.FillRound(g, _pressed ? t.GhostHover : t.GhostHover, new RectangleF(0, 0, w, h), 8f);
			var fg = _hover ? t.Text : t.SubText;
			var cx = w / 2f;
			var cy = h / 2f;

			if (t.IsDark)
			{
				// 深色模式：显示太阳（点击切换到浅色）
				using (var brush = new SolidBrush(Theme.Hex("#FBBF24")))
					g.FillEllipse(brush, cx - 4.5f, cy - 4.5f, 9, 9);
				using (var pen = new Pen(Theme.Hex("#FBBF24"), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
				{
					for (var i = 0; i < 8; i++)
					{
						var a = (float)(i * Math.PI / 4);
						g.DrawLine(pen, cx + (float)Math.Cos(a) * 7.2f, cy + (float)Math.Sin(a) * 7.2f, cx + (float)Math.Cos(a) * 9.6f, cy + (float)Math.Sin(a) * 9.6f);
					}
				}
			}
			else
			{
				// 浅色模式：显示月亮（点击切换到深色）
				using (var brush = new SolidBrush(fg))
				using (var moon = new GraphicsPath(FillMode.Alternate))
				{
					moon.AddEllipse(cx - 6.5f, cy - 7f, 13.5f, 13.5f);
					moon.AddEllipse(cx - 1.5f, cy - 9.5f, 12.5f, 12.5f);
					g.FillPath(brush, moon);
				}
			}
		}
	}

	/// <summary>标题栏用户信息胶囊</summary>
	class UserChip : LogicalControl
	{
		bool _hover;
		public bool LoggedIn { get; set; }
		public string DisplayName { get; set; } = "";

		public UserChip()
		{
			Cursor = Cursors.Hand;
		}

		protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			var r = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
			Gfx.FillAndDrawRound(g, _hover ? t.CardHover : t.CardBg, _hover ? ModernButton.Blend(t.CardBorder, t.Primary, 0.55f) : t.CardBorder, r, h / 2f - 0.5f, 1f);

			var av = new RectangleF(4, 4, h - 8, h - 8);
			Gfx.FillRound(g, LoggedIn ? t.SuccessSoft : t.PrimarySoft, av, av.Width / 2f);
			if (LoggedIn)
			{
				var first = string.IsNullOrEmpty(DisplayName) ? "我" : DisplayName.Substring(0, 1);
				Gfx.Text(g, first, Ui.Font(12.5f, FontStyle.Bold), t.Success, new RectangleF(av.X, av.Y - 0.5f, av.Width, av.Height), StringAlignment.Center, StringAlignment.Center);
			}
			else
			{
				Gfx.Text(g, "\uE77B", Ui.Font(12f, FontStyle.Regular, Ui.FontIcon), t.PrimarySoftText, new RectangleF(av.X, av.Y - 0.5f, av.Width, av.Height), StringAlignment.Center, StringAlignment.Center);
			}

			if (LoggedIn)
			{
				Gfx.Text(g, string.IsNullOrEmpty(DisplayName) ? "已登录" : DisplayName, Ui.Font(12.5f, FontStyle.Bold), t.Text, new RectangleF(h + 2, 0, w - h - 26, h), StringAlignment.Near, StringAlignment.Center, true);
				using (var brush = new SolidBrush(t.Success))
					g.FillEllipse(brush, w - 20, h / 2f - 4, 8, 8);
			}
			else
			{
				Gfx.Text(g, "未登录 · 扫码登录", Ui.Font(12.5f), t.SubText, new RectangleF(h + 2, 0, w - h - 10, h), StringAlignment.Near, StringAlignment.Center, true);
			}
		}
	}

	/// <summary>轻提示浮窗</summary>
	class ToastWindow : Form
	{
		readonly Timer _timer;
		string _text = "";
		bool _error;
		const float FontPx = 13f;

		public ToastWindow()
		{
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.Manual;
			TopMost = true;
			DoubleBuffered = true;
			BackColor = Theme.Current.CardBg;
			_timer = new Timer { Interval = 2800 };
			_timer.Tick += (s, e) =>
			{
				_timer.Stop();
				Hide();
			};
		}

		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				var cp = base.CreateParams;
				cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
				cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
				return cp;
			}
		}

		public void Popup(Form owner, string text, bool error)
		{
			_text = text ?? "";
			_error = error;
			var font = Ui.Font(FontPx, FontStyle.Regular);
			int textW;
			using (var bmp = new Bitmap(1, 1))
			using (var g = Graphics.FromImage(bmp))
			{
				textW = (int)Math.Ceiling(Gfx.Measure(g, _text, font).Width);
			}
			var w = Math.Min(620f, Math.Max(180f, textW + 68f));
			var h = 46f;
			ClientSize = new Size(Ui.Px(w), Ui.Px(h));
			if (owner != null)
			{
				var cx = owner.Left + owner.Width / 2;
				Location = new Point(cx - Width / 2, owner.Top + Ui.Px(76));
			}
			Invalidate(true);
			if (!Visible) Show(owner);
			BringToFront();
			_timer.Stop();
			_timer.Start();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.AntiAlias;
			g.Clear(Theme.Current.WindowBg);
			g.ScaleTransform(Ui.S, Ui.S);
			var t = Theme.Current;
			var w = ClientSize.Width / Ui.S;
			var h = ClientSize.Height / Ui.S;
			var bg = _error ? t.DangerSoft : t.SuccessSoft;
			var bd = _error ? t.DangerBorder : t.SuccessBorder;
			var fg = _error ? t.Danger : t.Success;
			Gfx.FillAndDrawRound(g, bg, bd, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), h / 2f, 1f);
			Gfx.Text(g, _error ? "\uE7BA" : "\uE73E", Ui.Font(14f, FontStyle.Regular, Ui.FontIcon), fg, new RectangleF(16, 0, 24, h), StringAlignment.Center, StringAlignment.Center);
			Gfx.Text(g, _text, Ui.Font(FontPx), t.Text, new RectangleF(46, 0, w - 62, h), StringAlignment.Near, StringAlignment.Center, true);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) _timer.Dispose();
			base.Dispose(disposing);
		}
	}

	/// <summary>
	/// 主窗口：自绘侧边栏 + 顶栏 + 页面容器 + 状态栏
	/// </summary>
	class MainForm : Form
	{
		#region Win32

		[DllImport("user32.dll")]
		static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
		[DllImport("user32.dll", CharSet = CharSet.Auto)]
		static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
		[DllImport("dwmapi.dll")]
		static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

		[StructLayout(LayoutKind.Sequential)]
		struct POINT { public int X; public int Y; }
		[StructLayout(LayoutKind.Sequential)]
		struct MINMAXINFO { public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize; }
		[StructLayout(LayoutKind.Sequential)]
		struct RECT { public int Left, Top, Right, Bottom; }
		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
		struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

		#endregion

		const float SidebarW = 196f;
		const float HeaderH = 64f;
		const float StatusH = 30f;

		class NavEntry
		{
			public string Title;
			public string Glyph;
			public PageBase Page;
			public RectangleF Rect;
		}

		readonly List<NavEntry> _nav = new List<NavEntry>();
		readonly Panel _contentHost;
		readonly GlyphButton _btnMin, _btnMax, _btnClose;
		readonly ThemeToggleButton _themeBtn;
		readonly UserChip _userChip;
		readonly Timer _clockTimer;
		ToastWindow _toast;

		PageBase _currentPage;
		int _hoverNav = -1;
		PageBase _queryPage, _orderPage, _passengersPage, _settingsPage, _aboutPage;
		string _statusText = "就绪";
		string _statusRight = "";
		bool _shown;

		public MainForm()
		{
			Text = Program.AppName;
			FormBorderStyle = FormBorderStyle.None;
			StartPosition = FormStartPosition.CenterScreen;
			ClientSize = new Size(Ui.Px(1280), Ui.Px(820));
			MinimumSize = new Size(Ui.Px(1060), Ui.Px(680));
			DoubleBuffered = true;
			KeyPreview = true;
			BackColor = Theme.Current.WindowBg;
			Icon = LoadIconSafe();

			_contentHost = new Panel { BackColor = Theme.Current.WindowBg };

			_btnMin = new GlyphButton { Glyph = "\uE921", GlyphPx = 9.5f, Radius = 6f };
			_btnMax = new GlyphButton { Glyph = "\uE922", GlyphPx = 9.5f, Radius = 6f };
			_btnClose = new GlyphButton { Glyph = "\uE8BB", GlyphPx = 9.5f, Radius = 6f, DangerHover = true };
			_themeBtn = new ThemeToggleButton();
			_userChip = new UserChip();

			_btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
			_btnMax.Click += (s, e) => WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
			_btnClose.Click += (s, e) => Close();
			_themeBtn.Click += (s, e) => ToggleTheme();
			_userChip.Click += (s, e) =>
			{
				if (!AppSession.Current.IsLoggedIn)
					ShowLoginDialog();
				else
					NavigateTo(_passengersPage);
			};

			// 页面
			_queryPage = new QueryPage();
			_orderPage = new OrderPage();
			_passengersPage = new PassengersPage();
			_settingsPage = new SettingsPage();
			_aboutPage = new AboutPage();

			_nav.Add(new NavEntry { Title = "车票查询", Glyph = "\uE721", Page = _queryPage });
			_nav.Add(new NavEntry { Title = "常用联系人", Glyph = "\uE716", Page = _passengersPage });
			_nav.Add(new NavEntry { Title = "设置", Glyph = "\uE713", Page = _settingsPage });
			_nav.Add(new NavEntry { Title = "关于", Glyph = "\uE946", Page = _aboutPage });

			foreach (var page in AllPages())
			{
				page.Visible = false;
				page.Bounds = new Rectangle(0, 0, _contentHost.Width, _contentHost.Height);
				_contentHost.Controls.Add(page);
			}

			Controls.AddRange(new Control[] { _contentHost, _btnMin, _btnMax, _btnClose, _themeBtn, _userChip });
			_contentHost.SendToBack();
			_btnMin.BringToFront();
			_btnMax.BringToFront();
			_btnClose.BringToFront();
			_themeBtn.BringToFront();
			_userChip.BringToFront();

			_clockTimer = new Timer { Interval = 1000 };
			_clockTimer.Tick += (s, e) => RefreshStatusRight();
			_clockTimer.Start();

			Load += async (s, e) => await OnLoadedAsync();
			Resize += (s, e) =>
			{
				UpdateMaxGlyph();
				ApplyDwm();
			};
			SizeChanged += (s, e) => UpdateMaxGlyph();
			Theme.Changed += OnThemeChanged;
			AppSession.Current.LoginStateChanged += OnLoginStateChanged;
			AppSession.Current.PassengersChanged += OnPassengersChanged;

			LayoutChrome();
		}

		IEnumerable<PageBase> AllPages()
		{
			yield return _queryPage;
			yield return _orderPage;
			yield return _passengersPage;
			yield return _settingsPage;
			yield return _aboutPage;
		}

		static Icon LoadIconSafe()
		{
			try
			{
				var path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(MainForm).Assembly.Location) ?? "", "mainForm.ico");
				if (System.IO.File.Exists(path)) return new Icon(path);
				return Icon.ExtractAssociatedIcon(typeof(MainForm).Assembly.Location);
			}
			catch (Exception)
			{
			}
			return null;
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			ApplyDwm();
		}

		void ApplyDwm()
		{
			if (!IsHandleCreated) return;
			try
			{
				if (WindowState != FormWindowState.Maximized)
				{
					var round = 2; // DWMWCP_ROUND
					DwmSetWindowAttribute(Handle, 33, ref round, 4);
				}
				else
				{
					var round = 1; // DWMWCP_DONOTROUND
					DwmSetWindowAttribute(Handle, 33, ref round, 4);
				}
				var t = Theme.Current;
				var border = ColorTranslator.ToWin32(t.IsDark ? Theme.Hex("#2A3446") : Theme.Hex("#D8DFEA"));
				DwmSetWindowAttribute(Handle, 34, ref border, 4);
			}
			catch (Exception)
			{
			}
		}

		async Task OnLoadedAsync()
		{
			_shown = true;
			if (AppSession.Current.Settings.TopMost)
				TopMost = true;
			NavigateTo(_queryPage);
			await AppSession.Current.InitializeAsync();
			if (IsDisposed) return;
			UpdateUserChip();
		}

		#region 窗口消息：拖动、缩放、最大化边界

		protected override void WndProc(ref Message m)
		{
			const int WM_NCHITTEST = 0x0084;
			const int WM_GETMINMAXINFO = 0x0024;

			if (m.Msg == WM_NCHITTEST)
			{
				base.WndProc(ref m);
				if ((int)m.Result != 1) // 不是 HTCLIENT 时（子控件等）不处理
				{
					return;
				}
				var lp = m.LParam.ToInt32();
				var sx = unchecked((short)(lp & 0xFFFF));
				var sy = unchecked((short)((lp >> 16) & 0xFFFF));
				var pt = PointToClient(new Point(sx, sy));

				if (WindowState == FormWindowState.Normal)
				{
					var b = Ui.Px(6);
					var left = pt.X < b;
					var right = pt.X >= ClientSize.Width - b;
					var top = pt.Y < b;
					var bottom = pt.Y >= ClientSize.Height - b;
					if (left && top) { m.Result = (IntPtr)13; return; }
					if (right && top) { m.Result = (IntPtr)14; return; }
					if (left && bottom) { m.Result = (IntPtr)16; return; }
					if (right && bottom) { m.Result = (IntPtr)17; return; }
					if (left) { m.Result = (IntPtr)10; return; }
					if (right) { m.Result = (IntPtr)11; return; }
					if (top) { m.Result = (IntPtr)12; return; }
					if (bottom) { m.Result = (IntPtr)15; return; }
				}

				// 顶栏 & 侧边栏顶部 Logo 区：允许拖动窗口（双击最大化）
				var logicalY = pt.Y / Ui.S;
				var logicalX = pt.X / Ui.S;
				if (logicalY < HeaderH || (logicalX < SidebarW && logicalY < 72))
				{
					m.Result = (IntPtr)2; // HTCAPTION
					return;
				}
				return;
			}

			if (m.Msg == WM_GETMINMAXINFO)
			{
				var mmi = (MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(MINMAXINFO));
				var monitor = MonitorFromWindow(Handle, 2); // MONITOR_DEFAULTTONEAREST
				if (monitor != IntPtr.Zero)
				{
					var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
					if (GetMonitorInfo(monitor, ref mi))
					{
						mmi.ptMaxPosition.X = mi.rcWork.Left - mi.rcMonitor.Left;
						mmi.ptMaxPosition.Y = mi.rcWork.Top - mi.rcMonitor.Top;
						mmi.ptMaxSize.X = mi.rcWork.Right - mi.rcWork.Left;
						mmi.ptMaxSize.Y = mi.rcWork.Bottom - mi.rcWork.Top;
						m.LParam = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(MINMAXINFO)));
						Marshal.StructureToPtr(mmi, m.LParam, false);
						m.Result = IntPtr.Zero;
						return;
					}
				}
			}

			base.WndProc(ref m);
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			AppSession.Current.Settings.Save();
			if (AppSession.Current.IsLoggedIn)
				AppSession.Current.Http.SaveCookies(AppPaths.CookiesFile);
			base.OnFormClosing(e);
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			Theme.Changed -= OnThemeChanged;
			AppSession.Current.LoginStateChanged -= OnLoginStateChanged;
			AppSession.Current.PassengersChanged -= OnPassengersChanged;
			_clockTimer.Stop();
			_toast?.Dispose();
			base.OnFormClosed(e);
		}

		#endregion

		#region 布局

		void UpdateMaxGlyph()
		{
			_btnMax.Glyph = WindowState == FormWindowState.Maximized ? "\uE923" : "\uE922";
			_btnMax.Invalidate();
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			LayoutChrome();
		}

		void LayoutChrome()
		{
			if (_btnClose == null || _contentHost == null || _userChip == null || _themeBtn == null) return;
			var W = ClientSize.Width / Ui.S;
			var H = ClientSize.Height / Ui.S;
			if (W < 100) return;

			const float cw = 42f, ch = 32f, cy = 14f;
			_btnClose.Bounds = Ui.R(W - 10 - cw, cy, cw, ch);
			_btnMax.Bounds = Ui.R(W - 10 - cw * 2, cy, cw, ch);
			_btnMin.Bounds = Ui.R(W - 10 - cw * 3, cy, cw, ch);
			_themeBtn.Bounds = Ui.R(W - 10 - cw * 3 - 8 - 36, cy, 36, ch);
			_userChip.Bounds = Ui.R(W - 10 - cw * 3 - 8 - 36 - 8 - 176, cy - 1, 176, 34);

			_contentHost.Bounds = Ui.R(SidebarW + 16, HeaderH + 8, W - SidebarW - 16 - 20, H - HeaderH - 8 - StatusH - 4);
			foreach (var page in AllPages())
				page.Bounds = new Rectangle(0, 0, _contentHost.ClientSize.Width, _contentHost.ClientSize.Height);
		}

		#endregion

		#region 导航与交互

		public void NavigateTo(PageBase page)
		{
			if (page == null) return;
			if (_currentPage == page)
			{
				page.OnActivated();
				Invalidate();
				return;
			}
			foreach (var p in AllPages())
				p.Visible = p == page;
			_currentPage = page;
			page.Bounds = new Rectangle(0, 0, _contentHost.ClientSize.Width, _contentHost.ClientSize.Height);
			page.OnActivated();
			Invalidate();
		}

		public void NavigateToQuery() => NavigateTo(_queryPage);
		public void NavigateToAbout() => NavigateTo(_aboutPage);

		public void NavigateToOrder(TrainTicket train, DateTime date, Station from, Station to)
		{
			((OrderPage)_orderPage).SetTrain(train, date, from, to);
			NavigateTo(_orderPage);
		}

		public void SetStatus(string text)
		{
			_statusText = text ?? "";
			InvalidateStatus();
		}

		void RefreshStatusRight()
		{
			var session = AppSession.Current;
			_statusRight = (session.IsLoggedIn ? "已登录" : "未登录") + "  ·  v" + Program.AppVersion + "  ·  " + DateTime.Now.ToString("HH:mm:ss");
			InvalidateStatus();
		}

		void InvalidateStatus()
		{
			if (!IsHandleCreated) return;
			var r = Ui.R(0, ClientSize.Height / Ui.S - StatusH, ClientSize.Width / Ui.S, StatusH);
			r.Inflate(Ui.Px(2), Ui.Px(2));
			Invalidate(r);
		}

		public void ShowToast(string text, bool error = false)
		{
			if (IsDisposed) return;
			if (InvokeRequired)
			{
				BeginInvoke(new Action<string, bool>(ShowToast), text, error);
				return;
			}
			if (_toast == null || _toast.IsDisposed)
				_toast = new ToastWindow();
			_toast.Popup(this, text, error);
		}

		public void ShowLoginDialog()
		{
			using (var dlg = new LoginDialog())
			{
				var dr = dlg.ShowDialog(this);
				if (dr == DialogResult.OK)
				{
					UpdateUserChip();
					ShowToast("登录成功，欢迎 " + (AppSession.Current.User?.DisplayName ?? ""));
					_currentPage?.OnActivated();
				}
			}
		}

		void ToggleTheme()
		{
			var dark = !Theme.Current.IsDark;
			Theme.Set(dark);
			var st = AppSession.Current.Settings;
			st.DarkMode = dark;
			st.Save();
		}

		void OnThemeChanged()
		{
			if (IsDisposed) return;
			if (InvokeRequired) { BeginInvoke(new Action(OnThemeChanged)); return; }
			ApplyThemeToAll();
		}

		public void ApplyTheme()
		{
			ApplyThemeToAll();
		}

		void ApplyThemeToAll()
		{
			var t = Theme.Current;
			BackColor = t.WindowBg;
			_contentHost.BackColor = t.WindowBg;
			foreach (var c in new Control[] { _btnMin, _btnMax, _btnClose, _themeBtn, _userChip })
				c.BackColor = t.WindowBg;
			foreach (var page in AllPages())
				page.ApplyTheme();
			ApplyDwm();
			Invalidate(true);
		}

		void OnLoginStateChanged()
		{
			if (IsDisposed) return;
			if (InvokeRequired) { BeginInvoke(new Action(OnLoginStateChanged)); return; }
			UpdateUserChip();
		}

		void OnPassengersChanged()
		{
			if (IsDisposed) return;
			if (InvokeRequired) { BeginInvoke(new Action(OnPassengersChanged)); return; }
			UpdateUserChip();
		}

		void UpdateUserChip()
		{
			var session = AppSession.Current;
			_userChip.LoggedIn = session.IsLoggedIn;
			_userChip.DisplayName = session.IsLoggedIn ? (session.User.DisplayName ?? session.User.UserName ?? "") : "";
			_userChip.Invalidate();
			RefreshStatusRight();
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			var p = LPoint(e);
			var idx = HitNav(p);
			if (idx != _hoverNav)
			{
				_hoverNav = idx;
				Cursor = idx >= 0 || IsOverNavArea(p) ? Cursors.Hand : Cursors.Default;
				InvalidateSidebar();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverNav != -1)
			{
				_hoverNav = -1;
				Cursor = Cursors.Default;
				InvalidateSidebar();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button != MouseButtons.Left) return;
			var p = LPoint(e);
			var idx = HitNav(p);
			if (idx >= 0)
				NavigateTo(_nav[idx].Page);
		}

		PointF LPoint(MouseEventArgs e) => new PointF(e.X / Ui.S, e.Y / Ui.S);

		bool IsOverNavArea(PointF p) => p.X < SidebarW;

		int HitNav(PointF p)
		{
			for (var i = 0; i < _nav.Count; i++)
				if (_nav[i].Rect.Contains(p)) return i;
			return -1;
		}

		void InvalidateSidebar()
		{
			if (IsHandleCreated)
				Invalidate(Ui.R(0, 0, SidebarW + 2, ClientSize.Height / Ui.S));
		}

		#endregion

		#region 绘制

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			e.Graphics.Clear(Theme.Current.WindowBg);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.AntiAlias;
			g.Clear(Theme.Current.WindowBg);
			g.ScaleTransform(Ui.S, Ui.S);

			var t = Theme.Current;
			var W = ClientSize.Width / Ui.S;
			var H = ClientSize.Height / Ui.S;

			DrawSidebar(g, W, H, t);
			DrawHeader(g, W, t);
			DrawStatusBar(g, W, H, t);
		}

		void DrawSidebar(Graphics g, float W, float H, Theme t)
		{
			using (var brush = new SolidBrush(t.SidebarBg))
				g.FillRectangle(brush, 0, 0, SidebarW, H);
			using (var pen = new Pen(t.SidebarBorder, 1f))
				g.DrawLine(pen, SidebarW - 0.5f, 0, SidebarW - 0.5f, H);

			// Logo
			var logo = new RectangleF(16, 15, 34, 34);
			using (var path = Gfx.RoundRect(logo, 10f))
			using (var brush = new LinearGradientBrush(new RectangleF(logo.X, logo.Y, logo.Width + 1, logo.Height + 1), t.Primary, Theme.Hex(t.IsDark ? "#7C3AED" : "#4F46E5"), 45f))
				g.FillPath(brush, path);
			DrawMiniTrain(g, new RectangleF(logo.X + 8.5f, logo.Y + 7.5f, 17, 19));

			Gfx.Text(g, "订票助手", Ui.Font(16f, FontStyle.Bold), t.Text, new RectangleF(60, 12, 120, 24), StringAlignment.Near, StringAlignment.Center);
			Gfx.Text(g, "2026 · 非官方客户端", Ui.Font(10.5f), t.Muted, new RectangleF(60, 35, 130, 16), StringAlignment.Near, StringAlignment.Center);

			// 导航
			var ny = 78f;
			for (var i = 0; i < _nav.Count; i++)
			{
				var item = _nav[i];
				var r = new RectangleF(10, ny, SidebarW - 20, 44);
				item.Rect = r;
				var selected = _currentPage == item.Page;
				var hover = i == _hoverNav;
				if (selected)
				{
					Gfx.FillRound(g, t.PrimarySoft, r, 11f);
				}
				else if (hover)
				{
					Gfx.FillRound(g, t.GhostHover, r, 11f);
				}
				var fg = selected ? t.PrimarySoftText : (hover ? t.Text : t.SubText);
				Gfx.Text(g, item.Glyph, Ui.Font(15f, FontStyle.Regular, Ui.FontIcon), fg, new RectangleF(r.X + 12, r.Y, 28, r.Height), StringAlignment.Center, StringAlignment.Center);
				Gfx.Text(g, item.Title, Ui.Font(14f, selected ? FontStyle.Bold : FontStyle.Regular), selected ? t.PrimarySoftText : (hover ? t.Text : t.Text), new RectangleF(r.X + 48, r.Y, r.Width - 54, r.Height), StringAlignment.Near, StringAlignment.Center);
				ny += 48f;
			}

			// 底部提示卡
			var tip = new RectangleF(12, H - 110, SidebarW - 24, 58);
			Gfx.FillRound(g, t.PrimarySoft, tip, 12f);
			Gfx.Text(g, "\uE72E", Ui.Font(13f, FontStyle.Regular, Ui.FontIcon), t.PrimarySoftText, new RectangleF(tip.X + 10, tip.Y + 10, 20, 20), StringAlignment.Center, StringAlignment.Center);
			Gfx.Text(g, "登录凭证仅保存在本机", Ui.Font(11.5f, FontStyle.Bold), t.PrimarySoftText, new RectangleF(tip.X + 10, tip.Y + 10, tip.Width - 16, 20), StringAlignment.Near, StringAlignment.Center);
			Gfx.Text(g, "不会上传到任何服务器", Ui.Font(10.5f), t.SubText, new RectangleF(tip.X + 10, tip.Y + 30, tip.Width - 16, 18), StringAlignment.Near, StringAlignment.Center);

			Gfx.Text(g, "v" + Program.AppVersion + " · GPL-3.0", Ui.Font(10.5f, FontStyle.Regular, Ui.FontLatin), t.Muted, new RectangleF(0, H - 36, SidebarW, 20), StringAlignment.Center, StringAlignment.Center);
		}

		void DrawHeader(Graphics g, float W, Theme t)
		{
			if (_currentPage != null)
			{
				var rightLimit = _userChip.Left / Ui.S - 14f;
				var maxW = Math.Max(120f, rightLimit - (SidebarW + 20));
				Gfx.Text(g, _currentPage.PageTitle, Ui.Font(19f, FontStyle.Bold), t.Text, new RectangleF(SidebarW + 20, 10, maxW, 28), StringAlignment.Near, StringAlignment.Center, true);
				Gfx.Text(g, _currentPage.PageSubtitle, Ui.Font(12f), t.Muted, new RectangleF(SidebarW + 20, 36, maxW, 18), StringAlignment.Near, StringAlignment.Center, true);
			}
			using (var pen = new Pen(t.Divider, 1f))
				g.DrawLine(pen, SidebarW + 16, HeaderH - 0.5f, W - 20, HeaderH - 0.5f);
		}

		void DrawStatusBar(Graphics g, float W, float H, Theme t)
		{
			var y = H - StatusH;
			using (var pen = new Pen(t.Divider, 1f))
				g.DrawLine(pen, 0, y + 0.5f, W, y + 0.5f);

			// 状态灯
			using (var brush = new SolidBrush(AppSession.Current.IsLoggedIn ? t.Success : t.Muted))
				g.FillEllipse(brush, SidebarW + 20, y + StatusH / 2f - 3, 6, 6);
			Gfx.Text(g, _statusText, Ui.Font(11.5f), t.SubText, new RectangleF(SidebarW + 32, y, W - SidebarW - 300, StatusH), StringAlignment.Near, StringAlignment.Center, true);
			Gfx.Text(g, _statusRight, Ui.Font(11.5f, FontStyle.Regular, Ui.FontLatin), t.Muted, new RectangleF(W - 320, y, 300, StatusH), StringAlignment.Far, StringAlignment.Center);
		}

		static void DrawMiniTrain(Graphics g, RectangleF r)
		{
			using (var pen = new Pen(Color.White, 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
			{
				var body = new RectangleF(r.X + 2, r.Y, r.Width - 4, r.Height - 5);
				using (var path = Gfx.RoundRect(body, 5f))
					g.DrawPath(pen, path);
				using (var brush = new SolidBrush(Color.White))
				{
					g.FillRectangle(brush, r.X + 5, r.Y + 3.5f, r.Width - 10, 4.5f);
					g.FillEllipse(brush, r.X + 5, r.Y + 10.5f, 2.8f, 2.8f);
					g.FillEllipse(brush, r.Right - 8, r.Y + 10.5f, 2.8f, 2.8f);
				}
				g.DrawLine(pen, r.X, r.Bottom, r.X + 3.5f, r.Y + r.Height - 3);
				g.DrawLine(pen, r.Right, r.Bottom, r.Right - 3.5f, r.Y + r.Height - 3);
			}
		}

		#endregion
	}
}

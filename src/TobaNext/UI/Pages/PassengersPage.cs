using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

using TobaNext.Core;
using TobaNext.UI.Controls;

namespace TobaNext.UI.Pages
{
	/// <summary>常用联系人卡片列表</summary>
	class PassengerCardsView : LogicalControl
	{
		const float CardH = 78f;
		public List<Passenger> Items { get; private set; } = new List<Passenger>();
		public string EmptyTitle { get; set; } = "暂未登录";
		public string EmptySubtitle { get; set; } = "扫码登录后，这里会显示 12306 账号下的常用联系人";

		protected override Color SurfaceColor => Theme.Current.WindowBg;

		public void SetItems(List<Passenger> items)
		{
			Items = items ?? new List<Passenger>();
			Invalidate();
		}

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			if (Items.Count == 0)
			{
				var cx = w / 2f;
				var cy = h / 2f - 40f;
				Gfx.FillRound(g, t.PrimarySoft, new RectangleF(cx - 30, cy - 30, 60, 60), 30f);
				Gfx.Text(g, "\uE716", Ui.Font(24f, FontStyle.Regular, Ui.FontIcon), t.Primary, new RectangleF(cx - 30, cy - 31, 60, 60), StringAlignment.Center, StringAlignment.Center);
				Gfx.Text(g, EmptyTitle, Ui.Font(15f, FontStyle.Bold), t.Text, new RectangleF(30, cy + 42, w - 60, 26), StringAlignment.Center, StringAlignment.Center);
				Gfx.Text(g, EmptySubtitle, Ui.Font(12.5f), t.SubText, new RectangleF(30, cy + 70, w - 60, 24), StringAlignment.Center, StringAlignment.Center, true);
				return;
			}

			var cols = w >= 760 ? 2 : 1;
			var cardW = (w - (cols - 1) * 12f) / cols;
			for (var i = 0; i < Items.Count; i++)
			{
				var p = Items[i];
				var col = i % cols;
				var row = i / cols;
				var r = new RectangleF(col * (cardW + 12f), row * (CardH + 10f), cardW, CardH);
				if (r.Y > h) break;
				Gfx.FillAndDrawRound(g, t.CardBg, t.CardBorder, r, 14f, 1f);

				// 头像圆
				var avatar = new RectangleF(r.X + 16, r.Y + 18, 42, 42);
				Gfx.FillRound(g, t.PrimarySoft, avatar, 21f);
				var first = string.IsNullOrEmpty(p.Name) ? "乘" : p.Name.Substring(0, 1);
				Gfx.Text(g, first, Ui.Font(17f, FontStyle.Bold), t.PrimarySoftText, new RectangleF(avatar.X, avatar.Y - 0.5f, avatar.Width, avatar.Height), StringAlignment.Center, StringAlignment.Center);

				var nx = r.X + 70;
				var nameFont = Ui.Font(15f, FontStyle.Bold);
				Gfx.Text(g, p.Name, nameFont, t.Text, new RectangleF(nx, r.Y + 14, 130, 26), StringAlignment.Near, StringAlignment.Center, true);
				var nw = Math.Min(130, Gfx.Measure(g, p.Name, nameFont).Width);
				var typeText = string.IsNullOrEmpty(p.TypeName) ? "成人" : p.TypeName;
				var tf = Ui.Font(10.5f);
				Gfx.Pill(g, t.ChipBg, Color.Transparent, t.SubText, typeText, tf, nx + nw + 8, r.Y + 18, 18, 6, 4);
				if (p.IsSelf)
					Gfx.Pill(g, t.PrimarySoft, Color.Transparent, t.PrimarySoftText, "本人", tf, nx + nw + 8 + Gfx.PillWidth(g, typeText, tf, 6) + 4, r.Y + 18, 18, 6, 4);

				Gfx.Text(g, (string.IsNullOrEmpty(p.IdTypeName) ? "居民身份证" : p.IdTypeName) + " " + p.MaskedIdNo, Ui.Font(12f), t.SubText, new RectangleF(nx, r.Y + 44, r.Width - 86, 20), StringAlignment.Near, StringAlignment.Center, true);

				if (!string.IsNullOrEmpty(p.Phone))
					Gfx.Text(g, p.Phone, Ui.Font(11.5f, FontStyle.Regular, Ui.FontLatin), t.Muted, new RectangleF(r.Right - 130, r.Y + 44, 116, 20), StringAlignment.Far, StringAlignment.Center);
			}
		}
	}

	/// <summary>
	/// 常用联系人页
	/// </summary>
	class PassengersPage : PageBase
	{
		readonly ModernButton _refreshBtn, _loginBtn;
		readonly PassengerCardsView _view;
		readonly Label _countLabel, _hintLabel;
		bool _loading;

		public PassengersPage()
		{
			PageTitle = "常用联系人";
			PageSubtitle = "12306 账号下的乘车人信息";

			_refreshBtn = new ModernButton { Text = "刷新列表", Glyph = "\uE72C", Kind = ButtonKind.Secondary, GlyphPx = 12f, FontPx = 12.5f, Bold = false, Radius = 9f };
			_refreshBtn.Click += async (s, e) => await RefreshAsync(true);
			_loginBtn = new ModernButton { Text = "扫码登录", Glyph = "\uE8D4", Kind = ButtonKind.Primary, GlyphPx = 13f };
			_loginBtn.Click += (s, e) => Host?.ShowLoginDialog();
			_view = new PassengerCardsView { BackColor = Theme.Current.WindowBg };
			_countLabel = new Label
			{
				AutoSize = false,
				BackColor = Theme.Current.WindowBg,
				ForeColor = Theme.Current.Muted,
				Font = Ui.FontDevice(12.5f),
				TextAlign = ContentAlignment.MiddleLeft,
				Text = ""
			};
			_hintLabel = new Label
			{
				AutoSize = false,
				BackColor = Theme.Current.WindowBg,
				ForeColor = Theme.Current.Muted,
				Font = Ui.FontDevice(12f),
				TextAlign = ContentAlignment.MiddleLeft,
				Text = "提示：联系人信息来自 12306，如需新增或修改联系人，请前往 12306 官网或 App 操作。"
			};

			Controls.AddRange(new Control[] { _view, _refreshBtn, _loginBtn, _countLabel, _hintLabel });

			AppSession.Current.LoginStateChanged += OnSessionChanged;
			AppSession.Current.PassengersChanged += OnPassengersChanged;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				AppSession.Current.LoginStateChanged -= OnSessionChanged;
				AppSession.Current.PassengersChanged -= OnPassengersChanged;
			}
			base.Dispose(disposing);
		}

		void OnSessionChanged()
		{
			if (IsDisposed) return;
			BeginInvoke(new Action(UpdateState));
		}

		void OnPassengersChanged()
		{
			if (IsDisposed) return;
			BeginInvoke(new Action(UpdateState));
		}

		public override void OnActivated()
		{
			UpdateState();
		}

		void UpdateState()
		{
			var session = AppSession.Current;
			var loggedIn = session.IsLoggedIn;
			_refreshBtn.Visible = loggedIn;
			_loginBtn.Visible = !loggedIn;
			if (!loggedIn)
			{
				_view.EmptyTitle = "暂未登录";
				_view.EmptySubtitle = "扫码登录后，这里会显示 12306 账号下的常用联系人";
				_view.SetItems(new List<Passenger>());
				_countLabel.Text = "";
			}
			else
			{
				_view.EmptyTitle = "暂无常用联系人";
				_view.EmptySubtitle = "请先在 12306 官网或 App 中添加常用联系人";
				_view.SetItems(session.Passengers);
				_countLabel.Text = "共 " + session.Passengers.Count + " 位联系人";
			}
			LayoutChildren();
		}

		async Task RefreshAsync(bool manual)
		{
			if (_loading) return;
			if (!AppSession.Current.IsLoggedIn)
			{
				Host?.ShowToast("请先登录");
				return;
			}
			_loading = true;
			_refreshBtn.SetState("加载中…", true, null);
			var (ok, msg) = await AppSession.Current.RefreshPassengersAsync();
			_loading = false;
			if (IsDisposed) return;
			_refreshBtn.SetState("刷新列表", false, null);
			if (!ok)
			{
				Host?.ShowToast("加载联系人失败：" + msg, true);
				if (msg.Contains("失效") || msg.Contains("登录"))
					AppSession.Current.ReportSessionExpired();
			}
			else if (manual)
			{
				Host?.ShowToast("常用联系人已更新");
			}
			UpdateState();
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
			_view.Bounds = Ui.R(0, 0, W, Math.Max(200, H - 84));
			_refreshBtn.Bounds = Ui.R(W - 108, 0, 108, 34);
			_countLabel.Bounds = Ui.R(0, 4, 300, 26);
			_loginBtn.Bounds = Ui.R(W / 2f - 75, H / 2f - 6, 150, 42);
			_hintLabel.Bounds = Ui.R(0, H - 30, W, 26);
			_view.Invalidate();
		}

		public override void ApplyTheme()
		{
			var t = Theme.Current;
			foreach (var l in new[] { _countLabel, _hintLabel })
			{
				l.BackColor = t.WindowBg;
				l.ForeColor = t.Muted;
			}
			_view.BackColor = t.WindowBg;
			base.ApplyTheme();
		}
	}
}

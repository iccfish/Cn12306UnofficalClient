using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using TobaNext.UI.Controls;

namespace TobaNext.UI.Pages
{
	/// <summary>“关于”页内容绘制</summary>
	class AboutView : LogicalControl
	{
		struct Bullet
		{
			public string Text;
			public float Lines;
		}

		protected override Color SurfaceColor => Theme.Current.WindowBg;

		static readonly string[] Highlights =
		{
			"全新现代化界面：自绘控件、深色 / 浅色主题、高分屏清晰适配",
			"动态查询接口：自动跟随 /otn/leftTicket/init 下发的 CLeftTicketUrl 及响应中的 c_url 轮换（如 queryG）",
			"解析 2026 新版 yp_info_new 字段：一次获取全部席别的余票与票价，支持无座识别",
			"新增席别支持：优选一等座、一等卧、二等卧、高级动卧、动卧等",
			"下单链路更新：submitOrderRequest → initDc → checkOrderInfo → getQueueCountAsync → confirmSingleForQueueAsys → queryOrderWaitTime",
			"扫码登录流程更新：create-qr64 → checkqr → uamtk → uamauthclient，兼容 JSONP 响应",
			"常用联系人改为 getPassengerDTOs 接口，并携带 allEncStr 用于下单",
		};

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			var x = 0f;
			var y = 0f;

			// ---------- 头部卡片 ----------
			var headH = 132f;
			Gfx.FillAndDrawRound(g, t.CardBg, t.CardBorder, new RectangleF(0.5f, 0.5f, w - 1f, headH), 16f, 1f);

			// Logo
			var logo = new RectangleF(26, 30, 72, 72);
			using (var path = Gfx.RoundRect(logo, 20f))
			using (var brush = new LinearGradientBrush(new RectangleF(logo.X, logo.Y, logo.Width + 1, logo.Height + 1), t.Primary, Theme.Hex(t.IsDark ? "#7C3AED" : "#4F46E5"), 45f))
				g.FillPath(brush, path);
			DrawTrainGlyph(g, new RectangleF(logo.X + 17, logo.Y + 15, 38, 42));

			Gfx.Text(g, "订票助手 2026", Ui.Font(25f, FontStyle.Bold), t.Text, new RectangleF(118, 28, 320, 38), StringAlignment.Near, StringAlignment.Center);
			var nameW = Gfx.Measure(g, "订票助手 2026", Ui.Font(25f, FontStyle.Bold)).Width;
			Gfx.Pill(g, t.PrimarySoft, Color.Transparent, t.PrimarySoftText, "v" + Program.AppVersion, Ui.Font(11.5f, FontStyle.Bold, Ui.FontLatin), 118 + nameW + 10, 36, 22, 9, 6);
			Gfx.Text(g, "12306 非官方桌面客户端 · 全新界面 · 2026 接口适配", Ui.Font(13f), t.SubText, new RectangleF(118, 68, w - 140, 24), StringAlignment.Near, StringAlignment.Center, true);
			Gfx.Text(g, "原版「订票助手.NET」由 木鱼 (iccfish) 自 2013 年起开发并开源，本项目在其基础上重构界面与网络层。", Ui.Font(11.5f), t.Muted, new RectangleF(118, 94, w - 140, 22), StringAlignment.Near, StringAlignment.Center, true);
			y = headH + 14f;

			// ---------- 2026 更新亮点 ----------
			var listH = 46f;
			foreach (var s in Highlights)
			{
				var lines = EstimateLines(g, s, w - 90, Ui.Font(12.5f));
				listH += 10f + lines * 20f + 8f;
			}
			Gfx.FillAndDrawRound(g, t.CardBg, t.CardBorder, new RectangleF(0.5f, y + 0.5f, w - 1f, listH), 16f, 1f);
			Gfx.Text(g, "2026 更新亮点", Ui.Font(14f, FontStyle.Bold), t.Text, new RectangleF(22, y + 12, 300, 28), StringAlignment.Near, StringAlignment.Center);
			var by = y + 46f;
			var font = Ui.Font(12.5f);
			foreach (var s in Highlights)
			{
				Gfx.FillRound(g, t.PrimarySoft, new RectangleF(26, by + 6, 20, 20), 10f);
				Gfx.Text(g, "\uE73E", Ui.Font(9.5f, FontStyle.Regular, Ui.FontIcon), t.Primary, new RectangleF(26, by + 5.5f, 20, 20), StringAlignment.Center, StringAlignment.Center);
				var lines = EstimateLines(g, s, w - 90, font);
				Gfx.TextWrapped(g, s, font, t.SubText, new RectangleF(56, by + 1, w - 80, lines * 20f + 4));
				by += 10f + lines * 20f + 8f;
			}
			y += listH + 14f;

			// ---------- 底部两栏 ----------
			var colW = (w - 16f) / 2f;
			var bottomH = Math.Max(120f, h - y - 4f);

			// 开源与致谢
			Gfx.FillAndDrawRound(g, t.CardBg, t.CardBorder, new RectangleF(0.5f, y + 0.5f, colW - 8f, bottomH), 16f, 1f);
			Gfx.Text(g, "开源与致谢", Ui.Font(13.5f, FontStyle.Bold), t.Text, new RectangleF(20, y + 12, 200, 26), StringAlignment.Near, StringAlignment.Center);
			Gfx.TextWrapped(g, "· 原版项目：订票助手.NET（github.com/iccfish/Cn12306UnofficalClient）\n· 原版作者：木鱼 / iccfish\n· 开源许可：GNU GPL-3.0\n· 本项目仅用于学习交流，非官方产品", Ui.Font(12f), t.SubText, new RectangleF(20, y + 42, colW - 44, bottomH - 50));

			// 免责声明
			var dx = colW + 8f;
			Gfx.FillAndDrawRound(g, t.WarnSoft, t.WarnBorder, new RectangleF(dx + 0.5f, y + 0.5f, colW - 8.5f, bottomH), 16f, 1f);
			Gfx.Text(g, "免责声明", Ui.Font(13.5f, FontStyle.Bold), t.Warn, new RectangleF(dx + 20, y + 12, 200, 26), StringAlignment.Near, StringAlignment.Center);
			Gfx.TextWrapped(g, "本软件为开源学习项目，与 12306 官方无关。铁路客票请以 12306 官方渠道为准；请遵守 12306 使用规则，合理查询、文明购票，严禁用于倒卖车票等违法违规行为。因使用本软件产生的一切后果由使用者自行承担。", Ui.Font(12f), t.SubText, new RectangleF(dx + 20, y + 42, colW - 44, bottomH - 50));
		}

		static float EstimateLines(Graphics g, string text, float width, Font font)
		{
			using (var bmp = new Bitmap(1, 1))
			{
				var size = g.MeasureString(text, font, (int)Math.Max(40, width), new StringFormat(StringFormatFlags.LineLimit));
				return Math.Max(1f, (float)Math.Ceiling(size.Height / 20f));
			}
		}

		static void DrawTrainGlyph(Graphics g, RectangleF r)
		{
			// 简易列车车头图形（白色线条）
			using (var brush = new SolidBrush(Color.White))
			using (var pen = new Pen(Color.White, 2.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
			{
				// 车身轮廓
				var body = new RectangleF(r.X + 4, r.Y, r.Width - 8, r.Height - 11);
				using (var path = Gfx.RoundRect(body, 10f))
					g.DrawPath(pen, path);
				// 前窗
				Gfx.FillRound(g, Color.White, new RectangleF(r.X + 11, r.Y + 6, r.Width - 22, 9), 4f);
				// 车灯
				g.FillEllipse(brush, r.X + 10, r.Y + 22, 5.5f, 5.5f);
				g.FillEllipse(brush, r.Right - 15.5f, r.Y + 22, 5.5f, 5.5f);
				// 铁轨
				g.DrawLine(pen, r.X, r.Bottom, r.X + 8, r.Y + r.Height - 5);
				g.DrawLine(pen, r.Right, r.Bottom, r.Right - 8, r.Y + r.Height - 5);
				g.DrawLine(pen, r.X + 6, r.Bottom - 5, r.Right - 6, r.Bottom - 5);
			}
		}
	}

	class AboutPage : PageBase
	{
		readonly AboutView _view;

		public AboutPage()
		{
			PageTitle = "关于";
			PageSubtitle = "版本信息、更新记录与开源致谢";
			_view = new AboutView { BackColor = Theme.Current.WindowBg };
			Controls.Add(_view);
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			if (LW > 10)
				_view.Bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
		}

		public override void ApplyTheme()
		{
			_view.BackColor = Theme.Current.WindowBg;
			base.ApplyTheme();
		}
	}
}

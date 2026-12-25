using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using TobaNext.Core;

namespace TobaNext.UI.Controls
{
	/// <summary>
	/// 余票列表（自绘、虚拟滚动）
	/// </summary>
	class TicketListView : LogicalControl
	{
		const float Pad = 8f;
		const float RowH = 92f;
		const float CardH = 84f;
		const float ScrollW = 6f;

		public List<TrainTicket> Items { get; private set; } = new List<TrainTicket>();
		public event Action<TrainTicket> BookClicked;

		float _scroll;
		bool _dragging;
		float _dragStartY;
		float _dragStartScroll;
		int _hoverIndex = -1;
		bool _hoverBook;
		float _angle;
		readonly Timer _spinTimer;

		public bool IsLoading { get; private set; }
		public string EmptyTitle { get; set; } = "输入出发站与到达站，开始查询余票";
		public string EmptySubtitle { get; set; } = "支持中文名、拼音、首字母或电报码搜索车站";
		public string ErrorText { get; set; } = "";

		public TicketListView()
		{
			SetStyle(ControlStyles.Selectable, true);
			BackColor = Theme.Current.WindowBg;
			_spinTimer = new Timer { Interval = 40 };
			_spinTimer.Tick += (s, e) => { _angle = (_angle + 24f) % 360f; Invalidate(); };
		}

		public void SetLoading(bool loading)
		{
			IsLoading = loading;
			if (loading) _spinTimer.Start(); else _spinTimer.Stop();
			if (loading) { Items = new List<TrainTicket>(); _scroll = 0; }
			Invalidate();
		}

		public void SetError(string error)
		{
			ErrorText = error ?? "";
			Items = new List<TrainTicket>();
			_scroll = 0;
			Invalidate();
		}

		protected override Color SurfaceColor => Theme.Current.WindowBg;

		public void SetData(List<TrainTicket> items)
		{
			Items = items ?? new List<TrainTicket>();
			_hoverIndex = -1;
			_hoverBook = false;
			ClampScroll();
			Invalidate();
		}

		public void ScrollToTop()
		{
			_scroll = 0;
			Invalidate();
		}

		float ContentHeight => Pad * 2 + Items.Count * RowH;
		float MaxScroll => Math.Max(0, ContentHeight - LH);

		void ClampScroll()
		{
			_scroll = Math.Max(0, Math.Min(MaxScroll, _scroll));
		}

		RectangleF RowRect(int index, float w)
		{
			return new RectangleF(Pad, Pad + index * RowH - _scroll, w - Pad * 2 - (MaxScroll > 0 ? ScrollW + 4 : 0), CardH);
		}

		RectangleF BookRect(int index, float w)
		{
			var r = RowRect(index, w);
			return new RectangleF(r.Right - 20 - 84, r.Y + (r.Height - 36) / 2f, 84, 36);
		}

		int HitRow(PointF p)
		{
			var idx = (int)Math.Floor((p.Y - Pad + _scroll) / RowH);
			if (idx < 0 || idx >= Items.Count) return -1;
			var r = RowRect(idx, LW);
			return p.Y >= r.Y && p.Y <= r.Bottom ? idx : -1;
		}

		#region 鼠标交互

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			var p = LPoint(e);
			if (_dragging)
			{
				var trackH = LH - 16;
				var content = ContentHeight;
				var thumbH = Math.Max(36f, trackH * LH / content);
				var usable = trackH - thumbH;
				var dy = p.Y - _dragStartY;
				if (usable > 0)
					_scroll = _dragStartScroll + dy / usable * MaxScroll;
				ClampScroll();
				Invalidate();
				return;
			}

			var idx = HitRow(p);
			var book = idx >= 0 && BookRect(idx, LW).Contains(p);
			if (idx != _hoverIndex || book != _hoverBook)
			{
				_hoverIndex = idx;
				_hoverBook = book;
				Invalidate();
			}
			Cursor = idx >= 0 && (book || Items[idx].CanBookNow) ? Cursors.Hand : Cursors.Default;
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (_hoverIndex != -1 || _hoverBook)
			{
				_hoverIndex = -1;
				_hoverBook = false;
				Invalidate();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			Focus();
			if (e.Button != MouseButtons.Left) return;
			var p = LPoint(e);
			if (MaxScroll > 0 && p.X >= LW - 16)
			{
				var trackY = 8f;
				var trackH = LH - 16;
				var thumbH = Math.Max(36f, trackH * LH / ContentHeight);
				var thumbY = trackY + (trackH - thumbH) * (_scroll / MaxScroll);
				if (p.Y >= thumbY && p.Y <= thumbY + thumbH)
				{
					_dragging = true;
					_dragStartY = p.Y;
					_dragStartScroll = _scroll;
					Capture = true;
				}
				else
				{
					// 点击轨道翻页
					_scroll += (p.Y < thumbY ? -1 : 1) * LH * 0.8f;
					ClampScroll();
					Invalidate();
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (_dragging)
			{
				_dragging = false;
				Capture = false;
				return;
			}
			if (e.Button != MouseButtons.Left) return;
			var p = LPoint(e);
			var idx = HitRow(p);
			if (idx >= 0)
			{
				var item = Items[idx];
				if ((BookRect(idx, LW).Contains(p) && item.CanBookNow) || item.CanBookNow)
					BookClicked?.Invoke(item);
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			_scroll -= e.Delta / 120f * RowH * 2.5f;
			ClampScroll();
			Invalidate();
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			ClampScroll();
		}

		#endregion

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			if (IsLoading)
			{
				DrawCenterState(g, w, h, t, true, "正在查询余票…", "正在连接 12306，请稍候");
				return;
			}
			if (Items.Count == 0)
			{
				if (!string.IsNullOrEmpty(ErrorText))
					DrawCenterState(g, w, h, t, false, "查询未成功", ErrorText);
				else
					DrawCenterState(g, w, h, t, false, EmptyTitle, EmptySubtitle);
				return;
			}
			for (var i = 0; i < Items.Count; i++)
			{
				var r = RowRect(i, w);
				if (r.Bottom < 0 || r.Y > h) continue;
				DrawRow(g, Items[i], i, r, t);
			}
			DrawScrollbar(g, w, h, t);
		}

		void DrawCenterState(Graphics g, float w, float h, Theme t, bool loading, string title, string subtitle)
		{
			var cy = h / 2f - 36f;
			var cx = w / 2f;
			if (loading)
			{
				var d = 34f;
				var rect = new RectangleF(cx - d / 2f, cy - d / 2f, d, d);
				using (var pen = new Pen(ModernButton.Blend(t.Primary, t.WindowBg, 0.78f), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
					g.DrawArc(pen, rect, 0, 360);
				using (var pen = new Pen(t.Primary, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
					g.DrawArc(pen, rect, _angle, 100);
			}
			else
			{
				var circle = new RectangleF(cx - 30f, cy - 30f, 60f, 60f);
				Gfx.FillRound(g, t.PrimarySoft, circle, 30f);
				Gfx.Text(g, string.IsNullOrEmpty(ErrorText) ? "\uE721" : "\uE783", Ui.Font(24f, FontStyle.Regular, Ui.FontIcon), string.IsNullOrEmpty(ErrorText) ? t.Primary : t.Danger, new RectangleF(circle.X, circle.Y - 1f, circle.Width, circle.Height), StringAlignment.Center, StringAlignment.Center);
			}
			Gfx.Text(g, title, Ui.Font(15f, FontStyle.Bold), loading ? t.Text : (string.IsNullOrEmpty(ErrorText) ? t.Text : t.Danger), new RectangleF(30, cy + 40, w - 60, 26), StringAlignment.Center, StringAlignment.Center);
			Gfx.Text(g, subtitle, Ui.Font(12.5f), t.SubText, new RectangleF(40, cy + 68, w - 80, 44), StringAlignment.Center, StringAlignment.Near, true);
		}

		void DrawScrollbar(Graphics g, float w, float h, Theme t)
		{
			if (MaxScroll <= 0) return;
			var trackY = 8f;
			var trackH = h - 16f;
			var thumbH = Math.Max(36f, trackH * h / ContentHeight);
			var thumbY = trackY + (trackH - thumbH) * (_scroll / MaxScroll);
			var x = w - Pad - ScrollW;
			Gfx.FillRound(g, Blend(t.Track, t.WindowBg, 0.35f), new RectangleF(x, trackY, ScrollW, trackH), ScrollW / 2f);
			Gfx.FillRound(g, _dragging ? t.ScrollThumbHover : t.ScrollThumb, new RectangleF(x, thumbY, ScrollW, thumbH), ScrollW / 2f);
		}

		void DrawRow(Graphics g, TrainTicket item, int index, RectangleF r, Theme t)
		{
			var hovered = index == _hoverIndex;
			var bg = hovered ? t.CardHover : t.CardBg;
			var border = hovered ? Blend(t.CardBorder, t.Primary, 0.55f) : t.CardBorder;
			Gfx.FillAndDrawRound(g, bg, border, r, 12f, 1f);

			var x = r.X + 18f;
			var cy = r.Y;

			// ---------- 车次 ----------
			var codeFont = Ui.Font(20f, FontStyle.Bold, Ui.FontLatin);
			var codeSize = Gfx.Measure(g, item.Code, codeFont).Width;
			Gfx.Text(g, item.Code, codeFont, t.Text, new RectangleF(x, cy + 12f, 90, 28), StringAlignment.Near, StringAlignment.Center);
			var bx = x + codeSize + 8f;
			if (item.IsStartStation)
			{
				var f = Ui.Font(10.5f, FontStyle.Regular);
				Gfx.Pill(g, t.PrimarySoft, Color.Transparent, t.PrimarySoftText, "始发", f, bx, cy + 17f, 18f, 5f, 4f);
				bx += Gfx.PillWidth(g, "始发", f, 5f) + 4f;
			}
			foreach (var badge in item.Badges)
			{
				var f = Ui.Font(10.5f, FontStyle.Regular);
				Gfx.Pill(g, t.SuccessSoft, t.SuccessBorder, t.Success, badge, f, bx, cy + 17f, 18f, 5f, 4f);
				bx += Gfx.PillWidth(g, badge, f, 5f) + 4f;
			}

			Gfx.Text(g, item.FromName + " → " + item.ToName, Ui.Font(12f), t.SubText, new RectangleF(x, cy + 44f, Math.Max(150f, bx - x - 4f), 22), StringAlignment.Near, StringAlignment.Center, true);

			// ---------- 时间 ----------
			var timeFont = Ui.Font(20f, FontStyle.Bold, Ui.FontLatin);
			// 动态计算时间块的起始位置，避免与车次标签重叠
			var timeMinX = item.ArriveDayOffset > 0 ? 262f : 246f;
			var tx = r.X + Math.Max(timeMinX, bx - r.X + 10f);
			Gfx.Text(g, item.StartTime, timeFont, t.Text, new RectangleF(tx, cy + 12f, 70, 28), StringAlignment.Near, StringAlignment.Center);
			Gfx.Text(g, item.Duration, Ui.Font(11.5f), t.Muted, new RectangleF(tx + 66f, cy + 10f, 76, 16), StringAlignment.Center, StringAlignment.Center);

			// 箭头
			var lineY = cy + 42f;
			var lineStart = tx + 74f;
			var lineEnd = tx + 136f;
			using (var pen = new Pen(Blend(t.Muted, t.CardBg, 0.35f), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
			{
				g.DrawLine(pen, lineStart, lineY, lineEnd, lineY);
				g.DrawLine(pen, lineEnd - 5f, lineY - 4f, lineEnd, lineY);
				g.DrawLine(pen, lineEnd - 5f, lineY + 4f, lineEnd, lineY);
			}
			// 小圆点
			using (var brush = new SolidBrush(Blend(t.Muted, t.CardBg, 0.2f)))
			{
				g.FillEllipse(brush, lineStart - 2.5f, lineY - 2.5f, 5, 5);
			}

			var arriveX = tx + 144f;
			var arriveSize = Gfx.Measure(g, item.ArriveTime, timeFont).Width;
			Gfx.Text(g, item.ArriveTime, timeFont, t.Text, new RectangleF(arriveX, cy + 12f, 70, 28), StringAlignment.Near, StringAlignment.Center);
			var offset = item.ArriveDayOffset;
			if (offset > 0)
			{
				Gfx.Text(g, "+" + offset + "天", Ui.Font(10.5f, FontStyle.Bold, Ui.FontLatin), t.Warn, new RectangleF(arriveX + arriveSize + 1f, cy + 12f, 28, 16), StringAlignment.Near, StringAlignment.Center);
			}

			// ---------- 席别余票 ----------
			var sx = arriveX + 74f + (offset > 0 ? 22f : 0f);
			var bookRect = BookRect(index, LW);
			var seatsRight = bookRect.X - 12f;
			var pillFont = Ui.Font(11.5f);
			var pillH = 24f;
			var py = cy + 14f;
			var px = sx;
			var anyDrawn = false;
			var hasTicket = item.HasTicket;

			if (hasTicket)
			{
				foreach (var seat in item.Seats)
				{
					if (!seat.HasTicket) continue;
					var text = seat.IsStanding ? (seat.Name + " " + seat.CountText) : (seat.Name + " " + seat.CountText);
					var pw = Gfx.PillWidth(g, text, pillFont, 8f);
					if (px + pw > seatsRight)
					{
						px = sx;
						py += pillH + 6f;
					}
					if (py + pillH > r.Bottom - 10f) break;
					Gfx.FillAndDrawRound(g, t.SuccessSoft, t.SuccessBorder, new RectangleF(px, py, pw, pillH), 7f, 1f);
					Gfx.Text(g, text, pillFont, t.Success, new RectangleF(px, py - 0.5f, pw, pillH), StringAlignment.Center, StringAlignment.Center);
					px += pw + 6f;
					anyDrawn = true;
				}
			}
			else if (item.Houbu)
			{
				var text = "可候补";
				var pw = Gfx.PillWidth(g, text, pillFont, 10f);
				Gfx.FillAndDrawRound(g, t.InfoSoft, t.InfoBorder, new RectangleF(px, py, pw, pillH), 7f, 1f);
				Gfx.Text(g, text, pillFont, t.Info, new RectangleF(px, py - 0.5f, pw, pillH), StringAlignment.Center, StringAlignment.Center);
				anyDrawn = true;
			}

			if (!anyDrawn)
			{
				Gfx.Text(g, "暂无余票", Ui.Font(12f), t.Muted, new RectangleF(sx, cy + 12f, 140, 28), StringAlignment.Near, StringAlignment.Center);
			}

			// ---------- 预订按钮 ----------
			var buttonHovered = hovered && _hoverBook;
			if (item.CanBookNow)
			{
				var fill = buttonHovered ? t.PrimaryHover : t.Primary;
				Gfx.FillRound(g, fill, bookRect, 9f);
				Gfx.Text(g, "预订", Ui.Font(13f, FontStyle.Bold), t.OnPrimary, new RectangleF(bookRect.X, bookRect.Y - 0.5f, bookRect.Width, bookRect.Height), StringAlignment.Center, StringAlignment.Center);
			}
			else
			{
				string label;
				if (item.CanBuyRaw == "IS_TIME_NOT_BUY") label = "未开售";
				else if (item.CanBuyRaw != "Y") label = string.IsNullOrEmpty(item.ButtonText) || item.ButtonText == "预订" ? "不可订" : item.ButtonText;
				else if (!hasTicket) label = item.Houbu ? "候补" : "无票";
				else label = "不可订";
				Gfx.FillRound(g, t.ChipBg, bookRect, 9f);
				Gfx.Text(g, label, Ui.Font(12.5f, FontStyle.Regular), t.Muted, new RectangleF(bookRect.X, bookRect.Y - 0.5f, bookRect.Width, bookRect.Height), StringAlignment.Center, StringAlignment.Center);
			}
		}

		static Color Blend(Color a, Color b, float ratio) => ModernButton.Blend(a, b, ratio);

		protected override void Dispose(bool disposing)
		{
			if (disposing) _spinTimer.Dispose();
			base.Dispose(disposing);
		}
	}
}

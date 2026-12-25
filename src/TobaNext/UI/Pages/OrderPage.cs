using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using TobaNext.Core;
using TobaNext.UI.Controls;
using TobaNext.UI.Dialogs;

namespace TobaNext.UI.Pages
{
	/// <summary>订单页顶部车次信息卡片</summary>
	class OrderTrainCard : LogicalControl
	{
		public TrainTicket Train { get; set; }
		public DateTime Date { get; set; }
		public string FromName { get; set; }
		public string ToName { get; set; }

		protected override Color SurfaceColor => Theme.Current.WindowBg;

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			Gfx.FillAndDrawRound(g, t.CardBg, t.CardBorder, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 16f, 1f);
			if (Train == null) return;

			// 车次
			var codeFont = Ui.Font(26f, FontStyle.Bold, Ui.FontLatin);
			Gfx.Text(g, Train.Code, codeFont, t.Text, new RectangleF(24, 18, 110, 38), StringAlignment.Near, StringAlignment.Center);
			var codeW = Gfx.Measure(g, Train.Code, codeFont).Width;
			if (Train.IsStartStation)
				Gfx.Pill(g, t.PrimarySoft, Color.Transparent, t.PrimarySoftText, "始发", Ui.Font(10.5f), 24 + codeW + 8, 27, 18, 5, 4);

			Gfx.Text(g, Date.ToString("yyyy年M月d日") + " " + DateBox.WeekName(Date), Ui.Font(12.5f), t.Muted, new RectangleF(24, 58, 200, 22), StringAlignment.Near, StringAlignment.Center);

			// 路线与时间
			var x = Math.Max(220f, w * 0.24f);
			var timeFont = Ui.Font(24f, FontStyle.Bold, Ui.FontLatin);
			var nameFont = Ui.Font(12.5f);

			Gfx.Text(g, Train.StartTime, timeFont, t.Text, new RectangleF(x, 16, 80, 34), StringAlignment.Near, StringAlignment.Center);
			Gfx.Text(g, string.IsNullOrEmpty(FromName) ? Train.FromName : FromName, nameFont, t.SubText, new RectangleF(x, 54, 110, 22), StringAlignment.Near, StringAlignment.Center, true);

			var arrX = x + 330f;
			Gfx.Text(g, Train.ArriveTime, timeFont, t.Text, new RectangleF(arrX, 16, 80, 34), StringAlignment.Near, StringAlignment.Center);
			var off = Train.ArriveDayOffset;
			if (off > 0)
				Gfx.Text(g, "+" + off + "天", Ui.Font(10.5f, FontStyle.Bold, Ui.FontLatin), t.Warn, new RectangleF(arrX + 76, 18, 34, 18), StringAlignment.Near, StringAlignment.Center);
			Gfx.Text(g, string.IsNullOrEmpty(ToName) ? Train.ToName : ToName, nameFont, t.SubText, new RectangleF(arrX, 54, 110, 22), StringAlignment.Near, StringAlignment.Center, true);

			var lineY = 40f;
			using (var pen = new Pen(ModernButton.Blend(t.Muted, t.CardBg, 0.35f), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
			{
				g.DrawLine(pen, x + 90, lineY, arrX - 22, lineY);
				g.DrawLine(pen, arrX - 28, lineY - 5, arrX - 22, lineY);
				g.DrawLine(pen, arrX - 28, lineY + 5, arrX - 22, lineY);
			}
			Gfx.Pill(g, t.ChipBg, Color.Transparent, t.SubText, "历时 " + Train.Duration, Ui.Font(11.5f), x + 128, lineY - 11, 22, 8, 6);

			// 右侧最低价
			var low = Train.LowestPrice;
			if (low > 0)
			{
				Gfx.Text(g, "¥" + FormatPrice(low) + " 起", Ui.Font(15f, FontStyle.Bold, Ui.FontLatin), t.Primary, new RectangleF(w - 160, 26, 136, 26), StringAlignment.Far, StringAlignment.Center);
				Gfx.Text(g, "当前查询结果最低票价", Ui.Font(11f), t.Muted, new RectangleF(w - 200, 52, 176, 20), StringAlignment.Far, StringAlignment.Center);
			}
		}

		public static string FormatPrice(decimal price)
		{
			return price == decimal.Truncate(price) ? ((int)price).ToString() : price.ToString("0.0");
		}
	}

	/// <summary>乘客选择列表</summary>
	class PassengerPickView : LogicalControl
	{
		const float RowH = 62f;
		public List<Passenger> Items { get; private set; } = new List<Passenger>();
		public HashSet<string> SelectedKeys { get; } = new HashSet<string>();
		public string EmptyText { get; set; } = "登录后自动加载常用联系人";
		public int MaxSelect { get; set; } = 5;
		public event Action SelectionChanged;
		int _hoverIndex = -1;

		protected override Color SurfaceColor => Theme.Current.CardBg;

		public static string KeyOf(Passenger p) => (p.Name ?? "") + "|" + (p.IdNo ?? "");

		public void SetItems(List<Passenger> items)
		{
			Items = items ?? new List<Passenger>();
			// 移除已不存在的选中项
			var valid = new HashSet<string>(Items.Select(KeyOf));
			SelectedKeys.RemoveWhere(k => !valid.Contains(k));
			Invalidate();
		}

		RectangleF RowRect(int i) => new RectangleF(8, 6 + i * RowH, LW - 16, RowH - 6);

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			var p = LPoint(e);
			var idx = -1;
			for (var i = 0; i < Items.Count; i++)
				if (RowRect(i).Contains(p)) idx = i;
			if (idx != _hoverIndex)
			{
				_hoverIndex = idx;
				Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
				Invalidate();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			_hoverIndex = -1;
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			var p = LPoint(e);
			for (var i = 0; i < Items.Count; i++)
			{
				if (!RowRect(i).Contains(p)) continue;
				var key = KeyOf(Items[i]);
				if (SelectedKeys.Contains(key))
					SelectedKeys.Remove(key);
				else if (SelectedKeys.Count < MaxSelect)
					SelectedKeys.Add(key);
				Invalidate();
				SelectionChanged?.Invoke();
				break;
			}
		}

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			if (Items.Count == 0)
			{
				Gfx.Text(g, EmptyText, Ui.Font(12.5f), t.Muted, new RectangleF(12, 0, w - 24, 84), StringAlignment.Center, StringAlignment.Center);
				return;
			}
			for (var i = 0; i < Items.Count; i++)
			{
				var p = Items[i];
				var r = RowRect(i);
				if (r.Y > h) break;
				var selected = SelectedKeys.Contains(KeyOf(p));
				var hovered = i == _hoverIndex;
				var bg = selected ? t.RowSelected : (hovered ? t.RowHover : t.CardBg);
				var border = selected ? t.Primary : (hovered ? t.CardBorder : Color.Transparent);
				if (bg != t.CardBg || border.A > 0)
					Gfx.FillAndDrawRound(g, bg, border, r, 12f, 1.2f);

				// 勾选框
				var box = new RectangleF(r.X + 14, r.Y + (r.Height - 18) / 2f, 18, 18);
				if (selected)
				{
					Gfx.FillRound(g, t.Primary, box, 5f);
					using (var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
					{
						g.DrawLines(pen, new[]
						{
							new PointF(box.X + 4.4f, box.Y + 9.4f),
							new PointF(box.X + 7.8f, box.Y + 13f),
							new PointF(box.X + 14f, box.Y + 5.4f)
						});
					}
				}
				else
				{
					Gfx.FillAndDrawRound(g, t.CardBg, hovered ? t.Primary : t.InputBorder, box, 5f, 1.4f);
				}

				// 姓名 + 类型
				var nameX = r.X + 44;
				var nameFont = Ui.Font(14.5f, FontStyle.Bold);
				Gfx.Text(g, p.Name, nameFont, t.Text, new RectangleF(nameX, r.Y + 10, 120, 24), StringAlignment.Near, StringAlignment.Center, true);
				var nw = Math.Min(120, Gfx.Measure(g, p.Name, nameFont).Width);
				var typeText = string.IsNullOrEmpty(p.TypeName) ? "成人" : p.TypeName;
				Gfx.Pill(g, t.ChipBg, Color.Transparent, t.SubText, typeText, Ui.Font(10.5f), nameX + nw + 8, r.Y + 13, 18, 6, 4);
				if (p.IsSelf)
					Gfx.Pill(g, t.PrimarySoft, Color.Transparent, t.PrimarySoftText, "本人", Ui.Font(10.5f), nameX + nw + 8 + Gfx.PillWidth(g, typeText, Ui.Font(10.5f), 6) + 4, r.Y + 13, 18, 6, 4);

				// 证件
				Gfx.Text(g, (string.IsNullOrEmpty(p.IdTypeName) ? "居民身份证" : p.IdTypeName) + "  " + p.MaskedIdNo, Ui.Font(12f), t.SubText, new RectangleF(nameX, r.Y + 33, r.Width - 60, 20), StringAlignment.Near, StringAlignment.Center, true);
			}
		}
	}

	/// <summary>席别选择行</summary>
	class SeatOptionRow : LogicalControl
	{
		bool _hover;
		public SeatOffer Seat { get; set; }
		public bool Selected { get; set; }
		public event EventHandler Chosen;

		public SeatOptionRow()
		{
			Cursor = Cursors.Hand;
		}

		protected override Color SurfaceColor => Theme.Current.CardBg;

		protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
		protected override void OnClick(EventArgs e) { Chosen?.Invoke(this, EventArgs.Empty); base.OnClick(e); }

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			if (Seat == null) return;
			var r = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
			var border = Selected ? t.Primary : (_hover ? ModernButton.Blend(t.CardBorder, t.Primary, 0.5f) : t.CardBorder);
			Gfx.FillAndDrawRound(g, Selected ? t.RowSelected : (_hover ? t.CardHover : t.CardBg), border, r, 11f, Selected ? 1.6f : 1f);

			// 单选圆点
			var cx = 20f;
			var cy = h / 2f;
			if (Selected)
			{
				using (var brush = new SolidBrush(t.Primary))
					g.FillEllipse(brush, cx - 8, cy - 8, 16, 16);
				using (var brush = new SolidBrush(Color.White))
					g.FillEllipse(brush, cx - 3.2f, cy - 3.2f, 6.4f, 6.4f);
			}
			else
			{
				using (var pen = new Pen(_hover ? t.Primary : t.InputBorder, 1.6f))
					g.DrawEllipse(pen, cx - 8, cy - 8, 16, 16);
			}

			Gfx.Text(g, Seat.IsStanding ? "无座" : Seat.Name, Ui.Font(14f, FontStyle.Bold), t.Text, new RectangleF(40, 0, 120, h), StringAlignment.Near, StringAlignment.Center, true);

			// 余票
			var countText = Seat.Unlimited ? "余票充足" : "余票 " + Seat.Count + " 张";
			Gfx.Text(g, countText, Ui.Font(12f), Seat.HasTicket ? t.Success : t.Danger, new RectangleF(w - 190, 0, 100, h), StringAlignment.Far, StringAlignment.Center);

			if (Seat.Price > 0)
				Gfx.Text(g, "¥" + OrderTrainCard.FormatPrice(Seat.Price), Ui.Font(15f, FontStyle.Bold, Ui.FontLatin), t.Text, new RectangleF(w - 86, 0, 72, h), StringAlignment.Far, StringAlignment.Center);
		}
	}

	/// <summary>下单日志与结果展示</summary>
	class OrderLogView : LogicalControl
	{
		public readonly List<string> Lines = new List<string>();
		public bool ResultVisible;
		public bool ResultSuccess;
		public string ResultTitle = "";
		public string ResultDetail = "";

		protected override Color SurfaceColor => Theme.Current.CardBg;

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			var y = 0f;
			if (ResultVisible)
			{
				var boxH = 78f;
				var bg = ResultSuccess ? t.SuccessSoft : t.DangerSoft;
				var bd = ResultSuccess ? t.SuccessBorder : t.DangerBorder;
				var fg = ResultSuccess ? t.Success : t.Danger;
				Gfx.FillAndDrawRound(g, bg, bd, new RectangleF(0.5f, 0.5f, w - 1f, boxH), 12f, 1f);
				Gfx.Text(g, ResultSuccess ? "\uE73E" : "\uE7BA", Ui.Font(18f, FontStyle.Regular, Ui.FontIcon), fg, new RectangleF(14, 12, 26, 30), StringAlignment.Center, StringAlignment.Center);
				Gfx.Text(g, ResultTitle, Ui.Font(14f, FontStyle.Bold), fg, new RectangleF(46, 10, w - 60, 28), StringAlignment.Near, StringAlignment.Center, true);
				Gfx.TextWrapped(g, ResultDetail, Ui.Font(12f), t.SubText, new RectangleF(46, 36, w - 60, boxH - 40));
				y = boxH + 10f;
			}

			// 日志（倒序显示最近的在上面？保持顺序，超过高度时显示后几条）
			var lineH = 22f;
			var maxLines = Math.Max(0, (int)((h - y) / lineH));
			var start = Math.Max(0, Lines.Count - maxLines);
			var lastY = y;
			for (var i = start; i < Lines.Count; i++)
			{
				var line = Lines[i];
				var isError = line.Contains("失败");
				using (var brush = new SolidBrush(isError ? t.Danger : t.Muted))
					g.FillEllipse(brush, 6, lastY + 8, 5, 5);
				Gfx.Text(g, line, Ui.Font(12f), isError ? t.Danger : t.SubText, new RectangleF(18, lastY, w - 22, lineH), StringAlignment.Near, StringAlignment.Center, true);
				lastY += lineH;
			}
			if (Lines.Count == 0 && !ResultVisible)
			{
				Gfx.Text(g, "提交订单后，这里会显示每一步的执行结果", Ui.Font(12f), t.Muted, new RectangleF(0, 0, w, 60), StringAlignment.Center, StringAlignment.Center, true);
			}
		}
	}

	/// <summary>
	/// 订单提交页
	/// </summary>
	class OrderPage : PageBase
	{
		TrainTicket _train;
		DateTime _date;
		Station _from, _to;

		readonly ModernButton _backBtn;
		readonly OrderTrainCard _trainCard;
		readonly RoundedPanel _leftCard, _rightCard;
		readonly Label _passengerTitle, _seatTitle, _tipLabel, _loginHint;
		readonly ModernButton _refreshPassengersBtn, _loginBtn, _submitBtn, _payBtn;
		readonly PassengerPickView _passengerView;
		readonly OrderLogView _logView;
		readonly List<SeatOptionRow> _seatRows = new List<SeatOptionRow>();

		SeatOffer _selectedSeat;
		bool _submitting;
		CancellationTokenSource _cts;
		string _lastOrderId = "";

		public OrderPage()
		{
			PageTitle = "提交订单";
			PageSubtitle = "确认乘车人与席别";

			_backBtn = new ModernButton { Text = "返回查询", Glyph = "\uE72B", Kind = ButtonKind.Ghost, GlyphPx = 12f, FontPx = 13f, Bold = false, Radius = 9f };
			_backBtn.Click += (s, e) => Host?.NavigateToQuery();

			_trainCard = new OrderTrainCard();

			_leftCard = new RoundedPanel { Radius = 16f, BackColor = Theme.Current.WindowBg };
			_rightCard = new RoundedPanel { Radius = 16f, BackColor = Theme.Current.WindowBg };

			_passengerTitle = MakeTitleLabel("选择乘客");
			_refreshPassengersBtn = new ModernButton { Text = "刷新", Glyph = "\uE72C", Kind = ButtonKind.Ghost, GlyphPx = 11f, FontPx = 12f, Bold = false, Radius = 8f };
			_refreshPassengersBtn.Click += async (s, e) => await RefreshPassengersAsync(true);
			_passengerView = new PassengerPickView { BackColor = Theme.Current.CardBg };
			_passengerView.SelectionChanged += () => UpdatePassengerTitle();

			_loginHint = new Label
			{
				Text = "登录后即可选择常用联系人并提交订单",
				AutoSize = false,
				TextAlign = ContentAlignment.MiddleCenter,
				BackColor = Theme.Current.CardBg,
				ForeColor = Theme.Current.Muted,
				Font = Ui.FontDevice(12.5f),
			};
			_loginBtn = new ModernButton { Text = "扫码登录", Glyph = "\uE8D4", Kind = ButtonKind.Primary, GlyphPx = 13f };
			_loginBtn.Click += (s, e) => Host?.ShowLoginDialog();

			_leftCard.Controls.AddRange(new Control[] { _passengerTitle, _refreshPassengersBtn, _passengerView, _loginHint, _loginBtn });

			_seatTitle = MakeTitleLabel("选择席别");
			_tipLabel = new Label
			{
				Text = "提示：提交订单后将自动排队锁座，出票成功后请在 30 分钟内前往 12306 官网或 App 完成支付。学生票、儿童票等特殊票种请前往官网办理。",
				AutoSize = false,
				BackColor = Theme.Current.CardBg,
				ForeColor = Theme.Current.Muted,
				Font = Ui.FontDevice(11.5f),
			};
			_submitBtn = new ModernButton { Text = "提交订单", Glyph = "\uE7BF", Kind = ButtonKind.Primary, GlyphPx = 14f };
			_submitBtn.Click += async (s, e) => await SubmitAsync();
			_payBtn = new ModernButton { Text = "前往 12306 支付", Glyph = "\uE8AB", Kind = ButtonKind.Soft, GlyphPx = 13f, Visible = false };
			_payBtn.Click += (s, e) => Pay();
			_logView = new OrderLogView { BackColor = Theme.Current.CardBg };

			_rightCard.Controls.AddRange(new Control[] { _seatTitle, _tipLabel, _submitBtn, _payBtn, _logView });

			Controls.AddRange(new Control[] { _trainCard, _backBtn, _leftCard, _rightCard });

			AppSession.Current.LoginStateChanged += OnLoginStateChanged;
			AppSession.Current.PassengersChanged += OnPassengersChanged;
		}

		Label MakeTitleLabel(string text)
		{
			return new Label
			{
				Text = text,
				AutoSize = false,
				BackColor = Theme.Current.CardBg,
				ForeColor = Theme.Current.Text,
				Font = Ui.FontDevice(14f, FontStyle.Bold),
				TextAlign = ContentAlignment.MiddleLeft,
			};
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				AppSession.Current.LoginStateChanged -= OnLoginStateChanged;
				AppSession.Current.PassengersChanged -= OnPassengersChanged;
				_cts?.Cancel();
			}
			base.Dispose(disposing);
		}

		void OnLoginStateChanged()
		{
			if (IsDisposed) return;
			BeginInvoke(new Action(() =>
			{
				if (!AppSession.Current.IsLoggedIn) _logView.Lines.Clear();
				UpdateLoginState();
			}));
		}

		void OnPassengersChanged()
		{
			if (IsDisposed) return;
			BeginInvoke(new Action(UpdatePassengers));
		}

		public void SetTrain(TrainTicket train, DateTime date, Station from, Station to)
		{
			_train = train;
			_date = date;
			_from = from;
			_to = to;
			_selectedSeat = null;
			_lastOrderId = "";
			_submitting = false;

			_trainCard.Train = train;
			_trainCard.Date = date;
			_trainCard.FromName = from != null ? from.Name : train.FromName;
			_trainCard.ToName = to != null ? to.Name : train.ToName;
			_trainCard.Invalidate();

			_logView.Lines.Clear();
			_logView.ResultVisible = false;
			_logView.Invalidate();
			_payBtn.Visible = false;
			_submitBtn.SetState("提交订单", false, null);

			BuildSeatRows();
			UpdatePassengers();
			UpdateLoginState();
			LayoutChildren();
		}

		public override void OnActivated()
		{
			UpdatePassengers();
			UpdateLoginState();
		}

		void BuildSeatRows()
		{
			foreach (var row in _seatRows)
			{
				_rightCard.Controls.Remove(row);
				row.Dispose();
			}
			_seatRows.Clear();
			if (_train == null) return;

			var seats = _train.Seats.Where(s => s.HasTicket).ToList();
			if (seats.Count == 0) seats = _train.Seats.ToList();

			foreach (var seat in seats)
			{
				var row = new SeatOptionRow { Seat = seat, BackColor = Theme.Current.CardBg };
				var captured = seat;
				row.Chosen += (s, e) =>
				{
					if (!captured.HasTicket) return;
					_selectedSeat = captured;
					foreach (var r in _seatRows) { r.Selected = r.Seat == captured; r.Invalidate(); }
				};
				_seatRows.Add(row);
				_rightCard.Controls.Add(row);
			}

			// 默认选中第一个有票的席别（优先二等座/硬卧/硬座等常见席别）
			var preferred = seats.FirstOrDefault(s => s.HasTicket);
			if (preferred != null)
			{
				_selectedSeat = preferred;
				foreach (var r in _seatRows) { r.Selected = r.Seat == preferred; r.Invalidate(); }
			}
			LayoutChildren();
		}

		void UpdatePassengers()
		{
			var session = AppSession.Current;
			_passengerView.MaxSelect = 5;
			if (!session.IsLoggedIn)
			{
				_passengerView.SetItems(new List<Passenger>());
				_passengerView.EmptyText = "登录后自动加载常用联系人";
			}
			else if (session.Passengers.Count == 0)
			{
				_passengerView.SetItems(new List<Passenger>());
				_passengerView.EmptyText = "暂无常用联系人，请先在 12306 添加联系人";
			}
			else
			{
				_passengerView.EmptyText = "暂无常用联系人";
				_passengerView.SetItems(session.Passengers);
			}
			UpdatePassengerTitle();
		}

		void UpdatePassengerTitle()
		{
			var n = _passengerView.SelectedKeys.Count;
			_passengerTitle.Text = n > 0 ? $"选择乘客（已选 {n}/5）" : "选择乘客";
		}

		void UpdateLoginState()
		{
			var loggedIn = AppSession.Current.IsLoggedIn;
			_loginHint.Visible = !loggedIn;
			_loginBtn.Visible = !loggedIn;
			_refreshPassengersBtn.Visible = loggedIn;
			LoginLayout();
		}

		async Task RefreshPassengersAsync(bool manual)
		{
			if (!AppSession.Current.IsLoggedIn)
			{
				Host?.ShowToast("请先登录");
				return;
			}
			_refreshPassengersBtn.SetState("加载中…", true, null);
			var (ok, msg) = await AppSession.Current.RefreshPassengersAsync();
			if (IsDisposed) return;
			_refreshPassengersBtn.SetState("刷新", false, null);
			if (!ok)
				Host?.ShowToast("加载联系人失败：" + msg, true);
			else if (manual)
				Host?.ShowToast("常用联系人已更新（" + AppSession.Current.Passengers.Count + " 人）");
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

			_backBtn.Bounds = Ui.R(0, 0, 104, 34);
			_trainCard.Bounds = Ui.R(0, 44, W, 100);

			var top = 160f;
			var bodyH = Math.Max(200, H - top);
			var leftW = Math.Max(330f, Math.Min(430f, W * 0.40f));
			_leftCard.Bounds = Ui.R(0, top, leftW, bodyH);
			_rightCard.Bounds = Ui.R(leftW + 16, top, W - leftW - 16, bodyH);

			// 左侧
			var lw = leftW;
			_passengerTitle.Bounds = Ui.R(20, 14, lw - 110, 30);
			_refreshPassengersBtn.Bounds = Ui.R(lw - 84, 16, 66, 28);
			_passengerView.Bounds = Ui.R(8, 52, lw - 16, bodyH - 60);
			_loginHint.Bounds = Ui.R(24, bodyH / 2f - 60, lw - 48, 24);
			_loginBtn.Bounds = Ui.R((lw - 140) / 2f, bodyH / 2f - 24, 140, 40);

			// 右侧（坐标相对于右侧卡片本身）
			var rw = W - leftW - 16;
			_seatTitle.Bounds = Ui.R(20, 14, 200, 30);
			var y = 50f;
			foreach (var r in _seatRows)
			{
				r.Bounds = Ui.R(16, y, rw - 32, 46);
				y += 52f;
			}
			y += 4f;
			_tipLabel.Bounds = Ui.R(18, y, rw - 36, 54);
			y += 58f;
			_submitBtn.Bounds = Ui.R(16, y, rw - 32, 44);
			y += 54f;
			_payBtn.Bounds = Ui.R(16, y, rw - 32, 40);
			var logTop = y + (_payBtn.Visible ? 50f : 0f);
			_logView.Bounds = Ui.R(18, logTop, rw - 36, Math.Max(40, bodyH - logTop - 14));
		}

		void LoginLayout()
		{
			var bodyH = _leftCard.Height / Ui.S;
			var lw = _leftCard.Width / Ui.S;
			if (bodyH < 50 || lw < 100) return;
			_loginHint.Bounds = Ui.R(24, bodyH / 2f - 64, lw - 48, 24);
			_loginBtn.Bounds = Ui.R((lw - 140) / 2f, bodyH / 2f - 28, 140, 40);
			_loginHint.BringToFront();
			_loginBtn.BringToFront();
		}

		public override void ApplyTheme()
		{
			var t = Theme.Current;
			foreach (var p in new[] { _leftCard, _rightCard })
			{
				p.BackColor = t.WindowBg;
				p.FillColor = Color.Empty;
				p.BorderColor = Color.Empty;
			}
			foreach (var l in new[] { _passengerTitle, _seatTitle, _loginHint, _tipLabel })
			{
				l.BackColor = t.CardBg;
				l.ForeColor = l == _passengerTitle || l == _seatTitle ? t.Text : t.Muted;
			}
			foreach (var c in new Control[] { _passengerView, _logView }.Concat(_seatRows))
				c.BackColor = t.CardBg;
			base.ApplyTheme();
		}

		async Task SubmitAsync()
		{
			if (_submitting) return;
			if (_train == null)
			{
				Host?.ShowToast("没有选择车次");
				return;
			}
			if (!AppSession.Current.IsLoggedIn)
			{
				Host?.ShowToast("请先扫码登录");
				Host?.ShowLoginDialog();
				return;
			}
			var selectedPassengers = _passengerView.Items.Where(p => _passengerView.SelectedKeys.Contains(PassengerPickView.KeyOf(p))).ToList();
			if (selectedPassengers.Count == 0)
			{
				Host?.ShowToast("请至少选择一位乘客");
				return;
			}
			if (_selectedSeat == null || !_selectedSeat.HasTicket)
			{
				Host?.ShowToast("请选择有余票的席别");
				return;
			}

			_submitting = true;
			_lastOrderId = "";
			_submitBtn.SetState("正在提交…", true, null);
			_payBtn.Visible = false;
			_logView.Lines.Clear();
			_logView.ResultVisible = false;
			_logView.Invalidate();
			LayoutChildren();

			_cts = new CancellationTokenSource();
			Action<string> progress = line =>
			{
				if (IsDisposed || !IsHandleCreated) return;
				try
				{
					BeginInvoke(new Action(() =>
					{
						_logView.Lines.Add(line);
						_logView.Invalidate();
					}));
				}
				catch (Exception) { }
			};

			var result = await AppSession.Current.Orders.SubmitAsync(_train, _date, selectedPassengers, _selectedSeat, progress, _cts.Token);
			if (IsDisposed) return;

			_submitting = false;
			_submitBtn.SetState(result.Success ? "已出票" : "重新提交", result.Success, null);
			_logView.ResultVisible = true;
			_logView.ResultSuccess = result.Success;
			if (result.Success)
			{
				_lastOrderId = result.OrderId;
				_logView.ResultTitle = "订票成功 · 订单号 " + result.OrderId;
				_logView.ResultDetail = result.Message;
				_payBtn.Visible = true;
				Host?.ShowToast("订票成功！订单号 " + result.OrderId);
			}
			else
			{
				_logView.ResultTitle = "下单未完成";
				_logView.ResultDetail = result.Message;
				Host?.ShowToast("下单失败：" + result.Message, true);
				if (result.NeedLogin)
				{
					AppSession.Current.ReportSessionExpired();
				}
			}
			_logView.Invalidate();
			LayoutChildren();
		}

		void Pay()
		{
			if (string.IsNullOrEmpty(_lastOrderId)) return;
			try
			{
				Clipboard.SetText(_lastOrderId);
			}
			catch (Exception) { }
			Host?.ShowToast("订单号已复制，正在打开 12306 官网，请在浏览器中登录后支付");
			try
			{
				System.Diagnostics.Process.Start("https://kyfw.12306.cn/otn/payOrder/init");
			}
			catch (Exception ex)
			{
				AppLog.Warn("打开支付页面失败: " + ex.Message);
				Host?.ShowToast("无法打开浏览器，请手动访问 12306 官网支付", true);
			}
		}
	}
}

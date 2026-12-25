using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TobaNext.UI.Controls
{
	/// <summary>
	/// 出发日期选择弹层（展示预售期内全部日期：今天起 15 天）
	/// </summary>
	class CalendarPopup : PopupForm
	{
		readonly DateTime _min;
		readonly DateTime _max;
		readonly DateTime _selected;
		readonly DateGrid _grid;
		public event Action<DateTime> DateSelected;

		public CalendarPopup(DateTime selected, DateTime min, DateTime max)
		{
			_min = min.Date;
			_max = max.Date;
			_selected = selected.Date;

			var weeks = ((int)(_max - _min).TotalDays + (int)_min.DayOfWeek) / 7 + 1;
			var width = 7 * 46f + 24f;
			var height = 52f + 26f + weeks * 52f + 14f;
			ClientSize = new Size(Ui.Px(width), Ui.Px(height));
			BackColor = Theme.Current.CardBg;

			_grid = new DateGrid(_min, _max, _selected)
			{
				Location = Ui.P(12, 52 + 26),
				Size = new Size(Ui.Px(width - 24), Ui.Px(weeks * 52f)),
			};
			_grid.DateChosen += d =>
			{
				DateSelected?.Invoke(d);
				Close();
			};
			Controls.Add(_grid);
			Shown += (s, e) => Activate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			var g = e.Graphics;
			g.ScaleTransform(Ui.S, Ui.S);
			var t = Theme.Current;
			Gfx.Text(g, "选择出发日期", Ui.Font(14f, FontStyle.Bold), t.Text, new RectangleF(16, 12, 200, 30), StringAlignment.Near, StringAlignment.Center);
			Gfx.Pill(g, t.PrimarySoft, Color.Transparent, t.PrimarySoftText, "预售期 15 天", Ui.Font(10.5f), ClientSize.Width / Ui.S - 16 - 78, 17, 20, 8, 5);

			var weekdays = new[] { "日", "一", "二", "三", "四", "五", "六" };
			for (var i = 0; i < 7; i++)
			{
				Gfx.Text(g, weekdays[i], Ui.Font(11.5f), t.Muted, new RectangleF(12 + i * 46, 52, 46, 24), StringAlignment.Center, StringAlignment.Center);
			}
		}

		class DateGrid : LogicalControl
		{
			readonly DateTime _min, _max, _selected;
			readonly List<DateTime> _dates = new List<DateTime>();
			int _hover = -1;
			public event Action<DateTime> DateChosen;

			public DateGrid(DateTime min, DateTime max, DateTime selected)
			{
				_min = min;
				_max = max;
				_selected = selected;
				for (var d = min; d <= max; d = d.AddDays(1))
					_dates.Add(d);
				BackColor = Theme.Current.CardBg;
			}

			protected override Color SurfaceColor => Theme.Current.CardBg;

			RectangleF CellRect(int index)
			{
				var col = (int)_dates[index].DayOfWeek;
				var row = (index + (int)_min.DayOfWeek) / 7;
				return new RectangleF(col * 46f + 3f, row * 52f + 2f, 40f, 48f);
			}

			int Hit(PointF p)
			{
				for (var i = 0; i < _dates.Count; i++)
					if (CellRect(i).Contains(p)) return i;
				return -1;
			}

			protected override void OnMouseMove(MouseEventArgs e)
			{
				base.OnMouseMove(e);
				var idx = Hit(LPoint(e));
				if (idx != _hover)
				{
					_hover = idx;
					Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
					Invalidate();
				}
			}

			protected override void OnMouseLeave(EventArgs e)
			{
				base.OnMouseLeave(e);
				_hover = -1;
				Invalidate();
			}

			protected override void OnMouseDown(MouseEventArgs e)
			{
				base.OnMouseDown(e);
				var idx = Hit(LPoint(e));
				if (idx >= 0) DateChosen?.Invoke(_dates[idx]);
			}

			protected override void OnPaintLogical(Graphics g, float w, float h)
			{
				var t = Theme.Current;
				var today = DateTime.Today;
				for (var i = 0; i < _dates.Count; i++)
				{
					var d = _dates[i];
					var r = CellRect(i);
					var isSel = d == _selected;
					var isHover = i == _hover;
					if (isSel)
					{
						Gfx.FillRound(g, t.Primary, r, 10f);
					}
					else if (isHover)
					{
						Gfx.FillAndDrawRound(g, t.PrimarySoft, t.Primary, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 10f, 1.2f);
					}

					var fg = isSel ? t.OnPrimary : (isHover ? t.PrimarySoftText : t.Text);
					Gfx.Text(g, d.Day.ToString(), Ui.Font(15f, FontStyle.Bold, Ui.FontLatin), fg, new RectangleF(r.X, r.Y + 3, r.Width, 26), StringAlignment.Center, StringAlignment.Center);

					var sub = d == today ? "今天" : (d == today.AddDays(1) ? "明天" : (d == today.AddDays(2) ? "后天" : (d.Month + "月")));
					var subColor = isSel ? BlendColor(t.OnPrimary, t.Primary, 0.25f) : (isHover ? t.PrimarySoftText : t.Muted);
					Gfx.Text(g, sub, Ui.Font(10.5f), subColor, new RectangleF(r.X, r.Y + 25, r.Width, 16), StringAlignment.Center, StringAlignment.Center);
				}
			}

			static Color BlendColor(Color a, Color b, float ratio) => ModernButton.Blend(a, b, ratio);
		}
	}
}

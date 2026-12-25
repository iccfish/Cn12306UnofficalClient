using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

using TobaNext.Core;

namespace TobaNext.UI.Controls
{
	/// <summary>
	/// 无边框圆角弹层基类
	/// </summary>
	class PopupForm : Form
	{
		[DllImport("dwmapi.dll")]
		static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

		public float Radius { get; set; } = 12f;

		public PopupForm()
		{
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.Manual;
			KeyPreview = true;
			DoubleBuffered = true;
			BackColor = Theme.Current.CardBg;
			Padding = new Padding(1);
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			try
			{
				var round = 2; // DWMWCP_ROUND
				DwmSetWindowAttribute(Handle, 33, ref round, 4);
				var corner = 2;
				DwmSetWindowAttribute(Handle, 16, ref corner, 4); // 旧版 Win11
			}
			catch (Exception)
			{
			}
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.Clear(Theme.Current.WindowBg);
			var t = Theme.Current;
			g.ScaleTransform(Ui.S, Ui.S);
			Gfx.FillAndDrawRound(g, t.CardBg, t.CardBorder, new RectangleF(0.5f, 0.5f, ClientSize.Width / Ui.S - 1f, ClientSize.Height / Ui.S - 1f), Radius, 1f);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Escape)
			{
				e.Handled = true;
				Close();
				return;
			}
			base.OnKeyDown(e);
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (keyData == Keys.Escape)
			{
				Close();
				return true;
			}
			return base.ProcessCmdKey(ref msg, keyData);
		}
	}

	/// <summary>
	/// 车站选择弹层：支持中文名 / 拼音 / 首字母 / 电报码搜索
	/// </summary>
	class StationPopup : PopupForm
	{
		const float WidthLogical = 320f;
		const float HeightLogical = 408f;
		readonly TextBox _input;
		readonly Label _placeholder;
		readonly StationResultList _list;
		public event Action<Station> StationSelected;

		public StationPopup(Station current)
		{
			ClientSize = new Size(Ui.Px(WidthLogical), Ui.Px(HeightLogical));
			BackColor = Theme.Current.CardBg;

			_input = new TextBox
			{
				BorderStyle = BorderStyle.None,
				Font = Ui.FontDevice(14.5f),
				BackColor = Theme.Current.InputBg,
				ForeColor = Theme.Current.Text,
				Location = Ui.P(46, 23),
				Width = Ui.Px(256),
			};
			_input.TextChanged += (s, e) =>
			{
				_placeholder.Visible = _input.TextLength == 0;
				RefreshItems();
			};
			_input.KeyDown += Input_KeyDown;

			_placeholder = new Label
			{
				Text = "输入城市、拼音或电报码",
				AutoSize = false,
				BackColor = Theme.Current.InputBg,
				ForeColor = Theme.Current.Muted,
				Font = Ui.FontDevice(13.5f),
				Location = Ui.P(46, 23),
				Size = new Size(Ui.Px(256), Ui.Px(22)),
				TextAlign = ContentAlignment.MiddleLeft,
				Cursor = Cursors.IBeam,
			};
			_placeholder.Click += (s, e) => _input.Focus();

			_list = new StationResultList
			{
				Location = Ui.P(10, 64),
				Size = new Size(Ui.Px(WidthLogical - 20), Ui.Px(HeightLogical - 76)),
			};
			_list.ItemChosen += s => Pick(s);

			Controls.Add(_list);
			Controls.Add(_placeholder);
			Controls.Add(_input);
			_list.SendToBack();
			_input.BringToFront();
			_placeholder.BringToFront();

			RefreshItems();
			if (current != null)
			{
				// 初始定位到当前车站附近
				var idx = _list.Items.IndexOf(current);
				if (idx >= 0) _list.SelectedIndex = idx;
			}
			Shown += (s, e) =>
			{
				Activate();
				_input.Focus();
			};
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.ScaleTransform(Ui.S, Ui.S);
			var t = Theme.Current;

			// 搜索框
			var box = new RectangleF(12.5f, 12.5f, WidthLogical - 25f, 40f);
			Gfx.FillAndDrawRound(g, t.InputBg, _input.Focused ? t.Primary : t.InputBorder, box, 10f, _input.Focused ? 1.6f : 1f);
			Gfx.Text(g, "\uE721", Ui.Font(14f, FontStyle.Regular, Ui.FontIcon), t.Muted, new RectangleF(24f, 12.5f, 20f, 40f), StringAlignment.Center, StringAlignment.Center);

			// 底部分隔线
			using (var pen = new Pen(t.Divider, 1f))
				g.DrawLine(pen, 12f, 62f, WidthLogical - 12f, 62f);
		}

		void RefreshItems()
		{
			var items = StationService.Search(_input.Text, 40);
			_list.SetItems(items);
		}

		void Input_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Down)
			{
				_list.MoveSelection(1);
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Up)
			{
				_list.MoveSelection(-1);
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Enter)
			{
				var s = _list.SelectedItem;
				if (s != null) Pick(s);
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
		}

		void Pick(Station station)
		{
			if (station == null) return;
			StationSelected?.Invoke(station);
			Close();
		}

		class StationResultList : LogicalControl
		{
			const float RowH = 44f;
			public List<Station> Items { get; private set; } = new List<Station>();
			public event Action<Station> ItemChosen;
			int _hover = -1;
			int _selected = -1;
			float _scroll;

			public StationResultList()
			{
				BackColor = Theme.Current.CardBg;
			}

			protected override Color SurfaceColor => Theme.Current.CardBg;

			public int SelectedIndex
			{
				get => _selected;
				set { _selected = value; EnsureVisible(); Invalidate(); }
			}

			public Station SelectedItem => _selected >= 0 && _selected < Items.Count ? Items[_selected] : null;

			public void SetItems(List<Station> items)
			{
				Items = items ?? new List<Station>();
				_selected = Items.Count > 0 ? 0 : -1;
				_hover = -1;
				_scroll = 0;
				Invalidate();
			}

			public void MoveSelection(int delta)
			{
				if (Items.Count == 0) return;
				_selected = Math.Max(0, Math.Min(Items.Count - 1, _selected + delta));
				EnsureVisible();
				Invalidate();
			}

			void EnsureVisible()
			{
				if (_selected < 0) return;
				var top = _selected * RowH;
				if (top < _scroll) _scroll = top;
				if (top + RowH > _scroll + LH) _scroll = top + RowH - LH;
				_scroll = Math.Max(0, Math.Min(Math.Max(0, Items.Count * RowH - LH), _scroll));
			}

			int HitRow(PointF p)
			{
				var idx = (int)Math.Floor((p.Y + _scroll) / RowH);
				return idx >= 0 && idx < Items.Count ? idx : -1;
			}

			protected override void OnMouseMove(MouseEventArgs e)
			{
				base.OnMouseMove(e);
				var idx = HitRow(LPoint(e));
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
				var idx = HitRow(LPoint(e));
				if (idx >= 0)
				{
					_selected = idx;
					ItemChosen?.Invoke(Items[idx]);
				}
			}

			protected override void OnMouseWheel(MouseEventArgs e)
			{
				base.OnMouseWheel(e);
				_scroll -= e.Delta / 120f * RowH * 2;
				_scroll = Math.Max(0, Math.Min(Math.Max(0, Items.Count * RowH - LH), _scroll));
				Invalidate();
			}

			protected override void OnPaintLogical(Graphics g, float w, float h)
			{
				var t = Theme.Current;
				if (Items.Count == 0)
				{
					Gfx.Text(g, "没有找到匹配的车站", Ui.Font(12.5f), t.Muted, new RectangleF(0, 0, w, h), StringAlignment.Center, StringAlignment.Center);
					return;
				}
				for (var i = 0; i < Items.Count; i++)
				{
					var y = i * RowH - _scroll;
					if (y + RowH < 0 || y > h) continue;
					if (i == _hover || i == _selected)
					{
						Gfx.FillRound(g, i == _hover ? t.RowHover : t.RowSelected, new RectangleF(4, y + 2, w - 8, RowH - 4), 9f);
					}
					var s = Items[i];
					var nameFont = Ui.Font(14f, FontStyle.Bold);
					Gfx.Text(g, s.Name, nameFont, t.Text, new RectangleF(16, y, 130, RowH), StringAlignment.Near, StringAlignment.Center, true);

					// 右侧：拼音 + 电报码
					var rightFont = Ui.Font(11.5f);
					Gfx.Text(g, s.Code, rightFont, t.Muted, new RectangleF(w - 58, y, 44, RowH), StringAlignment.Far, StringAlignment.Center);
					if (!string.IsNullOrEmpty(s.Pinyin))
						Gfx.Text(g, s.Pinyin, rightFont, t.Muted, new RectangleF(146, y, w - 210, RowH), StringAlignment.Far, StringAlignment.Center, true);
				}
			}
		}
	}
}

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
	/// <summary>
	/// 页面基类
	/// </summary>
	class PageBase : UserControl
	{
		public string PageTitle { get; protected set; } = "";
		public string PageSubtitle { get; protected set; } = "";

		protected MainForm Host => FindForm() as MainForm;

		protected float LW => ClientSize.Width / Ui.S;
		protected float LH => ClientSize.Height / Ui.S;

		public PageBase()
		{
			DoubleBuffered = true;
			BackColor = Theme.Current.WindowBg;
		}

		public virtual void OnActivated()
		{
		}

		public virtual void ApplyTheme()
		{
			BackColor = Theme.Current.WindowBg;
			Invalidate(true);
		}
	}

	/// <summary>车站选择框（卡片内）</summary>
	class StationBox : LogicalControl
	{
		bool _hover;
		public string Label { get; set; } = "出发站";
		public Station Station { get; set; }
		public event EventHandler StationClicked;

		public StationBox()
		{
			Cursor = Cursors.Hand;
		}

		protected override Color SurfaceColor => Theme.Current.CardBg;

		protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
		protected override void OnClick(EventArgs e) { StationClicked?.Invoke(this, EventArgs.Empty); base.OnClick(e); }

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
			Gfx.FillAndDrawRound(g, _hover ? t.CardHover : t.InputBg, _hover ? t.Primary : t.InputBorder, rect, 12f, _hover ? 1.5f : 1f);
			Gfx.Text(g, Label, Ui.Font(11.5f), t.Muted, new RectangleF(16, 10, w - 44, 18), StringAlignment.Near, StringAlignment.Center);
			Gfx.Text(g, Station != null ? Station.Name : "请选择车站", Ui.Font(18f, FontStyle.Bold), Station != null ? t.Text : t.Muted, new RectangleF(16, 30, w - 48, 30), StringAlignment.Near, StringAlignment.Center, true);
			Gfx.Text(g, "\uE70D", Ui.Font(11f, FontStyle.Regular, Ui.FontIcon), t.Muted, new RectangleF(w - 32, 34, 20, 24), StringAlignment.Center, StringAlignment.Center);
		}
	}

	/// <summary>日期选择框（卡片内）</summary>
	class DateBox : LogicalControl
	{
		bool _hover;
		public string Label { get; set; } = "出发日期";
		public DateTime Date { get; set; } = DateTime.Today;
		public event EventHandler DateClicked;

		public DateBox()
		{
			Cursor = Cursors.Hand;
		}

		protected override Color SurfaceColor => Theme.Current.CardBg;

		protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
		protected override void OnClick(EventArgs e) { DateClicked?.Invoke(this, EventArgs.Empty); base.OnClick(e); }

		public static string WeekName(DateTime d)
		{
			return "周" + "日一二三四五六"[(int)d.DayOfWeek];
		}

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
			Gfx.FillAndDrawRound(g, _hover ? t.CardHover : t.InputBg, _hover ? t.Primary : t.InputBorder, rect, 12f, _hover ? 1.5f : 1f);
			Gfx.Text(g, Label, Ui.Font(11.5f), t.Muted, new RectangleF(16, 10, w - 44, 18), StringAlignment.Near, StringAlignment.Center);
			Gfx.Text(g, Date.Month + "月" + Date.Day + "日", Ui.Font(18f, FontStyle.Bold), t.Text, new RectangleF(16, 30, w - 48, 30), StringAlignment.Near, StringAlignment.Center, true);
			var tag = Date == DateTime.Today ? "今天" : (Date == DateTime.Today.AddDays(1) ? "明天" : (Date == DateTime.Today.AddDays(2) ? "后天" : WeekName(Date)));
			Gfx.Text(g, "\uE787", Ui.Font(11f, FontStyle.Regular, Ui.FontIcon), t.Muted, new RectangleF(w - 32, 34, 20, 24), StringAlignment.Center, StringAlignment.Center);
			_ = tag;
		}
	}

	/// <summary>
	/// 车票查询页
	/// </summary>
	class QueryPage : PageBase
	{
		const float SearchCardH = 108f;
		const float RowA = 122f;
		const float RowB = 164f;
		const float ListTop = 206f;
		const float ChipH = 30f;

		readonly RoundedPanel _searchCard;
		readonly StationBox _fromBox, _toBox;
		readonly GlyphButton _swapBtn;
		readonly DateBox _dateBox;
		readonly ModernButton _queryBtn;
		readonly List<FilterChip> _typeChips = new List<FilterChip>();
		readonly List<FilterChip> _timeChips = new List<FilterChip>();
		readonly List<FilterChip> _sortChips = new List<FilterChip>();
		readonly ToggleSwitch _onlyAvailableSwitch, _autoSwitch, _studentSwitch;
		readonly Label _onlyAvailableLabel, _autoLabel, _studentLabel;
		readonly TicketListView _list;
		readonly Timer _autoTimer;

		Station _from, _to;
		DateTime _date = DateTime.Today;
		bool _student;
		string _typeFilter = "全部";
		int _timeFilter = -1; // -1 全天，否则 0..3
		string _sort = "出发";
		bool _onlyAvailable;
		bool _autoRefresh;
		int _countdown;
		bool _querying;
		bool _hasQueried;
		string _lastQueryTime = "";
		string _lastQueryPath = "";
		int _totalCount;
		List<TrainTicket> _all = new List<TrainTicket>();

		public QueryPage()
		{
			PageTitle = "车票查询";
			PageSubtitle = "实时查询 12306 余票";
			BackColor = Theme.Current.WindowBg;

			var t = Theme.Current;
			_searchCard = new RoundedPanel { Radius = 16f, BackColor = t.WindowBg };

			_fromBox = new StationBox { Label = "出发站" };
			_toBox = new StationBox { Label = "到达站" };
			_swapBtn = new GlyphButton { Glyph = "\uE8AB", GlyphPx = 15f, Radius = 12f }; // 交换
			_dateBox = new DateBox { Label = "出发日期" };
			_queryBtn = new ModernButton { Text = "查询车票", Glyph = "\uE721", Kind = ButtonKind.Primary, GlyphPx = 14f };

			_fromBox.StationClicked += (s, e) => PickStation(true);
			_toBox.StationClicked += (s, e) => PickStation(false);
			_dateBox.DateClicked += (s, e) => PickDate();
			_swapBtn.Click += (s, e) => SwapStations();
			_queryBtn.Click += async (s, e) => await RunQueryAsync(true);

			_searchCard.Controls.AddRange(new Control[] { _fromBox, _swapBtn, _toBox, _dateBox, _queryBtn });

			// 车次类型
			foreach (var type in new[] { "全部", "高铁", "动车", "直达", "特快", "快速", "其他" })
			{
				var chip = new FilterChip { Text = type, Selected = type == _typeFilter };
				chip.Click += (s, e) =>
				{
					_typeFilter = chip.Text;
					foreach (var c in _typeChips) c.Selected = c == chip;
					ApplyFilter();
				};
				_typeChips.Add(chip);
			}

			// 出发时段
			var timeNames = new[] { "全天", "00-06", "06-12", "12-18", "18-24" };
			for (var i = 0; i < timeNames.Length; i++)
			{
				var idx = i - 1;
				var chip = new FilterChip { Text = timeNames[i], Selected = i == 0 };
				chip.Click += (s, e) =>
				{
					_timeFilter = idx;
					foreach (var c in _timeChips) c.Selected = c == chip;
					ApplyFilter();
				};
				_timeChips.Add(chip);
			}

			// 排序
			foreach (var sort in new[] { "出发", "历时", "价格" })
			{
				var chip = new FilterChip { Text = sort, Selected = sort == _sort };
				chip.Click += (s, e) =>
				{
					_sort = chip.Text;
					foreach (var c in _sortChips) c.Selected = c == chip;
					ApplyFilter();
				};
				_sortChips.Add(chip);
			}

			_onlyAvailableSwitch = new ToggleSwitch();
			_onlyAvailableSwitch.CheckedChanged += (s, e) => { _onlyAvailable = _onlyAvailableSwitch.Checked; ApplyFilter(); };
			_onlyAvailableLabel = MakeLabel("只看有票");

			_autoSwitch = new ToggleSwitch();
			_autoSwitch.CheckedChanged += (s, e) =>
			{
				_autoRefresh = _autoSwitch.Checked;
				AppSession.Current.Settings.AutoRefresh = _autoRefresh;
				_countdown = AppSession.Current.Settings.QueryIntervalSeconds;
				UpdateAutoLabel();
				if (_autoRefresh && !_querying && _hasQueried) _countdown = 1;
			};
			_autoLabel = MakeLabel("自动刷新");

			_studentSwitch = new ToggleSwitch();
			_studentSwitch.CheckedChanged += async (s, e) =>
			{
				_student = _studentSwitch.Checked;
				AppSession.Current.Settings.StudentDefault = _student;
				if (_hasQueried && !_querying) await RunQueryAsync(true);
			};
			_studentLabel = MakeLabel("学生票");

			_list = new TicketListView();
			_list.BookClicked += train => Host?.NavigateToOrder(train, _date, _from, _to);

			Controls.Add(_searchCard);
			foreach (var c in _typeChips) Controls.Add(c);
			foreach (var c in _timeChips) Controls.Add(c);
			foreach (var c in _sortChips) Controls.Add(c);
			Controls.Add(_onlyAvailableSwitch);
			Controls.Add(_onlyAvailableLabel);
			Controls.Add(_autoSwitch);
			Controls.Add(_autoLabel);
			Controls.Add(_studentSwitch);
			Controls.Add(_studentLabel);
			Controls.Add(_list);
			_studentSwitch.BringToFront();
			_studentLabel.BringToFront();
			_searchCard.SendToBack();

			_autoTimer = new Timer { Interval = 1000 };
			_autoTimer.Tick += AutoTimer_Tick;
			_autoTimer.Start();

			// 初始值
			var settings = AppSession.Current.Settings;
			_from = StationService.FindByName(settings.LastFrom) ?? StationService.FindByName("北京南");
			_to = StationService.FindByName(settings.LastTo) ?? StationService.FindByName("上海虹桥");
			if (_from != null && string.Equals(_from.Code, _to?.Code, StringComparison.OrdinalIgnoreCase))
				_to = StationService.FindByName("上海虹桥");
			_fromBox.Station = _from;
			_toBox.Station = _to;
			_dateBox.Date = _date;
			_student = settings.StudentDefault;
			_studentSwitch.Checked = _student;
			_autoRefresh = settings.AutoRefresh;
			_autoSwitch.Checked = _autoRefresh;
			_countdown = settings.QueryIntervalSeconds;
			UpdateAutoLabel();
		}

		Label MakeLabel(string text)
		{
			return new Label
			{
				Text = text,
				AutoSize = false,
				BackColor = Theme.Current.WindowBg,
				ForeColor = Theme.Current.SubText,
				Font = Ui.FontDevice(12.5f),
				TextAlign = ContentAlignment.MiddleLeft,
			};
		}

		public override void ApplyTheme()
		{
			var t = Theme.Current;
			_searchCard.BackColor = t.WindowBg;
			_searchCard.FillColor = Color.Empty;
			_searchCard.BorderColor = Color.Empty;
			foreach (var l in new[] { _onlyAvailableLabel, _autoLabel, _studentLabel })
			{
				l.BackColor = t.WindowBg;
				l.ForeColor = t.SubText;
			}
			base.ApplyTheme();
		}

		public override void OnActivated()
		{
			// 第一次进入页面时预取 12306 查询路径，查询更快
			if (!_hasQueried && !_querying)
			{
				var _ = AppSession.Current.Tickets.InitAsync();
			}
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			LayoutChildren();
		}

		void LayoutChildren()
		{
			var W = LW;
			if (W < 100) return;

			// 搜索卡片
			_searchCard.Bounds = Ui.R(0, 0, W, SearchCardH);
			var qbW = 132f;
			var qx = W - 18 - qbW;
			_queryBtn.Bounds = Ui.R(qx, 30, qbW, 48);

			const float gap = 8f;
			const float start = 18f;
			const float swapW = 40f;
			const float dateW = 168f;
			// 学生票控件位于查询按钮左侧，搜索字段区域在其左侧结束
			var stuSwitchX = qx - 16 - 42;
			var stuLabelX = stuSwitchX - 6 - 52;
			var fieldEnd = stuLabelX - 12;
			var area = fieldEnd - start - swapW - dateW - gap * 3;
			var boxW = Math.Max(110f, area / 2f);
			var x = start;
			_fromBox.Bounds = Ui.R(x, 18, boxW, 72);
			x += boxW + gap;
			_swapBtn.Bounds = Ui.R(x, 34, swapW, 40);
			x += swapW + gap;
			_toBox.Bounds = Ui.R(x, 18, boxW, 72);
			x += boxW + gap;
			_dateBox.Bounds = Ui.R(x, 18, dateW, 72);

			// 行 A：车次类型
			var cx = 0f;
			foreach (var c in _typeChips)
			{
				var w = c.PreferredWidth();
				c.Bounds = Ui.R(cx, RowA, w, ChipH);
				cx += w + 8f;
			}
			_onlyAvailableSwitch.Bounds = Ui.R(W - 42, RowA + 3, 42, 24);
			_onlyAvailableLabel.Bounds = Ui.R(W - 42 - 8 - 62, RowA, 62, ChipH);

			// 学生票开关放搜索卡片内查询按钮左侧
			_studentSwitch.Bounds = Ui.R(stuSwitchX, 42, 42, 24);
			_studentLabel.Bounds = Ui.R(stuLabelX, 42, 52, 24);

			// 行 B：时段 + 排序 + 自动刷新
			cx = 0f;
			foreach (var c in _timeChips)
			{
				var w = c.PreferredWidth();
				c.Bounds = Ui.R(cx, RowB, w, ChipH);
				cx += w + 8f;
			}

			_autoSwitch.Bounds = Ui.R(W - 42, RowB + 3, 42, 24);
			_autoLabel.Bounds = Ui.R(W - 42 - 6 - 92, RowB, 92, ChipH);
			_autoLabel.TextAlign = ContentAlignment.MiddleRight;
			var sx = _autoLabel.Left / Ui.S - 18f;
			for (var i = _sortChips.Count - 1; i >= 0; i--)
			{
				var c = _sortChips[i];
				var w = c.PreferredWidth();
				sx -= w;
				c.Bounds = Ui.R(sx, RowB, w, ChipH);
				sx -= 8f;
			}

			// 列表
			_list.Bounds = Ui.R(0, ListTop, W, Math.Max(50, LH - ListTop));
		}

		void UpdateAutoLabel()
		{
			if (_autoRefresh)
			{
				var s = AppSession.Current.Settings.QueryIntervalSeconds;
				_autoLabel.Text = _countdown > 0 && _countdown <= s ? "自动刷新 " + _countdown + "s" : "自动刷新";
			}
			else
			{
				_autoLabel.Text = "自动刷新";
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			e.Graphics.Clear(Theme.Current.WindowBg);
		}

		async void AutoTimer_Tick(object sender, EventArgs e)
		{
			if (!_autoRefresh) return;
			if (_countdown > 0) _countdown--;
			UpdateAutoLabel();
			if (_countdown <= 0 && !_querying)
			{
				_countdown = AppSession.Current.Settings.QueryIntervalSeconds;
				if (_from != null && _to != null)
					await RunQueryAsync(false);
			}
		}

		void SwapStations()
		{
			if (_from == null || _to == null) return;
			var tmp = _from;
			_from = _to;
			_to = tmp;
			_fromBox.Station = _from;
			_toBox.Station = _to;
			Invalidate(true);
		}

		void PickStation(bool isFrom)
		{
			using (var popup = new StationPopup(isFrom ? _from : _to))
			{
				var screen = (isFrom ? _fromBox : _toBox).PointToScreen(Point.Empty);
				popup.Location = new Point(screen.X, screen.Y + (isFrom ? _fromBox : _toBox).Height + Ui.Px(4));
				popup.StationSelected += st =>
				{
					if (isFrom)
					{
						_from = st;
						_fromBox.Station = st;
					}
					else
					{
						_to = st;
						_toBox.Station = st;
					}
					SaveLastStations();
					Invalidate(true);
				};
				popup.ShowDialog(FindForm());
			}
		}

		void PickDate()
		{
			var today = DateTime.Today;
			using (var popup = new CalendarPopup(_date, today, today.AddDays(14)))
			{
				var screen = _dateBox.PointToScreen(Point.Empty);
				popup.Location = new Point(screen.X, screen.Y + _dateBox.Height + Ui.Px(4));
				popup.DateSelected += d =>
				{
					_date = d;
					_dateBox.Date = d;
					Invalidate(true);
				};
				popup.ShowDialog(FindForm());
			}
		}

		void SaveLastStations()
		{
			var s = AppSession.Current.Settings;
			if (_from != null) s.LastFrom = _from.Name;
			if (_to != null) s.LastTo = _to.Name;
			s.Save();
		}

		async Task RunQueryAsync(bool manual)
		{
			if (_querying) return;
			if (_from == null || _to == null)
			{
				Host?.ShowToast("请先选择出发站和到达站");
				return;
			}
			if (_from.Code == _to.Code)
			{
				Host?.ShowToast("出发站和到达站不能相同");
				return;
			}
			if (_date < DateTime.Today)
			{
				_date = DateTime.Today;
				_dateBox.Date = _date;
				_dateBox.Invalidate();
			}

			_querying = true;
			_hasQueried = true;
			_list.SetLoading(true);
			Host?.SetStatus(manual ? "正在查询余票…" : "自动刷新中…");
			if (manual) SaveLastStations();

			var from = _from;
			var to = _to;
			var date = _date;
			var student = _student;
			var result = await AppSession.Current.Tickets.QueryAsync(from.Code, to.Code, date, student);

			_querying = false;
			if (IsDisposed) return;

			if (result.Success)
			{
				_all = result.Trains;
				_totalCount = _all.Count;
				_lastQueryPath = result.QueryUrl ?? "";
				_lastQueryTime = DateTime.Now.ToString("HH:mm:ss");
				_list.SetError("");
				ApplyFilter();
				Host?.SetStatus($"共 {_totalCount} 趟车次 · 更新于 {_lastQueryTime}" + (_student ? " · 学生票" : "") + " · 接口 " + result.QueryUrl);
			}
			else
			{
				_list.SetLoading(false);
				if (_all.Count > 0 && !manual)
				{
					// 自动刷新失败时保留上次结果
					ApplyFilter();
				}
				else
				{
					_all = new List<TrainTicket>();
					_list.SetError(result.Error ?? "查询失败");
				}
				Host?.SetStatus("查询失败：" + (result.Error ?? "未知错误"));
				if (manual)
					Host?.ShowToast("查询失败：" + (result.Error ?? "未知错误"), true);
			}
			_countdown = AppSession.Current.Settings.QueryIntervalSeconds;
			UpdateAutoLabel();
		}

		void ApplyFilter()
		{
			IEnumerable<TrainTicket> q = _all;

			if (_typeFilter != "全部")
			{
				q = q.Where(x =>
				{
					var tt = x.TrainType;
					switch (_typeFilter)
					{
						case "高铁": return tt == "G" || tt == "C";
						case "动车": return tt == "D";
						case "直达": return tt == "Z";
						case "特快": return tt == "T";
						case "快速": return tt == "K";
						case "其他": return tt == "其他";
						default: return true;
					}
				});
			}
			if (_timeFilter >= 0)
			{
				var lo = _timeFilter * 6;
				var hi = lo + 6;
				q = q.Where(x =>
				{
					int h;
					return int.TryParse((x.StartTime ?? "").Split(':')[0], out h) && h >= lo && h < hi;
				});
			}
			if (_onlyAvailable)
				q = q.Where(x => x.HasTicket);

			switch (_sort)
			{
				case "历时":
					q = q.OrderBy(x => x.DurationMinutes);
					break;
				case "价格":
					q = q.OrderBy(x => x.LowestPrice > 0 ? x.LowestPrice : decimal.MaxValue).ThenBy(x => x.StartTime);
					break;
				default:
					q = q.OrderBy(x => x.StartTime ?? "");
					break;
			}

			var filtered = q.ToList();
			_list.SetLoading(false);
			if (filtered.Count == 0)
			{
				_list.SetError(_all.Count > 0 ? "没有符合筛选条件的车次，请尝试放宽筛选条件" : "没有查到符合条件的车次，请检查车站与日期");
			}
			else
			{
				_list.SetError("");
				_list.SetData(filtered);
			}
			if (_hasQueried && _querying == false && _all.Count > 0)
				Host?.SetStatus($"显示 {filtered.Count} / 共 {_all.Count} 趟车次 · 更新于 {_lastQueryTime}" + " · 接口 " + _lastQueryPath);
		}
	}
}

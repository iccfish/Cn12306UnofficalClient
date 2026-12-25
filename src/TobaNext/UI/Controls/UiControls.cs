using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace TobaNext.UI.Controls
{
	/// <summary>
	/// 以逻辑像素绘制的控件基类（自动处理高分屏缩放）
	/// </summary>
	class LogicalControl : Control
	{
		public LogicalControl()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
			SetStyle(ControlStyles.Selectable, false);
			BackColor = Color.Transparent;
		}

		protected float LW => ClientSize.Width / Ui.S;
		protected float LH => ClientSize.Height / Ui.S;

		protected virtual Color SurfaceColor
		{
			get
			{
				var rp = Parent as RoundedPanel;
				if (rp != null)
					return rp.FillColor.IsEmpty ? (rp.UseThemeColors ? Theme.Current.CardBg : rp.BackColor) : rp.FillColor;
				return Parent != null ? Parent.BackColor : Theme.Current.WindowBg;
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.HighQuality;
			g.TextRenderingHint = TextRenderingHint.AntiAlias;
			g.Clear(SurfaceColor);
			g.ScaleTransform(Ui.S, Ui.S);
			OnPaintLogical(g, LW, LH);
		}

		protected virtual void OnPaintLogical(Graphics g, float w, float h)
		{
		}

		protected PointF LPoint(MouseEventArgs e) => new PointF(e.X / Ui.S, e.Y / Ui.S);
	}

	/// <summary>
	/// 圆角卡片面板
	/// </summary>
	class RoundedPanel : Panel
	{
		public float Radius { get; set; } = 14f;
		public Color FillColor { get; set; } = Color.Empty;
		public Color BorderColor { get; set; } = Color.Empty;
		public float BorderWidth { get; set; } = 1f;
		public bool UseThemeColors { get; set; } = true;

		public RoundedPanel()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
			BackColor = Theme.Current.WindowBg;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.Clear(Parent != null ? Parent.BackColor : Theme.Current.WindowBg);
			var t = Theme.Current;
			var fill = FillColor.IsEmpty ? (UseThemeColors ? t.CardBg : BackColor) : FillColor;
			var border = BorderColor.IsEmpty ? (UseThemeColors ? t.CardBorder : Color.Transparent) : BorderColor;
			g.ScaleTransform(Ui.S, Ui.S);
			var r = new RectangleF(0.5f, 0.5f, ClientSize.Width / Ui.S - 1f, ClientSize.Height / Ui.S - 1f);
			if (border.A > 0 && BorderWidth > 0)
				Gfx.FillAndDrawRound(g, fill, border, r, Radius, BorderWidth);
			else
				Gfx.FillRound(g, fill, r, Radius);
		}
	}

	enum ButtonKind
	{
		Primary,
		Secondary,
		Soft,
		Ghost,
		Danger
	}

	/// <summary>
	/// 现代风格按钮
	/// </summary>
	class ModernButton : LogicalControl
	{
		bool _hover, _pressed;

		public string Text { get; set; } = "";
		public string Glyph { get; set; }
		public ButtonKind Kind { get; set; } = ButtonKind.Primary;
		public float Radius { get; set; } = 10f;
		public float FontPx { get; set; } = 14f;
		public bool Bold { get; set; } = true;
		public float GlyphPx { get; set; } = 14f;
		public bool Selected { get; set; }
		/// <summary>为 true 时忽略点击（视觉上禁用）</summary>
		public bool IsDisabled { get; set; }
		public Color? FillOverride { get; set; }
		public Color? TextOverride { get; set; }

		public ModernButton()
		{
			Cursor = Cursors.Hand;
		}

		protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
		protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
		protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
		protected override void OnEnabledChanged(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnEnabledChanged(e); }

		public void SetState(string text = null, bool? disabled = null, bool? selected = null)
		{
			if (text != null) Text = text;
			if (disabled.HasValue) IsDisabled = disabled.Value;
			if (selected.HasValue) Selected = selected.Value;
			Invalidate();
		}

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			var enabled = Enabled && !IsDisabled;
			Color fill, fg, border = Color.Transparent;
			float bw = 0;

			switch (Kind)
			{
				case ButtonKind.Primary:
					fill = !enabled ? Blend(t.Primary, t.CardBg, 0.55f) : (_pressed ? t.PrimaryPressed : (_hover ? t.PrimaryHover : t.Primary));
					fg = t.OnPrimary;
					if (!enabled) fg = Blend(t.OnPrimary, t.CardBg, 0.35f);
					break;
				case ButtonKind.Secondary:
					fill = _pressed ? t.ChipBg : (_hover ? t.CardHover : t.CardBg);
					fg = enabled ? t.Text : t.Muted;
					border = t.CardBorder;
					bw = 1;
					break;
				case ButtonKind.Soft:
					fill = _pressed ? Blend(t.PrimarySoft, t.Primary, 0.15f) : (_hover ? Blend(t.PrimarySoft, t.Primary, 0.08f) : t.PrimarySoft);
					fg = enabled ? t.PrimarySoftText : t.Muted;
					break;
				case ButtonKind.Danger:
					fill = _pressed ? Blend(t.Danger, Color.Black, 0.15f) : (_hover ? t.Danger : t.DangerSoft);
					fg = _hover || _pressed ? Color.White : t.Danger;
					if (_hover || _pressed) fill = t.Danger;
					border = t.DangerBorder;
					bw = 1;
					break;
				default: // Ghost
					fill = (_hover || _pressed) ? t.GhostHover : Color.Transparent;
					if (Selected) fill = t.PrimarySoft;
					fg = !enabled ? t.Muted : (Selected ? t.PrimarySoftText : t.SubText);
					break;
			}
			if (FillOverride.HasValue) fill = _hover ? Blend(FillOverride.Value, Color.White, 0.1f) : FillOverride.Value;
			if (TextOverride.HasValue) fg = TextOverride.Value;

			var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
			if (fill.A == 0 && bw <= 0) { }
			else if (bw > 0) Gfx.FillAndDrawRound(g, fill, border, rect, Radius, bw);
			else Gfx.FillRound(g, fill, rect, Radius);

			var hasText = !string.IsNullOrEmpty(Text);
			var hasGlyph = !string.IsNullOrEmpty(Glyph);
			var textFont = Ui.Font(FontPx, Bold ? FontStyle.Bold : FontStyle.Regular);
			var glyphFont = Ui.Font(GlyphPx, FontStyle.Regular, Ui.FontIcon);

			if (hasGlyph && !hasText)
			{
				Gfx.Text(g, Glyph, glyphFont, fg, new RectangleF(0, -0.5f, w, h), StringAlignment.Center, StringAlignment.Center);
			}
			else if (hasGlyph && hasText)
			{
				var tw = Gfx.Measure(g, Text, textFont).Width;
				var gw = Gfx.Measure(g, Glyph, glyphFont).Width;
				var gap = 6f;
				var total = tw + gw + gap;
				var x = (w - total) / 2f;
				Gfx.Text(g, Glyph, glyphFont, fg, new RectangleF(x, -0.5f, gw, h), StringAlignment.Center, StringAlignment.Center);
				Gfx.Text(g, Text, textFont, fg, new RectangleF(x + gw + gap, -0.5f, tw, h), StringAlignment.Near, StringAlignment.Center);
			}
			else if (hasText)
			{
				Gfx.Text(g, Text, textFont, fg, new RectangleF(0, -0.5f, w, h), StringAlignment.Center, StringAlignment.Center);
			}
		}

		public static Color Blend(Color a, Color b, float ratio)
		{
			ratio = Math.Max(0, Math.Min(1, ratio));
			return Color.FromArgb(
				(int)(a.A + (b.A - a.A) * ratio),
				(int)(a.R + (b.R - a.R) * ratio),
				(int)(a.G + (b.G - a.G) * ratio),
				(int)(a.B + (b.B - a.B) * ratio));
		}
	}

	/// <summary>
	/// 开关
	/// </summary>
	class ToggleSwitch : LogicalControl
	{
		bool _checked;
		public bool Checked
		{
			get => _checked;
			set { if (_checked != value) { _checked = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); } }
		}
		public event EventHandler CheckedChanged;

		public ToggleSwitch()
		{
			Cursor = Cursors.Hand;
		}

		protected override void OnClick(EventArgs e)
		{
			Checked = !Checked;
			base.OnClick(e);
		}

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			var trackH = 24f;
			var y = (h - trackH) / 2f;
			var track = new RectangleF(0.5f, y + 0.5f, w - 1f, trackH - 1f);
			var trackColor = _checked ? (Enabled ? t.Primary : t.Muted) : t.Track;
			Gfx.FillRound(g, trackColor, track, trackH / 2f);

			var knobD = trackH - 6f;
			var knobX = _checked ? w - knobD - 3f : 3f;
			var knob = new RectangleF(knobX, y + 3f, knobD, knobD);
			using (var brush = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
				g.FillEllipse(brush, new RectangleF(knob.X, knob.Y + 1f, knob.Width, knob.Height));
			using (var brush = new SolidBrush(Color.White))
				g.FillEllipse(brush, knob);
		}
	}

	/// <summary>
	/// 筛选标签
	/// </summary>
	class FilterChip : LogicalControl
	{
		bool _hover, _selected, _pressed;

		public string Text { get; set; } = "";
		public bool Selected
		{
			get => _selected;
			set { if (_selected != value) { _selected = value; Invalidate(); } }
		}
		public float FontPx { get; set; } = 12.5f;
		public Color? SelectedFill { get; set; }

		public FilterChip()
		{
			Cursor = Cursors.Hand;
		}

		public float PreferredWidth()
		{
			using (var bmp = new Bitmap(1, 1))
			using (var g = Graphics.FromImage(bmp))
			{
				g.PageUnit = GraphicsUnit.Pixel;
				return Gfx.Measure(g, Text, Ui.Font(FontPx, FontStyle.Regular)).Width + 26f;
			}
		}

		protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
		protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
		protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			Color fill, fg, border;
			if (_selected)
			{
				fill = SelectedFill ?? t.ChipSelBg;
				fg = t.ChipSelText;
				border = Color.Transparent;
				if (_hover) fill = ModernButton.Blend(fill, Color.White, 0.12f);
			}
			else
			{
				fill = _hover ? ModernButton.Blend(t.ChipBg, t.Text, 0.06f) : t.ChipBg;
				fg = t.ChipText;
				border = t.ChipBorder;
			}
			var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
			if (border.A > 0) Gfx.FillAndDrawRound(g, fill, border, rect, h / 2f - 0.5f, 1f);
			else Gfx.FillRound(g, fill, rect, h / 2f - 0.5f);

			Gfx.Text(g, Text, Ui.Font(FontPx, FontStyle.Regular), fg, new RectangleF(0, -0.5f, w, h), StringAlignment.Center, StringAlignment.Center);
		}
	}

	/// <summary>
	/// 旋转加载指示器
	/// </summary>
	class Spinner : LogicalControl
	{
		readonly Timer _timer;
		float _angle;
		bool _active;

		public bool Active
		{
			get => _active;
			set
			{
				if (_active == value) return;
				_active = value;
				if (_active) _timer.Start(); else _timer.Stop();
				Invalidate();
			}
		}
		public Color? ColorOverride { get; set; }
		public float Thickness { get; set; } = 2.4f;

		public Spinner()
		{
			_timer = new Timer { Interval = 40 };
			_timer.Tick += (s, e) => { _angle = (_angle + 24f) % 360f; Invalidate(); };
		}

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			if (!_active) return;
			var color = ColorOverride ?? Theme.Current.Primary;
			var d = Math.Min(w, h) - Thickness;
			var rect = new RectangleF(Thickness / 2f, Thickness / 2f, d, d);
			using (var pen = new Pen(ModernButton.Blend(color, SurfaceColor, 0.75f), Thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round })
				g.DrawArc(pen, rect, _angle, 360);
			using (var pen = new Pen(color, Thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round })
				g.DrawArc(pen, rect, _angle, 100);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) _timer.Dispose();
			base.Dispose(disposing);
		}
	}

	/// <summary>
	/// 细线图标按钮（如标题栏按钮）
	/// </summary>
	class GlyphButton : LogicalControl
	{
		bool _hover, _pressed;
		public string Glyph { get; set; } = "";
		public float GlyphPx { get; set; } = 13f;
		public Color? NormalColor { get; set; }
		public Color? HoverColor { get; set; }
		public Color? HoverBack { get; set; }
		public float Radius { get; set; } = 8f;
		public Color? PressedBack { get; set; }
		public bool DangerHover { get; set; }

		public GlyphButton()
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
			var fg = NormalColor ?? t.SubText;
			if (_hover || _pressed)
			{
				var back = _pressed ? (PressedBack ?? t.GhostHover) : (HoverBack ?? t.GhostHover);
				if (DangerHover && _hover) { back = Theme.Hex("#E81123"); fg = Color.White; }
				else if (HoverColor.HasValue) fg = HoverColor.Value;
				Gfx.FillRound(g, back, new RectangleF(0, 0, w, h), Radius);
			}
			Gfx.Text(g, Glyph, Ui.Font(GlyphPx, FontStyle.Regular, Ui.FontIcon), fg, new RectangleF(0, -0.5f, w, h), StringAlignment.Center, StringAlignment.Center);
		}
	}

	/// <summary>
	/// 自绘复选框（圆形/圆角）
	/// </summary>
	class CheckMark : LogicalControl
	{
		bool _checked, _hover;
		public bool Checked
		{
			get => _checked;
			set { if (_checked != value) { _checked = value; Invalidate(); } }
		}
		public event EventHandler CheckedChanged;
		public float BoxSize { get; set; } = 18f;

		public CheckMark()
		{
			Cursor = Cursors.Hand;
		}

		protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
		protected override void OnClick(EventArgs e)
		{
			Checked = !Checked;
			CheckedChanged?.Invoke(this, EventArgs.Empty);
			base.OnClick(e);
		}

		protected override void OnPaintLogical(Graphics g, float w, float h)
		{
			var t = Theme.Current;
			var box = new RectangleF((w - BoxSize) / 2f, (h - BoxSize) / 2f, BoxSize, BoxSize);
			if (_checked)
			{
				Gfx.FillRound(g, t.Primary, box, 5f);
				using (var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
				{
					var p1 = new PointF(box.X + box.Width * 0.24f, box.Y + box.Height * 0.52f);
					var p2 = new PointF(box.X + box.Width * 0.43f, box.Y + box.Height * 0.72f);
					var p3 = new PointF(box.X + box.Width * 0.78f, box.Y + box.Height * 0.30f);
					g.DrawLines(pen, new[] { p1, p2, p3 });
				}
			}
			else
			{
				Gfx.FillAndDrawRound(g, _hover ? t.CardHover : t.CardBg, _hover ? t.Primary : t.InputBorder, box, 5f, 1.4f);
			}
		}
	}
}

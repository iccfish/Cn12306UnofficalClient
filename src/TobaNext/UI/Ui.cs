using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace TobaNext.UI
{
	/// <summary>
	/// 界面缩放与绘图基础工具。所有界面尺寸均以 96 DPI 下的“逻辑像素”书写，
	/// 绘制时统一通过 Graphics.ScaleTransform(S, S) 缩放，保证高分屏清晰。
	/// </summary>
	static class Ui
	{
		/// <summary>设备像素 / 逻辑像素</summary>
		public static float S { get; private set; } = 1f;

		public const string FontUi = "Microsoft YaHei UI";
		public const string FontLatin = "Segoe UI";
		public const string FontIcon = "Segoe MDL2 Assets";

		static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();

		public static void Initialize()
		{
			using (var g = Graphics.FromHwnd(IntPtr.Zero))
			{
				S = Math.Max(1f, g.DpiX / 96f);
			}
		}

		public static int Px(float logical) => (int)Math.Round(logical * S);

		public static float L(float device) => device / S;

		public static Rectangle R(float x, float y, float w, float h)
			=> new Rectangle(Px(x), Px(y), Math.Max(1, Px(w)), Math.Max(1, Px(h)));

		public static Point P(float x, float y) => new Point(Px(x), Px(y));

		/// <summary>逻辑尺寸字体（用于在已缩放 Graphics 上绘制）</summary>
		public static Font Font(float px, FontStyle style = FontStyle.Regular, string family = null)
		{
			family = family ?? FontUi;
			var key = family + "|" + px + "|" + (int)style;
			Font f;
			if (_fonts.TryGetValue(key, out f)) return f;
			f = new Font(family, px, style, GraphicsUnit.Pixel);
			_fonts[key] = f;
			return f;
		}

		/// <summary>设备像素字体（用于标准 WinForms 控件，如 TextBox）</summary>
		public static Font FontDevice(float logicalPx, FontStyle style = FontStyle.Regular, string family = null)
		{
			return new Font(family ?? FontUi, logicalPx * S, style, GraphicsUnit.Pixel);
		}
	}

	static class Gfx
	{
		public static GraphicsPath RoundRect(RectangleF r, float radius)
		{
			var path = new GraphicsPath();
			var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
			if (d <= 0.5f)
			{
				path.AddRectangle(r);
				return path;
			}
			path.AddArc(r.X, r.Y, d, d, 180, 90);
			path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
			path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
			path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
			path.CloseFigure();
			return path;
		}

		public static void FillRound(Graphics g, Color color, RectangleF r, float radius)
		{
			using (var path = RoundRect(r, radius))
			using (var brush = new SolidBrush(color))
			{
				g.FillPath(brush, path);
			}
		}

		public static void DrawRound(Graphics g, Color color, RectangleF r, float radius, float width = 1f)
		{
			using (var path = RoundRect(r, radius))
			using (var pen = new Pen(color, width))
			{
				g.DrawPath(pen, path);
			}
		}

		public static void FillAndDrawRound(Graphics g, Color fill, Color border, RectangleF r, float radius, float borderWidth = 1f)
		{
			using (var path = RoundRect(r, radius))
			{
				using (var brush = new SolidBrush(fill))
					g.FillPath(brush, path);
				if (borderWidth > 0)
				using (var pen = new Pen(border, borderWidth))
					g.DrawPath(pen, path);
			}
		}

		public static void Text(Graphics g, string text, Font font, Color color, RectangleF rect, StringAlignment hAlign = StringAlignment.Near, StringAlignment vAlign = StringAlignment.Center, bool ellipsis = false)
		{
			if (string.IsNullOrEmpty(text)) return;
			using (var brush = new SolidBrush(color))
			using (var sf = new StringFormat(StringFormatFlags.NoWrap))
			{
				sf.Alignment = hAlign;
				sf.LineAlignment = vAlign;
				sf.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None;
				if (ellipsis) sf.FormatFlags |= StringFormatFlags.NoClip;
				g.DrawString(text, font, brush, rect, sf);
			}
		}

		/// <summary>多行自动换行文本</summary>
		public static void TextWrapped(Graphics g, string text, Font font, Color color, RectangleF rect)
		{
			if (string.IsNullOrEmpty(text)) return;
			using (var brush = new SolidBrush(color))
			using (var sf = new StringFormat(StringFormatFlags.LineLimit))
			{
				sf.Trimming = StringTrimming.EllipsisCharacter;
				sf.Alignment = StringAlignment.Near;
				sf.LineAlignment = StringAlignment.Near;
				g.DrawString(text, font, brush, rect, sf);
			}
		}

		public static SizeF Measure(Graphics g, string text, Font font)
		{
			if (string.IsNullOrEmpty(text)) return SizeF.Empty;
			using (var sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces))
			{
				return g.MeasureString(text, font, 10000, sf);
			}
		}

		/// <summary>绘制圆角描边胶囊（标签）</summary>
		public static void Pill(Graphics g, Color fill, Color border, Color textColor, string text, Font font, float x, float y, float height, float padX = 8f, float radius = 6f)
		{
			var size = Measure(g, text, font);
			var w = size.Width + padX * 2;
			var r = new RectangleF(x, y, w, height);
			if (border.A > 0)
				FillAndDrawRound(g, fill, border, r, radius);
			else
				FillRound(g, fill, r, radius);
			Text(g, text, font, textColor, new RectangleF(x, y - 0.5f, w, height), StringAlignment.Center, StringAlignment.Center);
		}

		public static float PillWidth(Graphics g, string text, Font font, float padX = 8f)
		{
			return Measure(g, text, font).Width + padX * 2;
		}
	}
}

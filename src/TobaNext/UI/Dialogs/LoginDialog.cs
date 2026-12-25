using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using TobaNext.Core;
using TobaNext.UI.Controls;

namespace TobaNext.UI.Dialogs
{
	/// <summary>
	/// 12306 扫码登录窗口
	/// </summary>
	class LoginDialog : PopupForm
	{
		const float W = 404f;
		const float H = 560f;

		enum UiState { Loading, Waiting, Scanned, Expired, Error, Completing }

		UiState _state = UiState.Loading;
		string _message = "";
		Bitmap _qr;
		string _uuid;
		CancellationTokenSource _cts;
		readonly GlyphButton _btnClose;
		readonly ModernButton _btnRefresh;
		readonly Spinner _spinner;
		bool _closed;

		public LoginDialog()
		{
			Radius = 16f;
			ClientSize = new Size(Ui.Px(W), Ui.Px(H));
			BackColor = Theme.Current.CardBg;
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.CenterParent;

			_btnClose = new GlyphButton
			{
				Glyph = "\uE711",
				GlyphPx = 12f,
				Location = Ui.P(W - 46, 12),
				Size = new Size(Ui.Px(34), Ui.Px(34)),
				BackColor = Theme.Current.CardBg,
			};
			_btnClose.Click += (s, e) => Close();

			_btnRefresh = new ModernButton
			{
				Text = "刷新二维码",
				Glyph = "\uE72C",
				Kind = ButtonKind.Primary,
				Location = Ui.P((W - 148) / 2f, 418),
				Size = new Size(Ui.Px(148), Ui.Px(40)),
				Visible = false,
			};
			_btnRefresh.Click += async (s, e) => await StartAsync();

			_spinner = new Spinner
			{
				Location = Ui.P(W / 2f - 18, 84 + 120 - 18),
				Size = new Size(Ui.Px(36), Ui.Px(36)),
				Active = true,
			};

			Controls.Add(_spinner);
			Controls.Add(_btnRefresh);
			Controls.Add(_btnClose);

			Shown += async (s, e) => await StartAsync();
			FormClosed += (s, e) =>
			{
				_closed = true;
				_cts?.Cancel();
				_qr?.Dispose();
				_qr = null;
			};
		}

		void SetState(UiState state, string message = "")
		{
			if (IsDisposed) return;
			if (InvokeRequired)
			{
				BeginInvoke(new Action<UiState, string>(SetState), state, message);
				return;
			}
			_state = state;
			_message = message ?? "";
			_spinner.Active = state == UiState.Loading || state == UiState.Completing;
			_spinner.Visible = _spinner.Active;
			_btnRefresh.Visible = state == UiState.Expired || state == UiState.Error;
			Invalidate(true);
		}

		async Task StartAsync()
		{
			_cts?.Cancel();
			_cts = new CancellationTokenSource();
			var ct = _cts.Token;

			if (_qr != null)
			{
				_qr.Dispose();
				_qr = null;
			}
			SetState(UiState.Loading);

			var (ok, message, qrBytes, uuid) = await AppSession.Current.Auth.CreateQrAsync();
			if (ct.IsCancellationRequested || _closed) return;
			if (!ok)
			{
				SetState(UiState.Error, message);
				return;
			}

			try
			{
				using (var ms = new MemoryStream(qrBytes))
				using (var tmp = Image.FromStream(ms))
				{
					_qr = new Bitmap(tmp);
				}
			}
			catch (Exception)
			{
				SetState(UiState.Error, "二维码图片解析失败");
				return;
			}
			_uuid = uuid;
			SetState(UiState.Waiting);

			await PollLoopAsync(uuid, ct);
		}

		async Task PollLoopAsync(string uuid, CancellationToken ct)
		{
			while (!ct.IsCancellationRequested && !_closed)
			{
				var (state, msg) = await AppSession.Current.Auth.CheckQrAsync(uuid);
				if (ct.IsCancellationRequested || _closed) return;

				switch (state)
				{
					case QrState.Waiting:
						if (_state != UiState.Waiting) SetState(UiState.Waiting);
						break;
					case QrState.Scanned:
						if (_state != UiState.Scanned) SetState(UiState.Scanned);
						break;
					case QrState.Confirmed:
						SetState(UiState.Completing, "扫码成功，正在登录…");
						var (ok, completeMsg) = await AppSession.Current.FinishLoginAsync();
						if (_closed) return;
						if (ok)
						{
							DialogResult = DialogResult.OK;
							Close();
							return;
						}
						SetState(UiState.Error, completeMsg);
						return;
					case QrState.Expired:
						SetState(UiState.Expired, "二维码已失效，请刷新后重试");
						return;
					case QrState.Error:
						SetState(UiState.Error, string.IsNullOrEmpty(msg) ? "系统异常，请稍后重试" : msg);
						return;
					default:
						// 网络抖动，继续重试
						break;
				}
				try
				{
					await Task.Delay(1200, ct);
				}
				catch (TaskCanceledException)
				{
					return;
				}
			}
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			base.OnPaintBackground(e);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.AntiAlias;
			g.Clear(Theme.Current.WindowBg);
			g.ScaleTransform(Ui.S, Ui.S);
			var t = Theme.Current;
			Gfx.FillAndDrawRound(g, t.CardBg, t.CardBorder, new RectangleF(0.5f, 0.5f, W - 1f, H - 1f), Radius, 1f);

			Gfx.Text(g, "扫码登录", Ui.Font(19f, FontStyle.Bold), t.Text, new RectangleF(28, 20, 240, 32), StringAlignment.Near, StringAlignment.Center);
			Gfx.Text(g, "使用 12306 App 扫码，安全便捷，无需输入密码", Ui.Font(12.5f), t.Muted, new RectangleF(28, 50, 330, 22), StringAlignment.Near, StringAlignment.Center, true);

			// 二维码卡片（始终白底，保证扫码识别）
			var qrBox = new RectangleF((W - 244f) / 2f, 86f, 244f, 244f);
			Gfx.FillAndDrawRound(g, Color.White, t.CardBorder, qrBox, 18f, 1f);
			if (_qr != null)
			{
				g.InterpolationMode = InterpolationMode.NearestNeighbor;
				g.PixelOffsetMode = PixelOffsetMode.Half;
				g.DrawImage(_qr, new RectangleF(qrBox.X + 18f, qrBox.Y + 18f, 208f, 208f));
				g.InterpolationMode = InterpolationMode.Default;
				g.PixelOffsetMode = PixelOffsetMode.Default;
			}

			// 状态遮罩
			if (_state == UiState.Scanned || _state == UiState.Expired || _state == UiState.Error)
			{
				var mask = _state == UiState.Expired || _state == UiState.Error
					? Color.FromArgb(235, 255, 255, 255)
					: Color.FromArgb(228, 255, 255, 255);
				Gfx.FillRound(g, mask, new RectangleF(qrBox.X + 8, qrBox.Y + 8, qrBox.Width - 16, qrBox.Height - 16), 12f);

				if (_state == UiState.Scanned)
				{
					Gfx.FillRound(g, t.SuccessSoft, new RectangleF(W / 2f - 26, qrBox.Y + 70, 52, 52), 26f);
					Gfx.Text(g, "\uE73E", Ui.Font(22f, FontStyle.Regular, Ui.FontIcon), t.Success, new RectangleF(W / 2f - 26, qrBox.Y + 70, 52, 52), StringAlignment.Center, StringAlignment.Center);
					Gfx.Text(g, "已扫码", Ui.Font(15f, FontStyle.Bold), t.Text, new RectangleF(0, qrBox.Y + 132, W, 26), StringAlignment.Center, StringAlignment.Center);
					Gfx.Text(g, "请在手机 12306 上确认登录", Ui.Font(12f), t.SubText, new RectangleF(0, qrBox.Y + 158, W, 22), StringAlignment.Center, StringAlignment.Center);
				}
				else
				{
					Gfx.Text(g, "\uE72C", Ui.Font(22f, FontStyle.Regular, Ui.FontIcon), t.Muted, new RectangleF(0, qrBox.Y + 78, W, 34), StringAlignment.Center, StringAlignment.Center);
					Gfx.Text(g, _state == UiState.Expired ? "二维码已失效" : "二维码获取失败", Ui.Font(14f, FontStyle.Bold), t.Text, new RectangleF(0, qrBox.Y + 122, W, 24), StringAlignment.Center, StringAlignment.Center);
				}
			}

			// 状态文字
			string status, sub;
			Color statusColor = t.Text;
			switch (_state)
			{
				case UiState.Loading:
					status = "正在获取二维码…";
					sub = "正在连接 12306";
					break;
				case UiState.Waiting:
					status = "请使用 12306 App 扫一扫";
					sub = "打开 12306 App → 首页 → 扫一扫";
					break;
				case UiState.Scanned:
					status = "等待手机确认";
					sub = "请在手机上点击「确认登录」";
					statusColor = t.Success;
					break;
				case UiState.Completing:
					status = "扫码成功，正在登录…";
					sub = "正在获取账号信息";
					statusColor = t.Success;
					break;
				case UiState.Expired:
					status = "二维码已过期";
					sub = "请点击下方按钮刷新二维码";
					statusColor = t.Warn;
					break;
				default:
					status = "登录失败";
					sub = _message;
					statusColor = t.Danger;
					break;
			}

			if (_state != UiState.Expired && _state != UiState.Error)
			{
				Gfx.Text(g, status, Ui.Font(15f, FontStyle.Bold), statusColor, new RectangleF(0, 344, W, 26), StringAlignment.Center, StringAlignment.Center);
				Gfx.Text(g, sub, Ui.Font(12.5f), t.Muted, new RectangleF(24, 368, W - 48, 22), StringAlignment.Center, StringAlignment.Center, true);
			}
			else
			{
				Gfx.Text(g, _state == UiState.Expired ? "二维码已过期" : "登录失败", Ui.Font(15f, FontStyle.Bold), statusColor, new RectangleF(0, 344, W, 26), StringAlignment.Center, StringAlignment.Center);
				Gfx.Text(g, sub, Ui.Font(12.5f), t.Muted, new RectangleF(24, 368, W - 48, 40), StringAlignment.Center, StringAlignment.Center, true);
			}

			// 底部提示
			var tipRect = new RectangleF(28, 420, W - 56, 104);
			if (_state != UiState.Expired && _state != UiState.Error)
			{
				Gfx.FillAndDrawRound(g, t.InfoSoft, t.InfoBorder, tipRect, 12f, 1f);
				var lines = new[]
				{
					"打开 12306 App，在首页点击「扫一扫」",
					"扫描二维码，并在手机上确认登录",
					"登录凭证仅保存在本机，不会上传任何服务器"
				};
				for (var i = 0; i < lines.Length; i++)
				{
					var y = tipRect.Y + 14 + i * 26;
					using (var brush = new SolidBrush(t.Info))
						g.FillEllipse(brush, tipRect.X + 18, y + 8, 5, 5);
					Gfx.Text(g, lines[i], Ui.Font(12f), t.SubText, new RectangleF(tipRect.X + 32, y, tipRect.Width - 44, 22), StringAlignment.Near, StringAlignment.Center, true);
				}
			}
			else
			{
				Gfx.Text(g, "如多次获取失败，可能触发了 12306 风控。请稍等片刻后重试，", Ui.Font(12f), t.Muted, new RectangleF(24, 476, W - 48, 22), StringAlignment.Center, StringAlignment.Center, true);
				Gfx.Text(g, "或先在浏览器中确认能否正常访问 12306 官网。", Ui.Font(12f), t.Muted, new RectangleF(24, 498, W - 48, 22), StringAlignment.Center, StringAlignment.Center, true);
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_cts?.Cancel();
				_qr?.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}

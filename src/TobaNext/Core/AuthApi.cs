using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

namespace TobaNext.Core
{
	/// <summary>
	/// 账号相关接口（2026 版）：扫码登录、用户信息、常用联系人
	/// </summary>
	class AuthApi
	{
		const string LoginPageReferer = "https://kyfw.12306.cn/otn/resources/login.html";
		readonly HttpSession _http;

		public AuthApi(HttpSession http)
		{
			_http = http;
		}

		#region 扫码登录

		public async Task<(bool ok, string message, byte[] qrBytes, string uuid)> CreateQrAsync()
		{
			var form = new Dictionary<string, string> { { "appid", "otn" } };
			var res = await _http.PostFormAsync("/passport/web/create-qr64", form, LoginPageReferer, true).ConfigureAwait(false);
			if (!res.Ok)
				return (false, "网络错误：" + (res.Error ?? ("HTTP " + res.Status)), null, null);

			var obj = JsonUtil.Parse(res.Text);
			if (obj == null)
				return (false, "二维码接口返回异常（可能触发了风控），请稍后重试", null, null);

			var code = JsonUtil.Str(obj, "result_code");
			if (code != "0")
			{
				var msg = JsonUtil.Str(obj, "result_message");
				return (false, string.IsNullOrEmpty(msg) ? "获取二维码失败，请稍后重试" : msg, null, null);
			}

			var image = JsonUtil.Str(obj, "image");
			var uuid = JsonUtil.Str(obj, "uuid");
			if (string.IsNullOrEmpty(image) || string.IsNullOrEmpty(uuid))
				return (false, "二维码数据不完整，请重试", null, null);

			try
			{
				return (true, "", Convert.FromBase64String(image), uuid);
			}
			catch (Exception)
			{
				return (false, "二维码图片解析失败", null, null);
			}
		}

		public async Task<(QrState state, string message)> CheckQrAsync(string uuid)
		{
			var form = new Dictionary<string, string>
			{
				{ "RAIL_DEVICEID", _http.GetCookie("RAIL_DEVICEID") ?? "" },
				{ "RAIL_EXPIRATION", _http.GetCookie("RAIL_EXPIRATION") ?? "" },
				{ "uuid", uuid ?? "" },
				{ "appid", "otn" }
			};
			var res = await _http.PostFormAsync("/passport/web/checkqr", form, LoginPageReferer, true).ConfigureAwait(false);
			if (!res.Ok)
				return (QrState.NetworkError, res.Error ?? ("HTTP " + res.Status));

			var obj = JsonUtil.Parse(res.Text);
			if (obj == null)
				return (QrState.NetworkError, "响应解析失败");

			var code = JsonUtil.Str(obj, "result_code");
			var msg = JsonUtil.Str(obj, "result_message");
			switch (code)
			{
				case "0": return (QrState.Waiting, msg);
				case "1": return (QrState.Scanned, msg);
				case "2": return (QrState.Confirmed, msg);
				case "3": return (QrState.Expired, msg);
				default: return (QrState.Error, string.IsNullOrEmpty(msg) ? "系统异常（" + code + "）" : msg);
			}
		}

		/// <summary>
		/// 扫码确认后换取登录态：uamtk -> uamauthclient
		/// </summary>
		public async Task<(bool ok, string message)> CompleteLoginAsync()
		{
			var uamtkRes = await _http.PostFormAsync("/passport/web/auth/uamtk", new Dictionary<string, string> { { "appid", "otn" } }, LoginPageReferer, true).ConfigureAwait(false);
			if (!uamtkRes.Ok)
				return (false, "获取登录凭证失败：" + (uamtkRes.Error ?? ("HTTP " + uamtkRes.Status)));

			var uamtkJson = JsonUtil.Parse(uamtkRes.Text);
			if (uamtkJson == null)
				return (false, "登录凭证响应异常，请重试");

			var uamtkCode = JsonUtil.Str(uamtkJson, "result_code");
			if (uamtkCode != "0")
			{
				var uamtkMsg = JsonUtil.Str(uamtkJson, "result_message");
				if (string.IsNullOrEmpty(uamtkMsg))
				{
					switch (uamtkCode)
					{
						case "91":
						case "92":
							uamtkMsg = "该账号需要短信验证后才能登录，请前往 12306 官网完成核验";
							break;
						case "94":
							uamtkMsg = "该账号已离线，请前往 12306 官网登录后重试";
							break;
						case "95":
							uamtkMsg = "该账号需要在 12306 App 中完成验证后重试";
							break;
						default:
							uamtkMsg = "登录核验未通过（" + uamtkCode + "）";
							break;
					}
				}
				return (false, uamtkMsg);
			}

			var apptk = JsonUtil.Str(uamtkJson, "newapptk");
			if (string.IsNullOrEmpty(apptk)) apptk = JsonUtil.Str(uamtkJson, "apptk");
			if (string.IsNullOrEmpty(apptk))
				return (false, "未获取到登录凭证");

			var authRes = await _http.PostFormAsync("/otn/uamauthclient", new Dictionary<string, string> { { "tk", apptk } }, LoginPageReferer, true).ConfigureAwait(false);
			if (!authRes.Ok)
				return (false, "登录确认失败：" + (authRes.Error ?? ("HTTP " + authRes.Status)));

			var authJson = JsonUtil.Parse(authRes.Text);
			if (authJson == null || JsonUtil.Str(authJson, "result_code") != "0")
			{
				var authMsg = authJson != null ? JsonUtil.Str(authJson, "result_message") : "";
				return (false, string.IsNullOrEmpty(authMsg) ? "登录确认失败，请重试" : authMsg);
			}

			return (true, "");
		}

		/// <summary>
		/// 检查本地保存的会话是否仍然有效（uamtk-static 返回 0 即已登录）
		/// </summary>
		public async Task<bool> IsSessionValidAsync()
		{
			try
			{
				var res = await _http.PostFormAsync("/passport/web/auth/uamtk-static", new Dictionary<string, string> { { "appid", "otn" } }, LoginPageReferer, true).ConfigureAwait(false);
				if (!res.Ok) return false;
				var obj = JsonUtil.Parse(res.Text);
				return obj != null && JsonUtil.Str(obj, "result_code") == "0";
			}
			catch (Exception)
			{
				return false;
			}
		}

		public async Task<UserInfo> GetUserInfoAsync()
		{
			var res = await _http.PostFormAsync("/otn/index/initMy12306Api", new Dictionary<string, string>(), "https://kyfw.12306.cn/otn/view/index.html", true).ConfigureAwait(false);
			if (!res.Ok) return null;
			var obj = JsonUtil.Parse(res.Text);
			if (obj == null) return null;
			var data = obj["data"];
			if (data == null || data.Type == JTokenType.Null) return null;

			var userName = FirstNonEmpty(JsonUtil.Str(data, "user_name"), JsonUtil.Str(data, "loginUser"), JsonUtil.Str(obj, "username"));
			var displayName = FirstNonEmpty(JsonUtil.Str(data, "name"), JsonUtil.Str(data, "user_name"), JsonUtil.Str(data, "loginUser"));
			return new UserInfo { UserName = userName, DisplayName = displayName };
		}

		static string FirstNonEmpty(params string[] values)
		{
			return values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
		}

		#endregion

		#region 常用联系人

		public async Task<(List<Passenger> passengers, string error)> GetPassengersAsync()
		{
			var res = await _http.PostFormAsync("/otn/confirmPassenger/getPassengerDTOs", new Dictionary<string, string>(), HttpSession.BaseUrl + "/otn/leftTicket/init", true).ConfigureAwait(false);
			if (!res.Ok)
				return (null, "网络错误：" + (res.Error ?? ("HTTP " + res.Status)));

			if (res.IsHtml && res.IsLoginRedirect)
				return (null, "登录状态已失效，请重新登录");

			var obj = JsonUtil.Parse(res.Text);
			if (obj == null)
				return (null, "响应解析失败，登录状态可能已失效");

			var data = obj["data"];
			if (data == null || data.Type == JTokenType.Null)
			{
				var msg = JsonUtil.Str(obj, "messages");
				return (null, string.IsNullOrEmpty(msg) ? "未获取到联系人信息，请重新登录后重试" : msg);
			}

			var list = new List<Passenger>();
			var arr = data["normal_passengers"] as JArray;
			if (arr != null)
			{
				foreach (var item in arr)
				{
					list.Add(new Passenger
					{
						Name = JsonUtil.Str(item, "passenger_name"),
						Sex = JsonUtil.Str(item, "sex_name"),
						IdTypeCode = JsonUtil.Str(item, "passenger_id_type_code"),
						IdTypeName = JsonUtil.Str(item, "passenger_id_type_name"),
						IdNo = JsonUtil.Str(item, "passenger_id_no"),
						TypeCode = JsonUtil.Str(item, "passenger_type"),
						TypeName = JsonUtil.Str(item, "passenger_type_name"),
						Phone = FirstNonEmpty(JsonUtil.Str(item, "mobile_no"), JsonUtil.Str(item, "phone_no")),
						VerifyState = FirstNonEmpty(JsonUtil.Str(item, "verify_state"), JsonUtil.Str(item, "passenger_verify_state")),
						AllEncStr = JsonUtil.Str(item, "allEncStr"),
						IsSelf = JsonUtil.Str(item, "isUserSelf") == "Y",
					});
				}
			}
			else
			{
				var exMsg = JsonUtil.Str(data, "exMsg");
				if (!string.IsNullOrEmpty(exMsg))
					return (null, exMsg);
			}

			return (list, null);
		}

		#endregion

		public async Task LogoutAsync()
		{
			try
			{
				await _http.GetAsync("/otn/login/loginOut", LoginPageReferer, true).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				AppLog.Warn("退出登录请求失败: " + ex.Message);
			}
			_http.ClearCookies();
		}
	}
}

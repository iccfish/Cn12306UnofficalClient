using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json.Linq;

namespace TobaNext.Core
{
	class OrderResult
	{
		public bool Success { get; set; }
		public string OrderId { get; set; } = "";
		public string Message { get; set; } = "";
		public string PayUrl { get; set; } = "https://kyfw.12306.cn/otn/payOrder/init";
		public bool NeedLogin { get; set; }
		public List<string> Log { get; } = new List<string>();
	}

	/// <summary>
	/// 下单接口（2026 版）
	/// 流程：submitOrderRequest -> initDc(取 Token) -> checkOrderInfo -> getQueueCountAsync
	///       -> confirmSingleForQueueAsys -> queryOrderWaitTime(排队取号)
	/// 对应官方页面在 2026 年的实际调用顺序，参数与官方一致。
	/// </summary>
	class OrderApi
	{
		readonly HttpSession _http;
		const string InitReferer = HttpSession.BaseUrl + "/otn/leftTicket/init";

		public OrderApi(HttpSession http)
		{
			_http = http;
		}

		public async Task<OrderResult> SubmitAsync(TrainTicket train, DateTime date, IList<Passenger> passengers, SeatOffer seat, Action<string> progress, CancellationToken ct = default(CancellationToken))
		{
			var result = new OrderResult();
			Action<string> step = s =>
			{
				result.Log.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + s);
				progress?.Invoke(s);
			};
			Func<string, OrderResult> fail = m =>
			{
				result.Message = m;
				result.Success = false;
				step("失败：" + m);
				return result;
			};

			if (train == null || seat == null || passengers == null || passengers.Count == 0)
				return fail("参数不完整");
			if (passengers.Count > 5)
				return fail("每单最多可为 5 位乘客购票");
			if (string.IsNullOrEmpty(train.SecretStr))
				return fail("车次信息已过期，请重新查询后再试");
			if (passengers.Any(p => string.IsNullOrEmpty(p.AllEncStr)))
				return fail("联系人信息不完整，请刷新常用联系人后重试");

			const string purpose = "ADULT";

			#region 1. submitOrderRequest

			step("正在提交订单请求…");
			var submitForm = new Dictionary<string, string>
			{
				{ "secretStr", HttpUtility.UrlDecode(train.SecretStr) ?? "" },
				{ "train_date", date.ToString("yyyy-MM-dd") },
				{ "back_train_date", DateTime.Now.ToString("yyyy-MM-dd") },
				{ "tour_flag", "dc" },
				{ "purpose_codes", purpose },
				{ "query_from_station_name", train.FromName ?? "" },
				{ "query_to_station_name", train.ToName ?? "" },
				{ "undefined", "" }
			};
			var submitRes = await _http.PostFormAsync("/otn/leftTicket/submitOrderRequest", submitForm, InitReferer, false).ConfigureAwait(false);
			if (!submitRes.Ok)
				return fail("网络错误：" + (submitRes.Error ?? ("HTTP " + submitRes.Status)));

			var submitObj = JsonUtil.Parse(submitRes.Text);
			if (submitObj == null)
			{
				result.NeedLogin = submitRes.IsHtml;
				return fail(result.NeedLogin ? "登录状态已失效，请重新登录" : "提交订单请求失败（服务器响应异常）");
			}
			if (!JsonUtil.Bool(submitObj, "status"))
			{
				var msg = JoinMessages(submitObj);
				if (msg.Contains("未登录") || msg.Contains("重新登录") || msg.Contains("登录"))
					result.NeedLogin = true;
				return fail(string.IsNullOrEmpty(msg) ? "提交订单请求失败" : msg);
			}
			step("订单请求已受理");

			#endregion

			#region 2. initDc：获取 Token 与订单表单信息

			step("正在获取订单确认信息…");
			var dcRes = await _http.PostFormAsync("/otn/confirmPassenger/initDc", new Dictionary<string, string> { { "_json_att", "" } }, InitReferer, true).ConfigureAwait(false);
			if (!dcRes.Ok)
				return fail("网络错误：" + (dcRes.Error ?? ("HTTP " + dcRes.Status)));
			var html = dcRes.Text ?? "";
			if (html.Length < 50)
				return fail("订单确认页面返回异常，请重试");

			var tokenMatch = Regex.Match(html, @"globalRepeatSubmitToken\s*=\s*['""]([^'""]+)['""]");
			if (!tokenMatch.Success)
			{
				var isLogin = html.IndexOf("login", StringComparison.OrdinalIgnoreCase) >= 0 && html.TrimStart().StartsWith("<");
				result.NeedLogin = isLogin;
				return fail(isLogin ? "登录状态已失效，请重新登录" : "未能获取订单提交凭证（Token），请重试");
			}
			var token = tokenMatch.Groups[1].Value;

			var formMatch = Regex.Match(html, @"ticketInfoForPassengerForm\s*=\s*([^;]+);", RegexOptions.Singleline);
			JObject formInfo = null;
			if (formMatch.Success)
			{
				var raw = formMatch.Groups[1].Value.Trim();
				try { formInfo = JObject.Parse(raw); }
				catch (Exception)
				{
					var brace = Regex.Match(raw, @"\{[\s\S]*\}");
					if (brace.Success)
					{
						try { formInfo = JObject.Parse(brace.Value); } catch (Exception) { }
					}
				}
			}
			if (formInfo == null)
				return fail("未能解析订单确认信息，服务器接口可能已调整");

			var keyCheck = JsonUtil.Str(formInfo, "key_check_isChange");
			var leftTicketStr = JsonUtil.Str(formInfo, "leftTicketStr");
			var trainLocation = JsonUtil.Str(formInfo, "train_location");
			var isAsync = JsonUtil.Str(formInfo, "isAsync");
			var needSlide = JsonUtil.Str(formInfo, "if_check_slide_passcode") == "1";
			step($"订单信息就绪（{(isAsync == "1" ? "异步" : "同步")}提交{(needSlide ? "，需要滑块验证" : "")}）");

			#endregion

			#region 3. checkOrderInfo

			step("正在校验乘客信息…");
			var passengerTicketStr = string.Join("_", passengers.Select(p => $"{seat.Code},0,{p.TicketPassengerType},{p.Name},{p.TicketIdType},{p.IdNo},{p.Phone ?? ""},N,{p.AllEncStr}"));
			var oldPassengerStr = string.Join("_", passengers.Select(p => $"{p.Name},{p.TicketIdType},{p.IdNo},{p.TicketPassengerType}")) + "_";

			var checkForm = new Dictionary<string, string>
			{
				{ "cancel_flag", "2" },
				{ "bed_level_order_num", "000000000000000000000000000000" },
				{ "passengerTicketStr", passengerTicketStr },
				{ "oldPassengerStr", oldPassengerStr },
				{ "tour_flag", "dc" },
				{ "randCode", "" },
				{ "_json_att", "" },
				{ "REPEAT_SUBMIT_TOKEN", token },
				{ "whatsSelect", "1" },
				{ "scene", "nc_login" }
			};
			var checkRes = await _http.PostFormAsync("/otn/confirmPassenger/checkOrderInfo", checkForm, InitReferer, true).ConfigureAwait(false);
			if (!checkRes.Ok)
				return fail("网络错误：" + (checkRes.Error ?? ("HTTP " + checkRes.Status)));
			var checkObj = JsonUtil.Parse(checkRes.Text);
			if (checkObj == null)
				return fail("校验乘客信息失败（服务器响应异常）");
			var checkData = checkObj["data"];
			if (!JsonUtil.Bool(checkObj, "status") || checkData == null || checkData.Type == JTokenType.Null)
			{
				var msg = JoinMessages(checkObj);
				return fail(string.IsNullOrEmpty(msg) ? "校验乘客信息失败" : msg);
			}
			if (JsonUtil.Bool(checkData, "isRelogin"))
			{
				result.NeedLogin = true;
				return fail("登录状态异常，请重新登录");
			}
			var checkErr = FirstNonEmpty(JsonUtil.Str(checkData, "errMsg"), JsonUtil.Str(checkData, "get608Msg"));
			if (!JsonUtil.Bool(checkData, "submitStatus") || !string.IsNullOrEmpty(checkErr))
				return fail(string.IsNullOrEmpty(checkErr) ? "订单校验未通过" : checkErr);

			if (JsonUtil.Str(checkData, "ifShowPassCode") == "Y")
				return fail("12306 要求图形验证码验证，本客户端暂不支持，请前往官网或 App 下单");

			var isCheckOrderInfo = JsonUtil.Str(checkData, "isCheckOrderInfo");
			step("乘客信息校验通过");

			#endregion

			#region 4. getQueueCountAsync

			step("正在查询排队情况…");
			var queueForm = new Dictionary<string, string>
			{
				{ "train_date", date.ToUniversalTime().ToString("R") },
				{ "train_no", train.TrainNo ?? "" },
				{ "stationTrainCode", train.Code ?? "" },
				{ "seatType", seat.Code ?? "" },
				{ "fromStationTelecode", train.FromCode ?? "" },
				{ "toStationTelecode", train.ToCode ?? "" },
				{ "leftTicket", leftTicketStr },
				{ "purpose_codes", purpose },
				{ "_json_att", "" },
				{ "REPEAT_SUBMIT_TOKEN", token },
				{ "isCheckOrderInfo", string.IsNullOrEmpty(isCheckOrderInfo) ? "1" : isCheckOrderInfo }
			};
			var queueRes = await _http.PostFormAsync("/otn/confirmPassenger/getQueueCountAsync", queueForm, InitReferer, true).ConfigureAwait(false);
			if (queueRes.Ok)
			{
				var queueObj = JsonUtil.Parse(queueRes.Text);
				if (queueObj == null || !JsonUtil.Bool(queueObj, "status") || queueObj["data"] == null || queueObj["data"].Type == JTokenType.Null)
				{
					var msg = queueObj != null ? JoinMessages(queueObj) : "";
					if (string.IsNullOrEmpty(msg))
						msg = "系统忙，可能登录已被限制，请稍后重试";
					return fail(msg);
				}
				var queueData = queueObj["data"];
				if (JsonUtil.Str(queueData, "isRelogin") == "Y")
				{
					result.NeedLogin = true;
					return fail("登录状态异常，请重新登录");
				}
				var count = JsonUtil.Str(queueData, "countT");
				step($"排队信息：当前排队 {count} 人" + (JsonUtil.Str(queueData, "op_2") == "true" ? "（排队人数较多）" : ""));
			}

			#endregion

			#region 5. confirmSingleForQueue

			step("正在提交订单（锁定席位）…");
			var confirmUrl = isAsync == "1" ? "/otn/confirmPassenger/confirmSingleForQueueAsys" : "/otn/confirmPassenger/confirmSingleForQueue";
			var confirmForm = new Dictionary<string, string>
			{
				{ "passengerTicketStr", passengerTicketStr },
				{ "oldPassengerStr", oldPassengerStr },
				{ "randCode", "" },
				{ "purpose_codes", purpose },
				{ "key_check_isChange", keyCheck },
				{ "leftTicketStr", leftTicketStr },
				{ "train_location", trainLocation },
				{ "choose_seats", "" },
				{ "seatDetailType", "000" },
				{ "_json_att", "" },
				{ "REPEAT_SUBMIT_TOKEN", token },
				{ "whatsSelect", "1" }
			};
			var confirmRes = await _http.PostFormAsync(confirmUrl, confirmForm, InitReferer, true).ConfigureAwait(false);
			if (!confirmRes.Ok)
				return fail("网络错误：" + (confirmRes.Error ?? ("HTTP " + confirmRes.Status)));
			var confirmObj = JsonUtil.Parse(confirmRes.Text);
			if (confirmObj == null)
				return fail("提交订单失败（服务器响应异常）");
			var confirmData = confirmObj["data"];
			if (!JsonUtil.Bool(confirmObj, "status") || confirmData == null || confirmData.Type == JTokenType.Null)
			{
				var msg = JoinMessages(confirmObj);
				return fail(string.IsNullOrEmpty(msg) ? "提交订单失败" : msg);
			}
			if (!JsonUtil.Bool(confirmData, "submitStatus"))
			{
				var err = FirstNonEmpty(JsonUtil.Str(confirmData, "errMsg"), JoinMessages(confirmObj));
				return fail(string.IsNullOrEmpty(err) ? "提交订单失败" : err);
			}
			step("订单已提交，正在排队分配席位…");

			#endregion

			#region 6. queryOrderWaitTime（排队等待结果）

			var orderId = "";
			var lastStatus = "";
			for (var i = 0; i < 45 && !ct.IsCancellationRequested; i++)
			{
				var random = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
				var waitUrl = "/otn/confirmPassenger/queryOrderWaitTime?random=" + random + "&tourFlag=dc&_json_att=&REPEAT_SUBMIT_TOKEN=" + Uri.EscapeDataString(token);
				var waitRes = await _http.GetAsync(HttpSession.BaseUrl + waitUrl, InitReferer, true).ConfigureAwait(false);
				if (waitRes.Ok)
				{
					var waitObj = JsonUtil.Parse(waitRes.Text);
					var waitData = waitObj != null ? waitObj["data"] : null;
					if (waitData != null && waitData.Type != JTokenType.Null)
					{
						var waitTime = (int)JsonUtil.Long(waitData, "waitTime");
						var waitCount = JsonUtil.Long(waitData, "waitCount");
						var msg = JsonUtil.Str(waitData, "msg");
						if (waitTime == -1)
						{
							orderId = JsonUtil.Str(waitData, "orderId");
							break;
						}
						if (waitTime == -2)
							return fail(string.IsNullOrEmpty(msg) ? "占座失败" : msg);
						if (waitTime == -3)
							return fail("订单被系统撤销，请重新查询后再次下单");
						if (waitTime == -4)
							return fail("排队已取消");

						var status = string.IsNullOrEmpty(msg)
							? $"排队中… 前方约 {waitCount} 人，预计等待 {Math.Max(0, waitTime)} 秒"
							: msg + (waitCount > 0 ? $"（前方约 {waitCount} 人）" : "");
						if (status != lastStatus)
						{
							lastStatus = status;
							step(status);
						}
					}
				}
				await Task.Delay(2000, ct).ConfigureAwait(false);
			}

			if (string.IsNullOrEmpty(orderId))
			{
				// 等待超时：到未完成订单里查一下是否其实已经出票
				var check = await QueryNotCompleteOrderIdAsync(token).ConfigureAwait(false);
				if (!string.IsNullOrEmpty(check))
					orderId = check;
			}

			if (string.IsNullOrEmpty(orderId))
				return fail("等待排队结果超时。订单可能仍在处理中，请稍后到 12306「未完成订单」中查看");

			result.Success = true;
			result.OrderId = orderId;
			result.Message = "订票成功，请在 30 分钟内完成支付";
			step("订票成功！订单号：" + orderId);
			step("请前往 12306 官网或 App 完成支付");
			return result;

			#endregion
		}

		async Task<string> QueryNotCompleteOrderIdAsync(string token)
		{
			try
			{
				var res = await _http.PostFormAsync("/otn/queryOrder/queryMyOrderNoComplete", new Dictionary<string, string>
				{
					{ "_json_att", "" },
					{ "REPEAT_SUBMIT_TOKEN", token ?? "" }
				}, HttpSession.BaseUrl + "/otn/queryOrder/initNoComplete", true).ConfigureAwait(false);
				if (!res.Ok) return "";
				var obj = JsonUtil.Parse(res.Text);
				var list = obj?["data"]?["orderDBList"] as JArray;
				if (list == null || list.Count == 0) return "";
				return JsonUtil.Str(list[0], "sequence_no");
			}
			catch (Exception)
			{
				return "";
			}
		}

		static string JoinMessages(JObject obj)
		{
			var list = new List<string>();
			var messages = obj["messages"];
			if (messages is JArray)
			{
				foreach (var m in (JArray)messages)
				{
					var s = (m.ToString() ?? "").Trim();
					if (!string.IsNullOrEmpty(s) && !list.Contains(s)) list.Add(s);
				}
			}
			else if (messages != null && messages.Type == JTokenType.String)
			{
				var s = messages.ToString().Trim();
				if (!string.IsNullOrEmpty(s)) list.Add(s);
			}
			var data = obj["data"];
			if (data != null && data.Type == JTokenType.Object)
			{
				var s = FirstNonEmpty(JsonUtil.Str(data, "errMsg"), JsonUtil.Str(data, "exMsg"), JsonUtil.Str(data, "msg"));
				if (!string.IsNullOrEmpty(s) && !list.Contains(s)) list.Add(s);
			}
			return string.Join("；", list);
		}

		static string FirstNonEmpty(params string[] values)
		{
			return values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
		}
	}
}

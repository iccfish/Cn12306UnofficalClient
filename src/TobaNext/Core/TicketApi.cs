using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

namespace TobaNext.Core
{
	/// <summary>
	/// 余票查询接口（2026 版）
	/// 流程：GET /otn/leftTicket/init 获取动态查询路径 CLeftTicketUrl（如 leftTicket/queryG）
	///       GET /otn/{CLeftTicketUrl}?leftTicketDTO.*  获取余票
	/// 说明：2025 年起查询路径会轮换，响应里也可能返回 c_url 要求切换，这里都做了兼容。
	/// </summary>
	class TicketApi
	{
		const string InitUrl = "/otn/leftTicket/init";
		readonly HttpSession _http;
		string _queryPath;
		public string LastQueryUrl { get; private set; } = "";

		public TicketApi(HttpSession http)
		{
			_http = http;
		}

		/// <summary>
		/// 从 /otn/leftTicket/init 页面解析当前查询路径
		/// </summary>
		public async Task<bool> InitAsync(bool force = false)
		{
			if (!force && !string.IsNullOrEmpty(_queryPath))
				return true;

			var res = await _http.GetAsync(InitUrl, HttpSession.BaseUrl + "/otn/leftTicket/init", false, "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8").ConfigureAwait(false);
			if (!res.Ok || string.IsNullOrEmpty(res.Text))
			{
				AppLog.Warn("初始化查询页失败: " + (res.Error ?? res.Status.ToString()));
				return false;
			}
			var m = Regex.Match(res.Text, @"CLeftTicketUrl\s*=\s*['""]([^'""]+)['""]");
			if (!m.Success)
			{
				AppLog.Warn("无法从查询页解析 CLeftTicketUrl");
				return false;
			}
			_queryPath = m.Groups[1].Value.Trim().TrimStart('/');
			if (_queryPath.StartsWith("otn/", StringComparison.OrdinalIgnoreCase))
				_queryPath = _queryPath.Substring(4);
			AppLog.Info("查询路径: " + _queryPath);
			return true;
		}

		public async Task<TicketQueryResult> QueryAsync(string fromCode, string toCode, DateTime date, bool student)
		{
			var result = new TicketQueryResult();
			var ok = await InitAsync().ConfigureAwait(false);
			if (!ok)
			{
				result.Error = "无法获取查询接口，请检查网络连接";
				return result;
			}

			SetQueryCookies(fromCode, toCode, date);

			for (var attempt = 0; attempt < 2; attempt++)
			{
				var path = _queryPath;
				var url = $"{HttpSession.BaseUrl}/otn/{path}?leftTicketDTO.train_date={date:yyyy-MM-dd}&leftTicketDTO.from_station={Uri.EscapeDataString(fromCode)}&leftTicketDTO.to_station={Uri.EscapeDataString(toCode)}&purpose_codes={(student ? "0X00" : "ADULT")}";
				LastQueryUrl = url;

				var res = await _http.GetAsync(url, HttpSession.BaseUrl + InitUrl, true).ConfigureAwait(false);
				if (!res.Ok)
				{
					result.Error = "网络错误：" + (res.Error ?? ("HTTP " + res.Status));
					return result;
				}

				var obj = JsonUtil.Parse(res.Text);
				if (obj == null)
				{
					// 可能被重定向到登录/错误页，重新初始化查询路径后再试
					await InitAsync(true).ConfigureAwait(false);
					continue;
				}

				if (!JsonUtil.Bool(obj, "status"))
				{
					// 接口路径轮换：响应里会带 c_url
					var curl = JsonUtil.Str(obj, "c_url");
					if (!string.IsNullOrEmpty(curl) && attempt == 0)
					{
						_queryPath = curl.Trim().TrimStart('/');
						if (_queryPath.StartsWith("otn/", StringComparison.OrdinalIgnoreCase))
							_queryPath = _queryPath.Substring(4);
						AppLog.Info("查询路径已切换为: " + _queryPath);
						continue;
					}
					if (attempt == 0 && string.IsNullOrEmpty(curl))
					{
						// 路径失效，重新读取 init 页面后再试一次
						var old = _queryPath;
						if (await InitAsync(true).ConfigureAwait(false) && old != _queryPath)
							continue;
					}

					var msg = ExtractMessage(obj);
					result.Error = string.IsNullOrEmpty(msg) ? "查询失败，请稍后重试" : msg;
					return result;
				}

				var data = obj["data"];
				var parsed = ParseData(data, date);
				if (parsed == null || parsed.Count == 0)
				{
					result.Error = "没有查到符合条件的车次：该路线当日可能没有直达列车，请尝试更换日期或车站";
					return result;
				}

				result.Trains = parsed;
				result.Success = true;
				result.QueryUrl = path;
				return result;
			}

			result.Error = "查询接口异常，请稍后重试";
			return result;
		}

		void SetQueryCookies(string fromCode, string toCode, DateTime date)
		{
			try
			{
				var from = StationService.FindByCode(fromCode);
				var to = StationService.FindByCode(toCode);
				_http.SetCookie("_jc_save_fromStation", Uri.EscapeDataString((from?.Name ?? fromCode) + "," + fromCode + "," + fromCode), "kyfw.12306.cn");
				_http.SetCookie("_jc_save_toStation", Uri.EscapeDataString((to?.Name ?? toCode) + "," + toCode + "," + toCode), "kyfw.12306.cn");
				_http.SetCookie("_jc_save_fromDate", date.ToString("yyyy-MM-dd"), "kyfw.12306.cn");
				_http.SetCookie("_jc_save_toDate", DateTime.Now.ToString("yyyy-MM-dd"), "kyfw.12306.cn");
				_http.SetCookie("_jc_save_wfdc_flag", "dc", "kyfw.12306.cn");
			}
			catch (Exception)
			{
			}
		}

		static string ExtractMessage(JObject obj)
		{
			var messages = obj["messages"];
			if (messages is JArray)
			{
				var arr = ((JArray)messages).Select(x => x.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
				if (arr.Length > 0) return string.Join("；", arr);
			}
			var err = JsonUtil.Str(obj, "errorMsg");
			if (!string.IsNullOrEmpty(err)) return err;
			return "";
		}

		List<TrainTicket> ParseData(JToken data, DateTime date)
		{
			if (data == null) return null;

			// 新格式：data.result = [ "字段|字段|...", ... ]
			var resultToken = data["result"];
			if (resultToken is JArray)
			{
				return ParseRows((JArray)resultToken);
			}

			// 旧格式（flag=1）：data 为 { "G1": { "queryLeftNewDTO": {...} }, ... }
			if (data is JObject)
			{
				var list = new List<TrainTicket>();
				foreach (var prop in ((JObject)data).Properties())
				{
					var dto = prop.Value["queryLeftNewDTO"];
					if (dto == null) continue;
					var t = ParseDto(dto);
					if (t != null) list.Add(t);
				}
				return list.Count > 0 ? list : null;
			}
			return null;
		}

		static List<TrainTicket> ParseRows(JArray rows)
		{
			var list = new List<TrainTicket>();
			foreach (var token in rows)
			{
				var row = token.ToString();
				if (string.IsNullOrEmpty(row)) continue;
				var f = row.Split('|');
				if (f.Length < 36) continue;
				try
				{
					var t = new TrainTicket
					{
						SecretStr = f[0],
						ButtonText = f[1],
						TrainNo = f[2],
						Code = f[3],
						StartStationCode = f[4],
						EndStationCode = f[5],
						FromCode = f[6],
						ToCode = f[7],
						StartTime = f[8],
						ArriveTime = f[9],
						Duration = f[10],
						CanBuyRaw = f[11],
						CanBuy = f[11] == "Y",
						StartDate = f[13],
						LocationCode = f[15],
						FromNo = f[16],
						ToNo = f[17],
						FromName = StationService.NameOfCode(f[6]),
						ToName = StationService.NameOfCode(f[7]),
						Houbu = f.Length > 37 && f[37] == "1",
						DynamicFlag = f.Length > 46 ? f[46] : "",
						SaleTime = f.Length > 55 ? f[55] : ""
					};
					t.Seats = ParseSeats(f);
					list.Add(t);
				}
				catch (Exception ex)
				{
					AppLog.Warn("解析车次行失败: " + ex.Message);
				}
			}
			return list;
		}

		static TrainTicket ParseDto(JToken dto)
		{
			var t = new TrainTicket
			{
				SecretStr = JsonUtil.Str(dto, "secretStr"),
				TrainNo = JsonUtil.Str(dto, "train_no"),
				Code = JsonUtil.Str(dto, "station_train_code"),
				StartStationCode = JsonUtil.Str(dto, "start_station_telecode"),
				EndStationCode = JsonUtil.Str(dto, "end_station_telecode"),
				FromCode = JsonUtil.Str(dto, "from_station_telecode"),
				ToCode = JsonUtil.Str(dto, "to_station_telecode"),
				FromName = StationService.NameOfCode(JsonUtil.Str(dto, "from_station_telecode")),
				ToName = StationService.NameOfCode(JsonUtil.Str(dto, "to_station_telecode")),
				StartTime = JsonUtil.Str(dto, "start_time"),
				ArriveTime = JsonUtil.Str(dto, "arrive_time"),
				Duration = JsonUtil.Str(dto, "lishi"),
				CanBuyRaw = JsonUtil.Str(dto, "canWebBuy"),
				CanBuy = JsonUtil.Str(dto, "canWebBuy") == "Y",
				StartDate = JsonUtil.Str(dto, "start_train_date"),
				LocationCode = JsonUtil.Str(dto, "location_code"),
				FromNo = JsonUtil.Str(dto, "from_station_no"),
				ToNo = JsonUtil.Str(dto, "to_station_no"),
				Houbu = JsonUtil.Bool(dto, "houbu_train_flag"),
				DynamicFlag = JsonUtil.Str(dto, "dw_flag"),
				SaleTime = JsonUtil.Str(dto, "sale_time"),
			};

			var ypNew = JsonUtil.Str(dto, "yp_info_new");
			if (!string.IsNullOrEmpty(ypNew))
				t.Seats = ParseYpInfoNew(ypNew);
			if (t.Seats.Count == 0)
			{
				// 退回经典字段
				var map = new[]
				{
					new { Field = "swz_num", Code = "9" }, new { Field = "tz_num", Code = "P" }, new { Field = "zy_num", Code = "M" },
					new { Field = "ze_num", Code = "O" }, new { Field = "gg_num", Code = "D" }, new { Field = "gr_num", Code = "6" },
					new { Field = "rw_num", Code = "4" }, new { Field = "srrb_num", Code = "F" }, new { Field = "yw_num", Code = "3" },
					new { Field = "rz_num", Code = "2" }, new { Field = "yz_num", Code = "1" }, new { Field = "wz_num", Code = "W" },
				};
				foreach (var m in map)
				{
					var raw = JsonUtil.Str(dto, m.Field);
					var offer = OfferFromClassic(m.Code, raw);
					if (offer != null) t.Seats.Add(offer);
				}
			}
			return t;
		}

		static readonly Dictionary<string, string> SeatNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			{ "9", "商务座" }, { "P", "特等座" }, { "M", "一等座" }, { "D", "优选一等座" }, { "O", "二等座" }, { "S", "二等包座" },
			{ "6", "高级软卧" }, { "A", "高级动卧" }, { "4", "软卧" }, { "I", "一等卧" }, { "J", "二等卧" }, { "3", "硬卧" },
			{ "F", "动卧" }, { "2", "软座" }, { "1", "硬座" }, { "H", "其他" }, { "W", "无座" }
		};

		/// <summary>
		/// 解析 2025+ 的 yp_info_new 字段：每 10 位一组 —— 席别代码(1) + 票价×10(5) + 余票(4)
		/// 余票 >= 3000 表示“无座/有”，实际张数为 余票 - 3000
		/// </summary>
		static List<SeatOffer> ParseYpInfoNew(string info)
		{
			var list = new List<SeatOffer>();
			if (string.IsNullOrEmpty(info) || info.Length % 10 != 0) return list;
			for (var i = 0; i + 10 <= info.Length; i += 10)
			{
				var group = info.Substring(i, 10);
				var code = group.Substring(0, 1);
				decimal price;
				int count;
				if (!decimal.TryParse(group.Substring(1, 5), NumberStyles.Integer, CultureInfo.InvariantCulture, out price)) continue;
				if (!int.TryParse(group.Substring(6, 4), NumberStyles.Integer, CultureInfo.InvariantCulture, out count)) continue;
				price = price / 10m;

				string name;
				var standing = false;
				if (SeatNames.TryGetValue(code, out name))
				{
					// 同一席别代码出现第二次，说明是无座（如二等座无座、硬座无座）
					if (list.Any(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase) && !s.IsStanding))
					{
						standing = true;
						name = "无座";
					}
				}
				else
				{
					name = code;
				}

				var unlimited = false;
				if (count >= 3000)
				{
					unlimited = true;
					count -= 3000;
				}
				else if (standing)
				{
					unlimited = count > 0;
				}

				list.Add(new SeatOffer
				{
					Code = standing ? "1" : code,
					Name = name,
					Price = price,
					Count = count,
					Unlimited = unlimited || (standing && count > 0),
					IsStanding = standing,
				});
			}
			return list;
		}

		static List<SeatOffer> ParseSeats(string[] f)
		{
			// 新字段（index 39）优先
			if (f.Length > 39 && !string.IsNullOrEmpty(f[39]))
			{
				var seats = ParseYpInfoNew(f[39]);
				if (seats.Count > 0)
					return seats;
			}

			// 退回经典字段
			var list = new List<SeatOffer>();
			var classic = new[]
			{
				new { Index = 32, Code = "9", Name = "商务座" }, new { Index = 31, Code = "M", Name = "一等座" },
				new { Index = 30, Code = "O", Name = "二等座" }, new { Index = 21, Code = "6", Name = "高级软卧" },
				new { Index = 23, Code = "4", Name = "软卧" }, new { Index = 33, Code = "F", Name = "动卧" },
				new { Index = 28, Code = "3", Name = "硬卧" }, new { Index = 24, Code = "2", Name = "软座" },
				new { Index = 29, Code = "1", Name = "硬座" },
			};
			foreach (var c in classic)
			{
				if (c.Index >= f.Length) continue;
				var raw = f[c.Index];
				if (string.IsNullOrEmpty(raw) || raw == "--" || raw == "*" || raw == "无") continue;
				var offer = new SeatOffer { Code = c.Code, Name = c.Name };
				int n;
				if (raw == "有") { offer.Unlimited = true; }
				else if (int.TryParse(raw, out n)) { offer.Count = n; offer.Unlimited = false; }
				else continue;
				list.Add(offer);
			}
			if (f.Length > 26 && f[26] == "有")
				list.Add(new SeatOffer { Code = "1", Name = "无座", Unlimited = true, IsStanding = true });
			return list;
		}

		static SeatOffer OfferFromClassic(string code, string raw)
		{
			if (string.IsNullOrEmpty(raw) || raw == "--" || raw == "*" || raw == "无") return null;
			string name;
			SeatNames.TryGetValue(code, out name);
			var offer = new SeatOffer { Code = code, Name = name ?? code, IsStanding = code == "W" };
			int n;
			if (raw == "有") offer.Unlimited = true;
			else if (int.TryParse(raw, out n)) offer.Count = n;
			else return null;
			return offer;
		}
	}
}

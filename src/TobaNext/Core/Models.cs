using System;
using System.Collections.Generic;
using System.Linq;

namespace TobaNext.Core
{
	/// <summary>
	/// 车站（来源：12306 station_name.js）
	/// </summary>
	class Station
	{
		public string Name { get; set; }
		public string Code { get; set; }
		public string Pinyin { get; set; }
		public string ShortPinyin { get; set; }
		public string Region { get; set; }
		public int Order { get; set; }

		public override string ToString() => Name;
	}

	/// <summary>
	/// 席别余票
	/// </summary>
	class SeatOffer
	{
		/// <summary>下单用的席别代码，如 O=二等座、M=一等座、9=商务座、1=硬座/无座</summary>
		public string Code { get; set; }
		public string Name { get; set; }
		/// <summary>票价（元），未知时为 0</summary>
		public decimal Price { get; set; }
		/// <summary>余票数；Unlimited 为 true 时无意义</summary>
		public int Count { get; set; }
		/// <summary>余票充足（显示“有”/无座）</summary>
		public bool Unlimited { get; set; }
		public bool IsStanding { get; set; }

		public bool HasTicket => Unlimited || Count > 0;

		/// <summary>用于界面显示的余票文本</summary>
		public string CountText => Unlimited ? "有" : (Count > 0 ? Count.ToString() : "无");
	}

	/// <summary>
	/// 一趟车次
	/// </summary>
	class TrainTicket
	{
		public string SecretStr { get; set; }
		public string TrainNo { get; set; }
		public string Code { get; set; }
		public string StartStationCode { get; set; }
		public string EndStationCode { get; set; }
		public string FromCode { get; set; }
		public string ToCode { get; set; }
		public string FromName { get; set; }
		public string ToName { get; set; }
		public string StartTime { get; set; }
		public string ArriveTime { get; set; }
		public string Duration { get; set; }
		public string StartDate { get; set; }
		public bool CanBuy { get; set; }
		public string CanBuyRaw { get; set; }
		public string ButtonText { get; set; }
		public string LocationCode { get; set; }
		public string FromNo { get; set; }
		public string ToNo { get; set; }
		public string DynamicFlag { get; set; }
		public string SaleTime { get; set; }
		public bool Houbu { get; set; }
		public List<SeatOffer> Seats { get; set; } = new List<SeatOffer>();

		public bool IsStartStation => !string.IsNullOrEmpty(StartStationCode) && StartStationCode == FromCode;

		public bool HasTicket => Seats.Any(s => s.HasTicket);

		public bool CanBookNow => CanBuy && HasTicket && !string.IsNullOrEmpty(SecretStr);

		/// <summary>历时（分钟）</summary>
		public int DurationMinutes
		{
			get
			{
				var parts = (Duration ?? "").Split(':');
				int h, m;
				if (parts.Length == 2 && int.TryParse(parts[0], out h) && int.TryParse(parts[1], out m))
					return h * 60 + m;
				return 0;
			}
		}

		/// <summary>是否跨天到达（+N 天）</summary>
		public int ArriveDayOffset
		{
			get
			{
				var s = SplitTime(StartTime);
				var a = SplitTime(ArriveTime);
				if (!s.HasValue || !a.HasValue) return 0;
				var total = s.Value + DurationMinutes;
				return total / (24 * 60);
			}
		}

		static int? SplitTime(string t)
		{
			var parts = (t ?? "").Split(':');
			int h, m;
			if (parts.Length == 2 && int.TryParse(parts[0], out h) && int.TryParse(parts[1], out m))
				return h * 60 + m;
			return null;
		}

		/// <summary>车次等级：G/C/D/Z/T/K 等</summary>
		public string TrainType
		{
			get
			{
				if (string.IsNullOrEmpty(Code)) return "";
				var c = char.ToUpperInvariant(Code[0]);
				if (c == 'G' || c == 'C' || c == 'D') return c.ToString();
				if (c == 'Z' || c == 'T' || c == 'K') return c.ToString();
				return "其他";
			}
		}

		/// <summary>车次后面的标签（复兴号 / 智能动车组 / 静音车厢 等）</summary>
		public List<string> Badges
		{
			get
			{
				var list = new List<string>();
				var f = (DynamicFlag ?? "").Split('#');
				if (f.Length > 0 && f[0] == "5") list.Add("智能");
				if (f.Length > 1 && f[1] == "1") list.Add("复兴号");
				if (f.Length > 2 && f[2].StartsWith("Q")) list.Add("静音");
				return list;
			}
		}

		public decimal LowestPrice
		{
			get
			{
				var prices = Seats.Where(s => s.HasTicket && s.Price > 0).Select(s => s.Price).ToList();
				return prices.Count > 0 ? prices.Min() : 0;
			}
		}
	}

	class TicketQueryResult
	{
		public bool Success { get; set; }
		public string Error { get; set; }
		public List<TrainTicket> Trains { get; set; } = new List<TrainTicket>();
		public string QueryUrl { get; set; }
	}

	/// <summary>常用联系人</summary>
	class Passenger
	{
		public string Name { get; set; }
		public string IdTypeName { get; set; }
		public string IdTypeCode { get; set; }
		public string IdNo { get; set; }
		public string TypeName { get; set; }
		public string TypeCode { get; set; }
		public string Phone { get; set; }
		public string VerifyState { get; set; }
		public string Sex { get; set; }
		/// <summary>12306 返回的联系人密文，下单时随 passengerTicketStr 一起提交</summary>
		public string AllEncStr { get; set; }
		public bool IsSelf { get; set; }

		public string MaskedIdNo
		{
			get
			{
				if (string.IsNullOrEmpty(IdNo) || IdNo.Length < 8) return IdNo ?? "";
				return IdNo.Substring(0, 4) + new string('*', Math.Max(4, IdNo.Length - 8)) + IdNo.Substring(IdNo.Length - 4);
			}
		}

		/// <summary>用于 passengerTicketStr 的证件类型代码</summary>
		public string TicketIdType => string.IsNullOrEmpty(IdTypeCode) ? "1" : IdTypeCode;

		/// <summary>用于 oldPassengerStr 的乘客类型</summary>
		public string TicketPassengerType => string.IsNullOrEmpty(TypeCode) ? "1" : TypeCode;
	}

	class UserInfo
	{
		public string UserName { get; set; }
		public string DisplayName { get; set; }
	}

	/// <summary>二维码登录状态</summary>
	enum QrState
	{
		Waiting = 0,      // 未扫码
		Scanned = 1,      // 已扫码，等待确认
		Confirmed = 2,    // 已确认登录
		Expired = 3,      // 已失效
		Error = 5,        // 系统异常
		NetworkError = -1
	}
}

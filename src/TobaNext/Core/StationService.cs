using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TobaNext.Core
{
	/// <summary>
	/// 车站数据服务。优先使用本地缓存，过期后从 12306 的 station_name.js 更新。
	/// </summary>
	static class StationService
	{
		const string StationUrl = "https://kyfw.12306.cn/otn/resources/js/framework/station_name.js";
		static readonly TimeSpan CacheMaxAge = TimeSpan.FromDays(14);

		static readonly object _lock = new object();
		static List<Station> _stations = new List<Station>();
		static Dictionary<string, Station> _byCode = new Dictionary<string, Station>(StringComparer.OrdinalIgnoreCase);
		static Dictionary<string, Station> _byName = new Dictionary<string, Station>(StringComparer.OrdinalIgnoreCase);

		public static int Count => _stations.Count;

		public static IReadOnlyList<Station> All => _stations;

		/// <summary>
		/// 启动时同步加载：优先本地缓存，否则内置兜底车站
		/// </summary>
		public static void EnsureLoaded()
		{
			lock (_lock)
			{
				if (_stations.Count > 0) return;
				try
				{
					if (File.Exists(AppPaths.StationsFile))
					{
						var js = File.ReadAllText(AppPaths.StationsFile, Encoding.UTF8);
						ParseInto(js);
					}
				}
				catch (Exception ex)
				{
					AppLog.Warn("读取车站缓存失败: " + ex.Message);
				}
				if (_stations.Count == 0)
					ParseFallback();
			}
		}

		public static async Task<bool> RefreshAsync(bool force = false)
		{
			try
			{
				if (!force && File.Exists(AppPaths.StationsFile))
				{
					var age = DateTime.Now - File.GetLastWriteTime(AppPaths.StationsFile);
					if (age < CacheMaxAge && _stations.Count > 1000)
						return true;
				}
				using (var http = new HttpSession())
				{
					var res = await http.GetAsync(StationUrl + "?station_version=1.9379").ConfigureAwait(false);
					if (!res.Ok || string.IsNullOrEmpty(res.Text) || res.Text.IndexOf("station_names", StringComparison.Ordinal) < 0)
						return false;
					lock (_lock)
					{
						ParseInto(res.Text);
					}
					File.WriteAllText(AppPaths.StationsFile, res.Text, Encoding.UTF8);
					AppLog.Info($"车站数据已更新：{_stations.Count} 个车站");
					return _stations.Count > 1000;
				}
			}
			catch (Exception ex)
			{
				AppLog.Warn("更新车站数据失败: " + ex.Message);
				return false;
			}
		}

		static void ParseInto(string js)
		{
			if (string.IsNullOrEmpty(js)) return;
			var start = js.IndexOf('\'');
			var end = js.LastIndexOf('\'');
			if (start < 0 || end <= start) return;
			var body = js.Substring(start + 1, end - start - 1);
			var list = new List<Station>();
			foreach (var item in body.Split(new[] { '@' }, StringSplitOptions.RemoveEmptyEntries))
			{
				var f = item.Split('|');
				if (f.Length < 5) continue;
				var name = f[1].Trim();
				var code = f[2].Trim().ToUpperInvariant();
				if (name.Length == 0 || code.Length == 0) continue;
				int order;
				int.TryParse(f[5], out order);
				list.Add(new Station
				{
					ShortPinyin = f[0].Trim().ToLowerInvariant(),
					Name = name,
					Code = code,
					Pinyin = f[3].Trim().ToLowerInvariant(),
					Order = order,
					Region = f.Length > 7 ? f[7].Trim() : ""
				});
			}
			if (list.Count < 50) return;

			var byCode = new Dictionary<string, Station>(StringComparer.OrdinalIgnoreCase);
			var byName = new Dictionary<string, Station>(StringComparer.OrdinalIgnoreCase);
			foreach (var s in list)
			{
				if (!byCode.ContainsKey(s.Code)) byCode[s.Code] = s;
				if (!byName.ContainsKey(s.Name)) byName[s.Name] = s;
			}
			_stations = list;
			_byCode = byCode;
			_byName = byName;
		}

		static void ParseFallback()
		{
			// 极少情况下（首次启动且无网络）使用的兜底车站列表
			const string data =
				"北京BJP,北京南VNP,北京西BXP,北京北VAP,北京东BOP,上海SHH,上海虹桥AOH,上海南SNH,上海西SXH," +
				"天津TJP,天津西TXP,重庆CQW,重庆北CUW,重庆西CXW,广州GZQ,广州南IZQ,广州东GGQ,深圳SZQ,深圳北IOQ," +
				"杭州HZH,杭州东HGH,南京NJH,南京南NKH,武汉WHN,汉口HKN,武昌WCN,西安XAY,西安北EAY,郑州ZZF,郑州东ZAF," +
				"成都CDW,成都东ICW,成都南CNW,长沙CSQ,长沙南CWQ,济南JNK,济南西JGK,青岛QDK,青岛北QHK,沈阳SYT,沈阳北SBT," +
				"哈尔滨HBB,哈尔滨西HEB,大连DLT,长春CCT,福州FZS,福州南FYS,厦门XMS,厦门北XKS,昆明KMM,贵阳GIW,南宁NNZ," +
				"合肥HFH,合肥南ENH,石家庄SJP,太原TNV,呼和浩特HHC,兰州LZJ,乌鲁木齐WMR,西宁XNO,银川YIJ,苏州SZH,无锡WXH," +
				"宁波NGH,温州RZH,徐州XCH,洛阳LYF,珠海ZHQ,三亚SEQ,海口HKQ,拉萨LSO,桂林GLZ,东莞DGQ,佛山FSQ,常州CZH,南通NUH,泉州QYS,香港西九龙XJA";
			var list = new List<Station>();
			var order = 0;
			foreach (var part in data.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
			{
				if (part.Length < 3) continue;
				var code = part.Substring(part.Length - 3);
				var name = part.Substring(0, part.Length - 3);
				list.Add(new Station { Name = name, Code = code, Pinyin = "", ShortPinyin = "", Order = order++ });
			}
			_stations = list;
			_byCode = list.ToDictionary(s => s.Code, StringComparer.OrdinalIgnoreCase);
			_byName = list.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
		}

		public static Station FindByName(string name)
		{
			if (string.IsNullOrWhiteSpace(name)) return null;
			EnsureLoaded();
			Station s;
			lock (_lock)
			{
				if (_byName.TryGetValue(name.Trim(), out s)) return s;
				if (_byCode.TryGetValue(name.Trim(), out s)) return s;
			}
			// “北京”匹配不到时，尝试“北京南”之类
			return Search(name.Trim(), 1).FirstOrDefault();
		}

		public static Station FindByCode(string code)
		{
			if (string.IsNullOrWhiteSpace(code)) return null;
			EnsureLoaded();
			lock (_lock)
			{
				Station s;
				return _byCode.TryGetValue(code.Trim(), out s) ? s : null;
			}
		}

		public static string NameOfCode(string code, string fallback = "")
		{
			var s = FindByCode(code);
			return s != null ? s.Name : (string.IsNullOrEmpty(fallback) ? code ?? "" : fallback);
		}

		/// <summary>
		/// 按 中文名 / 全拼 / 首字母 / 电报码 搜索车站
		/// </summary>
		public static List<Station> Search(string keyword, int limit = 30)
		{
			EnsureLoaded();
			keyword = (keyword ?? "").Trim();
			if (keyword.Length == 0)
			{
				lock (_lock) return _stations.OrderBy(s => s.Order).Take(limit).ToList();
			}
			lock (_lock)
			{
				return _stations
					.Select(s => new { S = s, Score = Score(s, keyword) })
					.Where(x => x.Score > 0)
					.OrderByDescending(x => x.Score)
					.ThenBy(x => x.S.Name.Length)
					.ThenBy(x => x.S.Order)
					.Take(limit)
					.Select(x => x.S)
					.ToList();
			}
		}

		static int Score(Station s, string kw)
		{
			var name = s.Name;
			var py = s.Pinyin ?? "";
			var sp = s.ShortPinyin ?? "";
			if (name.Equals(kw, StringComparison.OrdinalIgnoreCase)) return 100;
			if (s.Code.Equals(kw, StringComparison.OrdinalIgnoreCase)) return 95;
			if (name.StartsWith(kw, StringComparison.OrdinalIgnoreCase)) return 80;
			if (py.Length > 0 && py.StartsWith(kw, StringComparison.OrdinalIgnoreCase)) return 75;
			if (sp.Length > 0 && sp.StartsWith(kw, StringComparison.OrdinalIgnoreCase)) return 70;
			if (name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return 60;
			if (py.Length > 0 && py.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return 50;
			if (sp.Length > 0 && sp.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return 45;
			return 0;
		}
	}
}

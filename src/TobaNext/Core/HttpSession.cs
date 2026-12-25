using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TobaNext.Core
{
	class HttpResult
	{
		public int Status { get; set; }
		public string Text { get; set; } = "";
		public string FinalUrl { get; set; } = "";
		public string Error { get; set; }

		public bool Ok => Error == null && Status >= 200 && Status < 400;
		public bool IsHtml => Text != null && Text.TrimStart().StartsWith("<");
		public bool IsLoginRedirect => FinalUrl != null && (FinalUrl.IndexOf("/otn/resources/login", StringComparison.OrdinalIgnoreCase) >= 0
			|| FinalUrl.IndexOf("passport", StringComparison.OrdinalIgnoreCase) >= 0 && FinalUrl.IndexOf("login", StringComparison.OrdinalIgnoreCase) >= 0);
	}

	/// <summary>
	/// 12306 会话：基于 HttpClient 的 Cookie 容器封装
	/// </summary>
	class HttpSession : IDisposable
	{
		public const string BaseUrl = "https://kyfw.12306.cn";
		public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

		readonly CookieContainer _cookies = new CookieContainer();
		readonly HttpClient _client;

		public HttpSession()
		{
			var handler = new HttpClientHandler
			{
				CookieContainer = _cookies,
				UseCookies = true,
				AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
				AllowAutoRedirect = true,
				UseProxy = true,
			};
			_client = new HttpClient(handler)
			{
				Timeout = TimeSpan.FromSeconds(20)
			};
			_client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
			_client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.6");
			_client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json, text/javascript, */*; q=0.01");
		}

		public async Task<HttpResult> SendAsync(HttpMethod method, string url, IDictionary<string, string> form = null, string referer = null, bool xhr = false, string accept = null, string contentType = null)
		{
			if (url.StartsWith("/"))
				url = BaseUrl + url;

			try
			{
				using (var request = new HttpRequestMessage(method, url))
				{
					if (form != null)
					{
						request.Content = new FormUrlEncodedContent(form);
						if (!string.IsNullOrEmpty(contentType))
							request.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);
					}
					if (!string.IsNullOrEmpty(referer))
					{
						if (referer.StartsWith("/"))
							referer = BaseUrl + referer;
						request.Headers.TryAddWithoutValidation("Referer", referer);
					}
					if (xhr)
						request.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");
					if (!string.IsNullOrEmpty(accept))
						request.Headers.TryAddWithoutValidation("Accept", accept);
					if (method == HttpMethod.Post)
						request.Headers.TryAddWithoutValidation("Origin", BaseUrl);

					using (var response = await _client.SendAsync(request).ConfigureAwait(false))
					{
						var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
						var finalUrl = response.RequestMessage?.RequestUri?.ToString() ?? url;
						var result = new HttpResult
						{
							Status = (int)response.StatusCode,
							Text = text ?? "",
							FinalUrl = finalUrl
						};
						if (result.Status >= 400)
							result.Error = "HTTP " + result.Status;
						return result;
					}
				}
			}
			catch (TaskCanceledException)
			{
				return new HttpResult { Error = "请求超时" };
			}
			catch (Exception ex)
			{
				AppLog.Warn($"请求失败 {method} {url}: {ex.Message}");
				return new HttpResult { Error = ex.Message };
			}
		}

		public Task<HttpResult> GetAsync(string url, string referer = null, bool xhr = false, string accept = null)
			=> SendAsync(HttpMethod.Get, url, null, referer, xhr, accept);

		public Task<HttpResult> PostFormAsync(string url, IDictionary<string, string> form, string referer = null, bool xhr = true, string accept = null)
			=> SendAsync(HttpMethod.Post, url, form, referer, xhr, accept);

		#region Cookie 管理

		public string GetCookie(string name, string host = "kyfw.12306.cn")
		{
			try
			{
				var cookies = _cookies.GetCookies(new Uri("https://" + host));
				foreach (Cookie c in cookies)
				{
					if (string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
						return c.Value;
				}
			}
			catch (Exception)
			{
			}
			return "";
		}

		public void SetCookie(string name, string value, string domain = ".12306.cn", string path = "/")
		{
			try
			{
				_cookies.Add(new Cookie(name, value ?? "", path, domain));
			}
			catch (Exception)
			{
			}
		}

		public void ClearCookies()
		{
			try
			{
				foreach (Cookie c in _cookies.GetCookies(new Uri("https://kyfw.12306.cn")))
					c.Expired = true;
				foreach (Cookie c in _cookies.GetCookies(new Uri("https://www.12306.cn")))
					c.Expired = true;
			}
			catch (Exception)
			{
			}
		}

		public void SaveCookies(string file)
		{
			try
			{
				var list = new List<CookieDto>();
				foreach (var uri in new[] { "https://kyfw.12306.cn", "https://www.12306.cn" })
				{
					foreach (Cookie c in _cookies.GetCookies(new Uri(uri)))
					{
						list.Add(new CookieDto { Name = c.Name, Value = c.Value, Domain = c.Domain, Path = c.Path, Expires = c.Expires });
					}
				}
				File.WriteAllText(file, JsonConvert.SerializeObject(list), Encoding.UTF8);
			}
			catch (Exception ex)
			{
				AppLog.Warn("保存 Cookie 失败: " + ex.Message);
			}
		}

		public void LoadCookies(string file)
		{
			try
			{
				if (!File.Exists(file)) return;
				var list = JsonConvert.DeserializeObject<List<CookieDto>>(File.ReadAllText(file, Encoding.UTF8));
				if (list == null) return;
				foreach (var dto in list)
				{
					if (dto.Expires != DateTime.MinValue && dto.Expires < DateTime.Now) continue;
					var domain = string.IsNullOrEmpty(dto.Domain) ? "kyfw.12306.cn" : dto.Domain;
					var cookie = new Cookie(dto.Name, dto.Value ?? "", dto.Path ?? "/", domain);
					if (dto.Expires != DateTime.MinValue)
						cookie.Expires = dto.Expires;
					if (domain.StartsWith("."))
					{
						// 域 Cookie（如 .12306.cn）直接加入容器
						_cookies.Add(cookie);
					}
					else
					{
						// 主机 Cookie 需配合具体 URI 加入
						_cookies.Add(new Uri("https://" + domain + (dto.Path ?? "/")), cookie);
					}
				}
			}
			catch (Exception ex)
			{
				AppLog.Warn("读取 Cookie 失败: " + ex.Message);
			}
		}

		class CookieDto
		{
			public string Name { get; set; }
			public string Value { get; set; }
			public string Domain { get; set; }
			public string Path { get; set; }
			public DateTime Expires { get; set; }
		}

		#endregion

		public void Dispose()
		{
			_client.Dispose();
		}
	}

	static class JsonUtil
	{
		/// <summary>
		/// 宽容解析：自动剥离 JSONP 包装（如 callback({...})），也兼容前面带 BOM 或空白的内容
		/// </summary>
		public static JObject Parse(string text)
		{
			if (string.IsNullOrWhiteSpace(text)) return null;
			text = text.Trim().TrimStart('\uFEFF');
			if (text.Length == 0) return null;
			var start = text.IndexOf('{');
			if (start < 0) return null;
			var end = text.LastIndexOf('}');
			if (end <= start) return null;
			try
			{
				return JObject.Parse(text.Substring(start, end - start + 1));
			}
			catch (Exception)
			{
				return null;
			}
		}

		public static string Str(JToken token, string name)
		{
			if (token == null) return "";
			var v = token[name];
			if (v == null || v.Type == JTokenType.Null) return "";
			return v.Type == JTokenType.String ? v.ToString() : v.ToString(Formatting.None);
		}

		public static long Long(JToken token, string name)
		{
			if (token == null) return 0;
			var v = token[name];
			if (v == null) return 0;
			long r;
			return long.TryParse(v.ToString(), out r) ? r : 0;
		}

		public static bool Bool(JToken token, string name)
		{
			if (token == null) return false;
			var v = token[name];
			if (v == null) return false;
			var s = v.ToString();
			return s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1" || s.Equals("Y", StringComparison.OrdinalIgnoreCase);
		}
	}
}

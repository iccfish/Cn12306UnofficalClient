using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Newtonsoft.Json;

namespace TobaNext.Core
{
	/// <summary>
	/// 全局应用会话：持有网络会话、登录状态与联系人缓存
	/// </summary>
	class AppSession
	{
		public static AppSession Current { get; } = new AppSession();

		public HttpSession Http { get; }
		public TicketApi Tickets { get; }
		public AuthApi Auth { get; }
		public OrderApi Orders { get; }
		public AppSettings Settings { get; }

		public UserInfo User { get; private set; }
		public bool IsLoggedIn => User != null;
		public List<Passenger> Passengers { get; private set; } = new List<Passenger>();

		public event Action LoginStateChanged;
		public event Action PassengersChanged;

		AppSession()
		{
			Settings = AppSettings.Load();
			Http = new HttpSession();
			Tickets = new TicketApi(Http);
			Auth = new AuthApi(Http);
			Orders = new OrderApi(Http);
		}

		/// <summary>
		/// 启动时初始化：加载车站数据、恢复上次登录状态
		/// </summary>
		public async Task InitializeAsync()
		{
			StationService.EnsureLoaded();
			// 后台刷新车站数据，不阻塞界面
			var _ = StationService.RefreshAsync();

			try
			{
				if (File.Exists(AppPaths.CookiesFile) && File.Exists(AppPaths.SessionFile))
				{
					Http.LoadCookies(AppPaths.CookiesFile);
					// 用“我的 12306”接口校验会话是否仍有效
					UserInfo info = null;
					try { info = await Auth.GetUserInfoAsync().ConfigureAwait(false); } catch (Exception) { }
					if (info != null)
					{
						var saved = JsonConvert.DeserializeObject<UserInfo>(File.ReadAllText(AppPaths.SessionFile, Encoding.UTF8));
						if (string.IsNullOrEmpty(info.DisplayName) && saved != null && !string.IsNullOrEmpty(saved.DisplayName))
							info.DisplayName = saved.DisplayName;
						User = info;
						OnLoginStateChanged();
						await RefreshPassengersAsync().ConfigureAwait(false);
					}
					else
					{
						// 会话已失效，清理旧文件
						SafeDelete(AppPaths.SessionFile);
						SafeDelete(AppPaths.CookiesFile);
					}
				}
			}
			catch (Exception ex)
			{
				AppLog.Warn("恢复登录状态失败: " + ex.Message);
			}
		}

		/// <summary>
		/// 扫码确认后完成登录并保存会话
		/// </summary>
		public async Task<(bool ok, string message)> FinishLoginAsync()
		{
			var (ok, msg) = await Auth.CompleteLoginAsync().ConfigureAwait(false);
			if (!ok) return (false, msg);

			var info = await Auth.GetUserInfoAsync().ConfigureAwait(false) ?? new UserInfo { DisplayName = "已登录用户" };
			User = info;
			Http.SaveCookies(AppPaths.CookiesFile);
			try
			{
				File.WriteAllText(AppPaths.SessionFile, JsonConvert.SerializeObject(info), Encoding.UTF8);
			}
			catch (Exception ex)
			{
				AppLog.Warn("保存会话失败: " + ex.Message);
			}
			OnLoginStateChanged();
			await RefreshPassengersAsync().ConfigureAwait(false);
			return (true, "");
		}

		public async Task<(bool ok, string message)> RefreshPassengersAsync()
		{
			if (!IsLoggedIn) return (false, "尚未登录");
			var (list, error) = await Auth.GetPassengersAsync().ConfigureAwait(false);
			if (list == null)
			{
				AppLog.Warn("加载联系人失败: " + error);
				return (false, error ?? "加载联系人失败");
			}
			Passengers = list;
			PassengersChanged?.Invoke();
			return (true, "");
		}

		public async Task LogoutAsync()
		{
			await Auth.LogoutAsync().ConfigureAwait(false);
			User = null;
			Passengers = new List<Passenger>();
			SafeDelete(AppPaths.SessionFile);
			SafeDelete(AppPaths.CookiesFile);
			OnLoginStateChanged();
			PassengersChanged?.Invoke();
		}

		public void ReportSessionExpired()
		{
			if (User == null) return;
			User = null;
			Passengers = new List<Passenger>();
			SafeDelete(AppPaths.SessionFile);
			SafeDelete(AppPaths.CookiesFile);
			OnLoginStateChanged();
			PassengersChanged?.Invoke();
		}

		void OnLoginStateChanged() => LoginStateChanged?.Invoke();

		static void SafeDelete(string file)
		{
			try { if (File.Exists(file)) File.Delete(file); } catch (Exception) { }
		}
	}
}

using System;
using System.IO;
using System.Text;

using Newtonsoft.Json;

namespace TobaNext.Core
{
	/// <summary>
	/// 本地配置
	/// </summary>
	class AppSettings
	{
		public int QueryIntervalSeconds { get; set; } = 3;
		public bool AutoRefresh { get; set; } = false;
		public bool StudentDefault { get; set; } = false;
		public bool DarkMode { get; set; } = false;
		public bool TopMost { get; set; } = false;
		public string LastFrom { get; set; } = "北京南";
		public string LastTo { get; set; } = "上海虹桥";

		public static AppSettings Load()
		{
			try
			{
				if (File.Exists(AppPaths.SettingsFile))
				{
					var json = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8);
					var obj = JsonConvert.DeserializeObject<AppSettings>(json);
					if (obj != null)
					{
						obj.QueryIntervalSeconds = Math.Max(1, Math.Min(30, obj.QueryIntervalSeconds));
						return obj;
					}
				}
			}
			catch (Exception ex)
			{
				AppLog.Warn("读取设置失败，使用默认设置: " + ex.Message);
			}

			return new AppSettings();
		}

		public void Save()
		{
			try
			{
				File.WriteAllText(AppPaths.SettingsFile, JsonConvert.SerializeObject(this, Formatting.Indented), Encoding.UTF8);
			}
			catch (Exception ex)
			{
				AppLog.Warn("保存设置失败: " + ex.Message);
			}
		}
	}
}

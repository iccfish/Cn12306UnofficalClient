using System;
using System.IO;

namespace TobaNext.Core
{
	/// <summary>
	/// 本地数据目录（设置、会话、车站缓存、日志）
	/// </summary>
	static class AppPaths
	{
		public static string DataDir { get; }
		public static string SettingsFile => Path.Combine(DataDir, "settings.json");
		public static string CookiesFile => Path.Combine(DataDir, "cookies.json");
		public static string SessionFile => Path.Combine(DataDir, "session.json");
		public static string StationsFile => Path.Combine(DataDir, "stations.js");
		public static string LogFile => Path.Combine(DataDir, "logs", "app.log");

		static AppPaths()
		{
			var baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TobaNext");
			Directory.CreateDirectory(baseDir);
			Directory.CreateDirectory(Path.Combine(baseDir, "logs"));
			DataDir = baseDir;
		}
	}
}

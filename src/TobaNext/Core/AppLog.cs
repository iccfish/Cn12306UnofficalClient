using System;
using System.IO;
using System.Text;

namespace TobaNext.Core
{
	static class AppLog
	{
		static readonly object _lock = new object();

		public static void Init()
		{
			try
			{
				// 简单轮转：超过 1MB 就换新文件
				var fi = new FileInfo(AppPaths.LogFile);
				if (fi.Exists && fi.Length > 1024 * 1024)
				{
					var old = AppPaths.LogFile + ".old";
					if (File.Exists(old)) File.Delete(old);
					File.Move(AppPaths.LogFile, old);
				}
			}
			catch (Exception)
			{
				// 日志轮转失败不影响使用
			}
		}

		public static void Info(string message) => Write("INFO ", message, null);
		public static void Warn(string message) => Write("WARN ", message, null);
		public static void Error(string message, Exception ex = null) => Write("ERROR", message, ex);

		static void Write(string level, string message, Exception ex)
		{
			try
			{
				var sb = new StringBuilder();
				sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append(" [").Append(level).Append("] ").AppendLine(message);
				if (ex != null)
					sb.AppendLine(ex.ToString());

				lock (_lock)
				{
					File.AppendAllText(AppPaths.LogFile, sb.ToString(), Encoding.UTF8);
				}
			}
			catch (Exception)
			{
				// ignore
			}
		}
	}
}

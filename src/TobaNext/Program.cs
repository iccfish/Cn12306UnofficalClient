using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;

using TobaNext.Core;
using TobaNext.UI;

namespace TobaNext
{
	static class Program
	{
		public const string AppName = "订票助手 2026";
		public const string AppVersion = "2026.1.0";

		[STAThread]
		static void Main()
		{
			// 12306 现行站点全部使用 TLS 1.2+，.NET Framework 4.8 需显式启用
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
			ServicePointManager.DefaultConnectionLimit = 64;
			ServicePointManager.Expect100Continue = false;

			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);

			Ui.Initialize();
			Theme.Set(AppSession.Current.Settings.DarkMode);

			AppLog.Init();
			AppLog.Info($"{AppName} {AppVersion} 启动，DPI 缩放 {Ui.S:0.##}x");

			Application.ThreadException += (s, e) =>
			{
				AppLog.Error("未处理的界面异常", e.Exception);
				MessageBox.Show("发生了一个未预期的错误：\r\n" + e.Exception.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
			};
			AppDomain.CurrentDomain.UnhandledException += (s, e) =>
			{
				AppLog.Error("未处理的异常", e.ExceptionObject as Exception);
			};

			using (var form = new MainForm())
			{
				Application.Run(form);
			}
		}
	}
}

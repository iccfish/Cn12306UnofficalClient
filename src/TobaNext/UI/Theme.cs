using System;
using System.Drawing;

namespace TobaNext.UI
{
	/// <summary>
	/// 主题色板：浅色 / 深色
	/// </summary>
	class Theme
	{
		public static Theme Current { get; private set; } = CreateLight();

		public static event Action Changed;

		public bool IsDark { get; private set; }

		public Color WindowBg { get; private set; }
		public Color SidebarBg { get; private set; }
		public Color SidebarBorder { get; private set; }
		public Color CardBg { get; private set; }
		public Color CardBorder { get; private set; }
		public Color CardHover { get; private set; }
		public Color RowHover { get; private set; }
		public Color RowSelected { get; private set; }
		public Color InputBg { get; private set; }
		public Color InputBorder { get; private set; }
		public Color Divider { get; private set; }

		public Color Text { get; private set; }
		public Color SubText { get; private set; }
		public Color Muted { get; private set; }

		public Color Primary { get; private set; }
		public Color PrimaryHover { get; private set; }
		public Color PrimaryPressed { get; private set; }
		public Color OnPrimary { get; private set; }
		public Color PrimarySoft { get; private set; }
		public Color PrimarySoftText { get; private set; }

		public Color Success { get; private set; }
		public Color SuccessSoft { get; private set; }
		public Color SuccessBorder { get; private set; }
		public Color Warn { get; private set; }
		public Color WarnSoft { get; private set; }
		public Color WarnBorder { get; private set; }
		public Color Danger { get; private set; }
		public Color DangerSoft { get; private set; }
		public Color DangerBorder { get; private set; }
		public Color Info { get; private set; }
		public Color InfoSoft { get; private set; }
		public Color InfoBorder { get; private set; }

		public Color ChipBg { get; private set; }
		public Color ChipText { get; private set; }
		public Color ChipBorder { get; private set; }
		public Color ChipSelBg { get; private set; }
		public Color ChipSelText { get; private set; }

		public Color Track { get; private set; }
		public Color ScrollThumb { get; private set; }
		public Color ScrollThumbHover { get; private set; }
		public Color GhostHover { get; private set; }

		public static Color Hex(string hex)
		{
			return ColorTranslator.FromHtml(hex);
		}

		public static void Set(bool dark)
		{
			var next = dark ? CreateDark() : CreateLight();
			if (next.IsDark == Current.IsDark) return;
			Current = next;
			Changed?.Invoke();
		}

		public static Theme CreateLight()
		{
			return new Theme
			{
				IsDark = false,
				WindowBg = Hex("#F4F6FA"),
				SidebarBg = Hex("#FFFFFF"),
				SidebarBorder = Hex("#E8ECF3"),
				CardBg = Hex("#FFFFFF"),
				CardBorder = Hex("#E6EAF2"),
				CardHover = Hex("#FBFCFE"),
				RowHover = Hex("#F7F9FC"),
				RowSelected = Hex("#EFF5FF"),
				InputBg = Hex("#F7F9FC"),
				InputBorder = Hex("#E2E7F0"),
				Divider = Hex("#EDF0F5"),
				Text = Hex("#0F172A"),
				SubText = Hex("#475569"),
				Muted = Hex("#94A3B8"),
				Primary = Hex("#2563EB"),
				PrimaryHover = Hex("#1D4ED8"),
				PrimaryPressed = Hex("#1E40AF"),
				OnPrimary = Hex("#FFFFFF"),
				PrimarySoft = Hex("#EFF6FF"),
				PrimarySoftText = Hex("#1D4ED8"),
				Success = Hex("#059669"),
				SuccessSoft = Hex("#ECFDF5"),
				SuccessBorder = Hex("#A7F3D0"),
				Warn = Hex("#D97706"),
				WarnSoft = Hex("#FFFBEB"),
				WarnBorder = Hex("#FDE68A"),
				Danger = Hex("#DC2626"),
				DangerSoft = Hex("#FEF2F2"),
				DangerBorder = Hex("#FECACA"),
				Info = Hex("#4F46E5"),
				InfoSoft = Hex("#EEF2FF"),
				InfoBorder = Hex("#C7D2FE"),
				ChipBg = Hex("#EEF2F7"),
				ChipText = Hex("#334155"),
				ChipBorder = Hex("#E2E8F0"),
				ChipSelBg = Hex("#2563EB"),
				ChipSelText = Hex("#FFFFFF"),
				Track = Hex("#E2E8F0"),
				ScrollThumb = Hex("#CBD5E1"),
				ScrollThumbHover = Hex("#94A3B8"),
				GhostHover = Hex("#EFF2F7"),
			};
		}

		public static Theme CreateDark()
		{
			return new Theme
			{
				IsDark = true,
				WindowBg = Hex("#0B0E14"),
				SidebarBg = Hex("#11151D"),
				SidebarBorder = Hex("#1D2431"),
				CardBg = Hex("#141A24"),
				CardBorder = Hex("#232C3C"),
				CardHover = Hex("#18202C"),
				RowHover = Hex("#18202C"),
				RowSelected = Hex("#16233C"),
				InputBg = Hex("#0E131B"),
				InputBorder = Hex("#273144"),
				Divider = Hex("#1E2634"),
				Text = Hex("#F1F5F9"),
				SubText = Hex("#A6B1C4"),
				Muted = Hex("#66738B"),
				Primary = Hex("#3B82F6"),
				PrimaryHover = Hex("#60A5FA"),
				PrimaryPressed = Hex("#2563EB"),
				OnPrimary = Hex("#FFFFFF"),
				PrimarySoft = Hex("#17233B"),
				PrimarySoftText = Hex("#93C5FD"),
				Success = Hex("#34D399"),
				SuccessSoft = Hex("#0D2A22"),
				SuccessBorder = Hex("#1B5245"),
				Warn = Hex("#FBBF24"),
				WarnSoft = Hex("#2B2310"),
				WarnBorder = Hex("#5A4110"),
				Danger = Hex("#F87171"),
				DangerSoft = Hex("#2C1517"),
				DangerBorder = Hex("#5C2226"),
				Info = Hex("#818CF8"),
				InfoSoft = Hex("#1B203C"),
				InfoBorder = Hex("#363D70"),
				ChipBg = Hex("#1B2230"),
				ChipText = Hex("#C7D2E3"),
				ChipBorder = Hex("#2A3345"),
				ChipSelBg = Hex("#3B82F6"),
				ChipSelText = Hex("#FFFFFF"),
				Track = Hex("#232C3C"),
				ScrollThumb = Hex("#33415A"),
				ScrollThumbHover = Hex("#4B5C7B"),
				GhostHover = Hex("#1C2431"),
			};
		}
	}
}

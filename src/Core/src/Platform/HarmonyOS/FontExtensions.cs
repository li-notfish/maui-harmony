using HarmonyOS.Bindings.NativeNode;
using ArkText = HarmonyOS.ArkUI.Text;

namespace Microsoft.Maui.Platform
{
	public static class FontExtensions
	{
		public static void UpdateFont(this ArkText text, ITextStyle textStyle, IFontManager fontManager, double defaultFontSize = 16)
		{
			var font = textStyle.Font;
			text.FontSize = (float)(font.Size > 0 ? font.Size : defaultFontSize);

			var family = fontManager.GetFontFamily(font.Family);
			if (!string.IsNullOrWhiteSpace(family))
				text.SetFontFamily(family);

			text.SetFontWeight(ToPlatformFontWeight(font.Weight));
			text.SetFontStyle(font.Slant == FontSlant.Default
				? ArkUI_FontStyle.ARKUI_FONT_STYLE_NORMAL
				: ArkUI_FontStyle.ARKUI_FONT_STYLE_ITALIC);
		}

		internal static ArkUI_FontWeight ToPlatformFontWeight(FontWeight weight) =>
			weight == 0 ? ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W400 :
			System.Math.Clamp((int)weight / 100, 1, 9) switch
			{
				1 => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W100,
				2 => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W200,
				3 => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W300,
				4 => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W400,
				5 => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W500,
				6 => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W600,
				7 => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W700,
				8 => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W800,
				_ => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W900
			};
	}
}

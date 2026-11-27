using Microsoft.Maui.Platform;
using ArkText = HarmonyOS.ArkUI.Text;

namespace Microsoft.Maui.Handlers;

public partial class MenuFlyoutSeparatorHandler
{
	protected override ArkText CreatePlatformElement()
	{
		var text = new ArkText
		{
			Content = "────────",
			FontSize = (float)HarmonyControlDefaults.DetailTextFontSizeDefault
		};
		text.SetWidth(120f);
		text.SetHeight(1f);
		return text;
	}
}

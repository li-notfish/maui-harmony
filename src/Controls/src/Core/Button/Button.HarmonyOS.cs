using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls;

public partial class Button
{
	public static void MapText(IButtonHandler handler, Button button)
	{
		if (handler is ButtonHandler buttonHandler)
			buttonHandler.SetText(button.UpdateFormsText(button.Text, button.TextTransform));
	}

	public static void MapText(ButtonHandler handler, Button button) =>
		MapText((IButtonHandler)handler, button);

	public static void MapLineBreakMode(IButtonHandler handler, Button button)
	{
		if (handler is ButtonHandler buttonHandler)
			buttonHandler.SetLineBreakMode(button.LineBreakMode);
	}

	public static void MapLineBreakMode(ButtonHandler handler, Button button) =>
		MapLineBreakMode((IButtonHandler)handler, button);

	public static void MapWidthRequest(IButtonHandler handler, Button button)
	{
		if (button.WidthRequest >= 0)
			handler.PlatformView?.SetWidth((float)button.WidthRequest);
	}

	public static void MapHeightRequest(IButtonHandler handler, Button button)
	{
		if (button.HeightRequest >= 0)
			handler.PlatformView?.SetHeight((float)button.HeightRequest);
	}
}

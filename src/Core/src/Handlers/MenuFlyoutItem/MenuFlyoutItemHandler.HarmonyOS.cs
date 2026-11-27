using HarmonyOS.Bindings.NativeNode;
using ArkMenuItem = HarmonyOS.ArkUI.MenuItem;

namespace Microsoft.Maui.Handlers;

public partial class MenuFlyoutItemHandler
{
	protected override ArkMenuItem CreatePlatformElement() => new();

	protected override void ConnectHandler(ArkMenuItem platformView)
	{
		base.ConnectHandler(platformView);
		platformView.Click += OnClick;
	}

	protected override void DisconnectHandler(ArkMenuItem platformView)
	{
		platformView.Click -= OnClick;
		base.DisconnectHandler(platformView);
	}

	void OnClick(ArkUINodeEvent _)
	{
		if (((IElementHandler)this).VirtualView is IMenuFlyoutItem menuItem)
			menuItem.Clicked();
	}

	public static void MapText(IMenuFlyoutItemHandler handler, IMenuFlyoutItem view) =>
		handler.PlatformView.SetText(view.Text);

	public static void MapIsEnabled(IMenuFlyoutItemHandler handler, IMenuFlyoutItem view) =>
		handler.PlatformView.SetIsEnabled(view.IsEnabled);
}

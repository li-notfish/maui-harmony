using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers;

public abstract partial class ViewHandler
{
	partial void ConnectingHandler(ArkUINodeBase? platformView)
	{
		if (platformView is not null && VirtualView is not null)
			HarmonyViewHandlerFeatures.Connecting?.Invoke(this, VirtualView, platformView);
	}

	partial void DisconnectingHandler(ArkUINodeBase platformView)
	{
		if (VirtualView is not null)
			HarmonyViewHandlerFeatures.Disconnecting?.Invoke(this, VirtualView, platformView);
	}

	public override void UpdateValue(string property)
	{
		base.UpdateValue(property);
		if (VirtualView is not null && PlatformView is ArkUINodeBase node)
			HarmonyViewHandlerFeatures.UpdateProperty?.Invoke(this, VirtualView, node, property);
	}

	static partial void MappingSemantics(IViewHandler handler, IView view)
	{
		if (handler.PlatformView is ArkUINodeBase node)
			node.UpdateSemantics(view);
	}

	static partial void MappingFrame(IViewHandler handler, IView view)
	{
		if (handler.PlatformView is ArkUINodeBase node)
			node.Arrange(view.Frame);
	}

	public static void MapTranslationX(IViewHandler handler, IView view) => ((ArkUINodeBase?)handler.PlatformView)?.UpdateTranslationX(view);
	public static void MapTranslationY(IViewHandler handler, IView view) => ((ArkUINodeBase?)handler.PlatformView)?.UpdateTranslationY(view);
	public static void MapScale(IViewHandler handler, IView view) => ((ArkUINodeBase?)handler.PlatformView)?.UpdateScale(view);
	public static void MapScaleX(IViewHandler handler, IView view) => ((ArkUINodeBase?)handler.PlatformView)?.UpdateScaleX(view);
	public static void MapScaleY(IViewHandler handler, IView view) => ((ArkUINodeBase?)handler.PlatformView)?.UpdateScaleY(view);
	public static void MapRotation(IViewHandler handler, IView view) => ((ArkUINodeBase?)handler.PlatformView)?.UpdateRotation(view);
	public static void MapRotationX(IViewHandler handler, IView view) => ((ArkUINodeBase?)handler.PlatformView)?.UpdateRotationX(view);
	public static void MapRotationY(IViewHandler handler, IView view) => ((ArkUINodeBase?)handler.PlatformView)?.UpdateRotationY(view);
	public static void MapAnchorX(IViewHandler handler, IView view)
	{
		if (handler.PlatformView is ArkUINodeBase node)
			HarmonyViewHandlerFeatures.ApplyAnchor?.Invoke((ViewHandler)handler, view, node);
	}
	public static void MapAnchorY(IViewHandler handler, IView view) => MapAnchorX(handler, view);
}

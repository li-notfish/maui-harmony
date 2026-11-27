using System;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Platform;
using ArkColumn = HarmonyOS.ArkUI.Column;
using ArkFlyoutView = HarmonyOS.ArkUI.FlyoutView;

namespace Microsoft.Maui.Handlers;

public partial class FlyoutViewHandler : ViewHandler<IFlyoutView, ArkFlyoutView>
{
	IElementHandler? _flyoutHandler;
	IElementHandler? _detailHandler;

	protected override ArkFlyoutView CreatePlatformView() => new();

	public static void MapFlyout(IFlyoutViewHandler handler, IFlyoutView flyoutView)
	{
		if (handler is FlyoutViewHandler platformHandler)
			platformHandler.UpdateContent(ref platformHandler._flyoutHandler, platformHandler.PlatformView.FlyoutHost, flyoutView.Flyout);
	}

	public static void MapDetail(IFlyoutViewHandler handler, IFlyoutView flyoutView)
	{
		if (handler is FlyoutViewHandler platformHandler)
			platformHandler.UpdateContent(ref platformHandler._detailHandler, platformHandler.PlatformView.DetailHost, flyoutView.Detail);
	}

	public static void MapIsPresented(IFlyoutViewHandler handler, IFlyoutView flyoutView) =>
		(handler as FlyoutViewHandler)?.ApplyLayout();

	public static void MapFlyoutBehavior(IFlyoutViewHandler handler, IFlyoutView flyoutView) =>
		(handler as FlyoutViewHandler)?.ApplyLayout();

	public static void MapFlyoutWidth(IFlyoutViewHandler handler, IFlyoutView flyoutView) =>
		(handler as FlyoutViewHandler)?.ApplyLayout();

	public static void MapIsGestureEnabled(IFlyoutViewHandler handler, IFlyoutView flyoutView)
	{
		// ArkUI's managed node surface does not expose a drawer swipe gesture.
	}

	public static void MapToolbar(IFlyoutViewHandler handler, IFlyoutView flyoutView)
	{
		// Detail pages own their toolbar through Page/NavigationViewHandler.
	}

	void UpdateContent(ref IElementHandler? currentHandler, ArkColumn container, IView? content)
	{
		_ = MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");
		if (ReferenceEquals(currentHandler?.VirtualView, content))
			return;

		ClearContent(ref currentHandler, container);
		if (content is null)
			return;

		var contentHandler = content.ToHandler(MauiContext);
		if (contentHandler.PlatformView is not ArkUINodeBase node)
			return;

		currentHandler = contentHandler;
		node.SetWidthPercent(1);
		node.SetHeightPercent(1);
		container.AddChild(node);
	}

	static void ClearContent(ref IElementHandler? contentHandler, ArkColumn container)
	{
		if (contentHandler is null)
			return;
		if (contentHandler.VirtualView is IElement element && ReferenceEquals(element.Handler, contentHandler))
			element.Handler = null;
		if (contentHandler.PlatformView is ArkUINodeBase node)
		{
			container.RemoveChild(node);
			node.Dispose();
		}
		contentHandler = null;
	}

	void ApplyLayout()
	{
		var behavior = VirtualView.FlyoutBehavior;
		var visible = behavior == FlyoutBehavior.Locked ||
			(behavior != FlyoutBehavior.Disabled && VirtualView.IsPresented);
		PlatformView.SetFlyoutWidth(VirtualView.FlyoutWidth > 0 ? (float)VirtualView.FlyoutWidth : ArkFlyoutView.DefaultFlyoutWidth);
		PlatformView.SetFlyoutVisible(visible);
	}

	protected override void ConnectHandler(ArkFlyoutView platformView)
	{
		base.ConnectHandler(platformView);
		ApplyLayout();
	}

	protected override void DisconnectHandler(ArkFlyoutView platformView)
	{
		ClearContent(ref _flyoutHandler, platformView.FlyoutHost);
		ClearContent(ref _detailHandler, platformView.DetailHost);
		base.DisconnectHandler(platformView);
	}
}

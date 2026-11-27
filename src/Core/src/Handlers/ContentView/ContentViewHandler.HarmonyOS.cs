using System;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Platform;
using ArkContentView = HarmonyOS.ArkUI.ContentView;

namespace Microsoft.Maui.Handlers;

public partial class ContentViewHandler : ViewHandler<IContentView, ArkContentView>
{
	IElementHandler? _contentHandler;

	protected override ArkContentView CreatePlatformView() => new();

	public static partial void MapBackground(IContentViewHandler handler, IContentView view) =>
		handler.PlatformView.UpdateBackground(view);

	public static partial void MapContent(IContentViewHandler handler, IContentView page)
	{
		if (handler is ContentViewHandler contentViewHandler)
			contentViewHandler.UpdateContent();
	}

	void UpdateContent()
	{
		_ = MauiContext ?? throw new InvalidOperationException($"{nameof(MauiContext)} should have been set by base class.");
		ClearContent();

		if (VirtualView.PresentedContent is not IView content)
			return;

		var contentHandler = content.ToHandler(MauiContext);
		if (contentHandler.PlatformView is not ArkUINodeBase node)
			return;

		_contentHandler = contentHandler;
		PlatformView.SetContent(node);
	}

	void ClearContent()
	{
		if (_contentHandler is null)
			return;

		if (_contentHandler.VirtualView is IElement element &&
			_contentHandler.PlatformView is ArkUINodeBase node)
		{
			PlatformView.RemoveChild(node);
			element.Handler = null;
			node.Dispose();
		}

		_contentHandler = null;
	}

	protected override void DisconnectHandler(ArkContentView platformView)
	{
		ClearContent();
		base.DisconnectHandler(platformView);
	}
}

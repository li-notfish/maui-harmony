using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using ArkFrameView = HarmonyOS.ArkUI.FrameView;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers.Compatibility;

[Obsolete("Frame is obsolete as of .NET 9. Please use Border instead.")]
public class FrameRenderer : HarmonyViewHandler<Frame, ArkFrameView>
{
	public static IPropertyMapper<Frame, FrameRenderer> Mapper =
		new PropertyMapper<Frame, FrameRenderer>(ViewHandler.ViewMapper)
		{
			[Frame.HasShadowProperty.PropertyName] = MapHasShadow,
			[VisualElement.BackgroundColorProperty.PropertyName] = MapBackgroundColor,
			[VisualElement.BackgroundProperty.PropertyName] = MapBackground,
			[Frame.CornerRadiusProperty.PropertyName] = MapCornerRadius,
			[Frame.BorderColorProperty.PropertyName] = MapBorderColor,
			[Microsoft.Maui.Controls.Compatibility.Layout.IsClippedToBoundsProperty.PropertyName] = MapIsClippedToBounds,
			[Frame.ContentProperty.PropertyName] = MapContent,
			[nameof(Frame.Padding)] = MapPadding,
			[nameof(VisualElement.WidthRequest)] = MapWidthRequest,
			[nameof(VisualElement.HeightRequest)] = MapHeightRequest,
		};

	public static CommandMapper<Frame, FrameRenderer> CommandMapper =
		new(ViewHandler.ViewCommandMapper);

	IElementHandler? _contentHandler;

	public FrameRenderer() : this(Mapper, CommandMapper) { }

	public FrameRenderer(IPropertyMapper mapper, CommandMapper? commandMapper = null)
		: base(mapper, commandMapper ?? CommandMapper)
	{
	}

	protected override ArkFrameView CreatePlatformView() => new();

	public static void MapContent(FrameRenderer handler, Frame view)
	{
		if (handler._contentHandler is not null)
		{
			DisposeContent(handler._contentHandler, handler.PlatformView);
			handler._contentHandler = null;
		}

		if (view.Content is not IView content)
			return;

		var childHandler = content.ToHandler(handler.MauiContext!);
		handler._contentHandler = childHandler;
		if (childHandler.PlatformView is ArkUINode node)
			handler.PlatformView.SetContent(node, view.WidthRequest > 0, view.HeightRequest > 0);
	}

	public static void MapWidthRequest(FrameRenderer handler, Frame view)
	{
		if (view.WidthRequest > 0)
			handler.PlatformView.SetWidth((float)view.WidthRequest);
		else
			handler.PlatformView.SetWidthAuto();
	}

	public static void MapHeightRequest(FrameRenderer handler, Frame view)
	{
		if (view.HeightRequest > 0)
			handler.PlatformView.SetHeight((float)view.HeightRequest);
		else
			handler.PlatformView.SetHeightAuto();
	}

	public static void MapBackgroundColor(FrameRenderer handler, Frame view) =>
		handler.PlatformView.SetBackgroundColor((view.BackgroundColor ?? Colors.Transparent).ToUint());

	public static void MapBackground(FrameRenderer handler, Frame view)
	{
		if (((IView)view).Background is { } background)
			handler.PlatformView.UpdateBackground(background);
		else
			handler.PlatformView.SetBackgroundColor(Colors.Transparent.ToUint());
	}

	public static void MapBorderColor(FrameRenderer handler, Frame view)
	{
		if (view.BorderColor is { } color)
		{
			handler.PlatformView.SetBorderColor(color.ToUint());
			handler.PlatformView.SetBorderWidth(1f);
		}
		else
		{
			handler.PlatformView.SetBorderColor(Colors.Transparent.ToUint());
			handler.PlatformView.SetBorderWidth(0f);
		}
	}

	public static void MapCornerRadius(FrameRenderer handler, Frame view)
	{
		var radius = view.CornerRadius >= 0 ? view.CornerRadius : 0f;
		handler.PlatformView.SetBorderRadius(radius, radius, radius, radius);
	}

	public static void MapPadding(FrameRenderer handler, Frame view)
	{
		var padding = view.Padding;
		handler.PlatformView.SetPaddingEdges(
			(float)padding.Top,
			(float)padding.Right,
			(float)padding.Bottom,
			(float)padding.Left);
	}

	// ArkUI Stack does not currently expose Frame shadow or legacy clip mapping here.
	public static void MapHasShadow(FrameRenderer handler, Frame view) { }
	public static void MapIsClippedToBounds(FrameRenderer handler, Frame view) { }

	protected override void DisconnectHandler(ArkFrameView platformView)
	{
		if (_contentHandler is not null)
		{
			DisposeContent(_contentHandler, platformView);
			_contentHandler = null;
		}

		base.DisconnectHandler(platformView);
	}
}

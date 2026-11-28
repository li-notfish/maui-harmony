using System;
using System.Threading.Tasks;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using ArkButtonImagePosition = HarmonyOS.ArkUI.ButtonImagePosition;
using ArkButtonView = HarmonyOS.ArkUI.ButtonView;

namespace Microsoft.Maui.Handlers;

public partial class ButtonHandler : ViewHandler<IButton, ArkButtonView>
{
	bool _isPressed;
	bool _nativeClickDispatched;

	protected override ArkButtonView CreatePlatformView()
	{
		var button = new ArkButtonView();
		button.SetBackgroundColor(HarmonyControlDefaults.ButtonBackground.ToUint());
		var radius = HarmonyControlDefaults.ButtonCornerRadius;
		button.SetBorderRadius(radius, radius, radius, radius);
		var padding = HarmonyControlDefaults.ButtonPadding;
		button.SetPaddingEdges((float)padding.Top, (float)padding.Right, (float)padding.Bottom, (float)padding.Left);
		button.SetHitTestBehavior(ArkUI_HitTestMode.ARKUI_HIT_TEST_MODE_DEFAULT);

		button.TextNode.FontSize = (float)HarmonyControlDefaults.ButtonFontSize;
		button.TextNode.SetFontColor(HarmonyControlDefaults.ButtonTextColor);
		button.SetContentLayout(ArkButtonImagePosition.Left, 10f);
		return button;
	}

	protected override void ConnectHandler(ArkButtonView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.SubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK, OnClick);
		platformView.SubscribeEvent(ArkUI_NodeEventType.NODE_TOUCH_EVENT, OnTouch);
	}

	protected override void DisconnectHandler(ArkButtonView platformView)
	{
		platformView.UnsubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK, OnClick);
		platformView.UnsubscribeEvent(ArkUI_NodeEventType.NODE_TOUCH_EVENT, OnTouch);
		ImageSourceLoader.Reset();
		// Keep the native children attached to PlatformView so the same handler can
		// be disconnected and connected again without losing its text and image.
		base.DisconnectHandler(platformView);
	}

	public static void MapBackground(IButtonHandler handler, IButton button)
	{
		if (handler.PlatformView is not { } platformView)
			return;

		if (button.Background is SolidPaint { Color: not null } solid)
		{
			platformView.UpdateBackground(solid);
		}
		else
		{
			platformView.ResetBackground();
			platformView.SetBackgroundColor(HarmonyControlDefaults.ButtonBackground.ToUint());
		}
	}

	public static void MapText(IButtonHandler handler, IText button)
	{
		if (handler is ButtonHandler buttonHandler)
			buttonHandler.SetText(button.Text);
	}

	public void SetText(string? text)
	{
		if (((IElementHandler)this).PlatformView is ArkButtonView buttonView)
			buttonView.TextNode.Content = text ?? string.Empty;
	}

	public void SetLineBreakMode(LineBreakMode lineBreakMode)
	{
		if (((IElementHandler)this).PlatformView is not ArkButtonView buttonView)
			return;

		var label = buttonView.TextNode;
		label.SetMaxLines(lineBreakMode switch
		{
			LineBreakMode.NoWrap or LineBreakMode.HeadTruncation or
			LineBreakMode.MiddleTruncation or LineBreakMode.TailTruncation => 1,
			_ => 0
		});
		label.SetEllipsisMode((int)(lineBreakMode switch
		{
			LineBreakMode.HeadTruncation => ArkUI_EllipsisMode.ARKUI_ELLIPSIS_MODE_START,
			LineBreakMode.MiddleTruncation => ArkUI_EllipsisMode.ARKUI_ELLIPSIS_MODE_CENTER,
			_ => ArkUI_EllipsisMode.ARKUI_ELLIPSIS_MODE_END
		}));
	}

	public static void MapTextColor(IButtonHandler handler, ITextStyle button)
	{
		if (handler is ButtonHandler buttonHandler)
			buttonHandler.PlatformView.TextNode.SetFontColor(button.TextColor ?? HarmonyControlDefaults.ButtonTextColor);
	}

	public static void MapFont(IButtonHandler handler, ITextStyle button)
	{
		if (handler is ButtonHandler buttonHandler)
			buttonHandler.PlatformView.TextNode.UpdateFont(button, handler.GetRequiredService<IFontManager>(), HarmonyControlDefaults.ButtonFontSize);
	}

	public static void MapCharacterSpacing(IButtonHandler handler, ITextStyle button)
	{
		if (handler is ButtonHandler buttonHandler)
			buttonHandler.PlatformView.TextNode.SetLetterSpacing((float)button.CharacterSpacing);
	}

	public static void MapPadding(IButtonHandler handler, IButton button)
	{
		var padding = button.Padding;
		if (padding.IsNaN)
			padding = HarmonyControlDefaults.ButtonPadding;
		handler.PlatformView?.SetPaddingEdges((float)padding.Top, (float)padding.Right, (float)padding.Bottom, (float)padding.Left);
	}

	public static void MapStrokeColor(IButtonHandler handler, IButtonStroke buttonStroke)
	{
		if (buttonStroke.StrokeColor is not null)
			handler.PlatformView?.SetBorderColor(buttonStroke.StrokeColor.ToUint());
		else
			handler.PlatformView?.ResetAttribute(ArkUI_NodeAttributeType.NODE_BORDER_COLOR);
	}

	public static void MapStrokeThickness(IButtonHandler handler, IButtonStroke buttonStroke) =>
		handler.PlatformView?.SetBorderWidth((float)(buttonStroke.StrokeThickness >= 0 ? buttonStroke.StrokeThickness : 0));

	public static void MapCornerRadius(IButtonHandler handler, IButtonStroke buttonStroke)
	{
		var radius = buttonStroke.CornerRadius >= 0 ? buttonStroke.CornerRadius : HarmonyControlDefaults.ButtonCornerRadius;
		handler.PlatformView?.SetBorderRadius(radius, radius, radius, radius);
	}

	public static void MapImageSource(IButtonHandler handler, IImage image) =>
		MapImageSourceAsync(handler, image).FireAndForget(handler);

	public static Task MapImageSourceAsync(IButtonHandler handler, IImage image) =>
		handler.ImageSourceLoader.UpdateImageSourceAsync();

	public void UpdateContentLayout(ButtonContentLayout contentLayout)
	{
		var position = contentLayout.Position switch
		{
			ButtonContentLayout.ImagePosition.Top => ArkButtonImagePosition.Top,
			ButtonContentLayout.ImagePosition.Right => ArkButtonImagePosition.Right,
			ButtonContentLayout.ImagePosition.Bottom => ArkButtonImagePosition.Bottom,
			_ => ArkButtonImagePosition.Left,
		};
		PlatformView.SetContentLayout(position, (float)contentLayout.Spacing);
	}

	void OnClick(ArkUINodeEvent _)
	{
		if (_nativeClickDispatched)
			return;

		_nativeClickDispatched = true;
		_isPressed = false;
		VirtualView?.Clicked();
	}

	void OnTouch(ArkUINodeEvent e)
	{
		var pointer = ArkUIPointerEvent.From(e.InputEvent);
		if (pointer.IsNull)
			return;

		if (pointer.TouchAction is ArkPointerTouchAction.Pressed)
		{
			_isPressed = true;
			_nativeClickDispatched = false;
		}

		if (pointer.TouchAction is ArkPointerTouchAction.Pressed)
			VirtualView?.Pressed();
		else if (pointer.TouchAction is ArkPointerTouchAction.Released or ArkPointerTouchAction.Canceled)
			VirtualView?.Released();

		if (pointer.TouchAction is ArkPointerTouchAction.Released && _isPressed)
		{
			_isPressed = false;
			if (_nativeClickDispatched)
				return;

			MainThreadDispatcher.TryPost(() =>
			{
				if (_nativeClickDispatched)
					return;

				_nativeClickDispatched = true;
				VirtualView?.Clicked();
			});
		}
		else if (pointer.TouchAction is ArkPointerTouchAction.Canceled)
		{
			_isPressed = false;
			_nativeClickDispatched = false;
		}
	}

	void SetImageSource(MauiImageSource? platformImage)
	{
		PlatformView.ImageNode.SetVisibility(platformImage?.ResourceUrl is null
			? ArkUI_Visibility.ARKUI_VISIBILITY_NONE
			: ArkUI_Visibility.ARKUI_VISIBILITY_VISIBLE);
		PlatformView.ImageNode.Src = platformImage?.ResourceUrl ?? string.Empty;
		PlatformView.SetImageIncluded(true);
	}

	static ArkUI_FontWeight ToPlatformFontWeight(FontWeight weight) =>
		weight == 0 ? ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W400 :
		Math.Clamp((int)weight / 100, 1, 9) switch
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

	partial class ButtonImageSourcePartSetter
	{
		public override void SetImageSource(MauiImageSource? platformImage)
		{
			if (Handler is ButtonHandler buttonHandler)
				buttonHandler.SetImageSource(platformImage);
		}
	}
}

using System;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using ArkText = HarmonyOS.ArkUI.Text;

namespace Microsoft.Maui.Handlers;

public partial class LabelHandler : ViewHandler<ILabel, ArkText>
{
	int _maxLines = -1;
	LineBreakMode _lineBreakMode = LineBreakMode.WordWrap;

	protected override ArkText CreatePlatformView() => new();

	public static void MapBackground(ILabelHandler handler, ILabel label) =>
		handler.PlatformView?.UpdateBackground(label.Background);

	public static void MapText(ILabelHandler handler, ILabel label) =>
		SetText(handler.PlatformView, label.Text);

	public static void SetText(ArkText? text, string? value)
	{
		if (text is not null)
			text.Content = value ?? string.Empty;
	}

	public static void MapTextColor(ILabelHandler handler, ILabel label)
	{
		if (label.TextColor is not null)
			handler.PlatformView?.SetFontColor(label.TextColor);
		else
			handler.PlatformView?.ResetAttribute(ArkUI_NodeAttributeType.NODE_FONT_COLOR);
	}

	public static void MapHorizontalTextAlignment(ILabelHandler handler, ILabel label) =>
		handler.PlatformView!.TextAlign = label.HorizontalTextAlignment switch
		{
			TextAlignment.Center => ArkUI_TextAlignment.ARKUI_TEXT_ALIGNMENT_CENTER,
			TextAlignment.End => ArkUI_TextAlignment.ARKUI_TEXT_ALIGNMENT_END,
			_ => ArkUI_TextAlignment.ARKUI_TEXT_ALIGNMENT_START,
		};

	public static void MapVerticalTextAlignment(ILabelHandler handler, ILabel label)
	{
		var alignment = label.VerticalTextAlignment switch
		{
			TextAlignment.Start => ArkUI_TextVerticalAlignment.ARKUI_TEXT_VERTICAL_ALIGNMENT_TOP,
			TextAlignment.Center => ArkUI_TextVerticalAlignment.ARKUI_TEXT_VERTICAL_ALIGNMENT_CENTER,
			TextAlignment.End => ArkUI_TextVerticalAlignment.ARKUI_TEXT_VERTICAL_ALIGNMENT_BOTTOM,
			_ => ArkUI_TextVerticalAlignment.ARKUI_TEXT_VERTICAL_ALIGNMENT_BASELINE,
		};

		handler.PlatformView?.SetTextVerticalAlignment(alignment);
	}

	public static void MapTextDecorations(ILabelHandler handler, ILabel label)
	{
		var decoration = label.TextDecorations.HasFlag(TextDecorations.Strikethrough)
			? ArkUI_TextDecorationType.ARKUI_TEXT_DECORATION_TYPE_LINE_THROUGH
			: label.TextDecorations.HasFlag(TextDecorations.Underline)
				? ArkUI_TextDecorationType.ARKUI_TEXT_DECORATION_TYPE_UNDERLINE
				: ArkUI_TextDecorationType.ARKUI_TEXT_DECORATION_TYPE_NONE;

		handler.PlatformView?.SetTextDecoration(decoration);
	}

	public static void MapFont(ILabelHandler handler, ILabel label)
	{
		if (handler.PlatformView is { } text)
			text.UpdateFont(label, handler.GetRequiredService<IFontManager>());
	}

	public static void MapCharacterSpacing(ILabelHandler handler, ILabel label) =>
		handler.PlatformView?.SetLetterSpacing((float)label.CharacterSpacing);

	public static void MapLineHeight(ILabelHandler handler, ILabel label)
	{
		if (label.LineHeight >= 0)
			handler.PlatformView?.SetLineHeightMultiple((float)label.LineHeight);
		else
			handler.PlatformView?.ResetAttribute(ArkUI_NodeAttributeType.NODE_TEXT_LINE_HEIGHT_MULTIPLE);
	}

	public static void MapPadding(ILabelHandler handler, ILabel label)
	{
		var padding = label.Padding;
		if (padding.Top == 0 && padding.Right == 0 && padding.Bottom == 0 && padding.Left == 0)
			handler.PlatformView?.ResetAttribute(ArkUI_NodeAttributeType.NODE_PADDING);
		else
			handler.PlatformView?.SetPaddingEdges((float)padding.Top, (float)padding.Right, (float)padding.Bottom, (float)padding.Left);
	}

	public void SetLineBreakMode(LineBreakMode lineBreakMode, int maxLines)
	{
		_lineBreakMode = lineBreakMode;
		_maxLines = maxLines;
		UpdateLineBreakMode();
	}

	void UpdateLineBreakMode()
	{
		var truncation = _lineBreakMode is LineBreakMode.HeadTruncation or LineBreakMode.MiddleTruncation or LineBreakMode.TailTruncation;
		PlatformView.SetMaxLines(_lineBreakMode == LineBreakMode.NoWrap ? 1 : _maxLines >= 0 ? _maxLines : truncation ? 1 : int.MaxValue);
		PlatformView.SetEllipsisMode((int)(_lineBreakMode switch
		{
			LineBreakMode.HeadTruncation => ArkUI_EllipsisMode.ARKUI_ELLIPSIS_MODE_START,
			LineBreakMode.MiddleTruncation => ArkUI_EllipsisMode.ARKUI_ELLIPSIS_MODE_CENTER,
			_ => ArkUI_EllipsisMode.ARKUI_ELLIPSIS_MODE_END,
		}));
	}

	static ArkUI_FontWeight ToPlatformFontWeight(FontWeight weight) =>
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
			_ => ArkUI_FontWeight.ARKUI_FONT_WEIGHT_W900,
		};
}

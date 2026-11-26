using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls;

public partial class Label
{
	public static void MapText(ILabelHandler handler, Label label)
	{
		var text = label.HasFormattedTextSpans
			? label.FormattedText?.ToString()
			: label.Text;
		LabelHandler.SetText(handler.PlatformView, label.UpdateFormsText(text, label.TextTransform));
	}

	public static void MapText(LabelHandler handler, Label label) =>
		MapText((ILabelHandler)handler, label);

	public static void MapLineBreakMode(ILabelHandler handler, Label label) =>
		(handler as LabelHandler)?.SetLineBreakMode(label.LineBreakMode, label.MaxLines);

	public static void MapMaxLines(ILabelHandler handler, Label label) =>
		(handler as LabelHandler)?.SetLineBreakMode(label.LineBreakMode, label.MaxLines);

	public static void MapLineBreakMode(LabelHandler handler, Label label) =>
		MapLineBreakMode((ILabelHandler)handler, label);

	public static void MapMaxLines(LabelHandler handler, Label label) =>
		MapMaxLines((ILabelHandler)handler, label);
}

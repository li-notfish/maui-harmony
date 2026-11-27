using System.Diagnostics.CodeAnalysis;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using ArkShapeView = HarmonyOS.ArkUI.ShapeView;

namespace Microsoft.Maui.Handlers;

public partial class ShapeViewHandler : ViewHandler<IShapeView, ArkShapeView>
{
	protected override ArkShapeView CreatePlatformView() => new();

	public static void MapBackground(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (shapeView.Background is { } background)
			handler.PlatformView.UpdateBackground(background);
		else
			handler.PlatformView.SetFillColor(Colors.Transparent.ToUint());
	}

	internal static void MapFlowDirection(IShapeViewHandler handler, IShapeView shapeView) { }

	public static void MapShape(IShapeViewHandler handler, IShapeView shapeView)
	{
		UpdateFill(handler, shapeView);
		UpdateCornerRadius(handler, shapeView);
	}

	public static void MapAspect(IShapeViewHandler handler, IShapeView shapeView) { }

	public static void MapFill(IShapeViewHandler handler, IShapeView shapeView) =>
		UpdateFill(handler, shapeView);

	public static void MapStroke(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (shapeView.Stroke is SolidPaint solid && solid.Color is not null)
			handler.PlatformView.SetStrokeColor(solid.Color.ToUint());
		else
			handler.PlatformView.SetStrokeColor(Colors.Transparent.ToUint());
	}

	public static void MapStrokeThickness(IShapeViewHandler handler, IShapeView shapeView) =>
		handler.PlatformView.SetStrokeThickness(shapeView.StrokeThickness > 0 ? (float)shapeView.StrokeThickness : 0f);

	public static void MapStrokeDashPattern(IShapeViewHandler handler, IShapeView shapeView) { }
	public static void MapStrokeDashOffset(IShapeViewHandler handler, IShapeView shapeView) { }
	public static void MapStrokeLineCap(IShapeViewHandler handler, IShapeView shapeView) { }
	public static void MapStrokeLineJoin(IShapeViewHandler handler, IShapeView shapeView) { }
	public static void MapStrokeMiterLimit(IShapeViewHandler handler, IShapeView shapeView) { }

	static void UpdateFill(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (shapeView.Fill is { } fill)
			handler.PlatformView.UpdateBackground(fill);
		else
			handler.PlatformView.SetFillColor(Colors.Transparent.ToUint());
	}

	[UnconditionalSuppressMessage("Trimming", "IL2075",
		Justification = "CornerRadius is a public bindable property on Controls preserved by MAUI XAML and handler activation roots.")]
	static void UpdateCornerRadius(IShapeViewHandler handler, IShapeView shapeView)
	{
		// BoxView is a Controls type and cannot be referenced from Core. Its public
		// CornerRadius is nevertheless part of the shape changed through MapShape.
		var radius = shapeView.GetType().GetProperty("CornerRadius")?.GetValue(shapeView);
		if (radius is CornerRadius cornerRadius)
		{
			handler.PlatformView.SetCornerRadius(
				(float)cornerRadius.TopLeft,
				(float)cornerRadius.TopRight,
				(float)cornerRadius.BottomLeft,
				(float)cornerRadius.BottomRight);
		}
		else if (radius is float singleRadius)
		{
			handler.PlatformView.SetCornerRadius(singleRadius);
		}
		else if (radius is double doubleRadius)
		{
			handler.PlatformView.SetCornerRadius((float)doubleRadius);
		}
		else
		{
			handler.PlatformView.SetCornerRadius(0f);
		}
	}
}

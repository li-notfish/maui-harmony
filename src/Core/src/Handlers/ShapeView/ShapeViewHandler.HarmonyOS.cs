using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform;
using ArkCustomDrawNode = HarmonyOS.ArkUI.ArkCustomDrawNode;

namespace Microsoft.Maui.Handlers;

public partial class ShapeViewHandler : ViewHandler<IShapeView, ArkCustomDrawNode>
{
	readonly ShapeDrawable _drawable = new();
	PlatformCanvas? _canvas;
	Paint? _background;
	FlowDirection _flowDirection;

	protected override ArkCustomDrawNode CreatePlatformView()
	{
		var node = new ArkCustomDrawNode();
		_canvas = new PlatformCanvas();
		node.SetDrawCallback(Draw);
		return node;
	}

	protected override void ConnectHandler(ArkCustomDrawNode platformView)
	{
		base.ConnectHandler(platformView);
		_canvas ??= new PlatformCanvas();
		_background = VirtualView.Background;
		_flowDirection = ResolveFlowDirection(VirtualView);
		_drawable.UpdateShapeView(VirtualView);
		platformView.Invalidate();
	}

	protected override void DisconnectHandler(ArkCustomDrawNode platformView)
	{
		platformView.SetDrawCallback(null);
		_canvas?.Dispose();
		_canvas = null;
		base.DisconnectHandler(platformView);
	}

	void Draw(OHDrawingCanvas nativeCanvas, float width, float height)
	{
		if (_canvas is not { } canvas)
			return;

		canvas.Canvas = nativeCanvas;
		canvas.Save();
		try
		{
			canvas.ClipRectangle(0, 0, width, height);
			canvas.FillColor = _background?.ToColor() ?? Colors.Transparent;

			if (_flowDirection == FlowDirection.RightToLeft)
			{
				// Mirror the complete shape, including its aspect-adjusted path and render transform.
				canvas.Translate(width, 0);
				canvas.Scale(-1, 1);
			}

			_drawable.Draw(canvas, new RectF(0, 0, width, height));
		}
		finally
		{
			canvas.Restore();
			canvas.Unbind();
		}
	}

	void UpdateFill(IShapeView shapeView) => InvalidateShape();

	void UpdateCornerRadius(IShapeView shapeView) => InvalidateShape();

	void InvalidateShape() => PlatformView?.Invalidate();

	static void InvalidateShape(IShapeViewHandler handler)
	{
		if (handler is ShapeViewHandler h)
			h.InvalidateShape();
	}

	public static void MapBackground(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (handler is ShapeViewHandler h)
			h._background = shapeView.Background;
		InvalidateShape(handler);
	}

	public static void MapShape(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (handler is ShapeViewHandler h)
			h._drawable.UpdateShapeView(shapeView);
		InvalidateShape(handler);
	}

	public static void MapAspect(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (handler is ShapeViewHandler h)
		{
			// Shape.PathForBounds applies Fill/Uniform/UniformToFill to the generated path.
			h._drawable.UpdateShapeView(shapeView);
		}
		InvalidateShape(handler);
	}

	public static void MapFill(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (handler is ShapeViewHandler h)
			h.UpdateFill(shapeView);
	}

	public static void MapCornerRadius(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (handler is ShapeViewHandler h)
			h.UpdateCornerRadius(shapeView);
	}

	public static void MapStroke(IShapeViewHandler handler, IShapeView shapeView) => InvalidateShape(handler);
	public static void MapStrokeThickness(IShapeViewHandler handler, IShapeView shapeView) => InvalidateShape(handler);
	public static void MapStrokeDashPattern(IShapeViewHandler handler, IShapeView shapeView) => InvalidateShape(handler);
	public static void MapStrokeDashOffset(IShapeViewHandler handler, IShapeView shapeView) => InvalidateShape(handler);
	public static void MapStrokeLineCap(IShapeViewHandler handler, IShapeView shapeView) => InvalidateShape(handler);
	public static void MapStrokeLineJoin(IShapeViewHandler handler, IShapeView shapeView) => InvalidateShape(handler);
	public static void MapStrokeMiterLimit(IShapeViewHandler handler, IShapeView shapeView) => InvalidateShape(handler);

	public static void MapFlowDirection(IShapeViewHandler handler, IShapeView shapeView)
	{
		if (handler is ShapeViewHandler h)
		{
			h._flowDirection = ResolveFlowDirection(shapeView);
			handler.PlatformView?.SetLayoutDirection(h._flowDirection == FlowDirection.RightToLeft
				? ArkUI_Direction.ARKUI_DIRECTION_RTL
				: ArkUI_Direction.ARKUI_DIRECTION_LTR);
		}
		InvalidateShape(handler);
	}

	static FlowDirection ResolveFlowDirection(IView view)
	{
		IElement? current = view;
		while (current is IView currentView)
		{
			if (currentView.FlowDirection != FlowDirection.MatchParent)
				return currentView.FlowDirection;
			current = current.Parent;
		}

		return FlowDirection.LeftToRight;
	}
}

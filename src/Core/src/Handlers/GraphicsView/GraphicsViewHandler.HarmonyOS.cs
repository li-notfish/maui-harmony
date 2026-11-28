#nullable enable
using HarmonyOS.ArkUI;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform;

namespace Microsoft.Maui.Handlers;

public partial class GraphicsViewHandler : ViewHandler<IGraphicsView, ArkCustomDrawNode>
{
	private PlatformCanvas? _canvas;
	private IDrawable? _drawable;
	private Paint? _background;
	private FlowDirection _flowDirection;

	protected override ArkCustomDrawNode CreatePlatformView()
	{
		var platformView = new ArkCustomDrawNode();
		platformView.SetDrawCallback(Draw);
		return platformView;
	}

	void ConnectVirtualView(ArkCustomDrawNode platformView)
	{
		_canvas = new PlatformCanvas();
		_drawable = VirtualView?.Drawable;
		_background = VirtualView?.Background;
		_flowDirection = VirtualView?.FlowDirection ?? FlowDirection.LeftToRight;
		platformView.SubscribeEvent(ArkUI_NodeEventType.NODE_TOUCH_EVENT, OnTouch);
		platformView.Invalidate();
	}

	void DisconnectVirtualView(ArkCustomDrawNode platformView)
	{
		platformView.UnsubscribeEvent(ArkUI_NodeEventType.NODE_TOUCH_EVENT, OnTouch);
		platformView.SetDrawCallback(null);
		_drawable = null;
		_background = null;
		_canvas?.Dispose();
		_canvas = null;
	}

	void Draw(OHDrawingCanvas nativeCanvas, float width, float height)
	{
		if (_canvas is not { } canvas || _drawable is null || width <= 0 || height <= 0)
			return;

		canvas.Canvas = nativeCanvas;
		try
		{
			canvas.Save();
			canvas.ClipRectangle(0, 0, width, height);
			if (_background is not null)
			{
				canvas.SetFillPaint(_background, new RectF(0, 0, width, height));
				canvas.FillRectangle(0, 0, width, height);
			}

			if (_flowDirection == FlowDirection.RightToLeft)
			{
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

	public static void MapBackground(IGraphicsViewHandler handler, IGraphicsView graphicsView)
	{
		if (handler is GraphicsViewHandler harmonyHandler)
			harmonyHandler._background = graphicsView.Background;
		handler.PlatformView?.Invalidate();
	}

	public static void MapDrawable(IGraphicsViewHandler handler, IGraphicsView graphicsView)
	{
		if (handler is GraphicsViewHandler harmonyHandler)
			harmonyHandler._drawable = graphicsView.Drawable;
		handler.PlatformView?.Invalidate();
	}

	public static void MapFlowDirection(IGraphicsViewHandler handler, IGraphicsView graphicsView)
	{
		if (handler is GraphicsViewHandler harmonyHandler)
			harmonyHandler._flowDirection = graphicsView.FlowDirection;
		handler.PlatformView?.Invalidate();
	}

	void OnTouch(ArkUINodeEvent e)
	{
		if (VirtualView is not { } view)
			return;

		var pointer = ArkUIPointerEvent.From(e.InputEvent);
		if (pointer.IsNull)
			return;

		var touches = new[] { new PointF(pointer.X, pointer.Y) };
		switch (pointer.TouchAction)
		{
			case ArkPointerTouchAction.Pressed:
				view.StartInteraction(touches);
				break;
			case ArkPointerTouchAction.Moved:
				view.DragInteraction(touches);
				break;
			case ArkPointerTouchAction.Released:
				view.EndInteraction(touches, isInsideBounds: true);
				break;
			case ArkPointerTouchAction.Canceled:
				view.CancelInteraction();
				break;
		}
	}

	public static void MapInvalidate(IGraphicsViewHandler handler, IGraphicsView graphicsView, object? arg) =>
		handler.PlatformView?.Invalidate();
}

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using Microsoft.Maui.Graphics;
using ArkNode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Platform;

public static class HarmonyViewExtensions
{
	public static void UpdateWidth(this ArkNode node, IView view) => node.SetWidth((float)view.Width);

	public static void UpdateHeight(this ArkNode node, IView view) => node.SetHeight((float)view.Height);

	public static void UpdateMinimumWidth(this ArkNode node, IView view) { }

	public static void UpdateMinimumHeight(this ArkNode node, IView view) { }

	public static void UpdateMaximumWidth(this ArkNode node, IView view) { }

	public static void UpdateMaximumHeight(this ArkNode node, IView view) { }

	public static void UpdateIsEnabled(this ArkNode node, IView view) => node.Enabled = view.IsEnabled;

	public static void UpdateVisibility(this ArkNode node, IView view) =>
		node.SetVisibility(view.Visibility switch
		{
			Visibility.Visible => ArkUI_Visibility.ARKUI_VISIBILITY_VISIBLE,
			Visibility.Hidden => ArkUI_Visibility.ARKUI_VISIBILITY_HIDDEN,
			_ => ArkUI_Visibility.ARKUI_VISIBILITY_NONE,
		});

	public static void UpdateBackground(this ArkNode node, IView view) => node.UpdateBackground(view.Background);

	public static void UpdateBackground(this ArkNode node, Paint? paint)
	{
		switch (paint)
		{
			case SolidPaint solid when solid.Color is not null:
				ResetGradients(node);
				node.SetBackgroundColor(solid.Color.ToUint());
				break;
			case LinearGradientPaint linear when linear.GradientStops.Length > 0:
				node.ResetAttribute(ArkUI_NodeAttributeType.NODE_BACKGROUND_COLOR);
				node.ResetAttribute(ArkUI_NodeAttributeType.NODE_RADIAL_GRADIENT);
				node.SetLinearGradient(GetGradientAngle(linear), false,
					GetGradientColors(linear.GradientStops), GetGradientOffsets(linear.GradientStops));
				break;
			case RadialGradientPaint radial when radial.GradientStops.Length > 0:
				node.ResetAttribute(ArkUI_NodeAttributeType.NODE_BACKGROUND_COLOR);
				node.ResetAttribute(ArkUI_NodeAttributeType.NODE_LINEAR_GRADIENT);
				node.SetRadialGradient((float)radial.Center.X, (float)radial.Center.Y,
					(float)radial.Radius, false, GetGradientColors(radial.GradientStops),
					GetGradientOffsets(radial.GradientStops));
				break;
			default:
				node.ResetBackground();
				break;
		}
	}

	internal static void ResetBackground(this ArkNode node)
	{
		node.ResetAttribute(ArkUI_NodeAttributeType.NODE_BACKGROUND_COLOR);
		ResetGradients(node);
	}

	static void ResetGradients(ArkNode node)
	{
		node.ResetAttribute(ArkUI_NodeAttributeType.NODE_LINEAR_GRADIENT);
		node.ResetAttribute(ArkUI_NodeAttributeType.NODE_RADIAL_GRADIENT);
	}

	public static void UpdateOpacity(this ArkNode node, IView view) => node.UpdateOpacity(view.Opacity);

	public static void UpdateOpacity(this ArkNode node, double opacity) => node.SetOpacity(Math.Clamp((float)opacity, 0, 1));

	public static void UpdateAutomationId(this ArkNode node, IView view) => node.UpdateSemantics(view);

	public static void UpdateSemantics(this ArkNode node, IView view)
	{
		var text = view.Semantics?.Description ?? view.AutomationId;
		if (!string.IsNullOrEmpty(text))
			node.SetSemanticText(text);
		var description = view.Semantics?.Hint;
		if (!string.IsNullOrEmpty(description))
			node.SetSemanticDescription(description);
	}

	public static void UpdateTranslationX(this ArkNode node, IView view) => node.UpdateTransform(view);

	public static void UpdateTranslationY(this ArkNode node, IView view) => node.UpdateTransform(view);

	public static void UpdateScale(this ArkNode node, IView view) => node.UpdateTransform(view);

	public static void UpdateScaleX(this ArkNode node, IView view) => node.UpdateTransform(view);

	public static void UpdateScaleY(this ArkNode node, IView view) => node.UpdateTransform(view);

	public static void UpdateRotation(this ArkNode node, IView view) => node.UpdateTransform(view);

	public static void UpdateRotationX(this ArkNode node, IView view) => node.UpdateTransform(view);

	public static void UpdateRotationY(this ArkNode node, IView view) => node.UpdateTransform(view);

	public static void UpdateAnchorX(this ArkNode node, IView view) => node.SetPivot(0.5f, 0.5f);

	public static void UpdateAnchorY(this ArkNode node, IView view) => node.SetPivot(0.5f, 0.5f);

	public static void UpdateTransform(this ArkNode node, IView view)
	{
		node.SetTranslate((float)view.TranslationX, (float)view.TranslationY);
		node.SetScale((float)(view.Scale * view.ScaleX), (float)(view.Scale * view.ScaleY));
		node.SetRotation((float)view.RotationX, (float)view.RotationY, (float)view.Rotation);
	}

	public static void UpdateInputTransparent(this ArkNode node, IViewHandler handler, IView view) =>
		node.SetHitTestBehavior(view.InputTransparent
			? ArkUI_HitTestMode.ARKUI_HIT_TEST_MODE_NONE
			: ArkUI_HitTestMode.ARKUI_HIT_TEST_MODE_DEFAULT);

	public static void UpdateFlowDirection(this ArkNode node, IView view) =>
		node.SetLayoutDirection(view.FlowDirection switch
		{
			FlowDirection.LeftToRight => ArkUI_Direction.ARKUI_DIRECTION_LTR,
			FlowDirection.RightToLeft => ArkUI_Direction.ARKUI_DIRECTION_RTL,
			_ => ArkUI_Direction.ARKUI_DIRECTION_AUTO,
		});

	public static void UpdateToolTip(this ArkNode node, ToolTip? toolTip) { }

	public static void InvalidateMeasure(this ArkNode node, IView view) { }

	public static void Focus(this ArkNode node, FocusRequest request) => node.RequestFocus();

	public static void Unfocus(this ArkNode node, IView view) => node.ClearFocus();

	internal static IDisposable OnLoaded(this ArkNode node, Action action)
	{
		void Handler(ArkUINodeEvent _) => action();
		node.SubscribeEvent(ArkUI_NodeEventType.NODE_EVENT_ON_APPEAR, Handler);
		return new ActionDisposable(() => node.UnsubscribeEvent(ArkUI_NodeEventType.NODE_EVENT_ON_APPEAR, Handler));
	}

	internal static IDisposable OnUnloaded(this ArkNode node, Action action)
	{
		void Handler(ArkUINodeEvent _) => action();
		node.SubscribeEvent(ArkUI_NodeEventType.NODE_EVENT_ON_DISAPPEAR, Handler);
		return new ActionDisposable(() => node.UnsubscribeEvent(ArkUI_NodeEventType.NODE_EVENT_ON_DISAPPEAR, Handler));
	}

	internal static void Arrange(this ArkNode node, Rect frame)
	{
		node.SetPosition((float)frame.X, (float)frame.Y);
		if (frame.Width >= 0)
			node.SetWidth((float)frame.Width);
		if (frame.Height >= 0)
			node.SetHeight((float)frame.Height);
	}

	internal static Size GetDesiredSize(this ArkNode node, IView view, double widthConstraint, double heightConstraint)
	{
		var size = node.MeasuredSize;
		var width = size.width > 0 ? size.width : view.Width;
		var height = size.height > 0 ? size.height : view.Height;
		return new Size(width, height);
	}

	static float GetGradientAngle(LinearGradientPaint gradient)
	{
		var deltaX = (float)(gradient.EndPoint.X - gradient.StartPoint.X);
		var deltaY = (float)(gradient.EndPoint.Y - gradient.StartPoint.Y);
		var angle = MathF.Atan2(deltaX, -deltaY) * 180 / MathF.PI;
		return angle < 0 ? angle + 360 : angle;
	}

	static uint[] GetGradientColors(PaintGradientStop[] stops)
	{
		var colors = new uint[stops.Length];
		for (var index = 0; index < stops.Length; index++)
			colors[index] = stops[index].Color?.ToUint() ?? 0;
		return colors;
	}

	static float[] GetGradientOffsets(PaintGradientStop[] stops)
	{
		var offsets = new float[stops.Length];
		var implicitOffsets = true;
		foreach (var stop in stops)
			implicitOffsets &= stop.Offset == 0;
		for (var index = 0; index < stops.Length; index++)
			offsets[index] = implicitOffsets && stops.Length > 1 ? (float)index / (stops.Length - 1) : stops[index].Offset;
		return offsets;
	}
}

public static class HarmonyViewHandlerFeatures
{
	public static Action<ViewHandler, IView, ArkNode>? Connecting { get; set; }

	public static Action<ViewHandler, IView, ArkNode>? Disconnecting { get; set; }

	public static Action<ViewHandler, IView, ArkNode, string>? UpdateProperty { get; set; }

	public static Action<ViewHandler, IView, ArkNode>? ApplyAnchor { get; set; }
}

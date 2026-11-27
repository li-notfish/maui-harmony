#nullable enable
using System.Collections;
using System.Collections.Generic;
using Microsoft.Maui.Platform;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers.Items;

internal static class ItemsViewMaterializer
{
	public static void Rebuild(
		ArkUINode container,
		IEnumerable? items,
		DataTemplate? template,
		List<(ArkUINode Node, View View)> live,
		bool fillHeight,
		IMauiContext context)
	{
		container.RemoveAllChildren();
		DisposeAll(live);
		if (items is null)
			return;

		foreach (var item in items)
		{
			var view = template?.CreateContent() as View
				?? new Label { Text = item?.ToString() ?? string.Empty };
			view.BindingContext = item;
			var handler = ((IView)view).ToHandler(context);
			if (handler.PlatformView is not ArkUINode node)
				throw new System.InvalidOperationException($"No HarmonyOS handler is registered for {view.GetType()}.");

			node.SetWidthPercent(1f);
			if (fillHeight)
				node.SetHeightPercent(1f);
			container.AddChild(node);
			live.Add((node, view));
		}
	}

	public static void DisposeAll(List<(ArkUINode Node, View View)> live)
	{
		foreach (var (node, view) in live)
		{
			((IElement)view).Handler = null;
			node.Dispose();
		}
		live.Clear();
	}
}

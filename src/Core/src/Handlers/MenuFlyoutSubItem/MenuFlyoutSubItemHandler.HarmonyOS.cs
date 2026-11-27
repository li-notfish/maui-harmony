using System;
using System.Collections.Generic;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Platform;
using ArkMenuItemGroup = HarmonyOS.ArkUI.MenuItemGroup;

namespace Microsoft.Maui.Handlers;

public partial class MenuFlyoutSubItemHandler
{
	readonly List<IMenuElement> _materialized = new();

	protected override ArkMenuItemGroup CreatePlatformElement() => new();

	public override void SetVirtualView(IElement view)
	{
		base.SetVirtualView(view);
		Rebuild();
	}

	public static void MapText(IMenuFlyoutSubItemHandler handler, IMenuFlyoutSubItem view) =>
		handler.PlatformView.SetTitle(view.Text);

	public static void MapIsEnabled(IMenuFlyoutSubItemHandler handler, IMenuFlyoutSubItem view) =>
		handler.PlatformView.SetIsEnabled(view.IsEnabled);

	public void Add(IMenuElement view) => Rebuild();
	public void Remove(IMenuElement view) => Rebuild();
	public void Clear() => Rebuild();
	public void Insert(int index, IMenuElement view) => Rebuild();

	void Rebuild()
	{
		if (VirtualView is null)
			return;

		ReleaseItems();
		var children = new List<ArkUINodeBase>();
		foreach (var element in VirtualView)
		{
			var childHandler = element.ToHandler(MauiContext!);
			if (childHandler.PlatformView is not ArkUINodeBase node)
				throw new InvalidOperationException($"Unexpected submenu handler for {element.GetType()}.");
			node.SetWidthPercent(1f);
			children.Add(node);
			_materialized.Add(element);
		}
		PlatformView.SetItems(children);
	}

	void ReleaseItems()
	{
		foreach (var element in _materialized)
		{
			if (element.Handler is not null)
				element.Handler = null;
		}
		_materialized.Clear();
	}

	protected override void DisconnectHandler(ArkMenuItemGroup platformView)
	{
		ReleaseItems();
		platformView.ClearItems();
		base.DisconnectHandler(platformView);
	}
}

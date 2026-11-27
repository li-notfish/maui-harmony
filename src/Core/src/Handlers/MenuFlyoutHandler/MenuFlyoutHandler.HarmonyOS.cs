using System;
using System.Collections.Generic;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Platform;
using ArkMenu = HarmonyOS.ArkUI.Menu;
using ArkMenuItem = HarmonyOS.ArkUI.MenuItem;

namespace Microsoft.Maui.Handlers;

public partial class MenuFlyoutHandler : ElementHandler<IMenuFlyout, ArkMenu>, IMenuFlyoutHandler
{
	readonly List<IMenuElement> _materialized = new();

	protected override ArkMenu CreatePlatformElement() => new();

	public override void SetVirtualView(IElement view)
	{
		base.SetVirtualView(view);
		Rebuild();
	}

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
				throw new InvalidOperationException($"Unexpected menu handler for {element.GetType()}.");
			if (node is ArkMenuItem item)
			{
				item.SetWidth(120f);
				item.SetHeight(40f);
			}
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

	protected override void DisconnectHandler(ArkMenu platformView)
	{
		ReleaseItems();
		platformView.ClearItems();
		base.DisconnectHandler(platformView);
	}
}

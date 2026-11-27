using System;
using System.Collections.Generic;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using Microsoft.Maui.Platform;
using ArkMenuBar = HarmonyOS.ArkUI.MenuBar;
using ArkMenuItem = HarmonyOS.ArkUI.MenuItem;

namespace Microsoft.Maui.Handlers;

public partial class MenuBarHandler : ElementHandler<IMenuBar, ArkMenuBar>, IMenuBarHandler
{
	IMenuBarItem? _openItem;
	readonly List<IMenuBarItem> _topItems = new();
	readonly List<IMenuElement> _dropDownElements = new();

	protected override ArkMenuBar CreatePlatformElement() => new();

	public override void SetVirtualView(IElement view)
	{
		base.SetVirtualView(view);
		Rebuild();
	}

	public static void MapIsEnabled(IMenuBarHandler handler, IMenuBar view)
	{
		if (handler is MenuBarHandler menuBarHandler)
			menuBarHandler.UpdateIsEnabled(view.IsEnabled);
	}

	public void Add(IMenuBarItem view) => Rebuild();
	public void Remove(IMenuBarItem view) => Rebuild();
	public void Clear() => Rebuild();
	public void Insert(int index, IMenuBarItem view) => Rebuild();

	internal void Rebuild()
	{
		if (((IElementHandler)this).VirtualView is not IMenuBar menuBar)
			return;

		CloseMenu();
		ReleaseItemHandlers();
		PlatformView.SetDropDownItems(Array.Empty<ArkUINodeBase>());
		PlatformView.Enabled = menuBar.IsEnabled;
		PlatformView.TopRow.Enabled = menuBar.IsEnabled;
		var items = new List<ArkMenuItem>();
		foreach (var item in menuBar)
		{
			var childHandler = item.ToHandler(MauiContext!);
			if (childHandler.PlatformView is not ArkMenuItem button)
				throw new InvalidOperationException($"Unexpected menu bar item handler for {item.GetType()}.");
			button.SetHeight(40f);
			button.SetIsEnabled(menuBar.IsEnabled && item.IsEnabled);
			button.Click += _ => ToggleDropDown(item);
			items.Add(button);
			_topItems.Add(item);
		}
		PlatformView.SetTopItems(items);
	}

	void UpdateIsEnabled(bool isEnabled)
	{
		PlatformView.Enabled = isEnabled;
		PlatformView.TopRow.Enabled = isEnabled;
		foreach (var item in _topItems)
		{
			if (item.Handler?.PlatformView is ArkMenuItem button)
				button.SetIsEnabled(isEnabled && item.IsEnabled);
		}

		if (!isEnabled)
			CloseMenu();
	}

	void ToggleDropDown(IMenuBarItem item)
	{
		if (ReferenceEquals(_openItem, item))
		{
			CloseMenu();
			return;
		}

		_openItem = item;
		BuildDropDown();
		PlatformView.SetDropDownVisible(true);
	}

	void CloseMenu()
	{
		_openItem = null;
		PlatformView?.SetDropDownVisible(false);
	}

	void CloseMenuAfterActivation() => MainThreadDispatcher.TryPost(CloseMenu);

	void BuildDropDown()
	{
		ReleaseDropDownHandlers();
		var children = new List<ArkUINodeBase>();
		if (_openItem is not null)
		{
			foreach (var element in _openItem)
			{
				var childHandler = element.ToHandler(MauiContext!);
				if (childHandler.PlatformView is not ArkUINodeBase node)
					throw new InvalidOperationException($"Unexpected menu item handler for {element.GetType()}.");
				node.SetWidthPercent(1f);
				if (node is ArkMenuItem item)
				{
					item.SetHeight(40f);
					item.Click += _ => CloseMenuAfterActivation();
				}
				else if (node is HarmonyOS.ArkUI.MenuItemGroup group)
				{
					group.ItemActivated += CloseMenuAfterActivation;
				}
				children.Add(node);
				_dropDownElements.Add(element);
			}
		}
		PlatformView.SetDropDownItems(children);
	}

	void ReleaseDropDownHandlers()
	{
		foreach (var element in _dropDownElements)
		{
			if (element.Handler is not null)
				element.Handler = null;
		}
		_dropDownElements.Clear();
	}

	void ReleaseItemHandlers()
	{
		foreach (var item in _topItems)
		{
			if (item.Handler is not null)
				item.Handler = null;
		}
		_topItems.Clear();
		ReleaseDropDownHandlers();
	}

	protected override void DisconnectHandler(ArkMenuBar platformView)
	{
		ReleaseItemHandlers();
		platformView.ClearItems();
		base.DisconnectHandler(platformView);
	}
}

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using ArkColumn = HarmonyOS.ArkUI.Column;
using ArkRow = HarmonyOS.ArkUI.Row;
using ArkTabbedView = HarmonyOS.ArkUI.TabbedView;
using ArkStack = HarmonyOS.ArkUI.Stack;
using ArkText = HarmonyOS.ArkUI.Text;

namespace Microsoft.Maui.Controls;

public partial class TabbedPage
{
	readonly Dictionary<Page, ArkUINodeBase> _pageNodes = new();
	readonly List<(ArkColumn Node, Page Page, ArkText Title)> _tabEntries = new();
	ArkStack? _contentHost;
	ArkRow? _tabBar;
	Page? _visiblePage;
	ArkUINodeBase? _visibleNode;

	IMauiContext MauiContext => Handler?.MauiContext ?? throw new InvalidOperationException("MauiContext cannot be null here");

	ArkTabbedView CreatePlatformView()
	{
		var root = TabbedViewHandler.CreateHarmonyOSPlatformView();
		_contentHost = root.ContentHost;
		_tabBar = root.TabBar;

		RebuildTabs();
		ShowInitialPage();
		if (Children is INotifyCollectionChanged notifying)
			notifying.CollectionChanged += OnChildrenChanged;
		return root;
	}

	static ArkTabbedView? OnCreatePlatformView(ViewHandler<ITabbedView, ArkTabbedView> handler) =>
		handler.VirtualView is TabbedPage tabbedPage ? tabbedPage.CreatePlatformView() : null;

	partial void OnHandlerChangingPartial(HandlerChangingEventArgs args)
	{
		if (args.OldHandler is null)
			return;
		if (Children is INotifyCollectionChanged notifying)
			notifying.CollectionChanged -= OnChildrenChanged;
		if (!ReferenceEquals(args.NewHandler, args.OldHandler))
			ClearPlatformViews();
	}

	void OnChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		var removedPages = e.Action == NotifyCollectionChangedAction.Reset
			? _pageNodes.Keys.ToArray()
			: e.OldItems?.OfType<Page>().ToArray() ?? Array.Empty<Page>();

		if (_visiblePage is not null && !Children.Contains(_visiblePage))
			ReleasePage(_visiblePage);
		RebuildTabs();
		foreach (var page in removedPages)
		{
			if (!Children.Contains(page))
				ReleasePage(page);
		}
		ShowInitialPage();
	}

	void ReleasePage(Page page)
	{
		if (ReferenceEquals(_visiblePage, page))
			RemoveVisiblePage();
		if (!_pageNodes.Remove(page, out var node))
			return;
		page.Handler = null;
		node.Dispose();
	}

	internal static void MapBarBackground(ITabbedViewHandler handler, TabbedPage view) => view.ApplyTabBarColors();
	internal static void MapBarBackgroundColor(ITabbedViewHandler handler, TabbedPage view) => view.ApplyTabBarColors();
	internal static void MapBarTextColor(ITabbedViewHandler handler, TabbedPage view) => view.ApplyTabBarColors();
	internal static void MapUnselectedTabColor(ITabbedViewHandler handler, TabbedPage view) => view.ApplyTabBarColors();
	internal static void MapSelectedTabColor(ITabbedViewHandler handler, TabbedPage view) => view.ApplyTabBarColors();

	internal static void MapItemsSource(ITabbedViewHandler handler, TabbedPage view)
	{
		view.RebuildTabs();
		view.ShowInitialPage();
	}

	internal static void MapItemTemplate(ITabbedViewHandler handler, TabbedPage view)
	{
		view.RebuildTabs();
		view.ShowInitialPage();
	}

	internal static void MapSelectedItem(ITabbedViewHandler handler, TabbedPage view) => view.ShowInitialPage();
	internal static void MapCurrentPage(ITabbedViewHandler handler, TabbedPage view) => view.ShowInitialPage();

	void RebuildTabs()
	{
		if (_tabBar is null)
			return;
		_tabBar.RemoveAllChildren();
		foreach (var entry in _tabEntries)
			entry.Node.Dispose();
		_tabEntries.Clear();

		foreach (var page in Children)
		{
			var capturedPage = page;
			var entry = new ArkColumn();
			entry.SetFlexGrow(1);
			entry.SetHeightPercent(1);
			entry.SetPaddingEdges(8, 4, 8, 4);
			var title = new ArkText { Content = page.Title ?? string.Empty, FontSize = 12 };
			entry.AddChild(title);
			entry.Click += _ => CurrentPage = capturedPage;
			_tabBar.AddChild(entry);
			_tabEntries.Add((entry, page, title));
		}
		ApplyTabBarColors();
	}

	void ShowInitialPage()
	{
		var page = CurrentPage ?? SelectedItem as Page ?? Children.FirstOrDefault();
		ShowPage(page);
	}

	void ShowPage(Page? page)
	{
		if (page is null)
		{
			RemoveVisiblePage();
			ApplyTabBarColors();
			return;
		}
		if (ReferenceEquals(_visiblePage, page))
		{
			ApplyTabBarColors();
			return;
		}
		if (_contentHost is null)
			return;

		RemoveVisiblePage();
		if (!_pageNodes.TryGetValue(page, out var node))
		{
			var childHandler = page.ToHandler(MauiContext);
			if (childHandler.PlatformView is not ArkUINodeBase created)
				return;
			node = created;
			node.SetWidthPercent(1);
			node.SetHeightPercent(1);
			_pageNodes[page] = node;
		}
		_contentHost.AddChild(node);
		_visiblePage = page;
		_visibleNode = node;

		ApplyTabBarColors();
	}

	void RemoveVisiblePage()
	{
		if (_visibleNode is not null)
			_contentHost?.RemoveChild(_visibleNode);
		_visiblePage = null;
		_visibleNode = null;
	}

	void ApplyTabBarColors()
	{
		if (_tabBar is null)
			return;
		if (BarBackground is not null)
		{
			Paint? paint = BarBackground;
			_tabBar.UpdateBackground(paint);
		}
		else if (BarBackgroundColor is not null)
			_tabBar.SetBackgroundColor(BarBackgroundColor.ToUint());

		var selectedColor = SelectedTabColor ?? BarTextColor ?? Colors.Black;
		var unselectedColor = UnselectedTabColor ?? BarTextColor ?? Colors.Gray;
		foreach (var (_, page, title) in _tabEntries)
			Microsoft.Maui.Platform.HarmonyUIExtensions.SetFontColor(title, ReferenceEquals(page, _visiblePage) ? selectedColor : unselectedColor);
	}

	void ClearPlatformViews()
	{
		RemoveVisiblePage();
		_contentHost?.RemoveAllChildren();
		foreach (var page in _pageNodes.Keys.ToArray())
		{
			if (!_pageNodes.Remove(page, out var node))
				continue;
			page.Handler = null;
			node.Dispose();
		}
		foreach (var entry in _tabEntries)
			entry.Node.Dispose();
		_tabEntries.Clear();
		_tabBar?.RemoveAllChildren();
		_contentHost = null;
		_tabBar = null;
	}
}

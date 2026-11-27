using System.Collections.Generic;
using System.Linq;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using ArkNavigation = HarmonyOS.ArkUI.Navigation;

namespace Microsoft.Maui.Handlers;

public partial class NavigationViewHandler : ViewHandler<IStackNavigationView, ArkNavigation>
{
	readonly Dictionary<IView, ArkUINodeBase> _nodes = new(ReferenceEqualityComparer.Instance);
	readonly List<IView> _mounted = new();

	protected override ArkNavigation CreatePlatformView() => new();

	protected override void ConnectHandler(ArkNavigation platformView)
	{
		base.ConnectHandler(platformView);
		platformView.BackRequested += OnBackRequested;
		ApplyToolbar();
	}

	protected override void DisconnectHandler(ArkNavigation platformView)
	{
		platformView.BackRequested -= OnBackRequested;
		platformView.ClearContent();
		ReleasePages(_nodes.Keys.ToArray());
		_mounted.Clear();
		_nodes.Clear();
		base.DisconnectHandler(platformView);
	}

	public static void RequestNavigation(INavigationViewHandler handler, IStackNavigation navigation, object? args)
	{
		if (handler is NavigationViewHandler platformHandler && args is NavigationRequest request)
			platformHandler.SyncToStack(request);
	}

	public static void MapToolbar(INavigationViewHandler handler, IStackNavigationView view) =>
		(handler as NavigationViewHandler)?.ApplyToolbar();

	public void UpdateBarBackground(Paint? background)
	{
		if (background is not null)
			PlatformView.Toolbar.UpdateBackground(background);
	}

	public void UpdateBarTextColor(Color? color)
	{
		if (color is not null)
			PlatformView.SetBarTextColor(color.ToUint());
	}

	void SyncToStack(NavigationRequest request)
	{
		var content = PlatformView.ContentHost;
		var newStack = request.NavigationStack;
		var pagesToRelease = NavigationStackDiff.GetPagesToRelease(_nodes.Keys, newStack);

		// Keep retained handlers and nodes alive; only pages absent from the new
		// stack are disconnected and disposed.
		content.RemoveAllChildren();
		ReleasePages(pagesToRelease);
		_mounted.Clear();

		foreach (var page in newStack)
		{
			if (!_nodes.TryGetValue(page, out var node))
			{
				var childHandler = page.ToHandler(MauiContext!);
				if (childHandler.PlatformView is not ArkUINodeBase created)
					continue;
				node = created;
				_nodes[page] = node;
			}

			node.SetWidthPercent(1);
			node.SetHeightPercent(1);
			node.Visible = true;
			content.AddChild(node);
			_mounted.Add(page);
		}

		ApplyToolbar();
		VirtualView.NavigationFinished(newStack);
	}

	void ReleasePages(IEnumerable<IView> pages)
	{
		foreach (var page in pages)
		{
			if (!_nodes.TryGetValue(page, out var node))
				continue;

			_nodes.Remove(page);
			if (ReferenceEquals(page.Handler?.PlatformView, node))
				page.Handler = null;
			node.Dispose();
		}
	}

	void ApplyToolbar()
	{
		var toolbar = (VirtualView as IToolbarElement)?.Toolbar;
		var visible = toolbar?.IsVisible != false;
		var backVisible = toolbar?.BackButtonVisible == true && _mounted.Count > 1;
		PlatformView.SetTitle(toolbar?.Title);
		PlatformView.ApplyToolbar(visible, backVisible);
	}

	void OnBackRequested()
	{
		if (_mounted.Count < 2)
			return;
		MauiContext?.GetPlatformWindow().GetWindow()?.BackButtonClicked();
	}
}

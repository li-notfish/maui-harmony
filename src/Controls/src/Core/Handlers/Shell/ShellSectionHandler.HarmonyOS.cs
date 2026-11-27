using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Maui.Controls.Internals;
using ArkShellSectionView = HarmonyOS.ArkUI.ShellSectionView;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers
{
	/// <summary>Implements the official IStackNavigation contract for a ShellSection.</summary>
	public partial class ShellSectionHandler : ElementHandler<ShellSection, ArkShellSectionView>
	{
		readonly Dictionary<IView, ArkUINode> _pageViews = new();
		List<IView> _navigationStack = new();
		ShellSection? _shellSection;
		ArkUINode? _visibleView;

		public static PropertyMapper<ShellSection, ShellSectionHandler> Mapper =
			new PropertyMapper<ShellSection, ShellSectionHandler>(ElementMapper)
			{
				[nameof(ShellSection.Title)] = MapTitle,
				[nameof(ShellSection.CurrentItem)] = MapCurrentItem,
			};

		public static CommandMapper<ShellSection, ShellSectionHandler> CommandMapper =
			new CommandMapper<ShellSection, ShellSectionHandler>(ElementCommandMapper)
			{
				[nameof(IStackNavigation.RequestNavigation)] = RequestNavigation
			};

		public ShellSectionHandler() : base(Mapper, CommandMapper)
		{
		}

		protected override ArkShellSectionView CreatePlatformElement() => new();

		public override void SetVirtualView(IElement view)
		{
			if (_shellSection is IShellSectionController oldController)
				oldController.NavigationRequested -= OnNavigationRequested;
			base.SetVirtualView(view);
			_shellSection = VirtualView;
			if (_shellSection is IShellSectionController newController)
				newController.NavigationRequested += OnNavigationRequested;
		}

		protected override void ConnectHandler(ArkShellSectionView platformView)
		{
			base.ConnectHandler(platformView);
			SyncNavigationStack(false, null);
		}

		protected override void DisconnectHandler(ArkShellSectionView platformView)
		{
			if (_shellSection is IShellSectionController controller)
				controller.NavigationRequested -= OnNavigationRequested;
			_shellSection = null;
			platformView.ClearContent();
			_visibleView = null;
			foreach (var pair in _pageViews.ToArray())
			{
				if (pair.Key.Handler is not null)
					pair.Key.Handler = null;
				pair.Value.Dispose();
			}
			_pageViews.Clear();
			_navigationStack.Clear();
			base.DisconnectHandler(platformView);
		}

		public static void MapTitle(ShellSectionHandler handler, ShellSection item)
		{
			((item.Parent as ShellItem)?.Handler as ShellItemHandler)?.UpdateSectionMetadata();
			(item.FindParentOfType<Shell>()?.Handler as ShellHandler)?.UpdateCurrentPage();
		}

		public static void MapCurrentItem(ShellSectionHandler handler, ShellSection item) =>
			handler.SyncNavigationStack(false, null);

		public static void RequestNavigation(ShellSectionHandler handler, IStackNavigation view, object? arg3)
		{
			if (arg3 is not NavigationRequest request)
				throw new InvalidOperationException("Args must be NavigationRequest");
			handler.ApplyNavigationRequest(request);
			view.NavigationFinished(handler._navigationStack);
		}

		void OnNavigationRequested(object? sender, NavigationRequestedEventArgs e) =>
			SyncNavigationStack(e.Animated, e);

		void SyncNavigationStack(bool animated, NavigationRequestedEventArgs? e)
		{
			if (VirtualView?.CurrentItem is not { } currentContent || MauiContext is null)
				return;

			// ShellContent is not a separate native host on HarmonyOS. Its official controller
			// creates/caches the Page; this handler owns only that page's platform navigation.
			var rootPage = ((IShellContentController)currentContent).GetOrCreateContent();
			var pageStack = new List<IView> { rootPage };
			// Shell raises PopToRoot before updating Navigation.NavigationStack.
			if (e?.RequestType != NavigationRequestType.PopToRoot)
			{
				for (var i = 1; i < VirtualView.Navigation.NavigationStack.Count; i++)
					pageStack.Add(VirtualView.Navigation.NavigationStack[i]);
			}
			((IStackNavigation)VirtualView).RequestNavigation(new NavigationRequest(pageStack, animated));
		}

		void ApplyNavigationRequest(NavigationRequest request)
		{
			if (MauiContext is null)
				return;

			var newStack = request.NavigationStack.ToList();
			foreach (var page in newStack)
				GetOrCreatePageView(page);

			_visibleView = newStack.LastOrDefault() is { } topPage ? GetOrCreatePageView(topPage) : null;
			PlatformView.SetContent(_visibleView);

			// ShellContent root pages stay cached by their controller. Pushed pages which are
			// no longer in the requested stack are released, matching StackNavigationManager.
			foreach (var oldPage in _navigationStack.Where(p => !newStack.Contains(p)).ToList())
			{
				if (!IsShellContentRoot(oldPage))
					ReleasePage(oldPage);
			}
			_navigationStack = newStack;
			(VirtualView?.FindParentOfType<Shell>()?.Handler as ShellHandler)?.UpdateCurrentPage();
		}

		ArkUINode GetOrCreatePageView(IView page)
		{
			if (_pageViews.TryGetValue(page, out var cached))
				return cached;
			var platformPage = page.ToPlatform(MauiContext!);
			_pageViews[page] = platformPage;
			return platformPage;
		}

		bool IsShellContentRoot(IView page)
		{
			if (VirtualView is null)
				return false;
			return VirtualView.Items.Any(content =>
				ReferenceEquals(((IShellContentController)content).Page, page));
		}

		void ReleasePage(IView page)
		{
			if (!_pageViews.TryGetValue(page, out var platformPage))
				return;
			if (ReferenceEquals(_visibleView, platformPage))
			{
				PlatformView.RemoveChild(platformPage);
				_visibleView = null;
			}
			if (page.Handler is not null && ReferenceEquals(page.Handler.PlatformView, platformPage))
				page.Handler = null;
			platformPage.Dispose();
			_pageViews.Remove(page);
		}
	}
}

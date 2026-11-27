using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using ArkColumn = HarmonyOS.ArkUI.Column;
using ArkRow = HarmonyOS.ArkUI.Row;
using ArkStack = HarmonyOS.ArkUI.Stack;
using ArkShellView = HarmonyOS.ArkUI.ShellView;
using ArkText = HarmonyOS.ArkUI.Text;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers
{
	/// <summary>HarmonyOS Shell host. Navigation is owned by MAUI Shell and its section handlers.</summary>
	public partial class ShellHandler : ViewHandler<Shell, ArkShellView>, IAppearanceObserver
	{
		readonly Dictionary<ShellItem, ShellItemHandler> _itemHandlers = new();
		readonly List<ArkText> _ownedTabs = new();
		readonly List<ArkUINode> _ownedFlyoutNodes = new();
		readonly List<View> _flyoutViews = new();
		ArkColumn? _mainColumn;
		ArkStack? _contentHost;
		ArkRow? _topBar;
		ArkRow? _tabBar;
		ArkText? _navigationButton;
		ArkText? _title;
		ArkColumn? _backdrop;
		ArkColumn? _flyoutPanel;
		ArkUINode? _currentItemView;
		Window? _window;
		Page? _trackedPage;
		float _rootWidth;
		float _flyoutWidth = 280;

		static ShellHandler()
		{
			Mapper[Shell.NavBarIsVisibleProperty.PropertyName] = MapChromeVisibility;
			Mapper[Shell.TabBarIsVisibleProperty.PropertyName] = MapChromeVisibility;
		}

		protected override ArkShellView CreatePlatformView()
		{
			var root = new ArkShellView();
			_mainColumn = root.MainColumn;
			_topBar = root.TopBar;
			_navigationButton = root.NavigationButton;
			_title = root.TitleLabel;
			_contentHost = root.ContentHost;
			_tabBar = root.TabBar;
			_backdrop = root.Backdrop;
			_flyoutPanel = root.FlyoutPanel;
			_navigationButton.SubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK, OnNavigationButtonClicked);
			_backdrop.SubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK, OnBackdropClicked);
			root.SubscribeEvent(ArkUI_NodeEventType.NODE_ON_SIZE_CHANGE, OnRootSizeChanged);
			return root;
		}

		protected override void ConnectHandler(ArkShellView platformView)
		{
			base.ConnectHandler(platformView);
			AttachToWindow();
			(VirtualView as IShellController)?.AddAppearanceObserver(this, VirtualView);
			UpdateItems();
			UpdateCurrentItem();
			UpdateFlyout();
			UpdateFlyoutPresentation();
		}

		protected override void DisconnectHandler(ArkShellView platformView)
		{
			platformView.UnsubscribeEvent(ArkUI_NodeEventType.NODE_ON_SIZE_CHANGE);
			if (_window?.IsActivated == true)
				VirtualView?.CurrentPage?.SendDisappearing();
			AttachToWindow(null);
			TrackCurrentPage(null);
			(VirtualView as IShellController)?.RemoveAppearanceObserver(this);

			_contentHost?.RemoveAllChildren();
			_currentItemView = null;
			foreach (var handler in _itemHandlers.Values.Distinct())
			{
				if (handler.VirtualView?.Handler == handler)
					handler.VirtualView.Handler = null;
			}
			_itemHandlers.Clear();
			ClearFlyoutViews();
			DisposeOwnedFlyoutNodes();
			_backdrop?.UnsubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK);
			_navigationButton?.UnsubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK);
			DisposeTabs();
			base.DisconnectHandler(platformView);
		}

		public static void MapFlyout(ShellHandler handler, IFlyoutView flyoutView) => handler.UpdateFlyout();
		public static void MapIsPresented(ShellHandler handler, IFlyoutView flyoutView) => handler.UpdateFlyoutPresentation();
		public static void MapFlyoutBehavior(ShellHandler handler, IFlyoutView flyoutView) => handler.UpdateFlyoutPresentation();
		public static void MapFlyoutWidth(ShellHandler handler, IFlyoutView flyoutView) => handler.UpdateFlyoutPresentation();
		public static void MapFlyoutBackground(ShellHandler handler, Shell view) => handler.UpdateFlyoutBackground();
		public static void MapCurrentItem(ShellHandler handler, Shell view) => handler.UpdateCurrentItem();
		public static void MapFlyoutBackdrop(ShellHandler handler, Shell view) => handler.UpdateFlyoutBackdrop();
		public static void MapFlyoutFooter(ShellHandler handler, Shell view) => handler.UpdateFlyout();
		public static void MapFlyoutHeader(ShellHandler handler, Shell view) => handler.UpdateFlyout();
		public static void MapFlyoutHeaderBehavior(ShellHandler handler, Shell view) => handler.UpdateFlyout();
		public static void MapItems(ShellHandler handler, IFlyoutView flyoutView) => handler.UpdateItems();
		public static void MapFlyoutItems(ShellHandler handler, Shell view) => handler.UpdateFlyout();
		public static void MapChromeVisibility(ShellHandler handler, Shell view) => handler.UpdateChrome();

		void IAppearanceObserver.OnAppearanceChanged(ShellAppearance appearance)
		{
			var background = appearance.BackgroundColor ?? HarmonyShellDefaults.Background;
			_topBar?.SetBackgroundColor(background.ToUint());
			_tabBar?.SetBackgroundColor((appearance.TabBarBackgroundColor ?? background).ToUint());
			_title?.SetFontColor(appearance.TitleColor ?? HarmonyShellDefaults.Foreground);
			_navigationButton?.SetFontColor(appearance.ForegroundColor ?? HarmonyShellDefaults.Foreground);
			UpdateTabs();
		}

		internal void UpdateCurrentPage() => UpdateChrome();

		internal void UpdateItemMetadata()
		{
			UpdateTabs();
			UpdateFlyout();
		}

		void UpdateItems()
		{
			if (VirtualView is null || MauiContext is null || _contentHost is null)
				return;

			var items = VirtualView.Items.ToList();
			foreach (var removed in _itemHandlers.Keys.Where(k => !items.Contains(k)).ToList())
			{
				if (removed.Handler is ShellItemHandler removedHandler)
				{
					if (ReferenceEquals(removedHandler.PlatformView, _currentItemView))
					{
						_contentHost.RemoveAllChildren();
						_currentItemView = null;
					}
					removed.Handler = null;
				}
				_itemHandlers.Remove(removed);
			}

			UpdateCurrentItem();
			UpdateTabs();
			UpdateFlyout();
		}

		void UpdateCurrentItem()
		{
			if (VirtualView is null || MauiContext is null || _contentHost is null)
				return;

			var item = VirtualView.CurrentItem;
			if (item is null)
			{
				_contentHost.RemoveAllChildren();
				_currentItemView = null;
				UpdateChrome();
				return;
			}

			if (item.ToHandler(MauiContext) is not ShellItemHandler itemHandler)
				return;
			_itemHandlers[item] = itemHandler;
			var itemView = itemHandler.PlatformView;
			if (!ReferenceEquals(_currentItemView, itemView))
			{
				_contentHost.RemoveAllChildren();
				_currentItemView = itemView;
				itemView.SetWidthPercent(1);
				itemView.SetHeightPercent(1);
				_contentHost.AddChild(itemView);
			}
			itemHandler.UpdateCurrentSection();
			UpdateTabs();
			UpdateChrome();
		}

		void UpdateTabs()
		{
			if (_tabBar is null || VirtualView is null)
				return;
			DisposeTabs();
			foreach (var item in VirtualView.Items)
			{
				var selected = ReferenceEquals(item, VirtualView.CurrentItem);
				var title = CreateText(string.IsNullOrEmpty(item.Title) ? item.Route ?? string.Empty : item.Title, 13,
					selected ? HarmonyShellDefaults.SelectedTab : HarmonyShellDefaults.UnselectedTab);
				title.SetFlexGrow(1);
				title.SetHeightPercent(1);
				title.SetAlignSelf(ArkUI_ItemAlignment.ARKUI_ITEM_ALIGNMENT_CENTER);
				title.SubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK, _ => SelectItem(item));
				_ownedTabs.Add(title);
				_tabBar.AddChild(title);
			}
			UpdateChrome();
		}

		void DisposeTabs()
		{
			foreach (var tab in _ownedTabs)
				tab.UnsubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK);
			_tabBar?.RemoveAllChildren();
			foreach (var tab in _ownedTabs)
				tab.Dispose();
			_ownedTabs.Clear();
		}

		void SelectItem(ShellItem item)
		{
			if (VirtualView is not null && item.IsEnabled && !ReferenceEquals(VirtualView.CurrentItem, item))
				VirtualView.CurrentItem = item;
		}

		void UpdateChrome()
		{
			var shell = VirtualView;
			if (shell is null)
				return;
			var page = shell.CurrentPage;
			TrackCurrentPage(page);
			var canGoBack = shell.CurrentSection?.Navigation.NavigationStack.Count > 1;
			var navVisible = page is null || Shell.GetNavBarIsVisible(page);
			var tabsVisible = shell.Items.Count > 1 && (page is null || Shell.GetTabBarIsVisible(page));
			_topBar?.SetVisibility(navVisible ? ArkUI_Visibility.ARKUI_VISIBILITY_VISIBLE : ArkUI_Visibility.ARKUI_VISIBILITY_NONE);
			_tabBar?.SetVisibility(tabsVisible ? ArkUI_Visibility.ARKUI_VISIBILITY_VISIBLE : ArkUI_Visibility.ARKUI_VISIBILITY_NONE);
			if (_title is not null)
				_title.Content = page?.Title ?? shell.CurrentSection?.Title ?? shell.CurrentItem?.Title ?? string.Empty;
			if (_navigationButton is not null)
				_navigationButton.Content = canGoBack ? "Back" : "Menu";
			if (!navVisible)
				return;
			var flyoutAvailable = ((IFlyoutView)shell).FlyoutBehavior != FlyoutBehavior.Disabled;
			_navigationButton?.SetVisibility(canGoBack || flyoutAvailable
				? ArkUI_Visibility.ARKUI_VISIBILITY_VISIBLE : ArkUI_Visibility.ARKUI_VISIBILITY_NONE);
		}

		void TrackCurrentPage(Page? page)
		{
			if (ReferenceEquals(_trackedPage, page))
				return;
			if (_trackedPage is not null)
				_trackedPage.PropertyChanged -= OnCurrentPagePropertyChanged;
			_trackedPage = page;
			if (_trackedPage is not null)
				_trackedPage.PropertyChanged += OnCurrentPagePropertyChanged;
		}

		void OnCurrentPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == Page.TitleProperty.PropertyName ||
				e.PropertyName == Shell.NavBarIsVisibleProperty.PropertyName ||
				e.PropertyName == Shell.TabBarIsVisibleProperty.PropertyName)
				UpdateChrome();
		}

		void OnNavigationButtonClicked(ArkUINodeEvent _)
		{
			var shell = VirtualView;
			if (shell is null)
				return;
			if (shell.CurrentSection?.Navigation.NavigationStack.Count > 1)
				MauiContext?.GetPlatformWindow().GetWindow()?.BackButtonClicked();
			else if (((IFlyoutView)shell).FlyoutBehavior != FlyoutBehavior.Disabled)
				((IFlyoutView)shell).IsPresented = !((IFlyoutView)shell).IsPresented;
		}

		void OnBackdropClicked(ArkUINodeEvent _)
		{
			if (VirtualView is not null)
				((IFlyoutView)VirtualView).IsPresented = false;
		}

		void UpdateFlyoutPresentation()
		{
			if (VirtualView is null || _flyoutPanel is null || _backdrop is null)
				return;
			var flyout = (IFlyoutView)VirtualView;
			var behavior = flyout.FlyoutBehavior;
			_flyoutWidth = flyout.FlyoutWidth > 0 ? (float)flyout.FlyoutWidth : 280;
			_flyoutPanel.SetWidth(_flyoutWidth);
			var presented = behavior == FlyoutBehavior.Locked || (behavior != FlyoutBehavior.Disabled && flyout.IsPresented);
			_flyoutPanel.Visible = presented;
			_backdrop.Visible = presented && behavior != FlyoutBehavior.Locked;
			if (behavior == FlyoutBehavior.Disabled && flyout.IsPresented)
				flyout.IsPresented = false;
			ApplyLockedLayout();
			UpdateChrome();
		}

		void ApplyLockedLayout()
		{
			if (_mainColumn is null || VirtualView is null)
				return;
			var locked = ((IFlyoutView)VirtualView).FlyoutBehavior == FlyoutBehavior.Locked;
			if (locked && _rootWidth > 0)
			{
				var panelWidth = Math.Min(_flyoutWidth, _rootWidth * 0.6f);
				_flyoutPanel?.SetWidth(panelWidth);
				_mainColumn.SetWidth(Math.Max(0, _rootWidth - panelWidth));
				_mainColumn.SetPosition(panelWidth, 0);
			}
			else
			{
				_mainColumn.SetWidthPercent(1);
				_mainColumn.SetPosition(0, 0);
			}
		}

		void OnRootSizeChanged(ArkUINodeEvent e)
		{
			_rootWidth = e.SizeChangeWidth;
			ApplyLockedLayout();
		}

		void UpdateFlyoutBackdrop()
		{
			if (_backdrop is not null && VirtualView is not null)
				_backdrop.SetBackgroundColor(HarmonyShellDefaults.BrushColor(VirtualView.FlyoutBackdrop, Color.FromRgba(0, 0, 0, 0.4)).ToUint());
		}

		void UpdateFlyoutBackground()
		{
			if (_flyoutPanel is null || VirtualView is null)
				return;
			var color = VirtualView.FlyoutBackgroundColor ??
				HarmonyShellDefaults.BrushColor(VirtualView.FlyoutBackground, HarmonyShellDefaults.Background);
			_flyoutPanel.SetBackgroundColor(color.ToUint());
		}

		void UpdateFlyout()
		{
			if (_flyoutPanel is null || VirtualView is null || MauiContext is null)
				return;
			_flyoutPanel.RemoveAllChildren();
			ClearFlyoutViews();
			DisposeOwnedFlyoutNodes();
			var controller = (IShellController)VirtualView;
			AddFlyoutView(controller.FlyoutHeader);

			if (controller.FlyoutContent is { } content)
			{
				AddFlyoutView(content);
			}
			else
			{
				foreach (var item in controller.GenerateFlyoutGrouping().SelectMany(g => g).OfType<BaseShellItem>())
				{
					if (!item.FlyoutItemIsVisible)
						continue;
					var title = CreateText(string.IsNullOrEmpty(item.Title) ? item.Route ?? string.Empty : item.Title, 15,
						HarmonyShellDefaults.Foreground);
					title.SetHeight(48);
					title.SetWidthPercent(1);
					title.SetPaddingEdges(0, 12, 0, 16);
					if (!item.IsEnabled)
						title.SetFontColor(HarmonyShellDefaults.UnselectedTab);
					title.SubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK, _ => SelectFlyoutItem(item));
					_ownedFlyoutNodes.Add(title);
					_flyoutPanel.AddChild(title);
				}
			}
			AddFlyoutView(controller.FlyoutFooter);
			UpdateFlyoutBackground();
			UpdateFlyoutBackdrop();
		}

		void AddFlyoutView(View? view)
		{
			if (view is null || _flyoutPanel is null || MauiContext is null)
				return;
			var node = view.ToPlatform(MauiContext);
			node.SetWidthPercent(1);
			_flyoutViews.Add(view);
			_flyoutPanel.AddChild(node);
		}

		void SelectFlyoutItem(BaseShellItem item)
		{
			if (VirtualView is IShellController controller && item.IsEnabled)
				controller.OnFlyoutItemSelected(item);
		}

		void ClearFlyoutViews()
		{
			foreach (var view in _flyoutViews)
			{
				var platformView = view.Handler?.PlatformView as ArkUINode;
				view.Handler = null;
				platformView?.Dispose();
			}
			_flyoutViews.Clear();
		}

		void DisposeOwnedFlyoutNodes()
		{
			foreach (var node in _ownedFlyoutNodes)
				node.Dispose();
			_ownedFlyoutNodes.Clear();
		}

		void AttachToWindow() => AttachToWindow(FindWindow());

		void AttachToWindow(Window? window)
		{
			if (ReferenceEquals(_window, window))
				return;
			if (_window is not null)
				_window.PropertyChanged -= OnWindowPropertyChanged;
			_window = window;
			if (_window is not null)
				_window.PropertyChanged += OnWindowPropertyChanged;
		}

		Window? FindWindow()
		{
			var shell = VirtualView;
			var windows = IPlatformApplication.Current?.Application?.Windows;
			if (shell is null || windows is null)
				return null;
			return windows.OfType<Window>().FirstOrDefault(w => ReferenceEquals(w.Page, shell));
		}

		void OnWindowPropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (e.PropertyName != Window.IsActivatedProperty.PropertyName || _window is null)
				return;
			// Window raises Appearing/Disappearing for the Shell itself. Mirror that state to
			// Shell.CurrentPage, which is the actual page hosted by the native section stack.
			if (_window.IsActivated)
				VirtualView?.CurrentPage?.SendAppearing();
			else
				VirtualView?.CurrentPage?.SendDisappearing();
		}

		static ArkText CreateText(string content, float size, Color color)
		{
			var text = new ArkText { Content = content, FontSize = size };
			text.SetFontColor(color);
			return text;
		}
	}

	internal static class HarmonyShellDefaults
	{
		internal static readonly Color Background = Color.FromRgb(255, 255, 255);
		internal static readonly Color Foreground = Color.FromRgb(32, 32, 32);
		internal static readonly Color SelectedTab = Color.FromRgb(0, 102, 204);
		internal static readonly Color UnselectedTab = Color.FromRgb(96, 96, 96);

		internal static Color BrushColor(Brush? brush, Color fallback) =>
			brush is SolidColorBrush solid && solid.Color is not null ? solid.Color : fallback;
	}
}

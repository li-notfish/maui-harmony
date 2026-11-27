using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using Microsoft.Maui.Graphics;
using ArkColumn = HarmonyOS.ArkUI.Column;
using ArkRow = HarmonyOS.ArkUI.Row;
using ArkStack = HarmonyOS.ArkUI.Stack;
using ArkShellItemView = HarmonyOS.ArkUI.ShellItemView;
using ArkText = HarmonyOS.ArkUI.Text;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers
{
	/// <summary>Hosts the sections of one ShellItem without owning a separate navigation host.</summary>
	public partial class ShellItemHandler : ElementHandler<ShellItem, ArkShellItemView>, IAppearanceObserver
	{
		readonly Dictionary<ShellSection, ShellSectionHandler> _sectionHandlers = new();
		readonly List<ArkText> _ownedSectionTabs = new();
		ArkRow? _sectionTabs;
		ArkStack? _sectionHost;
		ArkUINode? _currentSectionView;

		public static PropertyMapper<ShellItem, ShellItemHandler> Mapper =
			new PropertyMapper<ShellItem, ShellItemHandler>(ElementMapper)
			{
				[nameof(ShellItem.Title)] = MapTitle,
				[nameof(ShellItem.CurrentItem)] = MapCurrentItem,
				[Shell.TabBarIsVisibleProperty.PropertyName] = MapTabBarIsVisible
			};

		public static CommandMapper<ShellItem, ShellItemHandler> CommandMapper =
			new CommandMapper<ShellItem, ShellItemHandler>(ElementCommandMapper);

		public ShellItemHandler() : base(Mapper, CommandMapper)
		{
		}

		protected override ArkShellItemView CreatePlatformElement()
		{
			var root = new ArkShellItemView();
			_sectionTabs = root.SectionTabs;
			_sectionHost = root.SectionHost;
			return root;
		}

		protected override void ConnectHandler(ArkShellItemView platformView)
		{
			base.ConnectHandler(platformView);
			if (VirtualView is IShellItemController controller)
				controller.ItemsCollectionChanged += OnItemsCollectionChanged;
			(VirtualView.FindParentOfType<Shell>() as IShellController)?.AddAppearanceObserver(this, VirtualView);
			UpdateCurrentSection();
		}

		protected override void DisconnectHandler(ArkShellItemView platformView)
		{
			if (VirtualView is IShellItemController controller)
				controller.ItemsCollectionChanged -= OnItemsCollectionChanged;
			(VirtualView.FindParentOfType<Shell>() as IShellController)?.RemoveAppearanceObserver(this);
			DisposeSectionTabs();
			_sectionHost?.RemoveAllChildren();
			_currentSectionView = null;
			foreach (var pair in _sectionHandlers.ToArray())
			{
				var sectionPlatformView = pair.Value.PlatformView;
				pair.Key.Handler = null;
				sectionPlatformView.Dispose();
			}
			_sectionHandlers.Clear();
			base.DisconnectHandler(platformView);
		}

		public static void MapTitle(ShellItemHandler handler, ShellItem item)
		{
			handler.UpdateSectionTabs();
			(item.FindParentOfType<Shell>()?.Handler as ShellHandler)?.UpdateItemMetadata();
		}

		public static void MapTabBarIsVisible(ShellItemHandler handler, ShellItem item)
		{
			handler.UpdateSectionTabs();
			(item.FindParentOfType<Shell>()?.Handler as ShellHandler)?.UpdateCurrentPage();
		}

		public static void MapCurrentItem(ShellItemHandler handler, ShellItem item) => handler.UpdateCurrentSection();

		void IAppearanceObserver.OnAppearanceChanged(ShellAppearance appearance)
		{
			_sectionTabs?.SetBackgroundColor((appearance.BackgroundColor ?? HarmonyShellDefaults.Background).ToUint());
			UpdateSectionTabs();
		}

		internal void UpdateSectionMetadata() => UpdateSectionTabs();

		internal void UpdateCurrentSection()
		{
			if (VirtualView is null || MauiContext is null || _sectionHost is null)
				return;
			var section = VirtualView.CurrentItem;
			if (section is null)
			{
				_sectionHost.RemoveAllChildren();
				_currentSectionView = null;
				UpdateSectionTabs();
				return;
			}

			if (section.ToHandler(MauiContext) is not ShellSectionHandler sectionHandler)
				return;
			_sectionHandlers[section] = sectionHandler;
			var sectionView = sectionHandler.PlatformView;
			if (!ReferenceEquals(_currentSectionView, sectionView))
			{
				_sectionHost.RemoveAllChildren();
				_currentSectionView = sectionView;
				sectionView.SetWidthPercent(1);
				sectionView.SetHeightPercent(1);
				_sectionHost.AddChild(sectionView);
			}
			UpdateSectionTabs();
			(VirtualView.FindParentOfType<Shell>()?.Handler as ShellHandler)?.UpdateCurrentPage();
		}

		void UpdateSectionTabs()
		{
			if (_sectionTabs is null || VirtualView is null)
				return;
			DisposeSectionTabs();
			foreach (var section in VirtualView.Items)
			{
				var selected = ReferenceEquals(section, VirtualView.CurrentItem);
				var title = new ArkText
				{
					Content = string.IsNullOrEmpty(section.Title) ? section.Route ?? string.Empty : section.Title,
					FontSize = 14
				};
				title.SetFontColor(selected ? HarmonyShellDefaults.SelectedTab : HarmonyShellDefaults.UnselectedTab);
				title.SetFlexGrow(1);
				title.SetHeightPercent(1);
				title.SetAlignSelf(ArkUI_ItemAlignment.ARKUI_ITEM_ALIGNMENT_CENTER);
				title.SubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK, _ => SelectSection(section));
				_ownedSectionTabs.Add(title);
				_sectionTabs.AddChild(title);
			}
			var visible = VirtualView.Items.Count > 1 && Shell.GetTabBarIsVisible(VirtualView);
			_sectionTabs.SetVisibility(visible ? ArkUI_Visibility.ARKUI_VISIBILITY_VISIBLE : ArkUI_Visibility.ARKUI_VISIBILITY_NONE);
		}

		void DisposeSectionTabs()
		{
			foreach (var tab in _ownedSectionTabs)
				tab.UnsubscribeEvent(ArkUI_NodeEventType.NODE_ON_CLICK);
			_sectionTabs?.RemoveAllChildren();
			foreach (var tab in _ownedSectionTabs)
				tab.Dispose();
			_ownedSectionTabs.Clear();
		}

		void SelectSection(ShellSection section)
		{
			if (VirtualView is IShellItemController controller && section.IsEnabled &&
				!ReferenceEquals(VirtualView.CurrentItem, section))
				controller.ProposeSection(section);
		}

		void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
		{
			var sections = VirtualView.Items.ToList();
			foreach (var removed in _sectionHandlers.Keys.Where(k => !sections.Contains(k)).ToList())
			{
				if (ReferenceEquals(removed.Handler?.PlatformView, _currentSectionView))
				{
					_sectionHost?.RemoveAllChildren();
					_currentSectionView = null;
				}
				var platformView = removed.Handler?.PlatformView as ArkUINode;
				removed.Handler = null;
				platformView?.Dispose();
				_sectionHandlers.Remove(removed);
			}
			UpdateCurrentSection();
		}
	}
}

#nullable enable
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Platform;
using ArkList = HarmonyOS.ArkUI.List;

namespace Microsoft.Maui.Controls.Handlers.Items
{
	public abstract partial class ItemsViewHandler<TItemsView> : HarmonyViewHandler<TItemsView, ArkUINodeBase>
		where TItemsView : ItemsView
	{
		// Base hook; concrete List/Swiper handlers materialize their own item collection.
		internal virtual void UpdateItems() { }

		protected override void ConnectHandler(ArkUINodeBase platformView)
		{
			base.ConnectHandler(platformView);
			UpdateItems();
		}

		public static void MapItemsSource(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
		{
			if (handler is CollectionViewHandler collection && itemsView is CollectionView view)
				CollectionViewHandler.MapItems(collection, view);
			else
				handler.UpdateItems();
		}
		public static void MapItemTemplate(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) => handler.UpdateItems();
		public static void MapEmptyView(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) => handler.UpdateItems();
		public static void MapEmptyViewTemplate(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) => handler.UpdateItems();

		public static void MapFlowDirection(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.PlatformView.UpdateFlowDirection(itemsView);

		public static void MapIsVisible(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.PlatformView.UpdateVisibility(itemsView);

		public static void MapHorizontalScrollBarVisibility(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
			=> UpdateScrollBarVisibility(handler, itemsView);

		public static void MapVerticalScrollBarVisibility(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
			=> UpdateScrollBarVisibility(handler, itemsView);

		public static void MapItemsUpdatingScrollMode(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
		{
			if (handler is CollectionViewHandler collection)
				collection.UpdateItemsUpdatingScrollMode();
			else if (handler is CarouselViewHandler carousel)
				carousel.UpdateItemsUpdatingScrollMode();
		}

		internal static void UpdateScrollBarVisibility(ItemsViewHandler<TItemsView> handler, ItemsView itemsView)
		{
			if (handler.PlatformView is not ArkList list)
				return;

			// ArkUI List has one scroll bar on its scrolling axis, unlike MAUI's two properties.
			var visibility = itemsView is StructuredItemsView { ItemsLayout: ItemsLayout { Orientation: ItemsLayoutOrientation.Horizontal } }
				? itemsView.HorizontalScrollBarVisibility
				: itemsView.VerticalScrollBarVisibility;
			list.ScrollBarDisplayMode = visibility switch
			{
				ScrollBarVisibility.Always => ArkUI_ScrollBarDisplayMode.ARKUI_SCROLL_BAR_DISPLAY_MODE_ON,
				ScrollBarVisibility.Never => ArkUI_ScrollBarDisplayMode.ARKUI_SCROLL_BAR_DISPLAY_MODE_OFF,
				_ => ArkUI_ScrollBarDisplayMode.ARKUI_SCROLL_BAR_DISPLAY_MODE_AUTO,
			};
		}
	}
}

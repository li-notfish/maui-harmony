#nullable enable
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.Handlers.Items
{
	public abstract partial class ItemsViewHandler<TItemsView> : HarmonyViewHandler<TItemsView, ArkUINodeBase>
		where TItemsView : ItemsView
	{
		internal virtual void UpdateItems() { }

		protected override void ConnectHandler(ArkUINodeBase platformView)
		{
			base.ConnectHandler(platformView);
			UpdateItems();
		}

		public static void MapItemsSource(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) => handler.UpdateItems();
		public static void MapItemTemplate(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) => handler.UpdateItems();
		public static void MapEmptyView(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) => handler.UpdateItems();
		public static void MapEmptyViewTemplate(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) => handler.UpdateItems();

		public static void MapFlowDirection(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.PlatformView.UpdateFlowDirection(itemsView);

		public static void MapIsVisible(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) =>
			handler.PlatformView.UpdateVisibility(itemsView);

		[MissingMapper]
		public static void MapHorizontalScrollBarVisibility(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) { }
		[MissingMapper]
		public static void MapVerticalScrollBarVisibility(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) { }
		[MissingMapper]
		public static void MapItemsUpdatingScrollMode(ItemsViewHandler<TItemsView> handler, ItemsView itemsView) { }
	}
}

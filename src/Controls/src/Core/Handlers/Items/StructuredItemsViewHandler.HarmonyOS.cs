#nullable enable
namespace Microsoft.Maui.Controls.Handlers.Items
{
	public abstract partial class StructuredItemsViewHandler<TItemsView> : ItemsViewHandler<TItemsView>
		where TItemsView : StructuredItemsView
	{
		public static void MapHeader(StructuredItemsViewHandler<TItemsView> handler, StructuredItemsView itemsView) => handler.UpdateItems();
		public static void MapFooter(StructuredItemsViewHandler<TItemsView> handler, StructuredItemsView itemsView) => handler.UpdateItems();
		public static void MapHeaderTemplate(StructuredItemsViewHandler<TItemsView> handler, StructuredItemsView itemsView) => handler.UpdateItems();
		public static void MapFooterTemplate(StructuredItemsViewHandler<TItemsView> handler, StructuredItemsView itemsView) => handler.UpdateItems();

		public static void MapItemsLayout(StructuredItemsViewHandler<TItemsView> handler, StructuredItemsView itemsView)
		{
			if (handler is CollectionViewHandler collection && itemsView is CollectionView view)
				CollectionViewHandler.MapItemsLayout(collection, view);
			else
				handler.UpdateItems();
		}

		public static void MapItemSizingStrategy(StructuredItemsViewHandler<TItemsView> handler, StructuredItemsView itemsView)
		{
			if (handler is CollectionViewHandler collection)
				collection.UpdateItemSizingStrategy();
		}
	}
}

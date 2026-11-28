#nullable enable
namespace Microsoft.Maui.Controls.Handlers.Items
{
	public abstract partial class SelectableItemsViewHandler<TItemsView> : StructuredItemsViewHandler<TItemsView>
		where TItemsView : SelectableItemsView
	{
		public static void MapSelectedItem(SelectableItemsViewHandler<TItemsView> handler, SelectableItemsView itemsView)
		{
			if (handler is CollectionViewHandler collection)
				collection.UpdateSelectionFromVirtualView();
		}

		public static void MapSelectedItems(SelectableItemsViewHandler<TItemsView> handler, SelectableItemsView itemsView)
		{
			if (handler is CollectionViewHandler collection)
				collection.UpdateSelectionFromVirtualView();
		}

		public static void MapSelectionMode(SelectableItemsViewHandler<TItemsView> handler, SelectableItemsView itemsView)
		{
			if (handler is CollectionViewHandler collection)
				collection.UpdateSelectionFromVirtualView();
		}
	}
}

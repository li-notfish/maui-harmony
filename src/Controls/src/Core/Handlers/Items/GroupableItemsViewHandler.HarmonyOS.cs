#nullable enable
namespace Microsoft.Maui.Controls.Handlers.Items
{
	public abstract partial class GroupableItemsViewHandler<TItemsView> : SelectableItemsViewHandler<TItemsView>
		where TItemsView : GroupableItemsView
	{
		public static void MapIsGrouped(GroupableItemsViewHandler<TItemsView> handler, GroupableItemsView itemsView) => handler.UpdateItems();
	}
}

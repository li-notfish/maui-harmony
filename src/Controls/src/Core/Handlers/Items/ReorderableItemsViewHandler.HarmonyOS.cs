#nullable enable
namespace Microsoft.Maui.Controls.Handlers.Items
{
	public abstract partial class ReorderableItemsViewHandler<TItemsView> : GroupableItemsViewHandler<TItemsView>
		where TItemsView : ReorderableItemsView
	{
		[MissingMapper]
		public static void MapCanReorderItems(ReorderableItemsViewHandler<TItemsView> handler, ReorderableItemsView itemsView) { }
	}
}

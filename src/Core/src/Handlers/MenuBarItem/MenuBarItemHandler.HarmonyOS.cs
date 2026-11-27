using ArkMenuItem = HarmonyOS.ArkUI.MenuItem;

namespace Microsoft.Maui.Handlers;

public partial class MenuBarItemHandler : ElementHandler<IMenuBarItem, ArkMenuItem>, IMenuBarItemHandler
{
	protected override ArkMenuItem CreatePlatformElement() => new();

	public static void MapText(IMenuBarItemHandler handler, IMenuBarItem view) =>
		handler.PlatformView.SetText(view.Text);

	public static void MapIsEnabled(IMenuBarItemHandler handler, IMenuBarItem view) =>
		handler.PlatformView.SetIsEnabled(view.IsEnabled && view.Parent is not IMenuBar { IsEnabled: false });

	// MenuBarHandler owns and rebuilds the drop-down contents.
	public void Add(IMenuElement view) => RebuildParent();
	public void Remove(IMenuElement view) => RebuildParent();
	public void Clear() => RebuildParent();
	public void Insert(int index, IMenuElement view) => RebuildParent();

	void RebuildParent()
	{
		if (((IElementHandler)this).VirtualView?.Parent?.Handler is MenuBarHandler menuBarHandler)
			menuBarHandler.Rebuild();
	}
}

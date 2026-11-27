using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers;

public partial class PageHandler : ContentViewHandler
{
	public static void MapBackground(IPageHandler handler, IContentView page) =>
		handler.PlatformView.UpdateBackground(page);

	public static void MapTitle(IPageHandler handler, IContentView page)
	{
		// NavigationPage owns the native title bar. Forward title changes to its
		// toolbar mapper instead of creating a second title inside the page.
		page.Parent?.Handler?.UpdateValue(nameof(IToolbar.Title));
	}
}

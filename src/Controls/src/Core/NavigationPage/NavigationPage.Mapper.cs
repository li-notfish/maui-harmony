#nullable disable
using System;
using Microsoft.Maui.Controls.Compatibility;
#if HARMONYOS
using Microsoft.Maui.Graphics;
#endif

namespace Microsoft.Maui.Controls
{
	public partial class NavigationPage
	{
		internal static new void RemapForControls()
		{
			// Adjust the mappings to preserve Controls.NavigationPage legacy behaviors
#if IOS
			NavigationViewHandler.Mapper.ReplaceMapping<NavigationPage, NavigationViewHandler>(PlatformConfiguration.iOSSpecific.NavigationPage.PrefersLargeTitlesProperty.PropertyName, MapPrefersLargeTitles);
#endif
#if HARMONYOS
			NavigationViewHandler.Mapper.ReplaceMapping<NavigationPage, INavigationViewHandler>(nameof(BarBackground), MapBarBackground);
			NavigationViewHandler.Mapper.ReplaceMapping<NavigationPage, INavigationViewHandler>(nameof(BarBackgroundColor), MapBarBackgroundColor);
			NavigationViewHandler.Mapper.ReplaceMapping<NavigationPage, INavigationViewHandler>(nameof(BarTextColor), MapBarTextColor);
#endif
		}

#if HARMONYOS
		internal static void MapBarBackground(INavigationViewHandler handler, NavigationPage view)
		{
			if (handler is NavigationViewHandler platformHandler)
				platformHandler.UpdateBarBackground(view.BarBackground);
		}

		internal static void MapBarBackgroundColor(INavigationViewHandler handler, NavigationPage view)
		{
			if (handler is NavigationViewHandler platformHandler && view.BarBackgroundColor is not null)
				platformHandler.UpdateBarBackground(view.BarBackgroundColor.AsPaint());
		}

		internal static void MapBarTextColor(INavigationViewHandler handler, NavigationPage view)
		{
			if (handler is NavigationViewHandler platformHandler)
				platformHandler.UpdateBarTextColor(view.BarTextColor);
		}
#endif
	}
}

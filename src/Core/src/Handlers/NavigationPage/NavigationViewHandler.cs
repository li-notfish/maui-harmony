#if __IOS__ || MACCATALYST
using PlatformView = UIKit.UIView;
#elif MONOANDROID
using PlatformView = Android.Views.View;
#elif WINDOWS
using PlatformView = Microsoft.UI.Xaml.Controls.Frame;
#elif TIZEN
using PlatformView = Microsoft.Maui.Platform.StackNavigationManager;
#elif HARMONYOS
using PlatformView = HarmonyOS.ArkUI.Navigation;
#elif (NETSTANDARD || !PLATFORM) || (NET6_0_OR_GREATER && !IOS && !ANDROID && !TIZEN && !HARMONYOS)
using PlatformView = System.Object;
#endif


namespace Microsoft.Maui.Handlers
{
	public partial class NavigationViewHandler : INavigationViewHandler
	{
		public static IPropertyMapper<IStackNavigationView, INavigationViewHandler> Mapper = new PropertyMapper<IStackNavigationView, INavigationViewHandler>(ViewMapper)
		{
#if HARMONYOS
			[nameof(IToolbarElement.Toolbar)] = MapToolbar,
			[nameof(IToolbar.Title)] = MapToolbar,
			[nameof(IToolbar.IsVisible)] = MapToolbar,
			[nameof(IToolbar.BackButtonVisible)] = MapToolbar,
#endif
		};

		public static CommandMapper<IStackNavigationView, INavigationViewHandler> CommandMapper = new(ViewCommandMapper)
		{
			[nameof(IStackNavigation.RequestNavigation)] = RequestNavigation
		};

		public NavigationViewHandler() : base(Mapper, CommandMapper)
		{
		}

		public NavigationViewHandler(IPropertyMapper? mapper)
			: base(mapper ?? Mapper, CommandMapper)
		{
		}

		public NavigationViewHandler(IPropertyMapper? mapper, CommandMapper? commandMapper)
			: base(mapper ?? Mapper, commandMapper ?? CommandMapper)
		{
		}

		IStackNavigationView INavigationViewHandler.VirtualView => VirtualView;

		PlatformView INavigationViewHandler.PlatformView => PlatformView;
	}
}

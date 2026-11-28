#if __IOS__ || MACCATALYST || MONOANDROID || WINDOWS || TIZEN
using PlatformView = Microsoft.Maui.Platform.PlatformTouchGraphicsView;
#elif HARMONYOS
using PlatformView = HarmonyOS.ArkUI.ArkCustomDrawNode;
#else
using PlatformView = System.Object;
#endif

namespace Microsoft.Maui.Handlers
{
	public partial interface IGraphicsViewHandler : IViewHandler
	{
		new IGraphicsView VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}
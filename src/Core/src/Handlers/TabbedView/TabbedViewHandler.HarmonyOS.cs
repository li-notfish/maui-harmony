using ArkTabbedView = HarmonyOS.ArkUI.TabbedView;

namespace Microsoft.Maui.Handlers;

public partial class TabbedViewHandler
{
	// TabbedPage supplies Children/SelectedItem and installs the platform-view
	// factory from Controls, following the existing Android/Tizen split. Core
	// deliberately has no dependency on Microsoft.Maui.Controls.TabbedPage.
	public static ArkTabbedView CreateHarmonyOSPlatformView() => new();
}

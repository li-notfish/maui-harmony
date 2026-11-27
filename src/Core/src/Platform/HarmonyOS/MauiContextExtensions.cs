using Microsoft.Extensions.DependencyInjection;
using ArkWindow = HarmonyOS.ArkUI.Window;

namespace Microsoft.Maui.Platform
{
	internal static partial class MauiContextExtensions
	{
		public static ArkWindow GetPlatformWindow(this IMauiContext mauiContext) =>
			mauiContext.Services.GetRequiredService<ArkWindow>();
	}
}

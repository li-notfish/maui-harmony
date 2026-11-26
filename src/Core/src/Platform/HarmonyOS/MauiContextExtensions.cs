using HarmonyOS.ArkUI;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Maui.Platform
{
	internal static partial class MauiContextExtensions
	{
		public static Stack GetPlatformWindow(this IMauiContext mauiContext) =>
			mauiContext.Services.GetRequiredService<Stack>();
	}
}

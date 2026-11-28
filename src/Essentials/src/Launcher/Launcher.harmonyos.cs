using System;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api.File;
using HBundleManager = HarmonyOS.Bindings.Api.Bundle.BundleManager;

namespace Microsoft.Maui.ApplicationModel
{
	partial class LauncherImplementation : ILauncher
	{
		Task<bool> PlatformCanOpenAsync(Uri uri)
		{
			if (uri is null)
				throw new ArgumentNullException(nameof(uri));

			return HarmonyThread.InvokeOnMainThreadAsync(() =>
				HBundleManager.CanOpenLink(uri.ToString()));
		}

		Task<bool> PlatformOpenAsync(Uri uri) => AppServicesPlatform.StartAbilityAsync(uri);

		Task<bool> PlatformOpenAsync(OpenFileRequest request)
		{
			if (request?.File is null)
				throw new ArgumentNullException(nameof(request));

			var fileUri = HarmonyThread.InvokeOnMainThread(() =>
				Fileuri.GetUriFromPath(request.File.FullPath));
			return AppServicesPlatform.StartAbilityAsync(new Uri(fileUri));
		}

		Task<bool> PlatformTryOpenAsync(Uri uri) => AppServicesPlatform.StartAbilityAsync(uri);
	}
}

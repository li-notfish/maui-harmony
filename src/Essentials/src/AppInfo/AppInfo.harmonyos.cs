#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.Interop;
using HBundleInfo = HarmonyOS.Bindings.Api.Enterprise.BundleInfo;
using HBundleManager = HarmonyOS.Bindings.Api.Bundle.BundleManager;
using HDarkMode = HarmonyOS.ArkUI.DarkMode;
using HUiAppearance = HarmonyOS.Bindings.Api.UiAppearance;

namespace Microsoft.Maui.ApplicationModel
{
	class AppInfoImplementation : IAppInfo
	{
		const int GetBundleInfoWithApplication = 1;

		static int configurationColorMode = -1;

		readonly HBundleInfo info;

		public AppInfoImplementation() =>
			info = HarmonyThread.InvokeOnMainThread(() =>
				new HBundleInfo(HBundleManager.GetBundleInfoForSelfSync(GetBundleInfoWithApplication)));

		internal static void SetConfigurationColorMode(int colorMode) =>
			Volatile.Write(ref configurationColorMode, colorMode);

		public string PackageName => info.Name;

		public string Name => info.AppInfo.Label;

		public string VersionString => info.VersionName;

		public Version Version => Utils.ParseVersion(VersionString);

		public string BuildString => info.VersionCode.ToString(CultureInfo.InvariantCulture);

		public AppTheme RequestedTheme
		{
			get
			{
				var colorMode = Volatile.Read(ref configurationColorMode);
				if (colorMode >= 0)
					return colorMode == 0 ? AppTheme.Dark : AppTheme.Light;

				return HarmonyThread.InvokeOnMainThread(() =>
					HUiAppearance.GetDarkMode() == HDarkMode.AlwaysDark ? AppTheme.Dark : AppTheme.Light);
			}
		}

		public AppPackagingModel PackagingModel => AppPackagingModel.Packaged;

		public LayoutDirection RequestedLayoutDirection => LayoutDirection.LeftToRight;

		public void ShowSettingsUI() =>
			HarmonyThread.InvokeOnMainThread(() => _ = ShowSettingsUIAsync());

		async Task ShowSettingsUIAsync()
		{
			try
			{
				var want = NativeValue.From(new Dictionary<string, object?>
				{
					["uri"] = "ohos.settings",
				});
				await NodeApi.CallMethodAsync<object?>(AbilityContext, "startAbility", want).ConfigureAwait(true);
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"AppInfo.ShowSettingsUI failed: {ex.GetType().Name}: {ex.Message}");
			}
		}

		static IntPtr AbilityContext
		{
			get
			{
				var context = NodeApi.GetProperty(NodeApi.GetGlobal(), "abilityContext"u8);
				if (context == IntPtr.Zero)
					throw new InvalidOperationException("The host did not export globalThis.abilityContext; AppInfo requires an ability context.");
				return context;
			}
		}
	}
}

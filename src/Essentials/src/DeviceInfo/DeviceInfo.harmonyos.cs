using System;
using Microsoft.Maui.ApplicationModel;
using HDeviceInfo = HarmonyOS.Bindings.Api.DeviceInfo;

namespace Microsoft.Maui.Devices
{
	class DeviceInfoImplementation : IDeviceInfo
	{
		public string Model =>
			HarmonyThread.InvokeOnMainThread(() => HDeviceInfo.ProductModel);

		public string Manufacturer =>
			HarmonyThread.InvokeOnMainThread(() => HDeviceInfo.Manufacture);

		public string Name =>
			HarmonyThread.InvokeOnMainThread(() => HDeviceInfo.MarketName);

		public string VersionString => Version.ToString();

		public Version Version => ParseOsVersion();

		public DevicePlatform Platform => DevicePlatform.Create("OpenHarmony");

		public DeviceIdiom Idiom =>
			HarmonyThread.InvokeOnMainThread(() => MapIdiom(HDeviceInfo.DeviceType));

		public DeviceType DeviceType =>
			HarmonyThread.InvokeOnMainThread(() =>
				IsEmulator(HDeviceInfo.ProductModel) ? DeviceType.Virtual :
				IsKnownDeviceType(HDeviceInfo.DeviceType) ? DeviceType.Physical :
				DeviceType.Unknown);

		internal static DeviceIdiom MapIdiom(string deviceType) =>
			deviceType?.Trim().ToLowerInvariant() switch
			{
				"phone" => DeviceIdiom.Phone,
				"tablet" => DeviceIdiom.Tablet,
				"wearable" => DeviceIdiom.Watch,
				"tv" => DeviceIdiom.TV,
				"2in1" => DeviceIdiom.Desktop,
				_ => DeviceIdiom.Unknown,
			};

		internal static bool IsEmulator() =>
			HarmonyThread.InvokeOnMainThread(() => IsEmulator(HDeviceInfo.ProductModel));

		internal static bool IsEmulator(string model)
		{
			model ??= string.Empty;
			return model.IndexOf("emulator", StringComparison.OrdinalIgnoreCase) >= 0 ||
				model.IndexOf("simulator", StringComparison.OrdinalIgnoreCase) >= 0 ||
				model.IndexOf("emu", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		internal static bool IsKnownDeviceType() =>
			HarmonyThread.InvokeOnMainThread(() => IsKnownDeviceType(HDeviceInfo.DeviceType));

		internal static bool IsKnownDeviceType(string deviceType) =>
			deviceType?.Trim().ToLowerInvariant() is
				"phone" or "tablet" or "wearable" or "tv" or "car" or "2in1";

		internal static Version ParseOsVersion() =>
			HarmonyThread.InvokeOnMainThread(ParseOsVersionCore);

		static Version ParseOsVersionCore()
		{
			var osFullName = HDeviceInfo.OsFullName ?? string.Empty;
			var separator = osFullName.LastIndexOf('-');
			var versionText = separator >= 0 ? osFullName[(separator + 1)..] : osFullName;

			if (Version.TryParse(versionText, out var version))
				return version;

			var apiVersion = HDeviceInfo.SdkApiVersion;
			return apiVersion > 0
				? new Version((int)Math.Min(apiVersion, int.MaxValue), 0)
				: new Version(0, 0);
		}
	}
}

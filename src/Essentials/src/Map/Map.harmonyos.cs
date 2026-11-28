#nullable enable
using System;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api.MapKit;
using HarmonyOS.Interop;
using Microsoft.Maui.Devices.Sensors;

namespace Microsoft.Maui.ApplicationModel
{
	partial class MapImplementation : IMap
	{
		public Task OpenAsync(double latitude, double longitude, MapLaunchOptions options) =>
			OpenCoreAsync(latitude, longitude, options);

		public Task OpenAsync(Placemark placemark, MapLaunchOptions options) =>
			OpenCoreAsync(placemark.Location.Latitude, placemark.Location.Longitude, options, placemark.FeatureName);

		public async Task<bool> TryOpenAsync(double latitude, double longitude, MapLaunchOptions options)
		{
			try
			{
				await OpenCoreAsync(latitude, longitude, options).ConfigureAwait(true);
				return true;
			}
			catch (Exception ex) when (ex is ArkTSException or InvalidOperationException or FeatureNotSupportedException)
			{
				return false;
			}
		}

		public async Task<bool> TryOpenAsync(Placemark placemark, MapLaunchOptions options)
		{
			try
			{
				await OpenCoreAsync(placemark.Location.Latitude, placemark.Location.Longitude, options, placemark.FeatureName).ConfigureAwait(true);
				return true;
			}
			catch (Exception ex) when (ex is ArkTSException or InvalidOperationException or FeatureNotSupportedException)
			{
				return false;
			}
		}

		static Task OpenCoreAsync(double latitude, double longitude, MapLaunchOptions? options, string? fallbackName = null)
		{
			if (options?.NavigationMode is not (null or NavigationMode.None))
			{
				throw new FeatureNotSupportedException(
					$"HarmonyOS Map Kit POI details do not implement NavigationMode.{options.NavigationMode}; only NavigationMode.None is supported.");
			}

			var name = !string.IsNullOrWhiteSpace(options?.Name) ? options.Name : fallbackName;
			return HarmonyThread.InvokeOnMainThreadAsync(() =>
				PetalMaps.OpenMapPoiDetailAsync(
					AppServicesPlatform.AbilityContext,
					new PoiDetailParams(new MapLocation(latitude, longitude), name)));
		}
	}
}

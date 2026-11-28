#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.ArkUI;
using HarmonyOS.Bindings.Api;
using PermissionStatus = Microsoft.Maui.ApplicationModel.PermissionStatus;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class GeolocationImplementation : IGeolocation
	{
		(IntPtr jsFunc, GCHandle Handle)? locationChangedCallback;
		(IntPtr jsFunc, GCHandle Handle)? locationErrorCallback;

		public bool IsEnabled => HarmonyThread.InvokeOnMainThread(() =>
			GeoLocationManager.IsLocationEnabled());

		public bool IsListeningForeground { get; private set; }

		public async Task<Location?> GetLastKnownLocationAsync()
		{
			await EnsureLocationAvailableAsync().ConfigureAwait(true);
			return await HarmonyThread.InvokeOnMainThreadAsync(() =>
				FromNative(GeoLocationManager.GetLastLocation())).ConfigureAwait(true);
		}

		public async Task<Location?> GetLocationAsync(GeolocationRequest request, CancellationToken cancelToken)
		{
			ArgumentNullException.ThrowIfNull(request);
			cancelToken.ThrowIfCancellationRequested();
			await EnsureLocationAvailableAsync().ConfigureAwait(true);

			// HarmonyOS has no cancellation channel for getCurrentLocation. WaitAsync
			// cancels only the managed wait; the native request may still complete.
			return await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				var nativeRequest = new CurrentLocationRequest(
					MaxAccuracy: GetMaxAccuracy(request.DesiredAccuracy),
					TimeoutMs: request.Timeout.TotalMilliseconds);
				var location = await GeoLocationManager.GetCurrentLocationAsync(nativeRequest).ConfigureAwait(true);
				return FromNative(location);
			}).WaitAsync(cancelToken).ConfigureAwait(true);
		}

		public async Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request)
		{
			ArgumentNullException.ThrowIfNull(request);
			if (IsListeningForeground)
				throw new InvalidOperationException("Already listening to location changes.");

			await EnsureLocationAvailableAsync().ConfigureAwait(true);
			return await HarmonyThread.InvokeOnMainThreadAsync(() =>
			{
				if (IsListeningForeground)
					throw new InvalidOperationException("Already listening to location changes.");

				var nativeRequest = new LocationRequest(
					Priority: LocationRequestPriority.Accuracy,
					Scenario: LocationRequestScenario.Navigation,
					TimeInterval: request.MinimumTime.TotalSeconds,
					DistanceInterval: 0,
					MaxAccuracy: GetMaxAccuracy(request.DesiredAccuracy));

				try
				{
					locationChangedCallback = NodeApi.CreateCallbackFunction(
						(Action<IntPtr[]>)(args => HarmonyThread.InvokeOnMainThread(() =>
						{
							if (args.Length == 0)
								return;
							var location = FromNative(args[0]);
							if (location is not null)
								OnLocationChanged(location);
						})));
					GeoLocationManager.On("locationChange", nativeRequest, locationChangedCallback.Value.jsFunc);

					locationErrorCallback = NodeApi.CreateCallbackFunction(
						(Action<IntPtr[]>)(args => HarmonyThread.InvokeOnMainThread(() =>
						{
							if (args.Length == 0)
								return;
							var error = (HarmonyOS.ArkUI.LocationError)NativeValue.ToInt(args[0]);
							StopListeningForeground();
							var geolocationError =
								error is HarmonyOS.ArkUI.LocationError.LocatingFailedLocationPermissionDenied or
									HarmonyOS.ArkUI.LocationError.LocatingFailedBackgroundPermissionDenied
								? GeolocationError.Unauthorized
								: GeolocationError.PositionUnavailable;
							OnLocationError(geolocationError);
						})));
					GeoLocationManager.On("locationError", locationErrorCallback.Value.jsFunc);
					IsListeningForeground = true;
					return true;
				}
				catch
				{
					if (locationChangedCallback is { } changed)
					{
						try
						{
							GeoLocationManager.Off("locationChange", changed.jsFunc);
						}
						catch
						{
							// Preserve the registration failure; cleanup is best effort.
						}
						NodeApi.FreeEventHandle(changed.Handle);
						locationChangedCallback = null;
					}
					if (locationErrorCallback is { } error)
					{
						NodeApi.FreeEventHandle(error.Handle);
						locationErrorCallback = null;
					}
					throw;
				}
			}).ConfigureAwait(true);
		}

		public void StopListeningForeground() => HarmonyThread.InvokeOnMainThread(() =>
		{
			if (!IsListeningForeground && locationChangedCallback is null && locationErrorCallback is null)
				return;

			OffAndFree("locationChange", ref locationChangedCallback);
			OffAndFree("locationError", ref locationErrorCallback);
			IsListeningForeground = false;
		});

		static void OffAndFree(
			string type,
			ref (IntPtr jsFunc, GCHandle Handle)? callback)
		{
			if (callback is not { } registered)
				return;

			callback = null;
			try
			{
				GeoLocationManager.Off(type, registered.jsFunc);
			}
			finally
			{
				NodeApi.FreeEventHandle(registered.Handle);
			}
		}

		static async Task EnsureLocationAvailableAsync()
		{
			var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>().ConfigureAwait(true);
			if (status != PermissionStatus.Granted && status != PermissionStatus.Restricted)
				throw new PermissionException("Location permission was not granted.");
			if (!await HarmonyThread.InvokeOnMainThreadAsync(() =>
				GeoLocationManager.IsLocationEnabled()).ConfigureAwait(true))
			{
				throw new FeatureNotEnabledException("Location services are not enabled on this device.");
			}
		}

		static double GetMaxAccuracy(GeolocationAccuracy accuracy) => accuracy switch
		{
			GeolocationAccuracy.Best => 1,
			GeolocationAccuracy.High => 10,
			GeolocationAccuracy.Medium => 100,
			GeolocationAccuracy.Low => 300,
			_ => 500
		};

		static Location? FromNative(IntPtr handle)
		{
			if (handle == IntPtr.Zero)
				return null;

			var latitude = NodeApi.GetProperty(handle, "latitude");
			var longitude = NodeApi.GetProperty(handle, "longitude");
			if (!NodeApi.IsNumber(latitude) || !NodeApi.IsNumber(longitude))
				return null;

			var location = new Location(
				NativeValue.ToDouble(latitude),
				NativeValue.ToDouble(longitude));
			var timestamp = NodeApi.GetProperty(handle, "timeStamp");
			if (NodeApi.IsNumber(timestamp))
			{
				location.Timestamp = DateTimeOffset.FromUnixTimeMilliseconds(
					(long)NativeValue.ToDouble(timestamp));
			}
			location.Altitude = OptionalDouble(handle, "altitude");
			location.Accuracy = OptionalDouble(handle, "accuracy");
			location.VerticalAccuracy = OptionalDouble(handle, "altitudeAccuracy");
			location.Speed = OptionalDouble(handle, "speed");
			location.Course = OptionalDouble(handle, "direction");
			return location;
		}

		static double? OptionalDouble(IntPtr handle, string name)
		{
			var value = NodeApi.GetProperty(handle, name);
			return NodeApi.IsNumber(value) ? NativeValue.ToDouble(value) : null;
		}
	}
}

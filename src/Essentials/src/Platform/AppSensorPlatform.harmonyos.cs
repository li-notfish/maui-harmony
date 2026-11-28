#nullable enable
using System;
using System.Collections.Generic;
using HarmonyOS.Bindings.Api;
using HarmonyOS.ArkUI;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	static class AppSensorPlatform
	{
		static readonly object sync = new();
		static HashSet<string>? supportedTypes;
		static bool sensorListUnavailable;

		internal static bool IsSupported(SensorId sensorId) => HarmonyThread.InvokeOnMainThread(() =>
		{
			EnsureSensorList();
			// If the platform cannot enumerate sensors, defer to sensor.on and surface
			// its real error rather than reporting a false negative.
			return sensorListUnavailable || supportedTypes!.Contains(SensorTypeName(sensorId));
		});

		internal static double IntervalMilliseconds(SensorSpeed speed) => speed switch
		{
			SensorSpeed.Fastest => 10,
			SensorSpeed.Game => 20,
			SensorSpeed.UI => 60,
			_ => 200
		};

		static void EnsureSensorList()
		{
			if (supportedTypes is not null)
				return;

			lock (sync)
			{
				if (supportedTypes is not null)
					return;

				var types = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				try
				{
					foreach (var sensor in Sensor.GetSensorListSync())
						types.Add(sensor.SensorName ?? string.Empty);
				}
				catch (Exception ex)
				{
					sensorListUnavailable = true;
					AppServicesPlatform.LogWarning($"Unable to enumerate sensors: {ex.Message}");
				}
				supportedTypes = types;
			}
		}

		static string SensorTypeName(SensorId sensorId) => sensorId switch
		{
			SensorId.Accelerometer => "accelerometer",
			SensorId.Gyroscope => "gyroscope",
			SensorId.MagneticField => "magneticField",
			SensorId.Barometer => "barometer",
			SensorId.Orientation => "orientation",
			SensorId.RotationVector => "rotationVector",
			_ => sensorId.ToString()
		};
	}
}

#nullable enable
using HarmonyOS.Bindings.Api;
using HarmonyOS.Bindings.Api.Util;
using HarmonyOS.ArkUI;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class MagnetometerImplementation
	{
		bool PlatformIsSupported => AppSensorPlatform.IsSupported(SensorId.MagneticField);

		void PlatformStart(SensorSpeed sensorSpeed) => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.On(SensorId.MagneticField, OnReading,
				new SensorOptions(AppSensorPlatform.IntervalMilliseconds(sensorSpeed))));

		void PlatformStop() => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.Off(SensorId.MagneticField, OnReading));

		void OnReading(MagneticFieldResponse reading) => HarmonyThread.InvokeOnMainThread(() =>
			RaiseReadingChanged(new MagnetometerData(reading.X, reading.Y, reading.Z)));
	}
}

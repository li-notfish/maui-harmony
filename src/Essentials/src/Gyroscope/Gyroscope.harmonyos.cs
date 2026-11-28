using HarmonyOS.Bindings.Api;
using HarmonyOS.Bindings.Api.Util;
using HarmonyOS.ArkUI;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class GyroscopeImplementation : IGyroscope
	{
		bool PlatformIsSupported => AppSensorPlatform.IsSupported(SensorId.Gyroscope);

		void PlatformStart(SensorSpeed sensorSpeed) => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.On(SensorId.Gyroscope, OnReading,
				new SensorOptions(AppSensorPlatform.IntervalMilliseconds(sensorSpeed))));

		void PlatformStop() => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.Off(SensorId.Gyroscope, OnReading));

		void OnReading(GyroscopeResponse reading) => HarmonyThread.InvokeOnMainThread(() =>
			RaiseReadingChanged(new GyroscopeData(reading.X, reading.Y, reading.Z)));
	}
}

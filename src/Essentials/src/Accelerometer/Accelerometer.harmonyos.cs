using HarmonyOS.Bindings.Api;
using HarmonyOS.Bindings.Api.Util;
using HarmonyOS.ArkUI;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class AccelerometerImplementation
	{
		public bool IsSupported => AppSensorPlatform.IsSupported(SensorId.Accelerometer);

		void PlatformStart(SensorSpeed sensorSpeed) => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.On(SensorId.Accelerometer, OnReading,
				new SensorOptions(AppSensorPlatform.IntervalMilliseconds(sensorSpeed))));

		void PlatformStop() => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.Off(SensorId.Accelerometer, OnReading));

		void OnReading(AccelerometerResponse reading) => HarmonyThread.InvokeOnMainThread(() =>
		{
			const double gravity = 9.80665;
			OnChanged(new AccelerometerData(
				reading.X / gravity,
				reading.Y / gravity,
				reading.Z / gravity));
		});
	}
}

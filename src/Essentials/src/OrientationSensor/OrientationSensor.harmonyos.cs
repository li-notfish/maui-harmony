#nullable enable
using HarmonyOS.Bindings.Api;
using HarmonyOS.Bindings.Api.Util;
using HarmonyOS.ArkUI;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class OrientationSensorImplementation : IOrientationSensor
	{
		bool PlatformIsSupported => AppSensorPlatform.IsSupported(SensorId.RotationVector);

		void PlatformStart(SensorSpeed sensorSpeed) => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.On(SensorId.RotationVector, OnReading,
				new SensorOptions(AppSensorPlatform.IntervalMilliseconds(sensorSpeed))));

		void PlatformStop() => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.Off(SensorId.RotationVector, OnReading));

		void OnReading(RotationVectorResponse reading) => HarmonyThread.InvokeOnMainThread(() =>
			RaiseReadingChanged(new OrientationSensorData(reading.X, reading.Y, reading.Z, reading.W)));
	}
}

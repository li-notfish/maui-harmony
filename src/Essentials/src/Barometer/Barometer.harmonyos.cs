using HarmonyOS.Bindings.Api;
using HarmonyOS.Bindings.Api.Util;
using HarmonyOS.ArkUI;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class BarometerImplementation : IBarometer
	{
		public bool IsSupported => AppSensorPlatform.IsSupported(SensorId.Barometer);

		void PlatformStart(SensorSpeed sensorSpeed) => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.On(SensorId.Barometer, OnReading,
				new SensorOptions(AppSensorPlatform.IntervalMilliseconds(sensorSpeed))));

		void PlatformStop() => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.Off(SensorId.Barometer, OnReading));

		void OnReading(BarometerResponse reading) => HarmonyThread.InvokeOnMainThread(() =>
			RaiseReadingChanged(new BarometerData(reading.Pressure)));
	}
}

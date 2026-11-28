using HarmonyOS.Bindings.Api;
using HarmonyOS.Bindings.Api.Util;
using HarmonyOS.ArkUI;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	partial class CompassImplementation : ICompass
	{
		bool PlatformIsSupported => AppSensorPlatform.IsSupported(SensorId.Orientation);

		// @ohos.sensor exposes no orientation low-pass filter option; this matches
		// the former HarmonyOS.Essentials implementation and uses the raw heading.
		void PlatformStart(SensorSpeed sensorSpeed, bool applyLowPassFilter) =>
			HarmonyThread.InvokeOnMainThread(() =>
				Sensor.On(SensorId.Orientation, OnReading,
					new SensorOptions(AppSensorPlatform.IntervalMilliseconds(sensorSpeed))));

		void PlatformStop() => HarmonyThread.InvokeOnMainThread(() =>
			Sensor.Off(SensorId.Orientation, OnReading));

		void OnReading(OrientationResponse reading) => HarmonyThread.InvokeOnMainThread(() =>
			RaiseReadingChanged(new CompassData(reading.Alpha)));
	}
}

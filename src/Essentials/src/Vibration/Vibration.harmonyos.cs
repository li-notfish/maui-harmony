#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HVibrator = HarmonyOS.Bindings.Api.Vibrator;

namespace Microsoft.Maui.Devices
{
	partial class VibrationImplementation : IVibration
	{
		const double DefaultDurationMs = 500;
		const double MaxDurationMs = 5000;

		public bool IsSupported =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				try
				{
					var vibrators = HVibrator.GetVibratorInfoSync();
					try
					{
						return vibrators.Length > 0;
					}
					finally
					{
						foreach (var vibrator in vibrators)
							vibrator.Dispose();
					}
				}
				catch (Exception ex)
				{
					HiLog.Warn("Essentials", $"Vibration.IsSupported failed: {ex.GetType().Name}: {ex.Message}");
					return false;
				}
			});

		void PlatformVibrate() =>
			PlatformVibrate(TimeSpan.FromMilliseconds(DefaultDurationMs));

		void PlatformVibrate(TimeSpan duration)
		{
			var milliseconds = Math.Clamp(duration.TotalMilliseconds, 0.0, MaxDurationMs);
			HarmonyThread.InvokeOnMainThread(() =>
			{
				var effect = NativeValue.From(new Dictionary<string, object?>
				{
					["type"] = "time",
					["duration"] = milliseconds,
				});
				var attribute = NativeValue.From(new Dictionary<string, object?>
				{
					["usage"] = "unknown",
				});

				_ = StartVibrationAsync(effect, attribute);
			});
		}

		void PlatformCancel() =>
			HarmonyThread.InvokeOnMainThread(HVibrator.StopVibrationSync);

		static async Task StartVibrationAsync(IntPtr effect, IntPtr attribute)
		{
			try
			{
				await HVibrator.StartVibrationAsync(effect, attribute).ConfigureAwait(true);
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"Vibration.Vibrate failed: {ex.GetType().Name}: {ex.Message}");
			}
		}
	}
}

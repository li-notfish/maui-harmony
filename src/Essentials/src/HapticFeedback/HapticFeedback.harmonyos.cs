#nullable enable
using System;
using System.Collections.Generic;
using HarmonyOS.Bindings.Api;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices
{
	partial class HapticFeedbackImplementation : IHapticFeedback
	{
		const string ClickEffectId = "haptic.effect.soft";
		const string LongPressEffectId = "haptic.effect.hard";

		public bool IsSupported =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				try
				{
					return Vibrator.IsSupportEffectSync(ClickEffectId) ||
						Vibrator.IsSupportEffectSync(LongPressEffectId);
				}
				catch (Exception ex)
				{
					HiLog.Warn("Essentials", $"HapticFeedback.IsSupported failed: {ex.GetType().Name}: {ex.Message}");
					return false;
				}
			});

		public void Perform(HapticFeedbackType type)
		{
			var effectId = type switch
			{
				HapticFeedbackType.Click => ClickEffectId,
				HapticFeedbackType.LongPress => LongPressEffectId,
				_ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown haptic feedback type.")
			};
			HarmonyThread.InvokeOnMainThread(() =>
			{
				try
				{
					if (!Vibrator.IsSupportEffectSync(effectId))
						return;

					var effect = NativeValue.From(effectId);
					var attribute = NativeValue.From(new Dictionary<string, object?>
					{
						["usage"] = "unknown"
					});
					_ = Vibrator.StartVibrationAsync(effect, attribute);
				}
				catch (Exception ex)
				{
					HiLog.Warn("Essentials", $"HapticFeedback.Perform failed: {ex.GetType().Name}: {ex.Message}");
				}
			});
		}
	}
}

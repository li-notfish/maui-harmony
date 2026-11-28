#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HBatteryInfo = HarmonyOS.Bindings.Api.BatteryInfo;
using HChargeState = HarmonyOS.ArkUI.BatteryChargeState;
using HCommonEvent = HarmonyOS.Bindings.Api.CommonEventManager;
using HPluggedType = HarmonyOS.ArkUI.BatteryPluggedType;
using HPower = HarmonyOS.Bindings.Api.Power;
using HPowerMode = HarmonyOS.ArkUI.DevicePowerMode;

namespace Microsoft.Maui.Devices
{
	partial class BatteryImplementation : IBattery
	{
		const string BatteryChangedEvent = "usual.event.BATTERY_CHANGED";
		const string PowerSaveChangedEvent = "usual.event.POWER_SAVE_MODE_CHANGED";

		readonly EventListenerRegistry batteryListeners = new();
		readonly EventListenerRegistry saverListeners = new();
		IntPtr batterySubscriber;
		IntPtr saverSubscriber;

		double lastLevel;
		BatteryState lastState;
		BatteryPowerSource lastSource;
		EnergySaverStatus lastSaver;

		public double ChargeLevel =>
			HarmonyThread.InvokeOnMainThread(() => HBatteryInfo.IsBatteryPresent
				? Math.Clamp(HBatteryInfo.BatterySoc / 100.0, 0.0, 1.0)
				: -1);

		public BatteryState State =>
			HarmonyThread.InvokeOnMainThread(() => HBatteryInfo.IsBatteryPresent
				? MapState(HBatteryInfo.ChargingStatus)
				: BatteryState.NotPresent);

		public BatteryPowerSource PowerSource =>
			HarmonyThread.InvokeOnMainThread(() => HBatteryInfo.IsBatteryPresent
				? MapPowerSource(MapState(HBatteryInfo.ChargingStatus), HBatteryInfo.PluggedType)
				: BatteryPowerSource.Unknown);

		public EnergySaverStatus EnergySaverStatus =>
			HarmonyThread.InvokeOnMainThread(() => MapSaverStatus(HPower.GetPowerMode()));

		void StartBatteryListeners() =>
			HarmonyThread.InvokeOnMainThread(StartBatteryListenersCore);

		void StartBatteryListenersCore()
		{
			if (batterySubscriber != IntPtr.Zero)
				return;

			try
			{
				lastLevel = ChargeLevel;
				lastState = State;
				lastSource = PowerSource;
				var subscriberInfo = NativeValue.From(new System.Collections.Generic.Dictionary<string, object?>
				{
					["events"] = new[] { BatteryChangedEvent },
				});
				batterySubscriber = HCommonEvent.CreateSubscriberSync(subscriberInfo);
				batteryListeners.Add(
					batterySubscriber,
					_ => QueueBatteryChanged(),
					js => _ = ObserveNativeOperation(
						HarmonyThread.InvokeOnMainThreadAsync(() => HCommonEvent.SubscribeToEventAsync(batterySubscriber, js)),
						"battery subscribe"));
			}
			catch (Exception ex)
			{
				RemoveBatteryListener();
				batterySubscriber = IntPtr.Zero;
				throw new FeatureNotSupportedException("Battery change notifications are not supported on this HarmonyOS device.", ex);
			}
		}

		void StopBatteryListeners() =>
			HarmonyThread.InvokeOnMainThread(StopBatteryListenersCore);

		void StopBatteryListenersCore() =>
			RemoveBatteryListener();

		void RemoveBatteryListener()
		{
			if (batteryListeners.Remove(batterySubscriber,
				js => _ = ObserveNativeOperation(
					HarmonyThread.InvokeOnMainThreadAsync(() => HCommonEvent.UnsubscribeAsync(js)),
					"battery unsubscribe")))
			{
				batterySubscriber = IntPtr.Zero;
			}
		}

		void StartEnergySaverListeners() =>
			HarmonyThread.InvokeOnMainThread(StartEnergySaverListenersCore);

		void StartEnergySaverListenersCore()
		{
			if (saverSubscriber != IntPtr.Zero)
				return;

			try
			{
				lastSaver = EnergySaverStatus;
				var subscriberInfo = NativeValue.From(new System.Collections.Generic.Dictionary<string, object?>
				{
					["events"] = new[] { PowerSaveChangedEvent },
				});
				saverSubscriber = HCommonEvent.CreateSubscriberSync(subscriberInfo);
				saverListeners.Add(
					saverSubscriber,
					_ => QueueSaverChanged(),
					js => _ = ObserveNativeOperation(
						HarmonyThread.InvokeOnMainThreadAsync(() => HCommonEvent.SubscribeToEventAsync(saverSubscriber, js)),
						"power save subscribe"));
			}
			catch (Exception ex)
			{
				RemoveSaverListener();
				saverSubscriber = IntPtr.Zero;
				throw new FeatureNotSupportedException("Energy saver change notifications are not supported on this HarmonyOS device.", ex);
			}
		}

		void StopEnergySaverListeners() =>
			HarmonyThread.InvokeOnMainThread(StopEnergySaverListenersCore);

		void StopEnergySaverListenersCore() =>
			RemoveSaverListener();

		void RemoveSaverListener()
		{
			if (saverListeners.Remove(saverSubscriber,
				js => _ = ObserveNativeOperation(
					HarmonyThread.InvokeOnMainThreadAsync(() => HCommonEvent.UnsubscribeAsync(js)),
					"power save unsubscribe")))
			{
				saverSubscriber = IntPtr.Zero;
			}
		}

		void QueueBatteryChanged() =>
			_ = ObserveNativeOperation(
				HarmonyThread.InvokeOnMainThreadAsync(() =>
				{
					if (batterySubscriber == IntPtr.Zero)
						return;

					try
					{
						var level = ChargeLevel;
						var state = State;
						var source = PowerSource;
						if (level == lastLevel && state == lastState && source == lastSource)
							return;

						lastLevel = level;
						lastState = state;
						lastSource = source;
						OnBatteryInfoChanged();
					}
					catch (Exception ex)
					{
						HiLog.Warn("Essentials", $"Battery.BatteryInfoChanged failed: {ex.GetType().Name}: {ex.Message}");
					}
				}),
				"battery event dispatch");

		void QueueSaverChanged() =>
			_ = ObserveNativeOperation(
				HarmonyThread.InvokeOnMainThreadAsync(() =>
				{
					if (saverSubscriber == IntPtr.Zero)
						return;

					try
					{
						var saver = EnergySaverStatus;
						if (saver == lastSaver)
							return;

						lastSaver = saver;
						OnEnergySaverChanged();
					}
					catch (Exception ex)
					{
						HiLog.Warn("Essentials", $"Battery.EnergySaverStatusChanged failed: {ex.GetType().Name}: {ex.Message}");
					}
				}),
				"power save event dispatch");

		internal static BatteryState MapState(HChargeState status) => status switch
		{
			HChargeState.Enable => BatteryState.Charging,
			HChargeState.Disable => BatteryState.Discharging,
			HChargeState.Full => BatteryState.Full,
			_ => BatteryState.Discharging,
		};

		internal static BatteryPowerSource MapPowerSource(BatteryState state, HPluggedType plugged) => state switch
		{
			BatteryState.Charging or BatteryState.Full => plugged switch
			{
				HPluggedType.Ac => BatteryPowerSource.AC,
				HPluggedType.Usb => BatteryPowerSource.Usb,
				HPluggedType.Wireless => BatteryPowerSource.Wireless,
				_ => BatteryPowerSource.Unknown,
			},
			BatteryState.Discharging => BatteryPowerSource.Battery,
			_ => BatteryPowerSource.Unknown,
		};

		internal static EnergySaverStatus MapSaverStatus(HPowerMode mode) => mode is
			HPowerMode.ModePowerSave or HPowerMode.ModeExtremePowerSave or HPowerMode.ModeCustomPowerSave
				? EnergySaverStatus.On
				: EnergySaverStatus.Off;

		static async Task ObserveNativeOperation(Task operation, string name)
		{
			try
			{
				await operation.ConfigureAwait(true);
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"Battery {name} failed: {ex.GetType().Name}: {ex.Message}");
			}
		}
	}
}

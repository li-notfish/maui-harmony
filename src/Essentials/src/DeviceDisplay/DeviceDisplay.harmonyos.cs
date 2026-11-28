#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HDisplay = HarmonyOS.Bindings.Api.Display;
using HDisplayObject = HarmonyOS.Bindings.Api.DisplayObject;
using HWindow = HarmonyOS.Bindings.Api.Window.Window;

namespace Microsoft.Maui.Devices
{
	sealed partial class DeviceDisplayImplementation
	{
		const float BaseLogicalDpi = 160.0f;

		readonly object keepScreenOnLock = new();
		bool keepScreenOn;
		int keepScreenOnVersion;
		Task keepScreenOnOperation = Task.CompletedTask;
		bool isListening;
		int listenerVersion;
		Action<double>? displayChangedHandler;

		protected override DisplayInfo GetMainDisplayInfo() =>
			HarmonyThread.InvokeOnMainThread(() =>
				BuildDisplayInfo(HDisplay.GetDefaultDisplaySync()));

		protected override bool GetKeepScreenOn()
		{
			lock (keepScreenOnLock)
				return keepScreenOn;
		}

		protected override void SetKeepScreenOn(bool value)
		{
			int version;
			lock (keepScreenOnLock)
			{
				if (keepScreenOn == value)
					return;

				keepScreenOn = value;
				version = ++keepScreenOnVersion;
			}

			HarmonyThread.InvokeOnMainThread(() =>
			{
				lock (keepScreenOnLock)
					keepScreenOnOperation = ApplyKeepScreenOnAsync(keepScreenOnOperation, value, version);
			});
		}

		protected override void StartScreenMetricsListeners() =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				if (isListening)
					return;

				isListening = true;
				var generation = ++listenerVersion;
				displayChangedHandler = _ => QueueDisplayChanged(generation);
				HDisplay.Change += displayChangedHandler;
			});

		protected override void StopScreenMetricsListeners() =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				if (!isListening)
					return;

				isListening = false;
				Interlocked.Increment(ref listenerVersion);
				if (displayChangedHandler is not null)
					HDisplay.Change -= displayChangedHandler;
				displayChangedHandler = null;
			});

		void QueueDisplayChanged(int generation) =>
			_ = ObserveDisplayChangedAsync(generation);

		async Task ObserveDisplayChangedAsync(int generation)
		{
			try
			{
				await HarmonyThread.InvokeOnMainThreadAsync(() =>
				{
					if (isListening && generation == Volatile.Read(ref listenerVersion))
						OnMainDisplayInfoChanged();
				}).ConfigureAwait(true);
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"DeviceDisplay.MainDisplayInfoChanged failed: {ex.GetType().Name}: {ex.Message}");
			}
		}

		async Task ApplyKeepScreenOnAsync(Task previousOperation, bool value, int version)
		{
			try
			{
				await previousOperation.ConfigureAwait(true);
				if (version != Volatile.Read(ref keepScreenOnVersion))
					return;

				var window = await HWindow.GetLastWindowAsync(AbilityContext).ConfigureAwait(true);
				if (window is null)
					return;

				if (version != Volatile.Read(ref keepScreenOnVersion))
				{
					await window.SetKeepScreenOnAsync(false).ConfigureAwait(true);
					return;
				}

				await window.SetKeepScreenOnAsync(value).ConfigureAwait(true);
				if (version != Volatile.Read(ref keepScreenOnVersion))
					await window.SetKeepScreenOnAsync(false).ConfigureAwait(true);
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"DeviceDisplay.KeepScreenOn failed: {ex.GetType().Name}: {ex.Message}");
			}
		}

		internal static DisplayInfo BuildDisplayInfo(HDisplayObject display) =>
			BuildDisplayInfo(display.Width, display.Height, display.DensityDpi, display.Rotation);

		internal static DisplayInfo BuildDisplayInfo(double width, double height, double dpi, double rotation) =>
			new(
				width,
				height,
				dpi / BaseLogicalDpi,
				width >= height ? DisplayOrientation.Landscape : DisplayOrientation.Portrait,
				MapRotation(rotation));

		internal static DisplayRotation MapRotation(double rotation) => rotation switch
		{
			1 => DisplayRotation.Rotation90,
			2 => DisplayRotation.Rotation180,
			3 => DisplayRotation.Rotation270,
			_ => DisplayRotation.Rotation0,
		};

		static IntPtr AbilityContext
		{
			get
			{
				var context = NodeApi.GetProperty(NodeApi.GetGlobal(), "abilityContext"u8);
				if (context == IntPtr.Zero)
					throw new InvalidOperationException("The host did not export globalThis.abilityContext; DeviceDisplay requires an ability context.");
				return context;
			}
		}
	}
}

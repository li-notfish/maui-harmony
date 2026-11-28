using System.Threading.Tasks;
using HarmonyOS.ArkUI;
using HarmonyOS.Bindings.Api.Multimedia;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices
{
	partial class FlashlightImplementation : IFlashlight
	{
		public Task<bool> IsSupportedAsync() =>
			HarmonyThread.InvokeOnMainThreadAsync(() =>
			{
				using var manager = Camera.GetCameraManager(AppServicesPlatform.AbilityContext);
				return manager.IsTorchModeSupported(TorchMode.On);
			});

		public Task TurnOnAsync() => SetTorchModeAsync(TorchMode.On);

		public Task TurnOffAsync() => SetTorchModeAsync(TorchMode.Off);

		static Task SetTorchModeAsync(TorchMode mode) =>
			HarmonyThread.InvokeOnMainThreadAsync(() =>
			{
				using var manager = Camera.GetCameraManager(AppServicesPlatform.AbilityContext);
				if (mode == TorchMode.On && !manager.IsTorchModeSupported(TorchMode.On))
					throw new FeatureNotSupportedException("The HarmonyOS camera manager does not support torch mode On.");
				manager.SetTorchMode(mode);
			});
	}
}

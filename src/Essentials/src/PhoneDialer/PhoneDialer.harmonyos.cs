using System;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using HSim = HarmonyOS.Bindings.Api.Telephony.Sim;
using HSimState = HarmonyOS.ArkUI.SimState;

namespace Microsoft.Maui.ApplicationModel.Communication
{
	partial class PhoneDialerImplementation : IPhoneDialer
	{
		public bool IsSupported => HarmonyThread.InvokeOnMainThread(() =>
			HSim.GetSimStateSync(0) is HSimState.SimStateReady or HSimState.SimStateLoaded);

		public void Open(string number)
		{
			if (string.IsNullOrWhiteSpace(number))
				throw new ArgumentNullException(nameof(number));

			// EscapeDataString also escapes '+'; retain it as the international prefix.
			var encoded = Uri.EscapeDataString(number).Replace("%2B", "+", StringComparison.Ordinal);
			_ = OpenCoreAsync(new Uri("tel:" + encoded));
		}

		static async Task OpenCoreAsync(Uri uri)
		{
			try
			{
				if (!await AppServicesPlatform.StartAbilityAsync(uri).ConfigureAwait(true))
					AppServicesPlatform.LogWarning($"No HarmonyOS application could open '{uri}'.");
			}
			catch (Exception ex)
			{
				// IPhoneDialer.Open is void. Never let an asynchronous failure escape
				// through async void; surface it in the platform log instead.
				AppServicesPlatform.LogWarning($"Unable to open '{uri}': {ex.Message}");
			}
		}
	}
}

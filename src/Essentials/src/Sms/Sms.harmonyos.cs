using System;
using System.Linq;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api.Bundle;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.ApplicationModel.Communication
{
	partial class SmsImplementation : ISms
	{
		public bool IsComposeSupported =>
			HarmonyThread.InvokeOnMainThread(() => BundleManager.CanOpenLink("sms:10086"));

		async Task PlatformComposeAsync(SmsMessage message)
		{
			var recipients = string.Join(",", (message.Recipients ?? Enumerable.Empty<string>()).Select(Uri.EscapeDataString));
			var uri = new Uri($"sms:{recipients}?body={Uri.EscapeDataString(message.Body ?? string.Empty)}", UriKind.Absolute);
			await AppServicesPlatform.StartAbilityOrThrowAsync(uri, "ohos.want.action.sendSms").ConfigureAwait(true);
		}
	}
}

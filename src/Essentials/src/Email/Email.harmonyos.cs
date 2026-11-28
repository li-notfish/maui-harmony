#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HBundleManager = HarmonyOS.Bindings.Api.Bundle.BundleManager;

namespace Microsoft.Maui.ApplicationModel.Communication
{
	partial class EmailImplementation : IEmail
	{
		public bool IsComposeSupported =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				try
				{
					return HBundleManager.CanOpenLink("mailto:");
				}
				catch (Exception ex)
				{
					HiLog.Warn("Essentials", $"Email.IsComposeSupported failed: {ex.GetType().Name}: {ex.Message}");
					return false;
				}
			});

		async Task PlatformComposeAsync(EmailMessage? message)
		{
			if (message?.Attachments?.Count > 0)
				throw new FeatureNotSupportedException("Email attachments are not supported by the HarmonyOS mailto channel.");
			if (!await AppServicesPlatform.StartAbilityAsync(new Uri(BuildMailtoUri(message))).ConfigureAwait(true))
				throw new FeatureNotSupportedException("No HarmonyOS application could compose the email message.");
		}

		static string BuildMailtoUri(EmailMessage? message)
		{
			if (message is null)
				return "mailto:";

			var query = new List<string>();
			AddRecipients("cc", message.Cc);
			AddRecipients("bcc", message.Bcc);
			AddValue("subject", message.Subject);
			AddValue("body", message.Body);

			var uri = "mailto:" + EncodeRecipients(message.To);
			if (query.Count > 0)
				uri += "?" + string.Join("&", query);
			return uri;

			void AddRecipients(string key, IEnumerable<string>? values) =>
				AddValue(key, string.Join(",", values ?? Array.Empty<string>()));

			static string EncodeRecipients(IEnumerable<string>? values) =>
				string.Join(",", (values ?? Enumerable.Empty<string>())
					.Where(value => !string.IsNullOrWhiteSpace(value))
					.Select(value => Uri.EscapeDataString(value)));

			void AddValue(string key, string? value)
			{
				if (!string.IsNullOrEmpty(value))
					query.Add(key + "=" + Uri.EscapeDataString(value));
			}
		}
	}
}

#nullable enable
using System;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api.Accessibility;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Accessibility
{
	partial class SemanticScreenReaderImplementation : ISemanticScreenReader
	{
		public void Announce(string text) =>
			HarmonyThread.InvokeOnMainThread(() => _ = AnnounceAsync(text));

		static async Task AnnounceAsync(string text)
		{
			try
			{
				using var eventInfo = new EventInfo("announcement", text);
				await global::HarmonyOS.Bindings.Api.Accessibility.Accessibility.SendAccessibilityEventAsync(eventInfo).ConfigureAwait(true);
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"SemanticScreenReader.Announce failed: {ex.GetType().Name}: {ex.Message}");
			}
		}
	}
}

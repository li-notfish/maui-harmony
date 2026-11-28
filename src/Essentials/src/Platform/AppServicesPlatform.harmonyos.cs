#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api;
using HarmonyOS.Interop;
using Uri = System.Uri;

namespace Microsoft.Maui.ApplicationModel
{
	// Shared only by the application-service HarmonyOS partials in this change.
	// The host exports its UIAbilityContext as globalThis.abilityContext.
	static class AppServicesPlatform
	{
		internal static IntPtr AbilityContext => HarmonyThread.InvokeOnMainThread(() =>
		{
			var context = NodeApi.GetProperty(NodeApi.GetGlobal(), "abilityContext"u8);
			return context != IntPtr.Zero
				? context
				: throw new InvalidOperationException("The HarmonyOS host did not export globalThis.abilityContext.");
		});

		internal static Task<bool> StartAbilityAsync(Uri uri, string? action = null)
		{
			if (uri is null)
				throw new ArgumentNullException(nameof(uri));

			return StartAbilityCoreAsync(uri, action);
		}

		static async Task<bool> StartAbilityCoreAsync(Uri uri, string? action)
		{
			try
			{
				await StartAbilityOrThrowAsync(uri, action).ConfigureAwait(true);
				return true;
			}
			catch (Exception ex)
			{
				LogWarning($"Unable to start an ability for '{uri}': {ex.Message}");
				return false;
			}
		}

		internal static Task StartAbilityOrThrowAsync(Uri uri, string? action = null)
		{
			if (uri is null)
				throw new ArgumentNullException(nameof(uri));

			return HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				var want = NativeValue.From(new Dictionary<string, object?>
				{
					["uri"] = uri.ToString()
				});
				if (!string.IsNullOrEmpty(action))
					NodeApi.SetProperty(want, "action"u8, action);
				await NodeApi.CallMethodAsync<object?>(AbilityContext, "startAbility", want).ConfigureAwait(true);
			});
		}

		internal static string ReadContextPath(string property)
		{
			if (string.IsNullOrEmpty(property))
				throw new ArgumentException("A context property is required.", nameof(property));

			return HarmonyThread.InvokeOnMainThread(() =>
				NativeValue.ToString(NodeApi.GetProperty(AbilityContext, property)) ?? string.Empty);
		}

		internal static void LogWarning(string message) =>
			HarmonyThread.InvokeOnMainThread(() => HiLog.Warn("Essentials", message));
	}
}

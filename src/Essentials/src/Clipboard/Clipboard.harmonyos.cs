#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HAccessControl = HarmonyOS.Bindings.Api.AbilityAccessCtrl;
using HPasteboard = HarmonyOS.Bindings.Api.Pasteboard;
using HPermissionStatus = HarmonyOS.ArkUI.PermissionStatus;
using HSystemPasteboard = HarmonyOS.Bindings.Api.SystemPasteboard;

namespace Microsoft.Maui.ApplicationModel.DataTransfer
{
	partial class ClipboardImplementation : IClipboard
	{
		static readonly string[] ReadPermissions = ["ohos.permission.READ_PASTEBOARD"];

		sealed class ClipboardPermission : Permissions.BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions { get; } = [(ReadPermissions[0], true)];
		}

		HSystemPasteboard? pasteboard;
		bool dialogShown;
		string? lastKnownText;
		bool isListening;
		int listenerVersion;
		Action? pasteboardUpdateHandler;

		HSystemPasteboard Pasteboard =>
			HarmonyThread.InvokeOnMainThread(() => pasteboard ??= HPasteboard.GetSystemPasteboard());

		public bool HasText =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				try
				{
					if (Pasteboard.HasDataSync())
					{
						var data = Pasteboard.GetDataSync();
						if (data.GetRecordCount() > 0)
						{
							var text = data.GetPrimaryText();
							if (!string.IsNullOrEmpty(text))
							{
								lastKnownText = text;
								return true;
							}
						}
					}
					return lastKnownText is not null;
				}
				catch (Exception ex) when (ex is ArkTSException or NapiException)
				{
					return lastKnownText is not null;
				}
			});

		public Task SetTextAsync(string? text) =>
			HarmonyThread.InvokeOnMainThreadAsync(() =>
			{
				var data = HPasteboard.CreatePlainTextData(text ?? string.Empty);
				Pasteboard.SetDataSync(data);
				lastKnownText = text ?? string.Empty;
			});

		public Task<string?> GetTextAsync() =>
			HarmonyThread.InvokeOnMainThreadAsync(GetTextAsyncCore);

		async Task<string?> GetTextAsyncCore()
		{
			try
			{
				return await ReadDataAsync().ConfigureAwait(true);
			}
			catch (Exception ex) when (ex is ArkTSException or NapiException)
			{
				if (!await RequestReadPermissionAsync().ConfigureAwait(true))
					throw;

				var data = await Pasteboard.GetDataAsync().ConfigureAwait(true);
				if (data.GetRecordCount() == 0)
					return null;

				var text = data.GetPrimaryText();
				lastKnownText = text;
				return text;
			}
		}

		async Task<string?> ReadDataAsync()
		{
			var data = await Pasteboard.GetDataAsync().ConfigureAwait(true);
			if (data.GetRecordCount() > 0)
			{
				var text = data.GetPrimaryText();
				lastKnownText = text;
				return text;
			}

			if (await RequestReadPermissionAsync().ConfigureAwait(true))
			{
				data = await Pasteboard.GetDataAsync().ConfigureAwait(true);
				if (data.GetRecordCount() > 0)
				{
					var text = data.GetPrimaryText();
					lastKnownText = text;
					return text;
				}
			}

			return null;
		}

		async Task<bool> RequestReadPermissionAsync()
		{
			// Validate module.json5 before any status short-circuit or exception
			// fallback can hide a missing declaration as a normal denial.
			new ClipboardPermission().EnsureDeclared();

			if (HasPermission())
				return true;

			if (dialogShown)
				return false;

			dialogShown = true;
			try
			{
				var context = NodeApi.GetProperty(NodeApi.GetGlobal(), "abilityContext"u8);
				if (context == IntPtr.Zero)
					throw new InvalidOperationException("The host did not export globalThis.abilityContext; Clipboard permission requests require an ability context.");

				var atManager = HAccessControl.CreateAtManager();
				await atManager.RequestPermissionsFromUserAsync(context, ReadPermissions).ConfigureAwait(true);
				return HasPermission();
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"Clipboard.READ_PASTEBOARD request failed: {ex.GetType().Name}: {ex.Message}");
				return false;
			}
		}

		static bool HasPermission() =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				try
				{
					var atManager = HAccessControl.CreateAtManager();
					return atManager.GetSelfPermissionStatus(ReadPermissions[0]) == HPermissionStatus.Granted;
				}
				catch (Exception ex)
				{
					HiLog.Warn("Essentials", $"Clipboard.READ_PASTEBOARD status query failed: {ex.GetType().Name}: {ex.Message}");
					return false;
				}
			});

		void StartClipboardListeners() =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				if (isListening)
					return;

				isListening = true;
				var generation = ++listenerVersion;
				pasteboardUpdateHandler = () => OnPasteboardUpdated(generation);
				Pasteboard.Update += pasteboardUpdateHandler;
			});

		void StopClipboardListeners() =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				if (!isListening)
					return;

				isListening = false;
				Interlocked.Increment(ref listenerVersion);
				if (pasteboard is not null && pasteboardUpdateHandler is not null)
					pasteboard.Update -= pasteboardUpdateHandler;
				pasteboardUpdateHandler = null;
			});

		void OnPasteboardUpdated(int generation) =>
			_ = ObservePasteboardUpdateAsync(generation);

		async Task ObservePasteboardUpdateAsync(int generation)
		{
			try
			{
				await HarmonyThread.InvokeOnMainThreadAsync(() =>
				{
					if (!isListening || generation != Volatile.Read(ref listenerVersion))
						return;

					lastKnownText = null;
					OnClipboardContentChanged();
				}).ConfigureAwait(true);
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"Clipboard.ClipboardContentChanged failed: {ex.GetType().Name}: {ex.Message}");
			}
		}
	}
}

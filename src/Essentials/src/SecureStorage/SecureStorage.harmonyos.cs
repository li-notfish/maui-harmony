#nullable enable
using System;
using System.Text;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HAsset = HarmonyOS.Bindings.Api.Security.Asset;

namespace Microsoft.Maui.Storage
{
	partial class SecureStorageImplementation : ISecureStorage
	{
		const double TagSecret = TagAlias - 1;
		const double TagAlias = 805306370;
		const double TagAccessibility = 536870915;
		const double TagReturnType = 536870976;
		const double TagConflictResolution = 536870980;
		const double AccessibilityFirstUnlocked = 1;
		const double ConflictOverwrite = 0;
		const double ReturnAll = 0;
		const long AssetNotFound = 24000003;

		Task<string?> PlatformGetAsync(string key) =>
			HarmonyThread.InvokeOnMainThreadAsync<string?>(() =>
			{
				IntPtr[] results;
				try
				{
					results = HAsset.QuerySync(QueryMap(
						(TagAlias, Bytes(key)),
						(TagReturnType, NativeValue.From(ReturnAll))));
				}
				catch (NapiException ex) when (ex.ErrorCode == AssetNotFound ||
					ex.Message.Contains("24000003", StringComparison.Ordinal))
				{
					return null!;
				}

				if (results.Length == 0)
					return null!;

				var secret = NativeValue.GetMapped(results[0], TagSecret);
				return secret == IntPtr.Zero
					? null
					: Encoding.UTF8.GetString(NativeValue.ToByteArray(secret));
			});

		async Task PlatformSetAsync(string key, string data) =>
			await HarmonyThread.InvokeOnMainThreadAsync(() =>
			{
				HAsset.AddSync(NativeValue.FromMap(
					(TagAccessibility, NativeValue.From(AccessibilityFirstUnlocked)),
					(TagConflictResolution, NativeValue.From(ConflictOverwrite)),
					(TagAlias, Bytes(key)),
					(TagSecret, Bytes(data))));
				return true;
			}).ConfigureAwait(true);

		bool PlatformRemove(string key) => HarmonyThread.InvokeOnMainThread(() =>
		{
			try
			{
				HAsset.RemoveSync(QueryMap((TagAlias, Bytes(key))));
				return true;
			}
			catch (NapiException ex) when (ex.ErrorCode == AssetNotFound ||
				ex.Message.Contains("24000003", StringComparison.Ordinal))
			{
				return false;
			}
		});

		void PlatformRemoveAll() => HarmonyThread.InvokeOnMainThread(() =>
			HAsset.RemoveSync(QueryMap()));

		static IntPtr QueryMap(params ReadOnlySpan<(double Key, IntPtr Value)> entries) =>
			NativeValue.FromMap(entries);

		static IntPtr Bytes(string value)
		{
			var byteCount = Encoding.UTF8.GetByteCount(value);
			if (byteCount <= 256)
			{
				Span<byte> bytes = stackalloc byte[byteCount];
				Encoding.UTF8.GetBytes(value.AsSpan(), bytes);
				return NativeValue.FromUint8Array(bytes);
			}

			return NativeValue.FromUint8Array(Encoding.UTF8.GetBytes(value));
		}
	}
}

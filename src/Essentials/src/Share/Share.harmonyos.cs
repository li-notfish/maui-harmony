#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api.File;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.ApplicationModel.DataTransfer
{
	partial class ShareImplementation : IShare
	{
		Task PlatformRequestAsync(ShareTextRequest request)
		{
			if (request is null)
				throw new ArgumentNullException(nameof(request));

			var text = !string.IsNullOrEmpty(request.Text) ? request.Text : request.Uri;
			return StartShareAsync(() => NativeValue.From(new Dictionary<string, object?>
			{
				["action"] = "ohos.want.action.sendData",
				["type"] = "text/plain",
				["parameters"] = new Dictionary<string, object?>
				{
					["text"] = text ?? string.Empty
				}
			}));
		}

		async Task PlatformRequestAsync(ShareFileRequest request)
		{
			if (request?.File is null)
				throw new ArgumentException("ShareFileRequest.File is required.", nameof(request));

			var descriptor = OpenReadOnly(request.File.FullPath);
			try
			{
				await StartShareAsync(() => CreateFileWant(
					new[] { descriptor },
					request.File.ContentType ?? "application/octet-stream")).ConfigureAwait(true);
			}
			finally
			{
				CloseDescriptor(descriptor);
			}
		}

		async Task PlatformRequestAsync(ShareMultipleFilesRequest request)
		{
			if (request?.Files is not { Count: > 0 })
				throw new ArgumentException("At least one file is required.", nameof(request));

			var descriptors = new List<int>(request.Files.Count);
			try
			{
				foreach (var file in request.Files)
				{
					if (file is null)
						throw new ArgumentException("Share files cannot contain null entries.", nameof(request));
					descriptors.Add(OpenReadOnly(file.FullPath));
				}

				await StartShareAsync(() => CreateFileWant(
					descriptors,
					request.Files[0].ContentType ?? "application/octet-stream")).ConfigureAwait(true);
			}
			finally
			{
				foreach (var descriptor in descriptors)
					CloseDescriptor(descriptor);
			}
		}

		static IntPtr CreateFileWant(IEnumerable<int> descriptors, string contentType)
		{
			var descriptorList = string.Join(",", descriptors);
			return NativeValue.From(new Dictionary<string, object?>
			{
				["action"] = "ohos.want.action.sendData",
				["uri"] = "fd://" + descriptorList.Split(',')[0],
				["type"] = contentType,
				["parameters"] = new Dictionary<string, object?>
				{
					["ability.params.stream"] = descriptorList
				}
			});
		}

		static Task StartShareAsync(Func<IntPtr> createWant) =>
			HarmonyThread.InvokeOnMainThreadAsync(() =>
				NodeApi.CallMethodAsync<object?>(
					AppServicesPlatform.AbilityContext,
					"startAbility",
					createWant()));

		static int OpenReadOnly(string fullPath) => HarmonyThread.InvokeOnMainThread(() =>
		{
			var file = Fs.OpenSync(fullPath, Fs.ReadOnly);
			if (file == IntPtr.Zero)
				throw new FeatureNotSupportedException($"Cannot open '{fullPath}' for sharing.");

			var descriptor = NativeValue.ToInt(NodeApi.GetProperty(file, "fd"));
			if (descriptor <= 0)
				throw new FeatureNotSupportedException($"Cannot resolve a file descriptor for '{fullPath}'.");
			return descriptor;
		});

		static void CloseDescriptor(int descriptor) =>
			HarmonyThread.InvokeOnMainThread(() => Fs.CloseSync(descriptor));
	}
}

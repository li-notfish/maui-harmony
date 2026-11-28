#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HarmonyOS.ArkUI;
using HarmonyOS.Bindings.Api.File;
using HarmonyOS.Bindings.Api.Multimedia;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;
using Path = System.IO.Path;

namespace Microsoft.Maui.Media
{
	partial class MediaPickerImplementation : IMediaPicker
	{
		const int MaxSelection = 500;

		public bool IsCaptureSupported => HarmonyThread.InvokeOnMainThread(() =>
		{
			try
			{
				using var manager = Camera.GetCameraManager(AppServicesPlatform.AbilityContext);
				return manager.GetSupportedCameras().Length > 0;
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"MediaPicker.IsCaptureSupported failed: {ex.GetType().Name}: {ex.Message}");
				return false;
			}
		});

		public async Task<FileResult?> PickPhotoAsync(MediaPickerOptions? options)
		{
			ValidateImageOptions(options);
			var uris = await SelectAsync(true, 1).ConfigureAwait(true);
			return uris.Count == 0 ? null : await ToFileResultAsync(uris[0]).ConfigureAwait(true);
		}

		public Task<List<FileResult>> PickPhotosAsync(MediaPickerOptions? options = null)
		{
			ValidateImageOptions(options);
			return PickMultipleAsync(true, options);
		}

		public async Task<FileResult?> PickVideoAsync(MediaPickerOptions? options)
		{
			var uris = await SelectAsync(false, 1).ConfigureAwait(true);
			return uris.Count == 0 ? null : await ToFileResultAsync(uris[0]).ConfigureAwait(true);
		}

		public Task<List<FileResult>> PickVideosAsync(MediaPickerOptions? options = null) =>
			PickMultipleAsync(false, options);

		public Task<FileResult?> CapturePhotoAsync(MediaPickerOptions? options)
		{
			ValidateImageOptions(options);
			return CaptureAsync(PickerMediaType.Photo);
		}

		public Task<FileResult?> CaptureVideoAsync(MediaPickerOptions? options) =>
			CaptureAsync(PickerMediaType.Video);

		static async Task<FileResult?> CaptureAsync(PickerMediaType mediaType)
		{
			return await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				using var result = await CameraPicker.PickAsync(
					AppServicesPlatform.AbilityContext,
					new[] { mediaType }).ConfigureAwait(true);
				return string.IsNullOrEmpty(result.ResultUri)
					? null
					: await ToFileResultAsync(result.ResultUri).ConfigureAwait(true);
			}).ConfigureAwait(true);
		}

		async Task<List<FileResult>> PickMultipleAsync(bool photos, MediaPickerOptions? options)
		{
			var requested = options?.SelectionLimit ?? 1;
			var selectionLimit = requested == 0 ? MaxSelection : Math.Min(requested, MaxSelection);
			var uris = await SelectAsync(photos, selectionLimit).ConfigureAwait(true);
			var results = new List<FileResult>(uris.Count);
			foreach (var uri in uris)
				results.Add(await ToFileResultAsync(uri).ConfigureAwait(true));
			return results;
		}

		static Task<List<string>> SelectAsync(bool photos, int selectionLimit)
		{
			if (selectionLimit < 1)
				throw new ArgumentOutOfRangeException(nameof(selectionLimit));

			return HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				using var picker = new PickerPhotoViewPicker();
				var optionsHandle = NativeValue.From(new Dictionary<string, object?>
				{
					["MIMEType"] = photos ? "image/*" : "video/*",
					["maxSelectNumber"] = (double)selectionLimit
				});
				using var options = new PickerPhotoSelectOptions(optionsHandle);
				using var selection = await picker.SelectAsync(options).ConfigureAwait(true);
				return new List<string>(selection.PhotoUris);
			});
		}

		static void ValidateImageOptions(MediaPickerOptions? options)
		{
			if (options is null)
				return;

			// The bindings expose no image processing pipeline. Reject non-default
			// processing requests instead of silently returning an unprocessed image.
			if (options.CompressionQuality != 100 || options.RotateImage ||
				options.MaximumWidth is > 0 || options.MaximumHeight is > 0 ||
				!options.PreserveMetaData)
			{
				throw new FeatureNotSupportedException(
					"HarmonyOS MediaPicker does not support image resizing, compression, rotation, or metadata removal.");
			}
		}

		static async Task<FileResult> ToFileResultAsync(string uri)
		{
			if (string.IsNullOrWhiteSpace(uri))
				throw new ArgumentException("The picker returned an empty media URI.", nameof(uri));

			var fileName = Path.GetFileName(uri) ?? string.Empty;
			if (string.IsNullOrEmpty(fileName))
				fileName = Guid.NewGuid().ToString("N") + ".bin";
			var contentType = GetContentType(fileName);

			var cache = AppServicesPlatform.ReadContextPath("cacheDir");
			if (string.IsNullOrEmpty(cache))
				throw new DirectoryNotFoundException("The HarmonyOS cache directory is unavailable.");
			// A unique directory prevents collisions while preserving the original
			// file name exposed by FileResult.
			var destinationDirectory = Path.Combine(cache, "MediaPicker", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(destinationDirectory);
			var destination = Path.Combine(destinationDirectory, fileName);
			await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				using (var source = await Fs.OpenAsync(uri).ConfigureAwait(true))
				{
					try
					{
						await CopyDescriptorToFileAsync(source.Fd, destination).ConfigureAwait(true);
					}
					finally
					{
						Fs.CloseSync(source.Fd);
					}
				}
			}).ConfigureAwait(true);
			return new FileResult(destination, contentType);
		}

		static async Task CopyDescriptorToFileAsync(double descriptor, string destination)
		{
			var buffer = new byte[128 * 1024];
			using var output = new FileStream(destination, global::System.IO.FileMode.Create,
				global::System.IO.FileAccess.Write, global::System.IO.FileShare.None,
				buffer.Length, useAsync: true);
			while (true)
			{
				var read = await Fs.ReadAsync(descriptor, buffer, options: null).ConfigureAwait(true);
				if (read <= 0)
					break;
				await output.WriteAsync(buffer.AsMemory(0, checked((int)read))).ConfigureAwait(true);
			}
		}

		static string GetContentType(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
		{
			".jpg" or ".jpeg" => "image/jpeg",
			".png" => "image/png",
			".gif" => "image/gif",
			".webp" => "image/webp",
			".heic" or ".heif" => "image/heic",
			".mp4" => "video/mp4",
			".mov" => "video/quicktime",
			".m4v" => "video/x-m4v",
			_ => "application/octet-stream"
		};
	}
}

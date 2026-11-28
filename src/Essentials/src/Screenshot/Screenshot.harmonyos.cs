#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api;
using HarmonyOS.Bindings.Api.Multimedia;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using PlatformScreenshot = HarmonyOS.Bindings.Api.Screenshot;

namespace Microsoft.Maui.Media
{
	partial class ScreenshotImplementation : IScreenshot
	{
		// screenshot.capture is available since API 14. CUSTOM_SCREEN_CAPTURE is
		// documented as a normal, user_grant permission in "开放权限（用户授权）".
		public bool IsCaptureSupported => true;

		public async Task<IScreenshotResult> CaptureAsync()
		{
			await Permissions.EnsureGrantedAsync<CustomScreenCapturePermission>().ConfigureAwait(true);
			return await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				using var pixelMap = await PlatformScreenshot.CapturePixelMapAsync().ConfigureAwait(true);
				try
				{
					int width;
					int height;
					using (var info = pixelMap.GetImageInfoSync())
					using (var size = info.Size)
					{
						width = checked((int)size.Width);
						height = checked((int)size.Height);
					}

					var pixels = new byte[checked((int)pixelMap.GetPixelBytesNumber())];
					await pixelMap.ReadPixelsToBufferAsync(pixels).ConfigureAwait(true);
					var png = await EncodeAsync(pixelMap, "image/png", 100).ConfigureAwait(true);
					return new ScreenshotResult(png, pixels, width, height);
				}
				finally
				{
					await pixelMap.ReleaseAsync().ConfigureAwait(true);
				}
			}).ConfigureAwait(true);
		}

		sealed class CustomScreenCapturePermission : Permissions.BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions { get; } =
				{ ("ohos.permission.CUSTOM_SCREEN_CAPTURE", true) };
		}

		internal static async Task<byte[]> EncodeAsync(ImagePixelMap pixelMap, string mimeType, int quality)
		{
			using var packer = Image.CreateImagePacker();
			try
			{
				using var options = new PackingOption(mimeType, quality);
				return await packer.PackToDataAsync(pixelMap, options).ConfigureAwait(true);
			}
			finally
			{
				await packer.ReleaseAsync().ConfigureAwait(true);
			}
		}
	}

	partial class ScreenshotResult
	{
		readonly byte[] pngData;
		readonly byte[] pixelBuffer;

		internal ScreenshotResult(byte[] pngData, byte[] pixelBuffer, int width, int height)
			: base()
		{
			this.pngData = pngData;
			this.pixelBuffer = pixelBuffer;
			Width = width;
			Height = height;
		}

		async Task<Stream> PlatformOpenReadAsync(ScreenshotFormat format, int quality)
		{
			var data = await GetEncodedDataAsync(format, quality).ConfigureAwait(true);
			return new MemoryStream(data, writable: false);
		}

		async Task PlatformCopyToAsync(Stream destination, ScreenshotFormat format, int quality)
		{
			var data = await GetEncodedDataAsync(format, quality).ConfigureAwait(true);
			await destination.WriteAsync(data.AsMemory()).ConfigureAwait(true);
		}

		Task<byte[]> PlatformToPixelBufferAsync() => Task.FromResult((byte[])pixelBuffer.Clone());

		Task<byte[]> GetEncodedDataAsync(ScreenshotFormat format, int quality) => format switch
		{
			ScreenshotFormat.Png => Task.FromResult(pngData),
			ScreenshotFormat.Jpeg => HarmonyThread.InvokeOnMainThreadAsync(() => EncodeJpegAsync(quality)),
			_ => throw new ArgumentOutOfRangeException(nameof(format))
		};

		async Task<byte[]> EncodeJpegAsync(int quality)
		{
			using var source = Image.CreateImageSource(pngData);
			try
			{
				using var pixelMap = await source.CreatePixelMapAsync().ConfigureAwait(true);
				try
				{
					return await ScreenshotImplementation.EncodeAsync(pixelMap, "image/jpeg", quality).ConfigureAwait(true);
				}
				finally
				{
					await pixelMap.ReleaseAsync().ConfigureAwait(true);
				}
			}
			finally
			{
				await source.ReleaseAsync().ConfigureAwait(true);
			}
		}
	}
}

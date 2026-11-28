#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HResourceManager = HarmonyOS.Bindings.Api.ResourceManager;

namespace Microsoft.Maui.Storage
{
	public partial class FileSystemImplementation : IFileSystem
	{
		string PlatformCacheDirectory =>
			RunOnMainThread(() => ReadContextPath("cacheDir"));

		string PlatformAppDataDirectory =>
			RunOnMainThread(() => ReadContextPath("filesDir"));

		Task<Stream> PlatformOpenAppPackageFileAsync(string filename) =>
			HarmonyThread.InvokeOnMainThreadAsync(() => OpenAppPackageFileAsyncCore(filename));

		Task<bool> PlatformAppPackageFileExistsAsync(string filename) =>
			HarmonyThread.InvokeOnMainThreadAsync(() => AppPackageFileExistsAsyncCore(filename));

		static async Task<Stream> OpenAppPackageFileAsyncCore(string filename)
		{
			var resourceManager = await HResourceManager.GetResourceManagerAsync().ConfigureAwait(true);
			var bytes = await resourceManager.GetRawFileContentBytesAsync(filename).ConfigureAwait(true);
			return new MemoryStream(bytes, writable: false);
		}

		static async Task<bool> AppPackageFileExistsAsyncCore(string filename)
		{
			try
			{
				var resourceManager = await HResourceManager.GetResourceManagerAsync().ConfigureAwait(true);
				var bytes = await resourceManager.GetRawFileContentBytesAsync(filename).ConfigureAwait(true);
				return bytes is not null;
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"FileSystem.AppPackageFileExistsAsync failed for '{filename}': {ex.GetType().Name}: {ex.Message}");
				return false;
			}
		}

		static string RunOnMainThread(Func<string> action) =>
			HarmonyThread.InvokeOnMainThread(action);

		static string ReadContextPath(string property)
		{
			var context = NodeApi.GetProperty(NodeApi.GetGlobal(), "abilityContext"u8);
			if (context == IntPtr.Zero)
				throw new InvalidOperationException("The host did not export globalThis.abilityContext; FileSystem requires an ability context.");

			return NodeApi.ToString(NodeApi.GetProperty(context, property)) ?? string.Empty;
		}
	}

	public abstract partial class FileBase
	{
		void PlatformInit(FileBase file)
		{
			// HarmonyOS files are represented by their sandbox path; no platform object is required.
		}

		Task<Stream> PlatformOpenReadAsync() =>
			Task.FromResult<Stream>(File.OpenRead(FullPath));

		string? PlatformGetContentType(string extension) =>
			extension.ToLowerInvariant() switch
			{
				".txt" => FileMimeTypes.TextPlain,
				".png" => FileMimeTypes.ImagePng,
				".jpg" or ".jpeg" => FileMimeTypes.ImageJpg,
				".gif" => "image/gif",
				".bmp" => "image/bmp",
				".webp" => "image/webp",
				".mp4" => "video/mp4",
				".mov" => "video/quicktime",
				".pdf" => FileMimeTypes.Pdf,
				_ => null,
			};
	}
}

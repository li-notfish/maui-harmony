#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api.File;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;
using Path = System.IO.Path;

namespace Microsoft.Maui.Storage
{
	partial class FilePickerImplementation : IFilePicker
	{
		const int MaxSelection = 500;

		async Task<IEnumerable<FileResult>?> PlatformPickAsync(PickOptions? options, bool allowMultiple = false)
		{
			var suffixes = GetSuffixFilters(options);
			var uris = await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				using var picker = new DocumentViewPicker();
				using var selectOptions = new DocumentSelectOptions(suffixes, allowMultiple ? MaxSelection : 1);
				return await picker.SelectAsync(selectOptions).ConfigureAwait(true);
			}).ConfigureAwait(true);

			if (uris.Length == 0)
				return null;

			var results = new List<FileResult>(uris.Length);
			foreach (var uri in uris)
				results.Add(await CopyToCacheAsync(uri).ConfigureAwait(true));
			return results;
		}

		static string[]? GetSuffixFilters(PickOptions? options)
		{
			var types = options?.FileTypes?.Value;
			if (types is null)
				return null;

			var typeList = types.ToArray();
			if (typeList.Any(t => string.Equals(t?.Trim(), "*/*", StringComparison.Ordinal)))
				return null;
			var filters = typeList.SelectMany(ToSuffixFilters).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
			return filters.Length == 0 ? null : filters;
		}

		static IEnumerable<string> ToSuffixFilters(string type)
		{
			if (string.IsNullOrWhiteSpace(type))
				throw new ArgumentException("A HarmonyOS file type filter cannot be empty.", nameof(type));
			type = type.Trim();
			if (type == "*/*")
				return Array.Empty<string>();
			if (type[0] == '.')
				return new[] { type.ToLowerInvariant() };
			if (!type.Contains('/', StringComparison.Ordinal))
				return new[] { "." + type.TrimStart('.').ToLowerInvariant() };

			return type.ToLowerInvariant() switch
			{
				"image/*" => new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".heic", ".heif" },
				"video/*" => new[] { ".mp4", ".m4v", ".mov", ".3gp", ".mkv", ".webm" },
				"audio/*" => new[] { ".mp3", ".m4a", ".aac", ".wav", ".ogg", ".flac" },
				"image/jpeg" => new[] { ".jpg", ".jpeg" },
				"audio/mpeg" => new[] { ".mp3" },
				"video/mpeg" => new[] { ".mpg", ".mpeg" },
				"text/plain" => new[] { ".txt" },
				"application/postscript" => new[] { ".ps", ".eps" },
				"application/x-zip-compressed" => new[] { ".zip" },
				"application/msword" => new[] { ".doc" },
				"application/vnd.openxmlformats-officedocument.wordprocessingml.document" => new[] { ".docx" },
				"application/vnd.ms-excel" => new[] { ".xls" },
				"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => new[] { ".xlsx" },
				"application/vnd.ms-powerpoint" => new[] { ".ppt" },
				"application/vnd.openxmlformats-officedocument.presentationml.presentation" => new[] { ".pptx" },
				_ when type.EndsWith("/*", StringComparison.Ordinal) =>
					throw new FeatureNotSupportedException($"DocumentViewPicker cannot map the MIME wildcard '{type}' to file suffix filters."),
				_ => new[] { "." + GetSubtypeExtension(type) }
			};
		}

		static string GetSubtypeExtension(string mimeType)
		{
			var subtype = mimeType.Substring(mimeType.IndexOf('/', StringComparison.Ordinal) + 1);
			var mapped = subtype switch
			{
				"jpeg" => "jpg",
				"svg+xml" => "svg",
				"x-tar" => "tar",
				"x-7z-compressed" => "7z",
				"x-rar-compressed" => "rar",
				_ => subtype
			};
			if (mapped.Length == 0 || mapped == "octet-stream" || mapped.StartsWith("vnd.", StringComparison.Ordinal) ||
				mapped.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_')))
			{
				throw new FeatureNotSupportedException($"DocumentViewPicker cannot reliably map MIME type '{mimeType}' to a file suffix filter; use an explicit suffix instead.");
			}
			return mapped;
		}

		static Task<FileResult> CopyToCacheAsync(string uri) =>
			HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				var destinationDirectory = Path.Combine(FileSystem.CacheDirectory, "maui-file-picker", Guid.NewGuid().ToString("N"));
				Directory.CreateDirectory(destinationDirectory);
				string? destination = null;
				FsFile? source = null;
				var completed = false;
				try
				{
					source = Fs.OpenFileSync(uri, 0);
					var descriptor = source.Fd;
					try
					{
						var fileName = Path.GetFileName(Uri.UnescapeDataString(source.Name));
						if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or "..")
							fileName = Path.GetFileName(Uri.UnescapeDataString(uri));
						if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or "..")
							fileName = "picked-file";
						foreach (var invalid in Path.GetInvalidFileNameChars())
							fileName = fileName.Replace(invalid, '_');

						destination = Path.Combine(destinationDirectory, fileName);
						var buffer = new byte[128 * 1024];
						using var output = new FileStream(destination, FileMode.Create, System.IO.FileAccess.Write, FileShare.None, buffer.Length, useAsync: true);
						while (true)
						{
							var read = await Fs.ReadAsync(descriptor, buffer, options: null).ConfigureAwait(true);
							if (read <= 0)
								break;
							await output.WriteAsync(buffer.AsMemory(0, checked((int)read))).ConfigureAwait(true);
						}
					}
					finally
					{
						Fs.CloseSync(descriptor);
					}
					completed = true;
					return new FileResult(destination);
				}
				finally
				{
					source?.Dispose();
					if (!completed)
					{
						try { Directory.Delete(destinationDirectory, recursive: true); }
						catch (IOException) { }
						catch (UnauthorizedAccessException) { }
					}
				}
			});
	}

	public partial class FilePickerFileType
	{
		static FilePickerFileType Create(params string[] mimeTypes) =>
			new(new Dictionary<DevicePlatform, IEnumerable<string>> { { DevicePlatform.Create("OpenHarmony"), mimeTypes } });

		static FilePickerFileType PlatformImageFileType() => Create("image/*");
		static FilePickerFileType PlatformPngFileType() => Create("image/png");
		static FilePickerFileType PlatformJpegFileType() => Create("image/jpeg");
		static FilePickerFileType PlatformVideoFileType() => Create("video/*");
		static FilePickerFileType PlatformPdfFileType() => Create("application/pdf");
	}
}

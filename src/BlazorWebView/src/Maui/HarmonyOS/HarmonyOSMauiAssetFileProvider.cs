using System;
using System.IO;
using HarmonyOS.Bindings.Api;
using HarmonyOS.Bindings.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace Microsoft.AspNetCore.Components.WebView.Maui
{
	/// <summary>
	/// Supplies Blazor static assets from HarmonyOS rawfile resources.
	/// </summary>
	internal sealed class HarmonyOSMauiAssetFileProvider : IFileProvider
	{
		readonly string _contentRootDir;

		public HarmonyOSMauiAssetFileProvider(string contentRootDir)
		{
			_contentRootDir = Normalize(contentRootDir);
		}

		public IDirectoryContents GetDirectoryContents(string subpath)
		{
			// ResourceManager exposes rawfile files, not directory enumeration.
			return NotFoundDirectoryContents.Singleton;
		}

		public IFileInfo GetFileInfo(string subpath)
		{
			var relativePath = Normalize(subpath);
			if (relativePath.Length == 0 || !TryGetRawPath(relativePath, out var rawPath))
				return new NotFoundFileInfo(subpath);

			try
			{
				// NAPI values are scoped to the current handle scope. Resolve the resource
				// manager for every read rather than retaining a wrapper across calls.
				var resourceManagerHandle = AbilityResourceAccess.GetResourceManager();
				if (resourceManagerHandle == IntPtr.Zero)
					return new NotFoundFileInfo(subpath);

				var resourceManager = new ResourceManagerObject(resourceManagerHandle);
				var bytes = resourceManager.GetRawFileContentBytesSync(rawPath);
				return bytes is null
					? new NotFoundFileInfo(subpath)
					: new HarmonyOSMauiAssetFileInfo(Path.GetFileName(relativePath), bytes);
			}
			catch
			{
				// Missing rawfiles and unavailable host resources both have the standard
				// IFileProvider not-found representation.
				return new NotFoundFileInfo(subpath);
			}
		}

		public IChangeToken Watch(string filter) => NullChangeToken.Singleton;

		bool TryGetRawPath(string relativePath, out string rawPath)
		{
			rawPath = string.Empty;
			foreach (var segment in relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
			{
				if (segment is "." or ".." || segment.IndexOf(':', StringComparison.Ordinal) >= 0)
					return false;
			}

			rawPath = _contentRootDir.Length == 0
				? relativePath
				: string.Concat(_contentRootDir, "/", relativePath);
			return true;
		}

		static string Normalize(string? path)
			=> string.IsNullOrWhiteSpace(path)
				? string.Empty
				: path.Replace('\\', '/').Trim('/');

		sealed class HarmonyOSMauiAssetFileInfo : IFileInfo
		{
			readonly byte[] _bytes;

			public HarmonyOSMauiAssetFileInfo(string name, byte[] bytes)
			{
				Name = name;
				_bytes = bytes;
			}

			public bool Exists => true;
			public long Length => _bytes.LongLength;
			public string? PhysicalPath => null;
			public string Name { get; }
			public DateTimeOffset LastModified => DateTimeOffset.MinValue;
			public bool IsDirectory => false;
			public Stream CreateReadStream() => new MemoryStream(_bytes, writable: false);
		}
	}
}

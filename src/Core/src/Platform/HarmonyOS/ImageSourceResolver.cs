using System;

namespace Microsoft.Maui.Platform;

internal static class ImageSourceResolver
{
	public static string? ResolveFile(string file) =>
		string.IsNullOrEmpty(file) ? null : file.Contains("://", StringComparison.Ordinal) ? file : $"file://{file}";
}

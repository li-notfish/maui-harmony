using System;

namespace Microsoft.Maui.Platform;

public sealed class MauiImageSource : IDisposable
{
	public string? ResourceUrl { get; init; }

	public MauiImageSource()
	{
	}

	public MauiImageSource(string? resourceUrl) => ResourceUrl = resourceUrl;

	public void Dispose()
	{
	}
}

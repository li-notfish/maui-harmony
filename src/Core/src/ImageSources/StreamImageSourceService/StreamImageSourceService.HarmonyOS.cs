using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui;

public partial class StreamImageSourceService
{
	public override async Task<IImageSourceServiceResult<MauiImageSource>?> GetImageAsync(IImageSource imageSource, CancellationToken cancellationToken = default)
	{
		if (imageSource is not IStreamImageSource streamSource || streamSource.IsEmpty)
			return null;

		try
		{
			await using var stream = await streamSource.GetStreamAsync(cancellationToken).ConfigureAwait(false);
			if (stream is null)
				return null;

			var directory = Path.GetTempPath();
			Directory.CreateDirectory(directory);
			var path = Path.Combine(directory, $"maui-{Guid.NewGuid():N}.png");
			await using (var file = File.Create(path))
				await stream.CopyToAsync(file, cancellationToken).ConfigureAwait(false);

			var image = new MauiImageSource { ResourceUrl = $"file://{path}" };
			return new ImageSourceServiceResult(image, () =>
			{
				image.Dispose();
				try { File.Delete(path); } catch (IOException) { }
			});
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			Logger?.LogWarning(exception, "Unable to load image stream.");
			return null;
		}
	}
}

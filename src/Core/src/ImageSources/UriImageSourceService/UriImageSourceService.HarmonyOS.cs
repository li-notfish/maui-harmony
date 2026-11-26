using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui;

public partial class UriImageSourceService
{
	public override Task<IImageSourceServiceResult<MauiImageSource>?> GetImageAsync(IImageSource imageSource, CancellationToken cancellationToken = default) =>
		GetImageAsync((IUriImageSource)imageSource, cancellationToken);

	public static Task<IImageSourceServiceResult<MauiImageSource>?> GetImageAsync(IUriImageSource imageSource, CancellationToken cancellationToken = default)
	{
		if (imageSource.IsEmpty)
			return Task.FromResult<IImageSourceServiceResult<MauiImageSource>?>(null);

		var image = new MauiImageSource { ResourceUrl = imageSource.Uri.AbsoluteUri };
		return Task.FromResult<IImageSourceServiceResult<MauiImageSource>?>(new ImageSourceServiceResult(image, image.Dispose));
	}
}

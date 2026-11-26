using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui;

public partial class FileImageSourceService
{
	public override Task<IImageSourceServiceResult<MauiImageSource>?> GetImageAsync(IImageSource imageSource, CancellationToken cancellationToken = default) =>
		GetImageAsync((IFileImageSource)imageSource, cancellationToken);

	public static Task<IImageSourceServiceResult<MauiImageSource>?> GetImageAsync(IFileImageSource imageSource, CancellationToken cancellationToken = default)
	{
		if (imageSource.IsEmpty)
			return Task.FromResult<IImageSourceServiceResult<MauiImageSource>?>(null);

		var path = ImageSourceResolver.ResolveFile(imageSource.File);
		var image = new MauiImageSource { ResourceUrl = path };
		return Task.FromResult<IImageSourceServiceResult<MauiImageSource>?>(new ImageSourceServiceResult(image, image.Dispose));
	}
}

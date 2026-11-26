using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui;

public partial class FontImageSourceService
{
	public override Task<IImageSourceServiceResult<MauiImageSource>?> GetImageAsync(IImageSource imageSource, CancellationToken cancellationToken = default) =>
		Task.FromResult<IImageSourceServiceResult<MauiImageSource>?>(null);
}

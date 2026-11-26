using System;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.Bindings.NativeNode;

namespace Microsoft.Maui.Platform
{
	public static class ImageSourcePartExtensions
	{
		public static async Task<IImageSourceServiceResult<MauiImageSource>?> UpdateSourceAsync(
			this IImageSourcePart image,
			ArkUINodeBase destinationContext,
			IImageSourceServiceProvider services,
			Action<MauiImageSource?> setImage,
			CancellationToken cancellationToken = default)
		{
			ArgumentNullException.ThrowIfNull(image);
			ArgumentNullException.ThrowIfNull(services);
			ArgumentNullException.ThrowIfNull(setImage);

			image.UpdateIsLoading(false);
			var imageSource = image.Source;
			if (imageSource is null)
				return null;

			var events = image as IImageSourcePartEvents;
			events?.LoadingStarted();
			image.UpdateIsLoading(true);

			try
			{
				var service = services.GetRequiredImageSourceService(imageSource);
				var result = await service.GetImageAsync(imageSource, cancellationToken).ConfigureAwait(false);
				var platformImage = result?.Value;
				var applied = !cancellationToken.IsCancellationRequested && platformImage is not null && imageSource == image.Source;

				if (applied)
					setImage(platformImage);
				else
					result?.Dispose();

				image.UpdateIsLoading(false);
				events?.LoadingCompleted(applied);
				return result;
			}
			catch (OperationCanceledException)
			{
				image.UpdateIsLoading(false);
				events?.LoadingCompleted(false);
				throw;
			}
			catch (Exception)
			{
				image.UpdateIsLoading(false);
				events?.LoadingCompleted(false);
				throw;
			}
		}
	}
}

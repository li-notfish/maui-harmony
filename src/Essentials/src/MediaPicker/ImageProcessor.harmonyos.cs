#nullable enable
using System.IO;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Essentials
{
	/// <summary>
	/// ImageProcessor.shared ProcessImageAsync is compiled only for IOS/ANDROID/WINDOWS;
	/// HarmonyOS returns null there and MediaPicker rejects non-default processing options.
	/// These guards prevent a direct internal call from silently dropping EXIF rotation or metadata.
	/// </summary>
	internal static partial class ImageProcessor
	{
		/// <inheritdoc/>
		public static partial Task<Stream> RotateImageAsync(Stream inputStream, string? originalFileName) =>
			Task.FromException<Stream>(new FeatureNotSupportedException("The HarmonyOS MAUI image-processing pipeline is disabled in ImageProcessor.shared; direct EXIF rotation is unavailable through this internal API."));

		/// <inheritdoc/>
		public static partial Task<byte[]?> ExtractMetadataAsync(Stream inputStream, string? originalFileName) =>
			Task.FromException<byte[]?>(new FeatureNotSupportedException("The HarmonyOS MAUI image-processing pipeline is disabled in ImageProcessor.shared; no EXIF byte[] extraction contract is available."));

		/// <inheritdoc/>
		public static partial Task<Stream> ApplyMetadataAsync(Stream processedStream, byte[] metadata, string? originalFileName) =>
			Task.FromException<Stream>(new FeatureNotSupportedException("The HarmonyOS MAUI image-processing pipeline is disabled in ImageProcessor.shared; applying an opaque EXIF byte[] is unavailable."));
	}
}

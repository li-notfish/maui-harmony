#nullable enable
using System.IO;

namespace Microsoft.Maui
{
	/// <inheritdoc/>
	public partial class EmbeddedFontLoader
	{
		/// <inheritdoc/>
		public string? LoadFont(EmbeddedFont font) =>
			new FileSystemEmbeddedFontLoader(Path.GetTempPath(), _serviceProvider).LoadFont(font);
	}
}

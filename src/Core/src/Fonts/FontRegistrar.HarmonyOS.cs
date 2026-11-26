#nullable enable

namespace Microsoft.Maui
{
	/// <inheritdoc/>
	public partial class FontRegistrar : IFontRegistrar
	{
		// ArkUI resolves application/system fonts by family name. Prefer the explicit
		// alias and otherwise retain the registered font name.
		static string? LoadNativeAppFont(string font, string filename, string? alias) =>
			!string.IsNullOrWhiteSpace(alias) ? alias : font;
	}
}

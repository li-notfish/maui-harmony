#nullable enable
using System;
using System.Collections.Concurrent;

namespace Microsoft.Maui
{
	/// <summary>Resolves MAUI font families for ArkUI text nodes.</summary>
	public class FontManager : IFontManager
	{
		readonly ConcurrentDictionary<string, string?> _fontFamilies = new(StringComparer.Ordinal);
		readonly IFontRegistrar _fontRegistrar;

		/// <inheritdoc/>
		public double DefaultFontSize => 16;

		/// <summary>Creates a HarmonyOS font manager.</summary>
		/// <param name="fontRegistrar">The registered font lookup service.</param>
		/// <param name="serviceProvider">The application service provider.</param>
		public FontManager(IFontRegistrar fontRegistrar, IServiceProvider? serviceProvider = null)
		{
			_fontRegistrar = fontRegistrar ?? throw new ArgumentNullException(nameof(fontRegistrar));
		}

		/// <summary>Resolves the native family for a MAUI font.</summary>
		public string GetFontFamily(string? fontFamily)
		{
			if (string.IsNullOrWhiteSpace(fontFamily))
				return string.Empty;

			return _fontFamilies.GetOrAdd(fontFamily, family =>
				_fontRegistrar.GetFont(family) ?? CleanseFontName(family)) ?? string.Empty;
		}

		static string CleanseFontName(string fontFamily)
		{
			var extensionIndex = fontFamily.LastIndexOf('.');
			var separatorIndex = fontFamily.LastIndexOfAny(new[] { '/', '\\' });
			return extensionIndex > separatorIndex
				? fontFamily.Substring(0, extensionIndex)
				: fontFamily;
		}
	}
}

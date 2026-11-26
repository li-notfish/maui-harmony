namespace Microsoft.Maui
{
	/// <inheritdoc/>
	public partial interface IFontManager
	{
		/// <summary>Resolves a MAUI font family to the name accepted by ArkUI.</summary>
		string GetFontFamily(string? fontFamily);
	}
}

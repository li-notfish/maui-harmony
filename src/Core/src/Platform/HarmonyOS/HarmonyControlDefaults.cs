namespace Microsoft.Maui.Platform;

public static class HarmonyControlDefaults
{
	public static Graphics.Color ButtonBackground { get; set; } = new(0x0A, 0x59, 0xF7);
	public static Graphics.Color ButtonTextColor { get; set; } = Graphics.Colors.White;
	public static float ButtonCornerRadius { get; set; } = 20f;
	public static Thickness ButtonPadding { get; set; } = new(24, 8);
	public static double ButtonFontSize { get; set; } = 16.0;
	public static double TextFontSizeDefault { get; set; } = 16.0;
	public static double DetailTextFontSizeDefault { get; set; } = 12.0;
	public static double StatusTextFontSizeDefault { get; set; } = 14.0;
}

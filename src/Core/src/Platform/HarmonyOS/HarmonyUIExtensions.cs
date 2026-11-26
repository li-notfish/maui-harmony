using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform;

public static class HarmonyUIExtensions
{
	public static uint ToUint(this Color color) =>
		(uint)((byte)(color.Alpha * 255) << 24 | (byte)(color.Red * 255) << 16 |
			(byte)(color.Green * 255) << 8 | (byte)(color.Blue * 255));

	public static void SetFontColor(this HarmonyOS.ArkUI.Text text, Color color)
	{
		var (red, green, blue, alpha) = ToArgb(color);
		text.SetFontColor(red, green, blue, alpha);
	}

	static (byte Red, byte Green, byte Blue, byte Alpha) ToArgb(Color color) =>
		((byte)(color.Red * 255), (byte)(color.Green * 255), (byte)(color.Blue * 255), (byte)(color.Alpha * 255));
}

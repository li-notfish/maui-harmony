namespace Microsoft.Maui.Platform;

public readonly record struct ButtonContentLayout(ButtonContentLayout.ImagePosition Position, double Spacing)
{
	public enum ImagePosition
	{
		Left,
		Top,
		Right,
		Bottom
	}
}

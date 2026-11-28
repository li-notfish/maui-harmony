using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers;

public abstract partial class ViewHandler<TVirtualView, TPlatformView>
{
	public override Size GetDesiredSize(double widthConstraint, double heightConstraint) =>
		PlatformView?.GetDesiredSize(VirtualView, widthConstraint, heightConstraint) ?? Size.Zero;

	public override void PlatformArrange(Rect frame) => PlatformView?.Arrange(frame);

	// ArkUI nodes are directly parented; unlike Android there is no wrapper container.
	protected override void SetupContainer() { }

	protected override void RemoveContainer() { }
}

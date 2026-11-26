using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Platform;

public abstract class HarmonyViewHandler<TVirtualView, TPlatformView> : ViewHandler<TVirtualView, TPlatformView>
	where TVirtualView : class, IView
	where TPlatformView : ArkUINodeBase
{
	protected HarmonyViewHandler(IPropertyMapper mapper, CommandMapper? commandMapper = null)
		: base(mapper, commandMapper)
	{
	}

	protected static void DisposeContent(IElementHandler? contentHandler, ArkUINodeBase container)
	{
		if (contentHandler is null)
			return;
		if (contentHandler.VirtualView is IElement element)
			element.Handler = null;
		if (contentHandler.PlatformView is ArkUINodeBase node)
		{
			container.RemoveChild(node);
			node.Dispose();
		}
	}
}

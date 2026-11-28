#nullable disable
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.Controls;

public partial class WebView
{
	public static void MapCookies(IWebViewHandler handler, WebView webView) =>
		WebViewHandler.MapCookies(handler, webView);
}

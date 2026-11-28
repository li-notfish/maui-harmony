namespace Microsoft.Maui
{
	public interface IWebViewDelegate
	{
		void LoadHtml(string? html, string? baseUrl);
		void LoadUrl(string? url);
	}

#if HARMONYOS
	// Controls can use this internal capability without changing IWebViewDelegate or making
	// Microsoft.Maui.Core depend on the Controls UrlWebViewSource type.
	internal interface IHarmonyWebViewDelegate
	{
		void LoadUrl(string? url, System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, string>> headers);
	}
#endif
}
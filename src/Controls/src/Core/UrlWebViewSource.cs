#nullable disable
using System.ComponentModel;
#if HARMONYOS
using System.Collections.Generic;
#endif

namespace Microsoft.Maui.Controls
{
	/// <summary>
	/// A <see cref="WebViewSource"/> that loads content from a URL.
	/// </summary>
	public class UrlWebViewSource : WebViewSource
	{
		/// <summary>Bindable property for <see cref="Url"/>.</summary>
		public static readonly BindableProperty UrlProperty = BindableProperty.Create(nameof(Url), typeof(string), typeof(UrlWebViewSource), default(string),
			propertyChanged: (bindable, oldvalue, newvalue) => ((UrlWebViewSource)bindable).OnSourceChanged());

		/// <summary>
		/// Gets or sets the URL to load in the <see cref="WebView"/>. This is a bindable property.
		/// </summary>
		public string Url
		{
			get { return (string)GetValue(UrlProperty); }
			set { SetValue(UrlProperty, value); }
		}

#if HARMONYOS
		/// <summary>Gets or sets the additional headers for the initial ArkWeb URL request.</summary>
		/// <remarks>Header propagation on redirects and subresource requests follows ArkWeb.</remarks>
		public IDictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
#endif

		/// <inheritdoc/>
		[EditorBrowsable(EditorBrowsableState.Never)]
		public override void Load(IWebViewDelegate renderer)
		{
#if HARMONYOS
			if (Headers is { Count: > 0 } && renderer is IHarmonyWebViewDelegate harmonyRenderer)
			{
				harmonyRenderer.LoadUrl(Url, Headers);
				return;
			}
#endif
			renderer.LoadUrl(Url);
		}
	}
}
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Bindings.Web;
using ArkWebViewHost = HarmonyOS.Bindings.Web.ArkWebViewHost;

namespace Microsoft.Maui.Handlers;

public partial class WebViewHandler : ViewHandler<IWebView, ArkWebViewHost>, IWebViewDelegate, IHarmonyWebViewDelegate
{
	readonly string _webTag = $"maui-web-{Guid.NewGuid():N}";
	ArkWebViewSurface? _surface;
	IWebViewSource? _pendingSource;
	string? _pendingUrl;
	KeyValuePair<string, string>[]? _pendingHeaders;
	string? _pendingHtml;
	string? _pendingBaseUrl;
	string? _userAgent;
	WebNavigationEvent _eventState;
	ArkWebErrorReceivedEventArgs? _navigationError;
	ArkWebErrorReceivedEventArgs? _lastError;
	bool _navigationCompleted;
	bool _navigationPageEnded;
	bool _disposed;

	internal ArkWebViewSurface? Surface => _surface;
	internal ArkWebErrorReceivedEventArgs? LastError => _lastError;

	protected override ArkWebViewHost CreatePlatformView() => new();

	protected override void ConnectHandler(ArkWebViewHost platformView)
	{
		_disposed = false;
		base.ConnectHandler(platformView);
		platformView.SizeChange += OnSizeChange;
		ArkWeb.SurfaceRegistered += OnSurfaceRegistered;
		ArkWeb.PlatformNodeBound += OnPlatformNodeBound;
		EnsureSurface();
	}

	protected override void DisconnectHandler(ArkWebViewHost platformView)
	{
		_disposed = true;
		platformView.SizeChange -= OnSizeChange;
		ArkWeb.SurfaceRegistered -= OnSurfaceRegistered;
		ArkWeb.PlatformNodeBound -= OnPlatformNodeBound;
		var surface = _surface;
		_surface = null;
		_pendingSource = null;
		_pendingUrl = null;
		_pendingHeaders = null;
		_pendingHtml = null;
		_pendingBaseUrl = null;
		ResetNavigationState();
		_lastError = null;
		if (surface is not null)
		{
			UnhookSurface(surface);
			surface.DetachPlatformNode();
		}
		try
		{
			if (surface is not null)
				ArkWeb.ReleaseSurface(surface);
		}
		finally
		{
			base.DisconnectHandler(platformView);
		}
	}

	void EnsureSurface()
	{
		if (_disposed || _surface is not null)
			return;
		var surface = ArkWeb.GetOrCreateSurface(_webTag);
		if (surface is not null)
			AttachSurface(surface);
	}

	void OnSurfaceRegistered(string webTag)
	{
		if (!_disposed && string.Equals(webTag, _webTag, StringComparison.Ordinal))
			EnsureSurface();
	}

	void OnPlatformNodeBound(string webTag)
	{
		if (_disposed || !string.Equals(webTag, _webTag, StringComparison.Ordinal) || _surface is null)
			return;
		_surface.TryAttachPlatformNode(PlatformView.Handle);
	}

	void AttachSurface(ArkWebViewSurface surface)
	{
		if (_disposed || _surface is not null)
			return;
		_surface = surface;
		surface.PageStarted += OnPageStarted;
		surface.ErrorReceived += OnErrorReceived;
		surface.PageEnded += OnPageEnded;
		surface.NavigationStarting += OnNavigationStarting;
		surface.TryAttachPlatformNode(PlatformView.Handle);
		surface.SetCustomUserAgent(_userAgent);
		if (_pendingSource is not null)
		{
			var source = _pendingSource;
			_pendingSource = null;
			_pendingHeaders = null;
			source.Load(this);
		}
		else if (_pendingHtml is not null)
		{
			surface.LoadDataAsync(_pendingHtml, _pendingBaseUrl ?? "about:blank");
		}
		else if (!string.IsNullOrEmpty(_pendingUrl))
		{
			var pendingHeaders = _pendingHeaders;
			_pendingHeaders = null;
			if (pendingHeaders is null)
				LoadUrl(_pendingUrl);
			else
				((IHarmonyWebViewDelegate)this).LoadUrl(_pendingUrl, pendingHeaders);
		}
	}

	void UnhookSurface(ArkWebViewSurface surface)
	{
		surface.PageStarted -= OnPageStarted;
		surface.ErrorReceived -= OnErrorReceived;
		surface.PageEnded -= OnPageEnded;
		surface.NavigationStarting -= OnNavigationStarting;
	}

	void OnSizeChange(ArkUINodeEvent eventArgs)
	{
		if (!_disposed && eventArgs.SizeChangeWidth > 0 && eventArgs.SizeChangeHeight > 0)
			_surface?.SetPlatformNodeSize(eventArgs.SizeChangeWidth, eventArgs.SizeChangeHeight);
	}

	public static void MapSource(IWebViewHandler handler, IWebView webView)
	{
		if (handler is WebViewHandler harmonyHandler && !harmonyHandler._disposed)
		{
			harmonyHandler._pendingUrl = null;
			harmonyHandler._pendingHeaders = null;
			harmonyHandler._pendingHtml = null;
			harmonyHandler._pendingBaseUrl = null;
			harmonyHandler.ResetNavigationState();
			if (harmonyHandler._surface is null)
				harmonyHandler._pendingSource = webView.Source;
			else
				webView.Source?.Load(harmonyHandler);
		}
	}

	public static void MapUserAgent(IWebViewHandler handler, IWebView webView)
	{
		if (handler is WebViewHandler harmonyHandler && !harmonyHandler._disposed)
		{
			harmonyHandler._userAgent = webView.UserAgent;
			harmonyHandler._surface?.SetCustomUserAgent(webView.UserAgent);
		}
	}

	public static void MapCookies(IWebViewHandler handler, IWebView webView)
	{
		if (handler is not WebViewHandler harmonyHandler || harmonyHandler._disposed || harmonyHandler._surface is null || webView.Cookies is null)
			return;
		foreach (Cookie cookie in webView.Cookies.GetAllCookies())
		{
			if (string.IsNullOrEmpty(cookie.Domain))
				continue;
			var scheme = cookie.Secure ? Uri.UriSchemeHttps : Uri.UriSchemeHttp;
			var origin = $"{scheme}://{cookie.Domain.TrimStart('.')}";
			harmonyHandler._surface.SetCookies(origin, cookie.ToString());
		}
	}

	public static void MapGoBack(IWebViewHandler handler, IWebView webView, object? arg)
	{
		if (handler is WebViewHandler harmonyHandler && !harmonyHandler._disposed && harmonyHandler._surface is not null)
		{
			harmonyHandler.ResetNavigationState();
			harmonyHandler._eventState = WebNavigationEvent.Back;
			harmonyHandler._surface.GoBack();
		}
	}

	public static void MapGoForward(IWebViewHandler handler, IWebView webView, object? arg)
	{
		if (handler is WebViewHandler harmonyHandler && !harmonyHandler._disposed && harmonyHandler._surface is not null)
		{
			harmonyHandler.ResetNavigationState();
			harmonyHandler._eventState = WebNavigationEvent.Forward;
			harmonyHandler._surface.GoForward();
		}
	}

	public static void MapReload(IWebViewHandler handler, IWebView webView, object? arg)
	{
		if (handler is WebViewHandler harmonyHandler && !harmonyHandler._disposed && harmonyHandler._surface is not null)
		{
			harmonyHandler.ResetNavigationState();
			harmonyHandler._eventState = WebNavigationEvent.Refresh;
			harmonyHandler._surface.Reload();
		}
	}

	public static void MapEval(IWebViewHandler handler, IWebView webView, object? arg)
	{
		if (handler is WebViewHandler harmonyHandler && arg is string script)
			_ = harmonyHandler.EvaluateAsync(script, null);
	}

	public static void MapEvaluateJavaScriptAsync(IWebViewHandler handler, IWebView webView, object? arg)
	{
		if (handler is WebViewHandler harmonyHandler && arg is EvaluateJavaScriptAsyncRequest request)
			_ = harmonyHandler.EvaluateAsync(request.Script, request);
		else if (arg is EvaluateJavaScriptAsyncRequest unmatchedRequest)
			unmatchedRequest.TrySetResult(string.Empty);
	}

	async Task EvaluateAsync(string script, EvaluateJavaScriptAsyncRequest? request)
	{
		if (_disposed || _surface is null)
		{
			request?.TrySetResult(string.Empty);
			return;
		}
		try
		{
			var result = await _surface.RunScriptAsync(script).ConfigureAwait(false);
			request?.TrySetResult(result);
		}
		catch (Exception exception)
		{
			if (request is null)
				return; // Eval has no result channel; observing the task avoids an unobserved fault.
			request.TrySetException(exception);
		}
	}

	public void LoadHtml(string? html, string? baseUrl)
	{
		if (_disposed || html is null)
			return;
		ResetNavigationState();
		_pendingSource = null;
		_pendingUrl = null;
		_pendingHeaders = null;
		_eventState = WebNavigationEvent.NewPage;
		_pendingHtml = html;
		_pendingBaseUrl = baseUrl;
		_surface?.LoadDataAsync(html, baseUrl ?? "about:blank");
	}

	public void LoadUrl(string? url) => LoadUrlCore(url, null);

	void IHarmonyWebViewDelegate.LoadUrl(string? url, IEnumerable<KeyValuePair<string, string>> headers) =>
		LoadUrlCore(url, headers);

	void LoadUrlCore(string? url, IEnumerable<KeyValuePair<string, string>>? headers)
	{
		if (_disposed || string.IsNullOrEmpty(url))
			return;
		ResetNavigationState();
		_pendingSource = null;
		_pendingHtml = null;
		_pendingBaseUrl = null;
		_eventState = WebNavigationEvent.NewPage;
		_pendingUrl = url;
		_pendingHeaders = _surface is null && headers is not null
			? new List<KeyValuePair<string, string>>(headers).ToArray()
			: null;
		MapCookies(this, VirtualView);
		if (_surface is null)
			return;
		if (headers is null)
			_surface.LoadUrlAsync(url);
		else
			_surface.LoadUrlAsync(url, headers);
	}

	bool OnNavigationStarting(string url)
	{
		if (_disposed)
			return true;
		return VirtualView.Navigating(_eventState, url);
	}

	void OnPageStarted(string url)
	{
		if (_disposed)
			return;

		// Preserve an error that arrived before its first PageBegin. Once PageEnd was seen,
		// even a same-URL PageBegin represents a new navigation and must reset the state.
		if (_navigationPageEnded || _navigationError is null ||
			!string.Equals(_navigationError.Url, url, StringComparison.Ordinal))
		{
			ResetNavigationState();
		}
		VirtualView.CanGoBack = _surface?.CanGoBack ?? false;
		VirtualView.CanGoForward = _surface?.CanGoForward ?? false;
	}

	void OnErrorReceived(object? sender, ArkWebErrorReceivedEventArgs args)
	{
		if (_disposed)
			return;

		_lastError = args;
		if (!args.IsMainFrame)
			return; // Subresource failures are observable but do not complete the navigation.

		var alreadyReported = _navigationCompleted && _navigationError is not null;
		_navigationError = args;
		if (alreadyReported)
			return;

		// Set terminal state before invoking user code: even a throwing Navigated subscriber
		// must not allow a later PageEnd to report the same navigation as successful.
		_navigationCompleted = true;
		_navigationPageEnded = false;
		VirtualView.CanGoBack = _surface?.CanGoBack ?? false;
		VirtualView.CanGoForward = _surface?.CanGoForward ?? false;
		VirtualView.Navigated(_eventState, args.Url, WebNavigationResult.Failure);
		_eventState = WebNavigationEvent.NewPage;
	}

	void OnPageEnded(string url)
	{
		if (_disposed || _surface is null)
			return;
		VirtualView.CanGoBack = _surface.CanGoBack;
		VirtualView.CanGoForward = _surface.CanGoForward;
		if (_navigationError is not null || _navigationCompleted)
		{
			// ArkWeb can raise PageEnd for its error page. Failure was already reported by
			// OnErrorReceived; never overwrite it with a synthetic success notification.
			_navigationPageEnded = true;
			_eventState = WebNavigationEvent.NewPage;
			return;
		}

		_navigationCompleted = true;
		_navigationPageEnded = true;
		VirtualView.Navigated(_eventState, url, WebNavigationResult.Success);
		_eventState = WebNavigationEvent.NewPage;
	}

	void ResetNavigationState()
	{
		_navigationError = null;
		_navigationCompleted = false;
		_navigationPageEnded = false;
	}
}

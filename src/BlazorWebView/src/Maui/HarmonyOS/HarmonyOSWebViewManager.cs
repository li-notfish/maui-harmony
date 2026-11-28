using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Web;
using HarmonyOS.Interop;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Maui.Dispatching;

namespace Microsoft.AspNetCore.Components.WebView.Maui
{
	/// <summary>
	/// Connects the Blazor <see cref="WebViewManager"/> to an ArkWeb surface.
	/// </summary>
	internal sealed class HarmonyOSWebViewManager : WebViewManager
	{
		internal static readonly Uri AppOriginUri = new($"https://{BlazorWebView.AppHostAddress}/");
		internal static string AppOrigin => AppOriginUri.AbsoluteUri;

		const string BlazorInitScript = @"
window.__receiveMessageCallbacks = window.__receiveMessageCallbacks || [];
window.__dispatchMessageCallback = function(message) {
	window.__receiveMessageCallbacks.forEach(function(callback) { callback(message); });
};
window.external = {
	sendMessage: function(message) { window.harmony.postMessage(message); },
	receiveMessage: function(callback) { window.__receiveMessageCallbacks.push(callback); }
};
Blazor.start();";

		readonly ArkWebViewSurface _surface;
		readonly IDispatcher _mauiDispatcher;
		readonly string _contentRootRelativeToAppRoot;
		int _disposed;

		public HarmonyOSWebViewManager(
			ArkWebViewSurface surface,
			IServiceProvider services,
			Dispatcher dispatcher,
			IFileProvider fileProvider,
			JSComponentConfigurationStore jsComponents,
			string contentRootRelativeToAppRoot,
			string hostPageRelativePath)
			: base(services, dispatcher, AppOriginUri, fileProvider, jsComponents, hostPageRelativePath)
		{
			_surface = surface ?? throw new ArgumentNullException(nameof(surface));
			_mauiDispatcher = services.GetRequiredService<IDispatcher>();
			_contentRootRelativeToAppRoot = contentRootRelativeToAppRoot;

			if (services.GetService<MauiBlazorMarkerService>() is null)
			{
				throw new InvalidOperationException(
					"Unable to find the required services. Please add all the required services by calling " +
					$"'{nameof(IServiceCollection)}.{nameof(BlazorWebViewServiceCollectionExtensions.AddMauiBlazorWebView)}' in the application startup code.");
			}

			_surface.RegisterMessageHandler(OnMessageReceived);
			_surface.SetRequestInterceptor(new RequestInterceptor(
				AppOriginUri.Scheme,
				HandleRequest,
				AppOrigin));
		}

		internal bool IsDisposed => Volatile.Read(ref _disposed) != 0;

		/// <inheritdoc />
		protected override void NavigateCore(Uri absoluteUri)
		{
			if (IsDisposed)
				return;

			if (!IsAppOrigin(absoluteUri))
				throw new InvalidOperationException("The Blazor start path must belong to the application origin.");

			Observe(_surface.LoadUrlAsync(absoluteUri.AbsoluteUri), "initial navigation");
		}

		internal async Task OnPageEndedAsync(string url)
		{
			if (IsDisposed || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || !IsAppOrigin(uri))
				return;

			try
			{
				await _surface.RunScriptAsync(BlazorInitScript).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				HiLog.Error("HarmonyWeb", $"Blazor startup script failed: {exception}");
			}
		}

		/// <inheritdoc />
		protected override void SendMessage(string message)
		{
			if (!IsDisposed)
				Observe(SendToPageAsync(message), "IPC send");
		}

		async Task SendToPageAsync(string json)
		{
			if (!IsDisposed)
				await _surface.RunScriptAsync($"__dispatchMessageCallback({json});").ConfigureAwait(false);
		}

		internal static bool IsAppOrigin(Uri uri)
			=> string.Equals(uri.Scheme, AppOriginUri.Scheme, StringComparison.OrdinalIgnoreCase)
				&& string.Equals(uri.Host, AppOriginUri.Host, StringComparison.OrdinalIgnoreCase)
				&& uri.Port == AppOriginUri.Port;

		void OnMessageReceived(string message)
		{
			if (IsDisposed)
				return;
			try
			{
				MessageReceived(AppOriginUri, message);
			}
			catch (Exception exception)
			{
				HiLog.Error("HarmonyWeb", $"Blazor IPC dispatch failed: {exception}");
			}
		}

		ArkWebResponse? HandleRequest(ArkWebRequest request)
		{
			if (IsDisposed || !Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) || !IsAppOrigin(uri))
				return null;

			// ArkWeb invokes request callbacks on a worker thread, while ResourceManager
			// NAPI calls must run on the UI thread. The surface invokes this delegate
			// outside its lifecycle lock, so waiting here cannot deadlock Disconnect.
			if (!_mauiDispatcher.IsDispatchRequired)
				return CreateResponseSafely(request);

			ArkWebResponse? response = null;
			using var completed = new ManualResetEventSlim(false);
			if (!_mauiDispatcher.Dispatch(() =>
			{
				try
				{
					response = CreateResponseSafely(request);
				}
				finally
				{
					completed.Set();
				}
			}))
				return null;

			completed.Wait();
			return response;
		}

		ArkWebResponse? CreateResponseSafely(ArkWebRequest request)
		{
			try
			{
				return CreateResponse(request);
			}
			catch (Exception exception)
			{
				HiLog.Error("HarmonyWeb", $"Blazor asset response failed: {exception}");
				return null;
			}
		}

		ArkWebResponse? CreateResponse(ArkWebRequest request)
		{
			if (IsDisposed || !Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) || !IsAppOrigin(uri))
				return null;

			var allowFallbackOnHostPage = !Path.HasExtension(uri.AbsolutePath);
			var contentUri = QueryStringHelper.RemovePossibleQueryString(request.Url);
			if (!TryGetResponseContentInternal(contentUri, allowFallbackOnHostPage, out var statusCode, out _, out var content, out var headers))
				return null;

			if (!headers.TryGetValue("Content-Type", out var contentType))
				contentType = "application/octet-stream";

			return new ArkWebResponse(statusCode, contentType, ReadOnlyMemory<byte>.Empty)
			{
				ContentStream = content,
				Headers = headers,
			};
		}

		internal bool TryGetResponseContentInternal(
			string uri,
			bool allowFallbackOnHostPage,
			out int statusCode,
			out string statusMessage,
			out Stream content,
			out IDictionary<string, string> headers)
		{
			var result = TryGetResponseContent(uri, allowFallbackOnHostPage, out statusCode, out statusMessage, out content, out headers);
			result |= StaticContentHotReloadManager.TryReplaceResponseContent(
				_contentRootRelativeToAppRoot,
				uri,
				ref statusCode,
				ref content,
				headers);
			return result;
		}

		internal void Dispose()
		{
			if (Interlocked.Exchange(ref _disposed, 1) != 0)
				return;
			_surface.RegisterMessageHandler(null);
			_surface.SetRequestInterceptor(null);
		}

		static async void Observe(Task task, string operation)
		{
			try
			{
				await task.ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				HiLog.Error("HarmonyWeb", $"Blazor {operation} failed: {exception}");
			}
		}
	}
}

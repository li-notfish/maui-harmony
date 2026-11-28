using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Bindings.Web;
using HarmonyOS.Interop;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Handlers;
using ArkWebViewHost = HarmonyOS.Bindings.Web.ArkWebViewHost;

namespace Microsoft.AspNetCore.Components.WebView.Maui
{
	/// <summary>
	/// The HarmonyOS <see cref="ViewHandler"/> for <see cref="BlazorWebView"/>.
	/// </summary>
	public partial class BlazorWebViewHandler : ViewHandler<IBlazorWebView, ArkWebViewHost>
	{
		static readonly object SchemeSync = new();
		static bool _schemeCustomized;

		readonly string _webTag = $"maui-blazor-{Guid.NewGuid():N}";
		ArkWebViewSurface? _surface;
		HarmonyOSWebViewManager? _webviewManager;
		bool _surfaceInitialized;
		bool _disposed;

		float _lastWidth;
		float _lastHeight;

		internal HarmonyOSWebViewManager? WebviewManager => _webviewManager;

		private bool RequiredStartupPropertiesSet => HostPage is not null && Services is not null;

		protected override ArkWebViewHost CreatePlatformView() => new();

		protected override void ConnectHandler(ArkWebViewHost platformView)
		{
			_disposed = false;
			base.ConnectHandler(platformView);

			EnsureSchemeCustomized();
			VirtualView.BlazorWebViewInitializing(new BlazorWebViewInitializingEventArgs());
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
			DisconnectRootComponents();

			var manager = _webviewManager;
			_webviewManager = null;
			if (manager is not null)
			{
				try
				{
					manager.Dispose();
				}
				catch (Exception exception)
				{
					HiLog.Error("HarmonyWeb", $"Blazor manager detachment failed: {exception}");
				}
				ObserveDisposal(manager);
			}

			var surface = _surface;
			_surface = null;
			_surfaceInitialized = false;
			try
			{
				if (surface is not null)
				{
					UnhookSurface(surface);
					surface.DetachPlatformNode();
					ArkWeb.ReleaseSurface(surface);
				}
			}
			finally
			{
				base.DisconnectHandler(platformView);
			}
		}

		static void EnsureSchemeCustomized()
		{
			lock (SchemeSync)
			{
				if (_schemeCustomized)
					return;

				// ArkWeb requires scheme customization before its first Web controller exists.
				ArkWeb.CustomizeSchemes(HarmonyOSWebViewManager.AppOriginUri.Scheme);
				_schemeCustomized = true;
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
			if (!string.Equals(webTag, _webTag, StringComparison.Ordinal))
				return;
			if (_disposed)
			{
				var lateSurface = ArkWeb.GetSurface(webTag);
				if (lateSurface is not null)
					ArkWeb.ReleaseSurface(lateSurface);
				return;
			}
			EnsureSurface();
		}

		void OnPlatformNodeBound(string webTag)
		{
			if (_disposed || !string.Equals(webTag, _webTag, StringComparison.Ordinal) || _surface is null)
				return;
			AttachPlatformNode();
		}

		void AttachSurface(ArkWebViewSurface surface)
		{
			if (_disposed)
			{
				ArkWeb.ReleaseSurface(surface);
				return;
			}
			if (_surface is not null)
			{
				if (!ReferenceEquals(_surface, surface))
					ArkWeb.ReleaseSurface(surface);
				return;
			}

			_surface = surface;
			surface.PageEnded += OnPageEnded;
			surface.NavigationStarting += OnNavigationStarting;
			AttachPlatformNode();
			_ = InitializeSurfaceAsync(surface);
		}

		async Task InitializeSurfaceAsync(ArkWebViewSurface surface)
		{
			try
			{
				await surface.InitializeAsync().ConfigureAwait(true);
				if (_disposed || !ReferenceEquals(_surface, surface))
					return;

				_surfaceInitialized = true;
				StartWebViewCoreIfPossible();
			}
			catch (Exception exception)
			{
				HiLog.Error("HarmonyWeb", $"Blazor surface initialization failed: {exception}");
			}
		}

		void AttachPlatformNode()
		{
			if (_disposed || _surface is null)
				return;
			if (_surface.TryAttachPlatformNode(PlatformView.Handle) && _lastWidth > 0 && _lastHeight > 0)
				_surface.SetPlatformNodeSize(_lastWidth, _lastHeight);
		}

		void OnSizeChange(ArkUINodeEvent eventArgs)
		{
			if (!_disposed && eventArgs.SizeChangeWidth > 0 && eventArgs.SizeChangeHeight > 0)
			{
				_lastWidth = eventArgs.SizeChangeWidth;
				_lastHeight = eventArgs.SizeChangeHeight;
				_surface?.SetPlatformNodeSize(_lastWidth, _lastHeight);
			}
		}

		void UnhookSurface(ArkWebViewSurface surface)
		{
			surface.PageEnded -= OnPageEnded;
			surface.NavigationStarting -= OnNavigationStarting;
			surface.RegisterMessageHandler(null);
		}

		void OnPageEnded(string url)
		{
			if (!_disposed && _webviewManager is not null)
				_ = _webviewManager.OnPageEndedAsync(url);
		}

		bool OnNavigationStarting(string url)
		{
			if (_disposed || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
				return false;

			var args = UrlLoadingEventArgs.CreateWithDefaultLoadingStrategy(uri, HarmonyOSWebViewManager.AppOriginUri);
			UrlLoading(args);
			switch (args.UrlLoadingStrategy)
			{
				case UrlLoadingStrategy.CancelLoad:
					return true;
				case UrlLoadingStrategy.OpenExternally:
					ObserveExternalNavigation(uri);
					return true;
				default:
					return false;
			}
		}

		void StartWebViewCoreIfPossible()
		{
			if (_disposed || !RequiredStartupPropertiesSet || _webviewManager is not null || !_surfaceInitialized)
				return;
			if (PlatformView is null || _surface is null)
				throw new InvalidOperationException($"Can't start {nameof(BlazorWebView)} without an ArkWeb surface.");

			var contentRootDir = Path.GetDirectoryName(HostPage!) ?? string.Empty;
			var hostPageRelativePath = Path.GetRelativePath(contentRootDir, HostPage!);
			var fileProvider = VirtualView.CreateFileProvider(contentRootDir);

			_webviewManager = new HarmonyOSWebViewManager(
				_surface,
				Services!,
				new MauiDispatcher(Services!.GetRequiredService<IDispatcher>()),
				fileProvider,
				VirtualView.JSComponents,
				contentRootDir,
				hostPageRelativePath);

			StaticContentHotReloadManager.AttachToWebViewManagerIfEnabled(_webviewManager);
			_ = InitializeManagerAsync(_webviewManager);
		}

		async Task InitializeManagerAsync(HarmonyOSWebViewManager manager)
		{
			try
			{
				var dispatcher = Services!.GetRequiredService<IDispatcher>();
				if (dispatcher.IsDispatchRequired)
					await dispatcher.DispatchAsync(() => InitializeManagerOnUiAsync(manager)).ConfigureAwait(false);
				else
					await InitializeManagerOnUiAsync(manager).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				HiLog.Error("HarmonyWeb", $"Blazor manager initialization failed: {exception}");
			}
		}

		async Task InitializeManagerOnUiAsync(HarmonyOSWebViewManager manager)
		{
			if (!IsCurrentManager(manager))
				return;

			if (RootComponents is not null)
			{
				foreach (var rootComponent in RootComponents.ToArray())
				{
					if (!IsCurrentManager(manager))
						return;
					await rootComponent.AddToWebViewManagerAsync(manager);
				}
			}

			if (!IsCurrentManager(manager))
				return;
			VirtualView.BlazorWebViewInitialized(
				new global::Microsoft.AspNetCore.Components.WebView.BlazorWebViewInitializedEventArgs
				{
					WebView = PlatformView,
				});
			manager.Navigate(VirtualView.StartPath);
		}

		bool IsCurrentManager(HarmonyOSWebViewManager manager)
			=> !_disposed && !manager.IsDisposed && ReferenceEquals(_webviewManager, manager);

		internal IFileProvider CreateFileProvider(string contentRootDir)
			=> new HarmonyOSMauiAssetFileProvider(contentRootDir);

		/// <summary>
		/// Calls the specified action on the Blazor dispatcher with the scoped component services.
		/// </summary>
		public virtual async Task<bool> TryDispatchAsync(Action<IServiceProvider> workItem)
		{
			ArgumentNullException.ThrowIfNull(workItem);
			var manager = _webviewManager;
			if (manager is null || manager.IsDisposed)
				return false;
			return await manager.TryDispatchAsync(workItem).ConfigureAwait(false);
		}

		static async void ObserveDisposal(HarmonyOSWebViewManager manager)
		{
			try
			{
				await manager.DisposeAsync().ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				HiLog.Error("HarmonyWeb", $"Blazor manager disposal failed: {exception}");
			}
		}

		static async void ObserveExternalNavigation(Uri uri)
		{
			try
			{
				await Browser.Default.OpenAsync(uri, BrowserLaunchMode.External).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				HiLog.Error("HarmonyWeb", $"External navigation failed: {exception}");
			}
		}
	}
}

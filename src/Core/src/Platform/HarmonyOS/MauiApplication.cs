using System;
using HarmonyOS.ArkUI;
using HarmonyOS.Bindings.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui
{
	/// <summary>
	/// Base class for the managed HarmonyOS application host. Native UIAbility and
	/// WindowStage callbacks enter this host through <see cref="MauiApplicationEntry"/>.
	/// </summary>
	public abstract class MauiApplication : IPlatformApplication
	{
		IMauiContext? _applicationContext;
		MauiApp? _mauiApp;
		IServiceProvider? _services;
		IApplication? _application;
		bool _isForeground;
		bool _isDestroyed;
		IWindow? _destroyedWindow;

		/// <summary>Initializes the platform application singleton.</summary>
		protected MauiApplication()
		{
			Current = this;
			IPlatformApplication.Current = this;
		}

		/// <summary>Gets the current HarmonyOS application host.</summary>
		public static MauiApplication Current { get; private set; } = null!;

		/// <inheritdoc/>
		public IServiceProvider Services => _services!;

		/// <inheritdoc/>
		public IApplication Application => _application!;

		internal IMauiContext? ApplicationContext => _applicationContext;

		internal Window? PlatformWindow { get; private set; }

		/// <summary>Creates the MAUI application using the standard builder pipeline.</summary>
		protected abstract MauiApp CreateMauiApp();

		/// <summary>Registers this host as the root-builder callback for the native ContentSlot.</summary>
		public void Run() => Host.RootBuilder = BuildUI;

		/// <summary>Builds and attaches the first MAUI window to a native NodeContent handle.</summary>
		/// <param name="contentHandle">The ArkUI NodeContent handle supplied by WindowStage.</param>
		public virtual void BuildUI(IntPtr contentHandle)
		{
			if (contentHandle == IntPtr.Zero)
				throw new ArgumentException("A valid NodeContent handle is required.", nameof(contentHandle));
			if (_isDestroyed)
				throw new InvalidOperationException("The HarmonyOS application has already been destroyed.");
			if (PlatformWindow is not null)
				throw new InvalidOperationException("The HarmonyOS root window has already been created.");

			EnsureInitialized();

			var platformWindow = new Window();
			platformWindow.SetWidthPercent(1);
			platformWindow.SetHeightPercent(1);
			PlatformWindow = platformWindow;

			var window = this.CreatePlatformWindow(Application, platformWindow);
			Host.AttachRoot(contentHandle, platformWindow);
			window.Created();
			OnForeground();
		}

		/// <summary>Forwards a native foreground notification to the current MAUI window.</summary>
		public virtual void OnForeground()
		{
			if (_isDestroyed || _isForeground || PlatformWindow is null)
				return;
			_isForeground = true;
			var window = this.GetWindow();
			window.Resumed();
			window.Activated();
		}

		/// <summary>Forwards a native background notification to the current MAUI window.</summary>
		public virtual void OnBackground()
		{
			if (_isDestroyed || !_isForeground || PlatformWindow is null)
				return;
			_isForeground = false;
			var window = this.GetWindow();
			window.Deactivated();
			window.Stopped();
		}

		/// <summary>Forwards a single native destroy notification to the current MAUI window.</summary>
		public virtual void OnDestroy()
		{
			if (_isDestroyed)
				return;

			// Destroying() disconnects the handler synchronously, so capture the
			// native root before notifying MAUI and never look it up afterwards.
			var platformWindow = PlatformWindow;
			PlatformWindow = null;
			_isDestroyed = true;
			try
			{
				if (platformWindow is not null && _application is not null)
				{
					foreach (var window in _application.Windows)
					{
						if (ReferenceEquals(window.Handler?.PlatformView, platformWindow))
						{
							OnWindowDestroying(window);
							break;
						}
					}
				}
			}
			finally
			{
				platformWindow?.Dispose();
			}
		}

		internal void OnWindowDestroying(IWindow window)
		{
			if (ReferenceEquals(_destroyedWindow, window))
				return;
			_destroyedWindow = window;
			window.Destroying();
		}

		/// <summary>Terminates the managed host and releases native dispatch resources.</summary>
		public void Terminate()
		{
			OnDestroy();
			Host.Shutdown();
		}

		void EnsureInitialized()
		{
			if (_applicationContext is not null)
				return;

			Dispatcher.Initialize();
			_mauiApp = CreateMauiApp() ?? throw new InvalidOperationException("CreateMauiApp returned null.");
			var rootContext = new MauiContext(_mauiApp.Services);
			_applicationContext = rootContext.MakeApplicationScope(this);
			_services = _applicationContext.Services;
			_application = _services.GetRequiredService<IApplication>();
			this.SetApplicationHandler(_application, _applicationContext);
		}
	}
}

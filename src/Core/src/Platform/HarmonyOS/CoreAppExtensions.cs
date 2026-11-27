using System;
using HarmonyOS.ArkUI;

namespace Microsoft.Maui.Platform
{
	internal static class CoreAppExtensions
	{
		public static IWindow GetWindow(this MauiApplication application)
		{
			foreach (var window in application.Application?.Windows ?? Array.Empty<IWindow>())
			{
				if (ReferenceEquals(window.Handler?.PlatformView, application.PlatformWindow))
					return window;
			}

			throw new InvalidOperationException("The HarmonyOS MAUI window has not been created.");
		}

		public static IWindow? GetWindow(this Stack platformWindow)
		{
			var application = IPlatformApplication.Current?.Application;
			if (application is null)
				return null;
			foreach (var window in application.Windows)
			{
				if (ReferenceEquals(window.Handler?.PlatformView, platformWindow))
					return window;
			}
			return null;
		}

		public static IWindow CreatePlatformWindow(this MauiApplication platformApplication, IApplication application, Window platformWindow)
		{
			if (application.Handler?.MauiContext is not { } applicationContext)
				throw new InvalidOperationException("The application handler must be connected before creating a window.");

			var mauiContext = applicationContext.MakeWindowScope(platformWindow, out _);
			var activationState = new ActivationState(mauiContext);
			var window = application.CreateWindow(activationState)
				?? throw new InvalidOperationException("IApplication.CreateWindow returned null.");
			platformWindow.SetWindowHandler(window, mauiContext);
			return window;
		}

		public static void RequestNewWindow(this MauiApplication platformApplication, IApplication application, OpenWindowRequest? request)
		{
			if (application.Windows.Count > 0)
				throw new NotSupportedException("HarmonyOS currently supports a single MAUI window per ability.");
			if (platformApplication.PlatformWindow is null)
				throw new InvalidOperationException("The WindowStage content root is not available.");
			platformApplication.CreatePlatformWindow(application, platformApplication.PlatformWindow).Created();
		}

		public static void ClosePlatformWindow(this MauiApplication platformApplication, IWindow window)
		{
			platformApplication.OnWindowDestroying(window);
			platformApplication.OnDestroy();
		}
	}
}

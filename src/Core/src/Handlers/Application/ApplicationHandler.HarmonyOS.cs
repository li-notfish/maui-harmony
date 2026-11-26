using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class ApplicationHandler : ElementHandler<IApplication, MauiApplication>
	{
		public static partial void MapTerminate(ApplicationHandler handler, IApplication application, object? args) =>
			handler.PlatformView.Terminate();

		public static partial void MapOpenWindow(ApplicationHandler handler, IApplication application, object? args) =>
			handler.PlatformView.RequestNewWindow(application, args as OpenWindowRequest);

		public static partial void MapCloseWindow(ApplicationHandler handler, IApplication application, object? args)
		{
			if (args is IWindow window)
				handler.PlatformView.ClosePlatformWindow(window);
		}

		public static partial void MapActivateWindow(ApplicationHandler handler, IApplication application, object? args)
		{
			if (args is IWindow window)
			{
				window.Resumed();
				window.Activated();
			}
		}
	}
}

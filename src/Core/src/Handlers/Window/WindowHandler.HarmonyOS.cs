using System;
using System.Threading.Tasks;
using HarmonyOS.ArkUI;
using HarmonyOS.Bindings.Hosting;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using Microsoft.Maui.Platform;
using Microsoft.Maui.Devices;
using SystemWindow = HarmonyOS.Bindings.Api.Window.Window;
using WindowObject = HarmonyOS.Bindings.Api.Window.WindowObject;

namespace Microsoft.Maui.Handlers
{
	public partial class WindowHandler : ElementHandler<IWindow, HarmonyOS.ArkUI.Window>
	{
		IElement? _contentElement;
		ArkUINodeBase? _content;
		IMenuBar? _menuBarElement;
		ArkUINodeBase? _menuBar;
		Column? _windowLayout;
		Stack? _contentHost;
		Task _systemWindowUpdate = Task.CompletedTask;
		int _systemWindowGeneration;

		protected override void ConnectHandler(HarmonyOS.ArkUI.Window platformView)
		{
			base.ConnectHandler(platformView);
			_systemWindowGeneration++;

			_windowLayout = new Column();
			_windowLayout.SetWidthPercent(1f);
			_windowLayout.SetHeightPercent(1f);
			_contentHost = new Stack();
			_contentHost.SetWidthPercent(1f);
			_contentHost.SetFlexGrow(1f);
			_windowLayout.AddChild(_contentHost);
			platformView.SetContent(_windowLayout);
		}

		public static void MapTitle(IWindowHandler handler, IWindow window)
		{
			if (handler is WindowHandler windowHandler)
				windowHandler.UpdateSystemWindow(systemWindow => systemWindow.SetWindowTitleAsync(window.Title ?? string.Empty));
		}

		public static void MapContent(IWindowHandler handler, IWindow window)
		{
			if (handler is not WindowHandler windowHandler || handler.MauiContext is not { } context)
				return;

			windowHandler.SetContent(window.Content, context);
			window.VisualDiagnosticsOverlay?.Initialize();
		}

		public static void MapMenuBar(IWindowHandler handler, IWindow window)
		{
			if (handler is WindowHandler windowHandler &&
				handler.MauiContext is { } context &&
				window is IMenuBarElement menuBarElement)
			{
				windowHandler.SetMenuBar(menuBarElement.MenuBar, context);
			}
		}

		public static void MapX(IWindowHandler handler, IWindow window)
		{
			if (handler is WindowHandler windowHandler)
				windowHandler.UpdateSystemWindow(async systemWindow =>
				{
					using var properties = systemWindow.GetWindowProperties();
					using var rect = properties.WindowRect;
					await systemWindow.MoveWindowToAsync(ToPhysicalPixels(window.X), rect.Top, moveConfiguration: null);
				});
		}

		public static void MapY(IWindowHandler handler, IWindow window)
		{
			if (handler is WindowHandler windowHandler)
				windowHandler.UpdateSystemWindow(async systemWindow =>
				{
					using var properties = systemWindow.GetWindowProperties();
					using var rect = properties.WindowRect;
					await systemWindow.MoveWindowToAsync(rect.Left, ToPhysicalPixels(window.Y), moveConfiguration: null);
				});
		}

		public static void MapWidth(IWindowHandler handler, IWindow window)
		{
			if (handler is WindowHandler windowHandler)
				windowHandler.UpdateSystemWindow(async systemWindow =>
				{
					using var properties = systemWindow.GetWindowProperties();
					using var rect = properties.WindowRect;
					await systemWindow.ResizeAsync(ToPhysicalPixels(window.Width), rect.Height);
				});
		}

		public static void MapHeight(IWindowHandler handler, IWindow window)
		{
			if (handler is WindowHandler windowHandler)
				windowHandler.UpdateSystemWindow(async systemWindow =>
				{
					using var properties = systemWindow.GetWindowProperties();
					using var rect = properties.WindowRect;
					await systemWindow.ResizeAsync(rect.Width, ToPhysicalPixels(window.Height));
				});
		}

		static double ToPhysicalPixels(double value)
		{
			var density = DeviceDisplay.Current.MainDisplayInfo.Density;
			return value * (density > 0 && !double.IsNaN(density) && !double.IsInfinity(density) ? density : 1d);
		}

		void UpdateSystemWindow(Func<WindowObject, Task> update)
		{
			_systemWindowUpdate = UpdateSystemWindowCore(_systemWindowUpdate, _systemWindowGeneration, update);
		}

		async Task UpdateSystemWindowCore(Task previous, int generation, Func<WindowObject, Task> update)
		{
			try
			{
				await previous;
				if (generation != _systemWindowGeneration)
					return;

				var context = AbilityResourceAccess.GetAbilityContext();
				if (context == IntPtr.Zero)
					throw new InvalidOperationException("The HarmonyOS host did not export globalThis.abilityContext.");

				using var systemWindow = await SystemWindow.GetLastWindowAsync(context);
				if (generation == _systemWindowGeneration)
					await update(systemWindow);
			}
			catch (Exception ex)
			{
				HiLog.Error("HarmonyHost", $"[Window] System window update failed: {ex}");
			}
		}

		public static void MapRequestDisplayDensity(IWindowHandler handler, IWindow window, object? args)
		{
			if (args is DisplayDensityRequest request)
				request.SetResult((float)DeviceDisplay.Current.MainDisplayInfo.Density);
		}

		void SetContent(IElement? content, IMauiContext context)
		{
			var platformContent = content?.ToPlatform(context);
			if (ReferenceEquals(_content, platformContent))
				return;

			DetachContent();
			_contentElement = content;
			_content = platformContent;
			if (_content is not null)
			{
				_content.SetWidthPercent(1f);
				_content.SetHeightPercent(1f);
				_contentHost!.AddChild(_content);
			}
		}

		void SetMenuBar(IMenuBar? menuBar, IMauiContext context)
		{
			var platformMenuBar = menuBar?.ToPlatform(context);
			if (ReferenceEquals(_menuBar, platformMenuBar))
				return;

			DetachMenuBar();
			_menuBarElement = menuBar;
			_menuBar = platformMenuBar;
			if (_menuBar is not null)
			{
				_menuBar.SetWidthPercent(1f);
				_windowLayout!.InsertChildAt(_menuBar, 0);
			}
		}

		void DetachContent()
		{
			if (_contentElement?.Handler?.PlatformView is not null &&
				ReferenceEquals(_contentElement.Handler.PlatformView, _content))
			{
				_contentElement.Handler = null;
			}

			if (_content is not null)
			{
				_contentHost?.RemoveChild(_content);
				_content.Dispose();
			}

			_contentElement = null;
			_content = null;
		}

		void DetachMenuBar()
		{
			if (_menuBarElement?.Handler?.PlatformView is not null &&
				ReferenceEquals(_menuBarElement.Handler.PlatformView, _menuBar))
			{
				_menuBarElement.Handler = null;
			}

			if (_menuBar is not null)
			{
				_windowLayout?.RemoveChild(_menuBar);
				_menuBar.Dispose();
			}

			_menuBarElement = null;
			_menuBar = null;
		}

		/// <inheritdoc/>
		protected override void DisconnectHandler(HarmonyOS.ArkUI.Window platformView)
		{
			_systemWindowGeneration++;
			DetachMenuBar();
			DetachContent();

			if (_contentHost is not null)
			{
				_windowLayout?.RemoveChild(_contentHost);
				_contentHost.Dispose();
			}

			if (_windowLayout is not null)
			{
				platformView.RemoveChild(_windowLayout);
				_windowLayout.Dispose();
			}

			_contentHost = null;
			_windowLayout = null;
			base.DisconnectHandler(platformView);
		}
	}
}

using System;
using HarmonyOS.ArkUI;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Platform;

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

		protected override void ConnectHandler(HarmonyOS.ArkUI.Window platformView)
		{
			base.ConnectHandler(platformView);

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
			// The UIAbility owns the system title bar on HarmonyOS.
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

		public static void MapX(IWindowHandler handler, IWindow view) { }
		public static void MapY(IWindowHandler handler, IWindow view) { }
		public static void MapWidth(IWindowHandler handler, IWindow view) { }
		public static void MapHeight(IWindowHandler handler, IWindow view) { }

		public static void MapRequestDisplayDensity(IWindowHandler handler, IWindow window, object? args)
		{
			if (args is DisplayDensityRequest request)
				request.SetResult(1);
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

using System;
using HarmonyOS.ArkUI;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class WindowHandler : ElementHandler<IWindow, Stack>
	{
		IElement? _contentElement;
		ArkUINodeBase? _content;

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
				_content.SetWidthPercent(1);
				_content.SetHeightPercent(1);
				PlatformView.AddChild(_content);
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
				PlatformView.RemoveChild(_content);
				_content.Dispose();
			}

			_contentElement = null;
			_content = null;
		}

		/// <inheritdoc/>
		protected override void DisconnectHandler(Stack platformView)
		{
			DetachContent();
			base.DisconnectHandler(platformView);
		}
	}
}

using System;
using System.Numerics;
using System.Threading.Tasks;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Graphics;
using ArkNode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Platform
{
	public static partial class ViewExtensions
	{
		public static Task UpdateBackgroundImageSourceAsync(this ArkNode platformView, IImageSource? imageSource, IImageSourceServiceProvider? provider) =>
			Task.CompletedTask;

		public static void UpdateClipsToBounds(this ArkNode platformView, IView view) { }
		public static void UpdateClip(this ArkNode platformView, IView view) { }
		public static void UpdateShadow(this ArkNode platformView, IView view) { }
		public static void UpdateBorder(this ArkNode platformView, IView view) { }

		internal static Rect GetPlatformViewBounds(this IView view) => view.Frame;
		internal static Matrix4x4 GetViewTransform(this IView view) => Matrix4x4.Identity;
		internal static Rect GetBoundingBox(this IView view) => view.Frame;

		// The binding exposes native parent handles, not managed wrappers for them.
		internal static object? GetParent(this object? view) => null;
		internal static IWindow? GetHostedWindow(this IView? view) => null;
	}
}

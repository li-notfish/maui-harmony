using System;
using System.Threading;
using HarmonyOS.Interop;

namespace Microsoft.Maui.ApplicationModel
{
	public static partial class MainThread
	{
		static bool PlatformIsMainThread =>
			HarmonySynchronizationContext.Current is { } context &&
			ReferenceEquals(SynchronizationContext.Current, context);

		static void PlatformBeginInvokeOnMainThread(Action action)
		{
			if (action is null)
				throw new ArgumentNullException(nameof(action));

			if (PlatformIsMainThread)
				action();
			else
				MainThreadDispatcher.Post(action);
		}
	}
}

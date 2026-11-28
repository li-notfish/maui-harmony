#nullable enable
using System;
using System.Threading.Tasks;
using HarmonyOS.Interop;

namespace Microsoft.Maui.ApplicationModel
{
	/// <summary>Executes N-API work on the thread that owns the HarmonyOS N-API environment.</summary>
	static class HarmonyThread
	{
		internal static T InvokeOnMainThread<T>(Func<T> action) =>
			InvokeOnMainThreadAsync(action).GetAwaiter().GetResult();

		internal static void InvokeOnMainThread(Action action) =>
			InvokeOnMainThreadAsync(() => { action(); return true; }).GetAwaiter().GetResult();

		internal static Task InvokeOnMainThreadAsync(Action action) =>
			Post(() => { action(); return true; });

		internal static Task<T> InvokeOnMainThreadAsync<T>(Func<T> action) =>
			Post(action);

		internal static Task<T> InvokeOnMainThreadAsync<T>(Func<Task<T>> action) =>
			Post(action).Unwrap();

		internal static Task InvokeOnMainThreadAsync(Func<Task> action) =>
			Post(action).Unwrap();

		static Task<T> Post<T>(Func<T> action)
		{
			ArgumentNullException.ThrowIfNull(action);
			if (MainThread.IsMainThread)
			{
				try
				{
					return Task.FromResult(action());
				}
				catch (Exception exception)
				{
					return Task.FromException<T>(exception);
				}
			}

			var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
			if (!MainThreadDispatcher.TryPost(() =>
			{
				try
				{
					completion.TrySetResult(action());
				}
				catch (Exception exception)
				{
					completion.TrySetException(exception);
				}
			}))
			{
				return Task.FromException<T>(new InvalidOperationException("The HarmonyOS UI dispatcher is unavailable or has shut down."));
			}

			return completion.Task;
		}
	}
}

using System;
using System.Threading;
using HarmonyOS.Interop;

namespace Microsoft.Maui.Animations
{
	/// <summary>Provides animation ticks on the HarmonyOS UI thread.</summary>
	public sealed class PlatformTicker : Ticker, IDisposable
	{
		readonly Timer _timer;
		bool _isRunning;

		/// <summary>Creates a stopped HarmonyOS ticker.</summary>
		public PlatformTicker() =>
			_timer = new Timer(OnTimer, null, Timeout.Infinite, Timeout.Infinite);

		/// <inheritdoc/>
		public override bool IsRunning => _isRunning;

		/// <inheritdoc/>
		public override void Start()
		{
			if (_isRunning)
				return;
			_isRunning = true;
			var interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(MaxFps, 1));
			_timer.Change(interval, interval);
		}

		/// <inheritdoc/>
		public override void Stop()
		{
			_isRunning = false;
			_timer.Change(Timeout.Infinite, Timeout.Infinite);
		}

		/// <summary>Stops the ticker and releases its timer.</summary>
		public void Dispose()
		{
			Stop();
			_timer.Dispose();
		}

		void OnTimer(object? state)
		{
			if (!_isRunning || !SystemEnabled)
				return;
			MainThreadDispatcher.Post(() =>
			{
				if (_isRunning && SystemEnabled)
					Fire?.Invoke();
			});
		}
	}
}

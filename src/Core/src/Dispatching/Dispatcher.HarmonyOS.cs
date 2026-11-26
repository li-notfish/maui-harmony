using System;
using System.Threading;
using HarmonyOS.Interop;

namespace Microsoft.Maui.Dispatching
{
	/// <inheritdoc/>
	public partial class Dispatcher : IDispatcher
	{
		static int s_uiThreadId = -1;
		readonly SynchronizationContext _context;

		internal Dispatcher(SynchronizationContext context)
		{
			_context = context ?? throw new ArgumentNullException(nameof(context));
			if (s_uiThreadId < 0 && ReferenceEquals(context, HarmonySynchronizationContext.Current))
				s_uiThreadId = Environment.CurrentManagedThreadId;
		}

		internal static void Initialize()
		{
			MainThreadDispatcher.AttachUiThread();
			HarmonySynchronizationContext.Install();
			s_uiThreadId = Environment.CurrentManagedThreadId;
			DispatcherProvider.SetCurrent(new DispatcherProvider());
		}

		static bool IsDispatchRequiredImplementation() =>
			s_uiThreadId < 0 || Environment.CurrentManagedThreadId != s_uiThreadId;

		static bool DispatchImplementation(Action action)
		{
			if (!IsDispatchRequiredImplementation())
			{
				action();
				return true;
			}

			return MainThreadDispatcher.Post(action);
		}

		static bool DispatchDelayedImplementation(TimeSpan delay, Action action)
		{
			Timer? timer = null;
			timer = new Timer(_ =>
			{
				try
				{
					DispatchImplementation(action);
				}
				finally
				{
					timer?.Dispose();
				}
			}, null, delay, Timeout.InfiniteTimeSpan);
			return true;
		}

		DispatcherTimer CreateTimerImplementation() => new(_context);
	}

	/// <inheritdoc/>
	partial class DispatcherTimer : IDispatcherTimer
	{
		readonly Dispatcher _dispatcher;
		readonly Timer _timer;
		TimeSpan _interval;
		int _isRunning;

		/// <summary>Creates a timer that posts ticks to the HarmonyOS UI thread.</summary>
		/// <param name="context">The synchronization context associated with the UI thread.</param>
		public DispatcherTimer(SynchronizationContext context)
		{
			_dispatcher = new Dispatcher(context ?? throw new ArgumentNullException(nameof(context)));
			_timer = new Timer(OnTimerTick, null, Timeout.Infinite, Timeout.Infinite);
			_interval = TimeSpan.Zero;
		}

		/// <inheritdoc/>
		public TimeSpan Interval
		{
			get => _interval;
			set
			{
				_interval = value;
				if (IsRunning)
					_timer.Change(value, IsRepeating ? value : Timeout.InfiniteTimeSpan);
			}
		}

		/// <inheritdoc/>
		public bool IsRepeating { get; set; }

		/// <inheritdoc/>
		public bool IsRunning => Volatile.Read(ref _isRunning) != 0;

		/// <inheritdoc/>
		public event EventHandler? Tick;

		/// <inheritdoc/>
		public void Start()
		{
			if (Interlocked.Exchange(ref _isRunning, 1) != 0)
				return;
			_timer.Change(_interval, IsRepeating ? _interval : Timeout.InfiniteTimeSpan);
		}

		/// <inheritdoc/>
		public void Stop()
		{
			Volatile.Write(ref _isRunning, 0);
			_timer.Change(Timeout.Infinite, Timeout.Infinite);
		}

		void OnTimerTick(object? state)
		{
			if (!IsRunning)
				return;

			_dispatcher.Dispatch(() =>
			{
				if (!IsRunning)
					return;
				Tick?.Invoke(this, EventArgs.Empty);
				if (!IsRepeating)
					Stop();
			});
		}
	}

	/// <inheritdoc/>
	public partial class DispatcherProvider
	{
		static Dispatcher? GetForCurrentThreadImplementation()
		{
			var context = HarmonySynchronizationContext.Current;
			return context is null ? null : new Dispatcher(context);
		}
	}
}

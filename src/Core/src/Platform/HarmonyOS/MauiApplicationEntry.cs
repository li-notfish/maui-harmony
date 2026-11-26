using System;

namespace Microsoft.Maui
{
	/// <summary>Entry points used by the native HarmonyOS UIAbility bridge.</summary>
	public static class MauiApplicationEntry
	{
		/// <summary>Registers a managed application for the next WindowStage content callback.</summary>
		public static void Run(MauiApplication application)
		{
			ArgumentNullException.ThrowIfNull(application);
			application.Run();
		}

		/// <summary>Forwards the current ability's foreground event.</summary>
		public static void OnForeground() => MauiApplication.Current?.OnForeground();

		/// <summary>Forwards the current ability's background event.</summary>
		public static void OnBackground() => MauiApplication.Current?.OnBackground();

		/// <summary>Forwards the current ability's destroy event.</summary>
		public static void OnDestroy() => MauiApplication.Current?.OnDestroy();
	}
}

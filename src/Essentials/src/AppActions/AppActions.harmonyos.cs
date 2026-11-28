using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Microsoft.Maui.ApplicationModel
{
	partial class AppActionsImplementation : IAppActions
	{
		// SDK evidence: @ohos.bundle.shortcutManager exposes only
		// getAllShortcutInfoForSelf, setShortcutVisibleForSelf and isShortcutSupported.
		// Those APIs query or hide shortcuts declared in shortcuts_config.json; they
		// cannot dynamically add, replace, or edit the AppAction list required by SetAsync.
		public bool IsSupported => false;

		public Task<IEnumerable<AppAction>> GetAsync() =>
			throw new FeatureNotSupportedException("HarmonyOS shortcutManager only reads statically declared shortcuts; MAUI dynamic app actions are not supported.");

		public Task SetAsync(IEnumerable<AppAction> actions) =>
			throw new FeatureNotSupportedException("HarmonyOS shortcutManager only changes visibility of statically declared shortcuts; dynamic AppAction registration is not supported.");

		public event EventHandler<AppActionEventArgs> AppActionActivated
		{
			// No AppAction activation is delivered because dynamic actions are unsupported.
			add { }
			remove { }
		}
	}
}

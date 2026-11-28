#nullable enable
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Authentication
{
	partial class WebAuthenticatorImplementation : IWebAuthenticator
	{
		// SDK evidence: AbilityKit UIAbilityContext.startAbility only launches a URI
		// and returns Promise<void>; it is not a WebAuthenticationBroker and cannot
		// produce WebAuthenticatorResult. The current host has no onNewWant/deep-link
		// callback routing to Essentials. Opening a browser alone would lose both the
		// callback query parameters and cancellation/completion semantics.
		public Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions webAuthenticatorOptions) =>
			throw new FeatureNotSupportedException("HarmonyOS has no bound web-authentication broker or application callback channel for returning WebAuthenticatorResult.");

		public Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions webAuthenticatorOptions, CancellationToken cancellationToken) =>
			throw new FeatureNotSupportedException("HarmonyOS has no bound web-authentication broker or application callback channel for returning WebAuthenticatorResult.");
	}
}

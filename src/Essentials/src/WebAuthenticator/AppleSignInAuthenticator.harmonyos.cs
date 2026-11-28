#nullable enable
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Authentication
{
	partial class AppleSignInAuthenticatorImplementation : IAppleSignInAuthenticator
	{
		public Task<WebAuthenticatorResult> AuthenticateAsync(AppleSignInAuthenticator.Options? options = null) =>
			// Sign in with Apple is Apple's AuthenticationServices capability, not a HarmonyOS SDK service.
			throw new FeatureNotSupportedException("Sign in with Apple AuthenticationServices is unavailable on HarmonyOS.");
	}
}

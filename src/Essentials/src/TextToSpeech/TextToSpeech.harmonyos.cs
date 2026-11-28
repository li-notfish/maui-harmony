#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api.AI;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using MauiTextToSpeech = HarmonyOS.Bindings.Api.AI.TextToSpeech;

namespace Microsoft.Maui.Media
{
	partial class TextToSpeechImplementation : ITextToSpeech
	{
		async Task PlatformSpeakAsync(string text, SpeechOptions options, CancellationToken cancelToken = default)
		{
			var language = GetLanguage(options);
			await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				var engine = await MauiTextToSpeech.CreateEngineAsync(
					new CreateEngineParams(language, Person: 0, Online: 1)).ConfigureAwait(true);
				// MAUI volume is 0-1, while Core Speech Kit accepts 0-2; rate and pitch map directly.
				var extra = new SpeechExtraParams(
					Speed: options?.Rate,
					Volume: options?.Volume * 2,
					Pitch: options?.Pitch,
					LanguageContext: language);
				await engine.SpeakAsync(text,
					new SpeakParams(Guid.NewGuid().ToString("N"), extra), cancelToken,
					HarmonyThread.InvokeOnMainThreadAsync).ConfigureAwait(true);
			}).ConfigureAwait(true);
		}

		async Task<IEnumerable<Locale>> PlatformGetLocalesAsync()
		{
			return await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				var voices = await MauiTextToSpeech.ListVoicesAsync(
					new VoiceQuery(Guid.NewGuid().ToString("N"), Online: 1, Language: string.Empty)).ConfigureAwait(true);
				try
				{
					return (IEnumerable<Locale>)voices.Select(v => v.Language)
						.Where(l => !string.IsNullOrWhiteSpace(l))
						.Distinct(StringComparer.OrdinalIgnoreCase)
						.Select(CreateLocale)
						.ToArray();
				}
				finally
				{
					foreach (var voice in voices)
						voice.Dispose();
				}
			}).ConfigureAwait(true);
		}

		static string GetLanguage(SpeechOptions? options)
		{
			var requested = options?.Locale?.Id;
			if (string.IsNullOrWhiteSpace(requested))
				requested = options?.Locale?.Language;
			if (string.IsNullOrWhiteSpace(requested))
				requested = CultureInfo.CurrentCulture.Name;
			requested = requested.Replace('_', '-');
			if (requested.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
				return "zh-CN";
			if (requested.StartsWith("en", StringComparison.OrdinalIgnoreCase))
				return "en-US";
			return requested;
		}

		static Locale CreateLocale(string id)
		{
			var parts = id.Replace('_', '-').Split('-');
			var language = parts[0];
			var country = parts.Length > 1 ? parts[1] : string.Empty;
			return new Locale(language, country, id, id.Replace('_', '-'));
		}
	}
}

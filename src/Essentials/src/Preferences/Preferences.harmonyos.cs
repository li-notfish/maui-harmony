#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HOptions = HarmonyOS.Bindings.Api.Data.PreferencesOptions;
using HPreferences = HarmonyOS.Bindings.Api.Data.Preferences;
using HPreferencesObject = HarmonyOS.Bindings.Api.Data.PreferencesObject;

namespace Microsoft.Maui.Storage
{
	class PreferencesImplementation : IPreferences
	{
		const string FileNamePrefix = "maui_prefs";

		readonly object storeLock = new();
		readonly Dictionary<string, HarmonyPreferencesStore> stores = new(StringComparer.Ordinal);

		public bool ContainsKey(string key, string? sharedName) =>
			RunOnMainThread(() => GetStore(sharedName).ContainsKey(key));

		public void Remove(string key, string? sharedName) =>
			RunOnMainThread(() => GetStore(sharedName).Remove(key));

		public void Clear(string? sharedName) =>
			RunOnMainThread(() => GetStore(sharedName).Clear());

		public void Set<T>(string key, T value, string? sharedName)
		{
			Preferences.CheckIsSupportedType<T>();
			RunOnMainThread(() =>
			{
				var store = GetStore(sharedName);
				if (value is null)
					store.Remove(key);
				else
					store.Set(key, Encode(value));
			});
		}

		public T Get<T>(string key, T defaultValue, string? sharedName)
		{
			Preferences.CheckIsSupportedType<T>();
			return RunOnMainThread(() =>
			{
				var raw = GetStore(sharedName).Get(key, null!);
				return raw is null ? defaultValue : Decode(raw, defaultValue);
			});
		}

		HarmonyPreferencesStore GetStore(string? sharedName)
		{
			var cacheKey = sharedName ?? string.Empty;
			lock (storeLock)
			{
				if (!stores.TryGetValue(cacheKey, out var store))
				{
					store = CreateDefaultStore(sharedName);
					stores.Add(cacheKey, store);
				}
				return store;
			}
		}

		static HarmonyPreferencesStore CreateDefaultStore(string? sharedName)
		{
			var name = FileNamePrefix;
			if (sharedName is not null)
			{
				var safe = new string(sharedName.Select(c =>
					char.IsLetterOrDigit(c) || c is '_' or '.' ? c : '_').ToArray());
				name = $"{FileNamePrefix}.{safe}.{StableHash(sharedName):x8}";
			}

			var context = NodeApi.GetProperty(NodeApi.GetGlobal(), "abilityContext"u8);
			if (context == IntPtr.Zero)
				throw new InvalidOperationException("The host did not export globalThis.abilityContext; Preferences requires an ability context.");

			var preferences = HPreferences.GetPreferencesSync(context, new HOptions(Name: name));
			return new HarmonyPreferencesStore(preferences);
		}

		static T RunOnMainThread<T>(Func<T> action) =>
			HarmonyThread.InvokeOnMainThread(action);

		static void RunOnMainThread(Action action) =>
			HarmonyThread.InvokeOnMainThread(action);

		internal static uint StableHash(string value)
		{
			unchecked
			{
				uint hash = 2166136261;
				foreach (var b in Encoding.UTF8.GetBytes(value))
					hash = (hash ^ b) * 16777619;
				return hash;
			}
		}

		internal static string Encode<T>(T value) => value switch
		{
			null => throw new ArgumentNullException(nameof(value)),
			bool b => "b:" + (b ? "1" : "0"),
			int i => "i:" + i.ToString(CultureInfo.InvariantCulture),
			long l => "i:" + l.ToString(CultureInfo.InvariantCulture),
			float f => "f:" + f.ToString("R", CultureInfo.InvariantCulture),
			double d => "d:" + d.ToString("R", CultureInfo.InvariantCulture),
			string s => "s:" + s,
			DateTime dateTime => "t:" + dateTime.ToBinary().ToString(CultureInfo.InvariantCulture),
			DateTimeOffset dateTimeOffset => "o:" + dateTimeOffset.ToString("O", CultureInfo.InvariantCulture),
			_ => throw new NotSupportedException($"Preferences does not support values of type {typeof(T)}."),
		};

		internal static T Decode<T>(string raw, T defaultValue)
		{
			var separator = raw.IndexOf(':', StringComparison.Ordinal);
			var tag = separator < 0 ? string.Empty : raw[..separator];
			var payload = separator < 0 ? raw : raw[(separator + 1)..];

			if (typeof(T) == typeof(string))
				return (T)(object)(tag == "s" ? payload : raw);

			try
			{
				return tag switch
				{
					"b" when typeof(T) == typeof(bool) && payload is "1" or "0" =>
						(T)(object)(payload == "1"),
					"i" when typeof(T) == typeof(int) &&
						long.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer) &&
						integer is >= int.MinValue and <= int.MaxValue => (T)(object)(int)integer,
					"i" when typeof(T) == typeof(long) &&
						long.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer) => (T)(object)integer,
					"f" when typeof(T) == typeof(float) &&
						float.TryParse(payload, NumberStyles.Float, CultureInfo.InvariantCulture, out var single) => (T)(object)single,
					"d" when typeof(T) == typeof(double) &&
						double.TryParse(payload, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => (T)(object)number,
					"t" when typeof(T) == typeof(DateTime) &&
						long.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var binary) =>
						(T)(object)DateTime.FromBinary(binary),
					"o" when typeof(T) == typeof(DateTimeOffset) &&
						DateTimeOffset.TryParse(payload, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dateTimeOffset) =>
						(T)(object)dateTimeOffset,
					_ => defaultValue,
				};
			}
			catch (FormatException)
			{
				return defaultValue;
			}
			catch (OverflowException)
			{
				return defaultValue;
			}
		}

		sealed class HarmonyPreferencesStore
		{
			readonly HPreferencesObject preferences;

			public HarmonyPreferencesStore(HPreferencesObject preferences) =>
				this.preferences = preferences;

			public bool ContainsKey(string key) => preferences.HasSync(key);

			public void Remove(string key)
			{
				preferences.DeleteSync(key);
				preferences.FlushSync();
			}

			public void Clear()
			{
				preferences.ClearSync();
				preferences.FlushSync();
			}

			public void Set(string key, string value)
			{
				NodeApi.CallMethodVoid(preferences.PinnedValue, "putSync"u8, key, value);
				preferences.FlushSync();
			}

			public string Get(string key, string defaultValue) =>
				NodeApi.CallMethod<string>(preferences.PinnedValue, "getSync"u8, key, defaultValue);
		}
	}
}

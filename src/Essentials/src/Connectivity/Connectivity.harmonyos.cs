#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using HNetBear = HarmonyOS.ArkUI.NetBearType;
using HNetCap = HarmonyOS.ArkUI.NetCap;
using HNetCapabilities = HarmonyOS.Bindings.Api.Net.NetCapabilities;
using HNetConnection = HarmonyOS.Bindings.Api.Net.NetConnection;
using HNetConnectionApi = HarmonyOS.Bindings.Api.Net.Connection;
using HNetHandle = HarmonyOS.Bindings.Api.Net.NetHandle;

namespace Microsoft.Maui.Networking
{
	partial class ConnectivityImplementation : IConnectivity
	{
		readonly object watcherLock = new();
		HNetConnection? watcher;
		Action<HNetHandle>? availableHandler;
		Action<HNetHandle>? lostHandler;
		Action<IntPtr>? propertiesHandler;
		int watcherGeneration;
		NetworkAccess lastAccess;
		List<ConnectionProfile> lastProfiles = new();

		public NetworkAccess NetworkAccess =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				if (!HNetConnectionApi.HasDefaultNetSync())
					return NetworkAccess.None;

				var capabilities = ReadDefaultCapabilities();
				if (capabilities?.NetworkCap is { } networkCapabilities &&
					(Array.IndexOf(networkCapabilities, HNetCap.NetCapabilityInternet) >= 0 ||
					 Array.IndexOf(networkCapabilities, HNetCap.NetCapabilityValidated) >= 0))
				{
					return NetworkAccess.Internet;
				}

				return NetworkAccess.Local;
			});

		public IEnumerable<ConnectionProfile> ConnectionProfiles =>
			HarmonyThread.InvokeOnMainThread(() =>
			{
				var profiles = new List<ConnectionProfile>();
				try
				{
					foreach (var network in HNetConnectionApi.GetAllNetsSync())
					{
						foreach (var bearer in HNetConnectionApi.GetNetCapabilitiesSync(network).BearerTypes)
							profiles.Add(MapBearer(bearer));
					}
				}
				catch (Exception ex)
				{
					HiLog.Warn("Essentials", $"Connectivity.ConnectionProfiles failed: {ex.GetType().Name}: {ex.Message}");
				}

				return profiles.Distinct();
			});

		void StartListeners() =>
			HarmonyThread.InvokeOnMainThread(StartListenersCore);

		void StartListenersCore()
		{
			lock (watcherLock)
			{
				if (watcher is not null)
					return;

				try
				{
					var connection = HNetConnectionApi.CreateNetConnection();
					watcher = connection;
					lastAccess = NetworkAccess;
					lastProfiles = new List<ConnectionProfile>(ConnectionProfiles);
					var generation = ++watcherGeneration;

					availableHandler = _ => QueueChanged(connection, generation);
					lostHandler = _ => QueueChanged(connection, generation);
					propertiesHandler = _ => QueueChanged(connection, generation);
					connection.NetAvailable += availableHandler;
					connection.NetLost += lostHandler;
					connection.NetConnectionPropertiesChange += propertiesHandler;
					_ = ObserveNativeOperation(
						HarmonyThread.InvokeOnMainThreadAsync(() => connection.RegisterAsync(CancellationToken.None)),
						"register");
				}
				catch (Exception ex)
				{
					DetachWatcher();
					throw new FeatureNotSupportedException("Connectivity change notifications are not supported on this HarmonyOS device.", ex);
				}
			}
		}

		void StopListeners() =>
			HarmonyThread.InvokeOnMainThread(StopListenersCore);

		void StopListenersCore()
		{
			lock (watcherLock)
				DetachWatcher();
		}

		void DetachWatcher()
		{
			Interlocked.Increment(ref watcherGeneration);
			var connection = watcher;
			watcher = null;
			if (connection is null)
				return;

			connection.NetAvailable -= availableHandler;
			connection.NetLost -= lostHandler;
			connection.NetConnectionPropertiesChange -= propertiesHandler;
			availableHandler = null;
			lostHandler = null;
			propertiesHandler = null;
			_ = ObserveNativeOperation(
				HarmonyThread.InvokeOnMainThreadAsync(() => connection.UnregisterAsync(CancellationToken.None)),
				"unregister");
		}

		void QueueChanged(HNetConnection source, int generation) =>
			_ = ObserveNativeOperation(
				HarmonyThread.InvokeOnMainThreadAsync(() =>
				{
					if (generation != Volatile.Read(ref watcherGeneration) || !ReferenceEquals(source, watcher))
						return;

					try
					{
						var access = NetworkAccess;
						var profiles = new List<ConnectionProfile>(ConnectionProfiles);
						if (access == lastAccess && profiles.SequenceEqual(lastProfiles))
							return;

						lastAccess = access;
						lastProfiles = profiles;
						OnConnectivityChanged(access, profiles);
					}
					catch (Exception ex)
					{
						HiLog.Warn("Essentials", $"Connectivity.ConnectivityChanged failed: {ex.GetType().Name}: {ex.Message}");
					}
				}),
				"event dispatch");

		internal static ConnectionProfile MapBearer(HNetBear bearer) => bearer switch
		{
			HNetBear.BearerWifi => ConnectionProfile.WiFi,
			HNetBear.BearerCellular => ConnectionProfile.Cellular,
			HNetBear.BearerEthernet => ConnectionProfile.Ethernet,
			HNetBear.BearerBluetooth => ConnectionProfile.Bluetooth,
			_ => ConnectionProfile.Unknown,
		};

		static HNetCapabilities? ReadDefaultCapabilities()
		{
			try
			{
				return HNetConnectionApi.GetNetCapabilitiesSync(HNetConnectionApi.GetDefaultNetSync());
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"Connectivity.NetworkAccess capabilities failed: {ex.GetType().Name}: {ex.Message}");
				return null;
			}
		}

		static async Task ObserveNativeOperation(Task operation, string name)
		{
			try
			{
				await operation.ConfigureAwait(true);
			}
			catch (Exception ex)
			{
				HiLog.Warn("Essentials", $"Connectivity {name} failed: {ex.GetType().Name}: {ex.Message}");
			}
		}
	}
}

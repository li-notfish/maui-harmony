using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api;
using HBundleManager = HarmonyOS.Bindings.Api.Bundle.BundleManager;

namespace Microsoft.Maui.ApplicationModel
{
	public static partial class Permissions
	{
		// Central migration of the former HarmonyPermissionMap. Empty arrays mean
		// that no runtime permission is needed (system picker or app sandbox).
		static class HarmonyPermissionMap
		{
			internal static readonly (string harmonyPermission, bool isRuntime)[] None =
				Array.Empty<(string, bool)>();

			internal static readonly (string harmonyPermission, bool isRuntime)[] Bluetooth =
				{ ("ohos.permission.ACCESS_BLUETOOTH", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] CalendarRead =
				{ ("ohos.permission.READ_CALENDAR", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] CalendarWrite =
				{ ("ohos.permission.WRITE_CALENDAR", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] Camera =
				{ ("ohos.permission.CAMERA", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] ContactsRead =
				{ ("ohos.permission.READ_CONTACTS", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] ContactsWrite =
				{ ("ohos.permission.WRITE_CONTACTS", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] Location =
				{ ("ohos.permission.APPROXIMATELY_LOCATION", true), ("ohos.permission.LOCATION", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] LocationAlways =
				{ ("ohos.permission.APPROXIMATELY_LOCATION", true), ("ohos.permission.LOCATION", true), ("ohos.permission.LOCATION_IN_BACKGROUND", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] Microphone =
				{ ("ohos.permission.MICROPHONE", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] NearbyWifi =
				{ ("ohos.permission.GET_WIFI_INFO", false), ("ohos.permission.LOCATION", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] NetworkState =
				{ ("ohos.permission.GET_NETWORK_INFO", false) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] Phone =
				{ ("ohos.permission.GET_TELEPHONY_STATE", false), ("ohos.permission.PLACE_CALL", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] Notifications =
				{ ("ohos.permission.PUBLISH_AGENT_REMINDER", false) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] Sensors =
				{ ("ohos.permission.ACCELEROMETER", false), ("ohos.permission.GYROSCOPE", false) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] Sms =
				{ ("ohos.permission.SEND_MESSAGES", true) };
			internal static readonly (string harmonyPermission, bool isRuntime)[] Vibrate =
				{ ("ohos.permission.VIBRATE", false) };
		}

		public abstract partial class BasePlatformPermission : BasePermission
		{
			internal virtual (string harmonyPermission, bool isRuntime)[] RequiredPermissions =>
				HarmonyPermissionMap.None;

			public override Task<PermissionStatus> CheckStatusAsync() =>
				HarmonyThread.InvokeOnMainThreadAsync(() =>
				{
					EnsureDeclared();
					var permissions = RequiredPermissions;
					if (permissions is null || permissions.Length == 0)
						return PermissionStatus.Granted;

					using var manager = AbilityAccessCtrl.CreateAtManager();
					var result = PermissionStatus.Granted;
					foreach (var (permission, _) in permissions)
					{
						var current = manager.GetSelfPermissionStatus(permission);
						if (current == HarmonyOS.ArkUI.PermissionStatus.Denied)
							return PermissionStatus.Denied;
						if (current == HarmonyOS.ArkUI.PermissionStatus.Restricted)
							result = PermissionStatus.Restricted;
						else if (current != HarmonyOS.ArkUI.PermissionStatus.Granted && result == PermissionStatus.Granted)
							result = PermissionStatus.Unknown;
					}
					return result;
				});

			public override Task<PermissionStatus> RequestAsync() =>
				HarmonyThread.InvokeOnMainThreadAsync(async () =>
				{
					EnsureDeclared();
					var permissions = RequiredPermissions;
					if (permissions is null || permissions.Length == 0)
						return PermissionStatus.Granted;

					using var manager = AbilityAccessCtrl.CreateAtManager();
					var missing = permissions
						.Where(item => item.isRuntime)
						.Select(item => item.harmonyPermission)
						.Where(permission => manager.GetSelfPermissionStatus(permission) != HarmonyOS.ArkUI.PermissionStatus.Granted)
						.ToArray();
					if (missing.Length > 0)
					{
						IntPtr context;
						try
						{
							context = AppServicesPlatform.AbilityContext;
						}
						catch (InvalidOperationException ex)
						{
							throw new PermissionException(ex.Message);
						}
						await manager.RequestPermissionsFromUserAsync(context, missing).ConfigureAwait(true);
					}

					return await CheckStatusAsync().ConfigureAwait(true);
				});

			public override void EnsureDeclared()
			{
				var required = RequiredPermissions;
				if (required is null || required.Length == 0)
					return;

				// Keep both the synchronous BundleManager call and every object derived
				// from its NAPI handle on the ArkTS/UI thread.
				HarmonyThread.InvokeOnMainThread(() =>
				{
					using var bundleInfo = HBundleManager.GetBundleInfoForSelfSync(
						HarmonyOS.ArkUI.BundleFlag.GetBundleInfoWithRequestedPermission);
					var declared = new HashSet<string>(StringComparer.Ordinal);
					foreach (var permission in bundleInfo.ReqPermissions)
					{
						using (permission)
							declared.Add(permission.Name);
					}

					var missing = required
						.Select(item => item.harmonyPermission)
						.Where(name => !declared.Contains(name))
						.ToArray();
					if (missing.Length > 0)
					{
						throw new PermissionException(
							$"The following permissions are not declared in module.json5 requestPermissions: {string.Join(", ", missing)}.");
					}
				});
			}

			public override bool ShouldShowRationale() => false;
		}

		public partial class Battery : BasePlatformPermission { }
		public partial class Bluetooth : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Bluetooth;
		}
		public partial class CalendarRead : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.CalendarRead;
		}
		public partial class CalendarWrite : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.CalendarWrite;
		}
		public partial class Camera : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Camera;
		}
		public partial class ContactsRead : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.ContactsRead;
		}
		public partial class ContactsWrite : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.ContactsWrite;
		}
		public partial class Flashlight : BasePlatformPermission { }
		public partial class LaunchApp : BasePlatformPermission { }
		public partial class LocationWhenInUse : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Location;
		}
		public partial class LocationAlways : LocationWhenInUse
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.LocationAlways;
		}
		public partial class Maps : BasePlatformPermission { }
		public partial class Media : BasePlatformPermission { }
		public partial class Microphone : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Microphone;
		}
		public partial class NearbyWifiDevices : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.NearbyWifi;
		}
		public partial class NetworkState : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.NetworkState;
		}
		public partial class Phone : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Phone;
		}
		public partial class Photos : BasePlatformPermission { }
		public partial class PhotosAddOnly : BasePlatformPermission { }
		public partial class PostNotifications : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Notifications;
		}
		public partial class Reminders : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Notifications;
		}
		public partial class Sensors : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Sensors;
		}
		public partial class Sms : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Sms;
		}
		public partial class Speech : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Microphone;
		}
		public partial class StorageRead : BasePlatformPermission { }
		public partial class StorageWrite : BasePlatformPermission { }
		public partial class Vibrate : BasePlatformPermission
		{
			internal override (string harmonyPermission, bool isRuntime)[] RequiredPermissions => HarmonyPermissionMap.Vibrate;
		}
	}
}

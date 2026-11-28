#nullable enable
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices.Sensors
{
	class GeocodingImplementation : IGeocoding
	{
		public async Task<IEnumerable<Placemark>> GetPlacemarksAsync(double latitude, double longitude)
		{
			return await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				EnsureGeocoderAvailable();
				var addresses = await GeoLocationManager.GetAddressesFromLocationAsync(
					new ReverseGeoCodeRequest(null, null, latitude, longitude, 10)).ConfigureAwait(true);
				return ConvertAddresses(addresses);
			}).ConfigureAwait(true);
		}

		public async Task<IEnumerable<Location>> GetLocationsAsync(string address)
		{
			return await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				EnsureGeocoderAvailable();
				var addresses = await GeoLocationManager.GetAddressesFromLocationNameAsync(
					new GeoCodeRequest(null, null, address, 10)).ConfigureAwait(true);
				var locations = new List<Location>(addresses.Length);
				try
				{
					foreach (var item in addresses)
					{
						if (item.Latitude is double lat && item.Longitude is double lon)
							locations.Add(new Location(lat, lon));
					}
					return (IEnumerable<Location>)locations;
				}
				finally
				{
					foreach (var item in addresses)
						item.Dispose();
				}
			}).ConfigureAwait(true);
		}

		static void EnsureGeocoderAvailable()
		{
			if (!GeoLocationManager.IsGeocoderAvailable())
				throw new FeatureNotSupportedException("HarmonyOS geoLocationManager.isGeocoderAvailable returned false; no geocoder service is available on this device.");
		}

		static IEnumerable<Placemark> ConvertAddresses(GeoAddress[] addresses)
		{
			var placemarks = new List<Placemark>(addresses.Length);
			try
			{
				foreach (var address in addresses)
				{
					placemarks.Add(new Placemark
					{
						Location = address.Latitude is double lat && address.Longitude is double lon ? new Location(lat, lon) : null,
						CountryCode = address.CountryCode,
						CountryName = address.CountryName,
						FeatureName = address.PlaceName ?? address.Premises,
						PostalCode = address.PostalCode,
						Locality = address.Locality,
						SubLocality = address.SubLocality,
						Thoroughfare = address.RoadName,
						SubThoroughfare = address.SubRoadName,
						AdminArea = address.AdministrativeArea,
						SubAdminArea = address.SubAdministrativeArea
					});
				}
				return placemarks;
			}
			finally
			{
				foreach (var address in addresses)
					address.Dispose();
			}
		}
	}
}

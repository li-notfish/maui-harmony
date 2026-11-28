#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using HarmonyOS.Bindings.Api;
using HarmonyOS.Interop;
using Microsoft.Maui.ApplicationModel;
using MauiContact = Microsoft.Maui.ApplicationModel.Communication.Contact;
using PlatformContact = HarmonyOS.Bindings.Api.Contact;

namespace Microsoft.Maui.ApplicationModel.Communication
{
	class ContactsImplementation : IContacts
	{
		public async Task<MauiContact?> PickContactAsync()
		{
			return await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				var contacts = await PlatformContact.SelectContactAsync().ConfigureAwait(true);
				if (contacts.Length == 0)
					return (MauiContact?)null;
				try
				{
					return ConvertContact(contacts[0]);
				}
				finally
				{
					foreach (var contact in contacts)
						contact.Dispose();
				}
			}).ConfigureAwait(true);
		}

		public async Task<IEnumerable<MauiContact>> GetAllAsync(CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			await Permissions.EnsureGrantedAsync<Permissions.ContactsRead>().ConfigureAwait(true);
			return await HarmonyThread.InvokeOnMainThreadAsync(async () =>
			{
				var contacts = await PlatformContact.QueryContactsAsync(AppServicesPlatform.AbilityContext).ConfigureAwait(true);
				var results = new List<MauiContact>(contacts.Length);
				try
				{
					foreach (var contact in contacts)
					{
						cancellationToken.ThrowIfCancellationRequested();
						results.Add(ConvertContact(contact));
					}
					return (IEnumerable<MauiContact>)results;
				}
				finally
				{
					foreach (var contact in contacts)
						contact.Dispose();
				}
			}).ConfigureAwait(true);
		}

		static MauiContact ConvertContact(ContactObject source)
		{
			using var name = source.Name;
			var phones = new List<ContactPhone>();
			if (source.PhoneNumbers is not null)
			{
				foreach (var phone in source.PhoneNumbers)
				{
					using (phone)
					{
						if (!string.IsNullOrWhiteSpace(phone.Number))
							phones.Add(new ContactPhone(phone.Number));
					}
				}
			}

			var emails = new List<ContactEmail>();
			if (source.Emails is not null)
			{
				foreach (var email in source.Emails)
				{
					using (email)
					{
						if (!string.IsNullOrWhiteSpace(email.EmailAddress))
							emails.Add(new ContactEmail(email.EmailAddress));
					}
				}
			}

			return new MauiContact(
				source.Id?.ToString(CultureInfo.InvariantCulture) ?? source.Key ?? string.Empty,
				name?.NamePrefix,
				name?.GivenName,
				name?.MiddleName,
				name?.FamilyName,
				name?.NameSuffix,
				phones,
				emails,
				name?.FullName ?? source.Key);
		}
	}
}

using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Extensions;
using K9.WebApplication.Packages;
using K9.WebApplication.ViewModels;
using K9.WebApplication.Helpers;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;

namespace K9.WebApplication.Services
{
    public class ContactService : BaseService, IContactService
    {
        public ContactService(INineStarKiBasePackage my)
            : base(my)
        {
        }

        public Contact GetOrCreateContact(string stripeCustomerId, string fullName, string emailAddress, string phoneNumber = "", int? userId = null)
        {
            if (!string.IsNullOrEmpty(emailAddress))
            {
                try
                {
                    var existingCustomer = My.ContactsRepository.Find(_ => (!string.IsNullOrEmpty(stripeCustomerId) && _.StripeCustomerId == stripeCustomerId) || _.EmailAddress == emailAddress).FirstOrDefault();
                    if (existingCustomer == null)
                    {
                        My.ContactsRepository.Create(new Contact
                        {
                            StripeCustomerId = stripeCustomerId,
                            FullName = string.IsNullOrEmpty(fullName) ? emailAddress : fullName,
                            EmailAddress = emailAddress,
                            PhoneNumber = phoneNumber
                        });
                        return My.ContactsRepository.Find(e => e.EmailAddress == emailAddress).FirstOrDefault();
                    }

                    var isUpdated = false;
                    if (existingCustomer.FullName != fullName)
                    {
                        existingCustomer.FullName = fullName;
                        isUpdated = true;
                    }

                    if (existingCustomer.EmailAddress != emailAddress)
                    {
                        existingCustomer.EmailAddress = emailAddress;
                        isUpdated = true;
                    }

                    if (userId != null && existingCustomer.UserId != userId)
                    {
                        existingCustomer.UserId = userId;
                        isUpdated = true;
                    }

                    if (isUpdated)
                    {
                        My.ContactsRepository.Update(existingCustomer);
                    }

                    return existingCustomer;
                }
                catch (Exception e)
                {
                    My.Logger.Error($"ContactService => CreateCustomer => {e.GetFullErrorMessage()}");
                    throw;
                }
            }

            My.Logger.Error($"ContactService => CreateCustomer => Email Address is Empty");
            return null;
        }

        public Contact Find(int id)
        {
            return My.ContactsRepository.Find(id);
        }

        public Contact Find(string emailAddress)
        {
            return My.ContactsRepository.Find(e => e.EmailAddress == emailAddress).FirstOrDefault();
        }

        public List<Contact> ListContacts()
        {
            return My.ContactsRepository.List().OrderBy(e => e.FullName).ToList();
        }

        public void EnableMarketingEmails(string externalId, bool value = true)
        {
            if (externalId != null)
            {
                var contact = My.ContactsRepository.Find(e => e.Name == externalId).FirstOrDefault();
                if (contact == null)
                {
                    My.Logger.Log(LogLevel.Error, $"ContactService => EnableMarketingEmails => Contact with External Id: {externalId} not found");
                    throw new Exception("Contact not found");
                }

                try
                {
                    contact.IsUnsubscribed = !value;
                    My.ContactsRepository.Update(contact);
                }
                catch (Exception e)
                {
                    My.Logger.Log(LogLevel.Error,
                        $"ContactService => EnableMarketingEmails => Could not update contact => ContactId: {contact.Id} Error => {e.GetFullErrorMessage()}");
                    throw;
                }

                var user = My.UsersRepository.Find(e => e.EmailAddress == contact.EmailAddress).FirstOrDefault();
                if (user != null)
                {
                    user.IsUnsubscribed = !value;
                    try
                    {
                        My.UsersRepository.Update(user);
                    }
                    catch (Exception e)
                    {
                        My.Logger.Log(LogLevel.Error,
                            $"ContactService => EnableMarketingEmails => Could not update user => UserId: {user.Id} => Error: {e.GetFullErrorMessage()}");
                        throw;
                    }
                }
            }
        }

        public List<UnreachableEmailResultItem> UnsubscribeUnreachableEmails(string emailAddresses)
        {
            var addresses = EmailAddressBatch.Parse(emailAddresses);
            var results = new List<UnreachableEmailResultItem>();

            foreach (var address in addresses)
            {
                var result = new UnreachableEmailResultItem { EmailAddress = address };
                results.Add(result);

                if (!EmailAddressBatch.IsValid(address))
                {
                    result.Result = Globalisation.Dictionary.ActivationRecoveryInvalid;
                    continue;
                }

                try
                {
                    var normalizedAddress = address.ToLowerInvariant();
                    var users = My.UsersRepository.Find(e => !e.IsDeleted && e.EmailAddress != null &&
                        e.EmailAddress.ToLower() == normalizedAddress).ToList();
                    var contacts = My.ContactsRepository.Find(e => !e.IsDeleted && e.EmailAddress != null &&
                        e.EmailAddress.ToLower() == normalizedAddress).ToList();

                    if (!users.Any() && !contacts.Any())
                    {
                        result.Result = Globalisation.Dictionary.UnreachableEmailsNotFound;
                        continue;
                    }

                    if (users.Any(u => u.IsSystemStandard || string.Equals(u.Username, "SYSTEM", StringComparison.OrdinalIgnoreCase)) ||
                        contacts.Any(c => c.IsSystemStandard))
                    {
                        result.Result = Globalisation.Dictionary.UnreachableEmailsProtected;
                        continue;
                    }

                    // Preserve all user, contact, membership and email history; only change mailing preferences.
                    var changed = false;
                    foreach (var user in users.Where(u => !u.IsUnsubscribed))
                    {
                        user.IsUnsubscribed = true;
                        My.UsersRepository.Update(user);
                        changed = true;
                    }

                    foreach (var contact in contacts.Where(c => !c.IsUnsubscribed))
                    {
                        contact.IsUnsubscribed = true;
                        My.ContactsRepository.Update(contact);
                        changed = true;
                    }

                    result.Result = changed
                        ? Globalisation.Dictionary.UnreachableEmailsUpdated
                        : Globalisation.Dictionary.UnreachableEmailsAlreadyUnsubscribed;
                }
                catch (Exception ex)
                {
                    My.Logger.Error($"ContactService => UnsubscribeUnreachableEmails => {ex.GetFullErrorMessage()}");
                    result.Result = Globalisation.Dictionary.UnreachableEmailsUpdateFailed;
                }
            }

            return results;
        }

        public bool AreMarketingEmailsEnableForContact(int id)
        {
            var contact = My.ContactsRepository.Find(id);
            if (contact == null)
            {
                My.Logger.Log(LogLevel.Error, $"ContactService => AreMarketingEmailsEnableForContact => Contact with ContactId: {id} not found");
                throw new Exception("Contact not found");
            }
            return !contact.IsUnsubscribed;
        }

        public int ImportContactsFromDonations(IEnumerable<Donation> donations)
        {
            var existing = new HashSet<string>(My.ContactsRepository.List()
                .Where(e => !string.IsNullOrWhiteSpace(e.EmailAddress)).Select(e => e.EmailAddress.Trim()), StringComparer.OrdinalIgnoreCase);
            var contacts = (donations ?? Enumerable.Empty<Donation>())
                .Where(e => !string.IsNullOrWhiteSpace(e.CustomerEmail) && existing.Add(e.CustomerEmail.Trim()))
                .Select(e => new Contact
                {
                    FullName = string.IsNullOrWhiteSpace(e.Customer) ? e.CustomerEmail.Trim() : e.Customer,
                    EmailAddress = e.CustomerEmail.Trim()
                }).ToList();
            if (contacts.Count > 0) My.ContactsRepository.CreateBatch(contacts);
            return contacts.Count;
        }
    }
}

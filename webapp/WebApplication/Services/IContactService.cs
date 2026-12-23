using K9.DataAccessLayer.Models;
using System.Collections.Generic;
using K9.WebApplication.ViewModels;

namespace K9.WebApplication.Services
{
    public interface IContactService : IBaseService
    {
        Contact GetOrCreateContact(string stripeCustomerId, string fullName, string emailAddress,
            string phoneNumber = "", int? userId = null); 
        Contact Find(int id);
        Contact Find(string emailAddress);
        List<Contact> ListContacts();
        int ImportContactsFromDonations(IEnumerable<Donation> donations);
        void EnableMarketingEmails(string externalId, bool value = true);
        bool AreMarketingEmailsEnableForContact(int id);
        List<UnreachableEmailResultItem> UnsubscribeUnreachableEmails(string emailAddresses);
    }
}

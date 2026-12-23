using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace K9.WebApplication.Helpers
{
    public static class EmailAddressBatch
    {
        public static List<string> Parse(string emailAddresses)
        {
            if ((emailAddresses?.Length ?? 0) > 20000)
                throw new ArgumentException(Globalisation.Dictionary.ActivationRecoveryInputLimit);

            var addresses = Regex.Split(emailAddresses ?? string.Empty, @"[\s,;]+")
                .Where(address => !string.IsNullOrWhiteSpace(address))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (addresses.Count > 100)
                throw new ArgumentException(Globalisation.Dictionary.ActivationRecoveryLimit);

            return addresses;
        }

        public static bool IsValid(string address)
        {
            if (string.IsNullOrWhiteSpace(address) || address.Length > 254)
                return false;

            try
            {
                var mailAddress = new MailAddress(address);
                return string.Equals(mailAddress.Address, address, StringComparison.OrdinalIgnoreCase) &&
                       mailAddress.Host.Contains(".");
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}

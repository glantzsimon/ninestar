using System;
using System.Threading.Tasks;
using MailKit.Security;

namespace K9.SharedLibrary.Helpers
{
    // Optional sequential-send capability; existing IMailer implementations remain compatible.
    public interface IBatchMailer
    {
        IMailerBatch CreateBatch();
    }

    public interface IMailerBatch : global::System.IDisposable
    {
        void SendEmail(string subject, string body, string recipientEmailAddress, string recipientDisplayName,
            string fromEmailAddress, string fromDisplayName, bool isHtml = true);
    }

    public interface IMailer
    {
        void SendEmail(string subject, string body, string recipientEmailAddress, string recipientDisplayName,
            bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null);

        void SendEmail(string subject, string body, string recipientEmailAddress, string recipientDisplayName, string fromEmailAddress, string fromDisplayName, bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null);

        Task SendEmailAsync(string subject, string body, string recipientEmailAddress, string recipientDisplayName, string fromEmailAddress = "", string fromDisplayName = "", bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null);
    }
}

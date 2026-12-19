using K9.SharedLibrary.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using System.Threading.Tasks;

namespace K9.SharedLibrary.Helpers
{
    public class Mailer : IMailer
    {
        private readonly SmtpConfiguration _config;

        public Mailer(IOptions<SmtpConfiguration> config)
        {
            _config = config.Value;
        }

        public void SendEmail(string subject, string body, string recipientEmailAddress, string recipientDisplayName, bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null)
        {
            SendEmail(subject, body, recipientEmailAddress, recipientDisplayName, _config.SmtpFromEmailAddress,
                _config.SmtpFromDisplayName, isHtml, socketOptions, port);
        }

        public void SendEmail(string subject, string body, string recipientEmailAddress, string recipientDisplayName, string fromEmailAddress, string fromDisplayName, bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null)
        {
            var message = CreateMessage(subject, body, recipientEmailAddress, recipientDisplayName,
                fromEmailAddress, fromDisplayName, isHtml);

            using (var client = new SmtpClient())
            {
                client.Connect(_config.SmtpServer, port.HasValue ? port.Value : _config.SmtpPort, socketOptions);
                client.Authenticate(_config.SmtpUserId, _config.SmtpPassword);

                client.Send(message);
                client.Disconnect(true);
            }
        }

        public async Task SendEmailAsync(string subject, string body, string recipientEmailAddress, string recipientDisplayName, string fromEmailAddress = "", string fromDisplayName = "", bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null)
        {
            var message = CreateMessage(subject, body, recipientEmailAddress, recipientDisplayName,
                string.IsNullOrWhiteSpace(fromEmailAddress) ? _config.SmtpFromEmailAddress : fromEmailAddress,
                string.IsNullOrWhiteSpace(fromDisplayName) ? _config.SmtpFromDisplayName : fromDisplayName, isHtml);

            using (var client = new SmtpClient())
            {
                await client.ConnectAsync(_config.SmtpServer, port.HasValue ? port.Value : _config.SmtpPort, socketOptions).ConfigureAwait(false);
                await client.AuthenticateAsync(_config.SmtpUserId, _config.SmtpPassword).ConfigureAwait(false);

                await client.SendAsync(message).ConfigureAwait(false);
                await client.DisconnectAsync(true).ConfigureAwait(false);
            }
        }

        private static MimeMessage CreateMessage(string subject, string body, string recipientEmailAddress, string recipientDisplayName,
            string fromEmailAddress, string fromDisplayName, bool isHtml)
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(fromDisplayName, fromEmailAddress));
            message.To.Add(new MailboxAddress(recipientDisplayName, recipientEmailAddress));
            message.Subject = subject;

            var bodyBuilder = new BodyBuilder();
            if (isHtml)
                bodyBuilder.HtmlBody = body;
            else
                bodyBuilder.TextBody = body;

            message.Body = bodyBuilder.ToMessageBody();
            return message;
        }
        
    }
}

using K9.SharedLibrary.Helpers;
using K9.SharedLibrary.Models;
using MailKit.Security;
using MimeKit;
using System.Reflection;
using Xunit;

namespace K9.WebApplication.Tests.Unit.Services
{
    public class MailerTransportTests
    {
        [Theory]
        [InlineData("", false, 0)]
        [InlineData(", \"SmtpRequireTls\": true, \"SmtpMaxMessagesPerSecond\": 2", true, 2)]
        public void SmtpConfigurationSupportsOptionalSettings(string additional, bool requireTls, int rate)
        {
            var json = "{\"SmtpConfiguration\": {\"SmtpServer\": \"smtp.example.com\", \"SmtpPort\": 587," +
                       "\"SmtpUserId\": \"user\", \"SmtpPassword\": \"test\", \"SmtpFromEmailAddress\": \"sender@example.com\"," +
                       "\"SmtpFromDisplayName\": \"NineStar\"" + additional + "}}";

            var config = ConfigHelper.GetConfiguration<SmtpConfiguration>(json).Value;

            Assert.Equal("smtp.example.com", config.SmtpServer);
            Assert.Equal(587, config.SmtpPort);
            Assert.Equal(requireTls, config.SmtpRequireTls);
            Assert.Equal(rate, config.SmtpMaxMessagesPerSecond);
        }

        [Theory]
        [InlineData(false, SecureSocketOptions.Auto, 587, SecureSocketOptions.Auto)]
        [InlineData(true, SecureSocketOptions.Auto, 587, SecureSocketOptions.StartTls)]
        [InlineData(true, SecureSocketOptions.StartTlsWhenAvailable, 587, SecureSocketOptions.StartTls)]
        [InlineData(true, SecureSocketOptions.None, 465, SecureSocketOptions.SslOnConnect)]
        [InlineData(true, SecureSocketOptions.SslOnConnect, 2465, SecureSocketOptions.SslOnConnect)]
        public void TlsRequirementCannotFallBackToPlaintext(bool requireTls, SecureSocketOptions requested, int port,
            SecureSocketOptions expected)
        {
            var mailer = new Mailer(new Options<SmtpConfiguration>(new SmtpConfiguration { SmtpRequireTls = requireTls }));
            var method = typeof(Mailer).GetMethod("ResolveSocketOptions", BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.Equal(expected, (SecureSocketOptions)method.Invoke(mailer, new object[] { requested, port }));
        }

        [Fact]
        public void PlainTextPreservesActionUrlsAndOmitsHeadAndScripts()
        {
            var html = "<html><head><style>secret-style</style></head><body><p>Hello &amp; welcome</p>" +
                       "<p><a href='https://example.com/activate?a=1&amp;b=2'>Activate</a></p>" +
                       "<script>secret-script</script><a href='https://example.com/unsubscribe'>Unsubscribe</a></body></html>";

            var text = HtmlEmailText.ToPlainText(html);

            Assert.Contains("Hello & welcome", text);
            Assert.Contains("Activate (https://example.com/activate?a=1&b=2)", text);
            Assert.Contains("Unsubscribe (https://example.com/unsubscribe)", text);
            Assert.DoesNotContain("secret-style", text);
            Assert.DoesNotContain("secret-script", text);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void MessageUsesRequestedBodyFormat(bool isHtml)
        {
            var body = isHtml ? "<p>Hello</p>" : "Hello";
            var method = typeof(Mailer).GetMethod("CreateMessage", BindingFlags.Static | BindingFlags.NonPublic);
            var message = (MimeMessage)method.Invoke(null, new object[]
            {
                "Subject", body, "recipient@example.com", "Recipient", "sender@example.com", "NineStar", isHtml
            });

            Assert.Equal("Hello", message.TextBody);
            if (isHtml)
                Assert.Equal(body, message.HtmlBody);
            else
                Assert.Null(message.HtmlBody);
        }
    }
}

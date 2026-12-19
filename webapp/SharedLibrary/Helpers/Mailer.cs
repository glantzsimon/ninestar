using K9.SharedLibrary.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using NLog;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace K9.SharedLibrary.Helpers
{
    public class Mailer : IMailer, IBatchMailer
    {
        private readonly SmtpConfiguration _config;
        private static readonly ILogger Logger = LogManager.GetCurrentClassLogger();
        private static readonly SemaphoreSlim SendGate = new SemaphoreSlim(1, 1);
        private static long _lastSendAttempt;

        public Mailer(IOptions<SmtpConfiguration> config)
        {
            _config = config.Value;
            if (_config.SmtpMaxMessagesPerSecond < 0)
                throw new ArgumentOutOfRangeException(nameof(config), "SmtpMaxMessagesPerSecond cannot be negative.");
        }

        public void SendEmail(string subject, string body, string recipientEmailAddress, string recipientDisplayName, bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null)
        {
            SendEmail(subject, body, recipientEmailAddress, recipientDisplayName, _config.SmtpFromEmailAddress,
                _config.SmtpFromDisplayName, isHtml, socketOptions, port);
        }

        public void SendEmail(string subject, string body, string recipientEmailAddress, string recipientDisplayName, string fromEmailAddress, string fromDisplayName, bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null)
        {
            using (var batch = new SmtpBatch(this, socketOptions, port ?? _config.SmtpPort))
            {
                batch.SendEmail(subject, body, recipientEmailAddress, recipientDisplayName,
                    fromEmailAddress, fromDisplayName, isHtml);
            }
        }

        public IMailerBatch CreateBatch()
        {
            return new SmtpBatch(this, SecureSocketOptions.Auto, _config.SmtpPort);
        }

        public async Task SendEmailAsync(string subject, string body, string recipientEmailAddress, string recipientDisplayName, string fromEmailAddress = "", string fromDisplayName = "", bool isHtml = true, SecureSocketOptions socketOptions = SecureSocketOptions.Auto, int? port = null)
        {
            var message = CreateMessage(subject, body, recipientEmailAddress, recipientDisplayName,
                string.IsNullOrWhiteSpace(fromEmailAddress) ? _config.SmtpFromEmailAddress : fromEmailAddress,
                string.IsNullOrWhiteSpace(fromDisplayName) ? _config.SmtpFromDisplayName : fromDisplayName, isHtml);

            var client = new SmtpClient();
            var accepted = false;
            try
            {
                var smtpPort = port ?? _config.SmtpPort;
                await client.ConnectAsync(_config.SmtpServer, smtpPort, ResolveSocketOptions(socketOptions, smtpPort)).ConfigureAwait(false);
                await client.AuthenticateAsync(_config.SmtpUserId, _config.SmtpPassword).ConfigureAwait(false);

                await SendMessageAsync(client, message).ConfigureAwait(false);
                accepted = true;
            }
            finally
            {
                // Cleanup must never turn an accepted message into a send failure.
                try
                {
                    if (client.IsConnected)
                        await client.DisconnectAsync(accepted).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "SMTP disconnect failed.");
                }
                finally
                {
                    DisposeClient(client);
                }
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
            {
                bodyBuilder.HtmlBody = body;
                try
                {
                    bodyBuilder.TextBody = HtmlEmailText.ToPlainText(body);
                }
                catch (Exception ex)
                {
                    // A malformed HTML alternative must not prevent the original HTML email.
                    Logger.Warn("Could not generate plain-text email alternative: {0}", ex.GetType().Name);
                }
            }
            else
                bodyBuilder.TextBody = body;

            message.Body = bodyBuilder.ToMessageBody();
            return message;
        }

        private SecureSocketOptions ResolveSocketOptions(SecureSocketOptions socketOptions, int port)
        {
            if (!_config.SmtpRequireTls)
                return socketOptions;

            if (socketOptions == SecureSocketOptions.SslOnConnect || socketOptions == SecureSocketOptions.StartTls)
                return socketOptions;

            return port == 465 || port == 2465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        }

        private int GetRateDelayMilliseconds()
        {
            if (_lastSendAttempt == 0)
                return 0;

            var interval = 1000.0 / _config.SmtpMaxMessagesPerSecond;
            var elapsed = (Stopwatch.GetTimestamp() - _lastSendAttempt) * 1000.0 / Stopwatch.Frequency;
            return (int)Math.Max(0, Math.Ceiling(interval - elapsed));
        }

        private void SendMessage(SmtpClient client, MimeMessage message)
        {
            if (_config.SmtpMaxMessagesPerSecond == 0)
            {
                client.Send(message);
                return;
            }

            SendGate.Wait();
            try
            {
                var delay = GetRateDelayMilliseconds();
                if (delay > 0)
                    Thread.Sleep(delay);

                _lastSendAttempt = Stopwatch.GetTimestamp();
                client.Send(message);
            }
            finally
            {
                SendGate.Release();
            }
        }

        private async Task SendMessageAsync(SmtpClient client, MimeMessage message)
        {
            if (_config.SmtpMaxMessagesPerSecond == 0)
            {
                await client.SendAsync(message).ConfigureAwait(false);
                return;
            }

            await SendGate.WaitAsync().ConfigureAwait(false);
            try
            {
                var delay = GetRateDelayMilliseconds();
                if (delay > 0)
                    await Task.Delay(delay).ConfigureAwait(false);

                _lastSendAttempt = Stopwatch.GetTimestamp();
                await client.SendAsync(message).ConfigureAwait(false);
            }
            finally
            {
                SendGate.Release();
            }
        }

        private static void DisposeClient(SmtpClient client)
        {
            try
            {
                client.Dispose();
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "SMTP client disposal failed.");
            }
        }

        private sealed class SmtpBatch : IMailerBatch, global::System.IDisposable
        {
            private readonly Mailer _owner;
            private readonly SecureSocketOptions _socketOptions;
            private readonly int _port;
            private SmtpClient _client;
            private bool _disposed;

            public SmtpBatch(Mailer owner, SecureSocketOptions socketOptions, int port)
            {
                _owner = owner;
                _socketOptions = socketOptions;
                _port = port;
            }

            public void SendEmail(string subject, string body, string recipientEmailAddress, string recipientDisplayName,
                string fromEmailAddress, string fromDisplayName, bool isHtml = true)
            {
                if (_disposed)
                    throw new ObjectDisposedException(nameof(SmtpBatch));

                var message = CreateMessage(subject, body, recipientEmailAddress, recipientDisplayName,
                    fromEmailAddress, fromDisplayName, isHtml);

                try
                {
                    if (_client == null || !_client.IsConnected || !_client.IsAuthenticated)
                    {
                        CloseClient(false);
                        _client = new SmtpClient();
                        _client.Connect(_owner._config.SmtpServer, _port, _owner.ResolveSocketOptions(_socketOptions, _port));
                        _client.Authenticate(_owner._config.SmtpUserId, _owner._config.SmtpPassword);
                    }

                    _owner.SendMessage(_client, message);
                }
                catch
                {
                    // Reconnect for the next message, but never retry this one inside the transport.
                    CloseClient(false);
                    throw;
                }
            }

            public void Dispose()
            {
                _disposed = true;
                CloseClient(true);
            }

            private void CloseClient(bool quit)
            {
                var client = _client;
                _client = null;
                if (client == null)
                    return;

                try
                {
                    if (client.IsConnected)
                        client.Disconnect(quit);
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "SMTP disconnect failed.");
                }
                finally
                {
                    DisposeClient(client);
                }
            }
        }
    }
}

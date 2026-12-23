using K9.Base.DataAccessLayer.Models;
using K9.DataAccessLayer.Enums;
using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Extensions;
using K9.SharedLibrary.Helpers;
using K9.SharedLibrary.Models;
using K9.WebApplication.Config;
using K9.WebApplication.Exceptions;
using MailKit.Net.Smtp;
using NLog;
using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace K9.WebApplication.Services
{
    public class EmailQueueService : IEmailQueueService
    {
        private static readonly int[] RetryDelayMinutes = { 10, 30, 120, 360 };
        private const int MaxFailedAttempts = 5;
        private const int MaxOverdueDays = 7;
        private const int MaxQueueAgeDays = 30;

        private readonly IRepository<EmailQueueItem> _emailQueueItemsRepository;
        private readonly IRepository<User> _usersRepository;
        private readonly IRepository<Contact> _contactsRepository;
        private readonly IRepository<MembershipOption> _membershipOptionsRepository;
        private readonly IRepository<UserMembership> _userMembershipsRepository;
        private readonly IRepository<EmailTemplate> _emailTemplatesRepository;
        private readonly IRepository<SystemSetting> _systemSettingsRepository;
        private readonly ILogger _logger;
        private readonly SmtpConfiguration _smtpConfig;
        private readonly IMailer _mailer;
        private readonly DefaultValuesConfiguration _defaultConfig;

        public EmailQueueService(IRepository<EmailQueueItem> emailQueueItemsRepository, IRepository<User> usersRepository, IRepository<Contact> contactsRepository, IRepository<MembershipOption> membershipOptionsRepository, IRepository<UserMembership> userMembershipsRepository, IRepository<EmailTemplate> emailTemplatesRepository, IRepository<SystemSetting> systemSettingsRepository, ILogger logger, IOptions<DefaultValuesConfiguration> defaultConfig, IOptions<SmtpConfiguration> smtpConfig, IMailer mailer)
        {
            _emailQueueItemsRepository = emailQueueItemsRepository;
            _usersRepository = usersRepository;
            _contactsRepository = contactsRepository;
            _membershipOptionsRepository = membershipOptionsRepository;
            _userMembershipsRepository = userMembershipsRepository;
            _emailTemplatesRepository = emailTemplatesRepository;
            _systemSettingsRepository = systemSettingsRepository;
            _logger = logger;
            _smtpConfig = smtpConfig.Value;
            _mailer = mailer;
            _defaultConfig = defaultConfig.Value;
        }

        public void AddEmailToQueue(int emailTemplateId, string recipientEmailAddress, string subject, string body, EEmailType type = EEmailType.General, TimeSpan? scheduledOn = null)
        {
            var contact = _contactsRepository.Find(e => e.EmailAddress == recipientEmailAddress).FirstOrDefault();
            if (contact == null)
            {
                _logger.Log(LogLevel.Error, $"EmailQueueService => AddEmailToQueue => Contact not found: {recipientEmailAddress}");
                throw new Exception("Contact not found");
            }

            AddEmailToQueueForContact(emailTemplateId, contact.Id, subject, body, type, scheduledOn);
        }

        public void AddEmailToQueueForContact(int emailTemplateId, int contactId, string subject, string body, EEmailType type = EEmailType.General, TimeSpan? scheduledOn = null)
        {
            var contact = _contactsRepository.Find(contactId);
            if (contact == null)
            {
                _logger.Log(LogLevel.Error, $"EmailQueueService => AddEmailToQueueForContact => Contact not found. ContactId: {contactId}");
                throw new Exception("Contact not found");
            }

            AddEmailToQueue(emailTemplateId, null, contactId, subject, body, type, scheduledOn);
        }

        public void AddEmailToQueueForUser(int emailTemplateId, int userId, string subject, string body, EEmailType type = EEmailType.General, TimeSpan? scheduledOn = null, bool isTest = false)
        {
            var user = _usersRepository.Find(userId);
            if (user == null)
            {
                _logger.Log(LogLevel.Error, $"EmailQueueService => AddEmailToQueueForUser => User not found. UserId: {userId}");
                throw new Exception("User not found");
            }

            AddEmailToQueue(emailTemplateId, userId, null, subject, body, type, scheduledOn, isTest);
        }

        public void SendEmailImmediatelyForUser(int emailTemplateId, int userId, string subject, string body, EEmailType type = EEmailType.General)
        {
            var user = _usersRepository.Find(userId);
            if (user == null)
            {
                _logger.Error($"EmailQueueService => SendEmailImmediatelyForUser => User not found. UserId: {userId}");
                throw new Exception("User not found");
            }

            // Direct sends are recorded as completed attempts, never as pending queue work.
            var item = new EmailQueueItem
            {
                Name = Guid.NewGuid().ToString(),
                Type = type,
                UserId = userId,
                EmailTemplateId = emailTemplateId,
                Subject = subject,
                Body = body,
                IsProcessed = true
            };

            try
            {
                _mailer.SendEmail(subject, body, user.EmailAddress, user.FullName,
                    _smtpConfig.SmtpFromEmailAddress, _smtpConfig.SmtpFromDisplayName);
                item.SentOn = DateTime.Now;
                item.Result = "Success";
            }
            catch (Exception ex)
            {
                item.FailedAttemptCount = 1;
                item.Result = $"Direct send failed: {ex.GetFullErrorMessage()}";
                RecordDirectSend(item);
                throw;
            }

            RecordDirectSend(item);
        }

        private void RecordDirectSend(EmailQueueItem item)
        {
            try
            {
                _emailQueueItemsRepository.Create(item);
            }
            catch (Exception ex)
            {
                // A history write failure must not trigger another SMTP attempt or mask an SMTP error.
                _logger.Error($"EmailQueueService => RecordDirectSend => Could not record direct send outcome for template {item.EmailTemplateId}, UserId {item.UserId}, SentOn {item.SentOn}: {ex.GetFullErrorMessage()}");
            }
        }

        public void ProcessQueue()
        {
            var systemSettings = _systemSettingsRepository.List().FirstOrDefault() ?? new SystemSetting();
            if (!systemSettings.IsPausedEmailJobQueue)
            {
                var now = DateTime.Now;
                var emailsToSend = _emailQueueItemsRepository.Find(e =>
                        !e.IsProcessed &&
                        !e.SentOn.HasValue &&
                        ((e.ScheduledOn.HasValue && e.ScheduledOn.Value <= now) || !e.ScheduledOn.HasValue))
                    .OrderBy(e => e.Id)
                    .Take(_defaultConfig.EmailQueueMaxBatchSize)
                    .Select(e =>
                    {
                        if (e.UserId.HasValue)
                        {
                            e.User = _usersRepository.Find(u => u.Id == e.UserId).FirstOrDefault();
                        }
                        else if (e.ContactId.HasValue)
                        {
                            e.Contact = _contactsRepository.Find(c => c.Id == e.ContactId).FirstOrDefault();
                        }

                        return e;
                    })
                    .ToList();

                _logger.Log(LogLevel.Info,
                    $"EmailQueueService => ProcessQueue => Sending {emailsToSend.Count} emails => Batch Size: {_defaultConfig.EmailQueueMaxBatchSize}");

                using (var batch = (_mailer as IBatchMailer)?.CreateBatch())
                {
                    foreach (var emailQueueItem in emailsToSend)
                    {
                        try
                        {
                            var expiryReason = GetExpiryReason(emailQueueItem, DateTime.Now);
                            if (expiryReason != null)
                            {
                                _logger.Info($"EmailQueueService => ProcessQueue => {expiryReason} => mailId: {emailQueueItem.Id}");
                                MarkEmailAsProcessed(emailQueueItem, expiryReason);
                                continue;
                            }

                            if (!emailQueueItem.UserId.HasValue && !emailQueueItem.ContactId.HasValue)
                            {
                                var error =
                                    "EmailQueueService => ProcessQueue => Email cannot be sent. Both contactId and userId are null";
                                _logger.Error(error);
                                MarkEmailAsProcessed(emailQueueItem, error);
                                continue;
                            }

                            if (emailQueueItem.UserId.HasValue)
                            {
                                if (emailQueueItem.User == null)
                                {
                                    var error =
                                        $"EmailQueueService => ProcessQueue => User not found: UserId {emailQueueItem.UserId}";
                                    _logger.Error(error);
                                    MarkEmailAsProcessed(emailQueueItem, error);
                                    continue;
                                }

                                if (emailQueueItem.User.IsUnsubscribed)
                                {
                                    var resultText =
                                        $"EmailQueueService => ProcessQueue => User with UserId {emailQueueItem.UserId} has unsubscribed. Cannot send email: {emailQueueItem.Subject}";
                                    _logger.Info(resultText);
                                    MarkEmailAsProcessed(emailQueueItem, resultText);
                                    continue;
                                }

                                if (emailQueueItem.Type == EEmailType.MembershipPromotion)
                                {
                                    var userMemberships = _userMembershipsRepository
                                        .Find(e => e.UserId == emailQueueItem.UserId)
                                        .Select(e =>
                                        {
                                            e.MembershipOption = _membershipOptionsRepository
                                                .Find(o => o.Id == e.MembershipOptionId).FirstOrDefault();
                                            return e;
                                        })
                                        .Where(e => e.IsActive)
                                        .ToList();

                                    var maxSubscriptionType = userMemberships.Select(e => e.MembershipOption.SubscriptionType)
                                        .DefaultIfEmpty(MembershipOption.ESubscriptionType.Free).Max();
                                    if (maxSubscriptionType > MembershipOption.ESubscriptionType.Free)
                                    {
                                        var resultText =
                                            $"EmailQueueService => ProcessQueue => User with UserId {emailQueueItem.UserId} has already upgraded their membership to {maxSubscriptionType.ToString().SplitOnCapitalLetter()}. Cannot send email: {emailQueueItem.Subject}";
                                        _logger.Info(resultText);
                                        MarkEmailAsProcessed(emailQueueItem, resultText);
                                        continue;
                                    }
                                }
                            }
                            else if (emailQueueItem.ContactId.HasValue)
                            {
                                if (emailQueueItem.Contact == null)
                                {
                                    var error =
                                        $"EmailQueueService => ProcessQueue => Contact not found: ContactId {emailQueueItem.ContactId}";
                                    _logger.Error(error);
                                    MarkEmailAsProcessed(emailQueueItem, error);
                                    continue;
                                }

                                if (emailQueueItem.Contact.IsUnsubscribed)
                                {
                                    var resultText =
                                        $"EmailQueueService => ProcessQueue => Contact with ContactId {emailQueueItem.ContactId} has unsubscribed. Cannot send email: {emailQueueItem.Subject}";
                                    _logger.Info(resultText);
                                    MarkEmailAsProcessed(emailQueueItem, resultText);
                                    continue;
                                }
                            }

                            SendEmail(emailQueueItem, batch);
                        }
                        catch (Exception ex)
                        {
                            var fullErrorMessage = ex.GetFullErrorMessage();

                            var error =
                                $"EmailQueueService => ProcessQueue => Error sending mail with mailId: {emailQueueItem.Id} => {fullErrorMessage}";
                            _logger.Log(LogLevel.Error, error);

                            RecordFailedAttempt(emailQueueItem, error, IsPermanentRecipientFailure(ex, fullErrorMessage));

                            continue;
                        }

                        try
                        {
                            emailQueueItem.SentOn = DateTime.Now;
                            emailQueueItem.Result = "Success";
                            emailQueueItem.IsProcessed = true;
                            _emailQueueItemsRepository.Update(emailQueueItem);
                        }
                        catch (Exception e)
                        {
                            _logger.Log(LogLevel.Error,
                                $"EmailQueueService => ProcessQueue => Email sent but error updating mail with maildId: {emailQueueItem.Id} => Error: {e.GetFullErrorMessage()}");
                        }
                    }
                }
            }
        }

        private static string GetExpiryReason(EmailQueueItem email, DateTime now)
        {
            // ScheduledOn can move on retry. The creation-date limit prevents old campaigns
            // from becoming eligible again, while allowing the existing 22-day reminders.
            if (email.CreatedOn.HasValue && email.CreatedOn.Value <= now.AddDays(-MaxQueueAgeDays))
                return $"Expired: queued at least {MaxQueueAgeDays} days ago. Email not sent.";

            var dueOn = email.ScheduledOn ?? email.CreatedOn;
            if (!dueOn.HasValue)
                return "Expired: no creation or scheduled date available. Email not sent.";

            if (dueOn.Value <= now.AddDays(-MaxOverdueDays))
                return $"Expired: at least {MaxOverdueDays} days overdue. Email not sent.";

            return null;
        }

        private void RecordFailedAttempt(EmailQueueItem email, string error, bool permanentRecipientFailure)
        {
            try
            {
                email.FailedAttemptCount++;
                if (permanentRecipientFailure)
                {
                    email.Result = error;
                    email.IsProcessed = true;
                    email.ScheduledOn = null;
                }
                else if (email.FailedAttemptCount >= MaxFailedAttempts)
                {
                    // Retain the row and original SMTP error for operator review/requeue.
                    // A retry limit is not a hard bounce and must not unsubscribe the recipient.
                    email.Result = $"Retry limit reached after {email.FailedAttemptCount} failed attempts. {error}";
                    email.IsProcessed = true;
                    email.ScheduledOn = null;
                    _logger.Warn($"EmailQueueService => ProcessQueue => Retry limit reached for mailId: {email.Id}");
                }
                else
                {
                    email.Result = error;
                    email.ScheduledOn = DateTime.Now.AddMinutes(RetryDelayMinutes[email.FailedAttemptCount - 1]);
                }

                _emailQueueItemsRepository.Update(email);
            }
            catch (Exception e)
            {
                _logger.Log(LogLevel.Error,
                    $"EmailQueueService => ProcessQueue => Could not record failed attempt for mailId: {email.Id} => {e.GetFullErrorMessage()}");
            }
        }

        private static bool IsPermanentRecipientFailure(Exception exception, string fullErrorMessage)
        {
            if (exception is SmtpCommandException smtpException)
            {
                if (smtpException.ErrorCode != SmtpErrorCode.RecipientNotAccepted ||
                    (int)smtpException.StatusCode < 500 || (int)smtpException.StatusCode >= 600)
                {
                    return false;
                }

                // Only explicit permanent address failures are terminal. Policy, reputation
                // and authentication failures may clear after a provider/configuration change.
                return Regex.IsMatch(smtpException.Message, @"^\s*(?:\d{3}[\s-]+)?5\.1\.[136](?:\s|$)") ||
                    fullErrorMessage.IndexOf("mailbox unavailable or not local", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            // Preserve the legacy terminal mailbox error for non-MailKit exceptions.
            return fullErrorMessage.IndexOf("mailbox unavailable or not local", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void MarkEmailAsProcessed(EmailQueueItem email, string result)
        {
            try
            {
                email.Result = result;
                email.IsProcessed = true;
                _emailQueueItemsRepository.Update(email);
            }
            catch (Exception e)
            {
                _logger.Log(LogLevel.Error, $"EmailQueueService => ProcessQueue => MarkEmailAsProcessed: {email.Id} => Error: {e.GetFullErrorMessage()}");
            }
        }

        private void AddEmailToQueue(int emailTemplateId, int? userId, int? contactId, string subject, string body, EEmailType type, TimeSpan? scheduledOn, bool allowResend = false)
        {
            var _90DaysAgo = DateTime.Today.Subtract(TimeSpan.FromDays(90));

            if (!allowResend && _emailQueueItemsRepository.Exists(e =>
                    e.EmailTemplateId == emailTemplateId &&
                    ((e.UserId.HasValue && e.UserId == userId) || (e.ContactId.HasValue && e.ContactId == contactId)) &&
                    (!e.SentOn.HasValue || e.SentOn >= _90DaysAgo)))
            {
                var user = userId.HasValue ? _usersRepository.Find(userId.Value) : null;
                var contact = contactId.HasValue ? _contactsRepository.Find(contactId.Value) : null;
                var person = userId.HasValue ? $"user {user.FullName} (UserId {userId})" : $"contact {contact.FullName} (ContactId {contactId})";
                var emailTemplate = _emailTemplatesRepository.Find(emailTemplateId);
                var errorMessage = $"EmailQueueService => AddEmailToQueue => Email template '{emailTemplate.Name}' (Id {emailTemplateId}) has already been sent to {person} in the last 90 days";
                _logger.Log(LogLevel.Error, errorMessage);
                throw new EmailTemplateAlreadySentException(errorMessage);
            }

            _emailQueueItemsRepository.Create(new EmailQueueItem
            {
                Name = Guid.NewGuid().ToString(),
                Type = type,
                UserId = userId,
                ContactId = contactId,
                EmailTemplateId = emailTemplateId,
                Subject = subject,
                Body = body,
                ScheduledOn = scheduledOn.HasValue ? DateTime.Now.Add(scheduledOn.Value) : (DateTime?)null
            });
        }

        private void SendEmail(EmailQueueItem email, IMailerBatch batch)
        {
            if (batch != null)
                batch.SendEmail(email.Subject, email.Body, email.RecipientEmailAddress, email.RecipientName,
                    _smtpConfig.SmtpFromEmailAddress, _smtpConfig.SmtpFromDisplayName);
            else
                _mailer.SendEmail(email.Subject, email.Body, email.RecipientEmailAddress, email.RecipientName,
                    _smtpConfig.SmtpFromEmailAddress, _smtpConfig.SmtpFromDisplayName);
        }

    }
}
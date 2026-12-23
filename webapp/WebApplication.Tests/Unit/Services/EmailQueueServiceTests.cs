using K9.Base.DataAccessLayer.Models;
using K9.DataAccessLayer.Enums;
using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Helpers;
using K9.SharedLibrary.Models;
using K9.WebApplication.Config;
using K9.WebApplication.Exceptions;
using K9.WebApplication.Services;
using MailKit.Net.Smtp;
using MailKit.Security;
using Moq;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Xunit;

namespace K9.WebApplication.Tests.Unit.Services
{
    public class EmailQueueServiceTests
    {
        private readonly Mock<IRepository<EmailQueueItem>> _queue = new Mock<IRepository<EmailQueueItem>>();
        private readonly Mock<IRepository<User>> _users = new Mock<IRepository<User>>();
        private readonly Mock<IRepository<Contact>> _contacts = new Mock<IRepository<Contact>>();
        private readonly Mock<IRepository<MembershipOption>> _options = new Mock<IRepository<MembershipOption>>();
        private readonly Mock<IRepository<UserMembership>> _memberships = new Mock<IRepository<UserMembership>>();
        private readonly Mock<IRepository<EmailTemplate>> _templates = new Mock<IRepository<EmailTemplate>>();
        private readonly Mock<IRepository<SystemSetting>> _settings = new Mock<IRepository<SystemSetting>>();
        private readonly Mock<IMailer> _mailer = new Mock<IMailer>();
        private readonly Mock<IBatchMailer> _batchMailer;
        private readonly EmailQueueService _service;
        private readonly Contact _contact = new Contact { Id = 3, FullName = "Test Contact", EmailAddress = "contact@example.com" };
        private readonly User _user = new User { Id = 4, FirstName = "Test", LastName = "User", EmailAddress = "user@example.com" };
        private readonly List<EmailQueueItem> _items = new List<EmailQueueItem>();

        public EmailQueueServiceTests()
        {
            _batchMailer = _mailer.As<IBatchMailer>();
            _contacts.Setup(e => e.Find(_contact.Id)).Returns(_contact);
            _contacts.Setup(e => e.Find(It.IsAny<Expression<Func<Contact, bool>>>()))
                .Returns((Expression<Func<Contact, bool>> predicate) => new[] { _contact }.Where(predicate.Compile()).ToList());
            _users.Setup(e => e.Find(_user.Id)).Returns(_user);
            _users.Setup(e => e.Find(It.IsAny<Expression<Func<User, bool>>>()))
                .Returns((Expression<Func<User, bool>> predicate) => new[] { _user }.Where(predicate.Compile()).ToList());
            _templates.Setup(e => e.Find(1)).Returns(new EmailTemplate { Id = 1, Name = "Test template" });
            _queue.Setup(e => e.Exists(It.IsAny<Expression<Func<EmailQueueItem, bool>>>()))
                .Returns((Expression<Func<EmailQueueItem, bool>> predicate) => _items.Any(predicate.Compile()));
            _queue.Setup(e => e.Find(It.IsAny<Expression<Func<EmailQueueItem, bool>>>()))
                .Returns((Expression<Func<EmailQueueItem, bool>> predicate) => _items.Where(predicate.Compile()).ToList());
            _settings.Setup(e => e.List()).Returns(new List<SystemSetting> { new SystemSetting() });
            _memberships.Setup(e => e.Find(It.IsAny<Expression<Func<UserMembership, bool>>>()))
                .Returns(new List<UserMembership>());

            _service = new EmailQueueService(_queue.Object, _users.Object, _contacts.Object, _options.Object,
                _memberships.Object, _templates.Object, _settings.Object, new Mock<ILogger>().Object,
                new Options<DefaultValuesConfiguration>(new DefaultValuesConfiguration { EmailQueueMaxBatchSize = 10 }),
                new Options<SmtpConfiguration>(new SmtpConfiguration { SmtpFromEmailAddress = "sender@example.com", SmtpFromDisplayName = "NineStar" }),
                _mailer.Object);
        }

        [Fact]
        public void DifferentContactDoesNotBlockTemplateAndAddressOverloadPreservesSchedule()
        {
            _items.Add(new EmailQueueItem { EmailTemplateId = 1, ContactId = 99, SentOn = DateTime.Now });
            var before = DateTime.Now.AddMinutes(20);

            _service.AddEmailToQueue(1, _contact.EmailAddress, "Subject", "Body", EEmailType.General, TimeSpan.FromMinutes(20));

            var after = DateTime.Now.AddMinutes(20);
            _queue.Verify(e => e.Create(It.Is<EmailQueueItem>(item =>
                item.ContactId == _contact.Id && item.EmailTemplateId == 1 &&
                item.ScheduledOn >= before && item.ScheduledOn <= after)), Times.Once);
        }

        [Fact]
        public void SameContactStillCannotReceiveSameTemplateWithinWindow()
        {
            _items.Add(new EmailQueueItem { EmailTemplateId = 1, ContactId = _contact.Id, SentOn = DateTime.Now });

            Assert.Throws<EmailTemplateAlreadySentException>(() =>
                _service.AddEmailToQueueForContact(1, _contact.Id, "Subject", "Body"));
            _queue.Verify(e => e.Create(It.IsAny<EmailQueueItem>()), Times.Never);
        }

        [Fact]
        public void UserWithNoActiveMembershipCanReceivePromotion()
        {
            var item = AddPendingUserEmail(EEmailType.MembershipPromotion);

            _service.ProcessQueue();

            VerifySend(Times.Once());
            Assert.True(item.IsProcessed);
            Assert.True(item.SentOn.HasValue);
        }

        [Fact]
        public void ActivePaidMemberStillDoesNotReceiveUpgradePromotion()
        {
            var item = AddPendingUserEmail(EEmailType.MembershipPromotion);
            var option = new MembershipOption { Id = 2, SubscriptionType = MembershipOption.ESubscriptionType.MonthlyPlatinum };
            _options.Setup(e => e.Find(It.IsAny<Expression<Func<MembershipOption, bool>>>()))
                .Returns(new List<MembershipOption> { option });
            _memberships.Setup(e => e.Find(It.IsAny<Expression<Func<UserMembership, bool>>>()))
                .Returns(new List<UserMembership> {
                    new UserMembership { UserId = _user.Id, MembershipOptionId = 2,
                        StartsOn = DateTime.Today.AddDays(-1), EndsOn = DateTime.Today.AddDays(1) }
                });

            _service.ProcessQueue();

            VerifySend(Times.Never());
            Assert.True(item.IsProcessed);
            Assert.False(item.SentOn.HasValue);
        }

        [Theory]
        [InlineData(SmtpErrorCode.RecipientNotAccepted, 550, "5.1.1 User unknown", true)]
        [InlineData(SmtpErrorCode.RecipientNotAccepted, 550, "5.7.1 Blocked sender", false)]
        [InlineData(SmtpErrorCode.RecipientNotAccepted, 450, "4.2.0 Temporary failure", false)]
        [InlineData(SmtpErrorCode.SenderNotAccepted, 550, "5.1.1 Sender unknown", false)]
        public void OnlyPermanentRecipientAddressFailuresAreTerminal(SmtpErrorCode errorCode, int status, string message, bool terminal)
        {
            var item = AddPendingUserEmail(EEmailType.General);
            _mailer.Setup(e => e.SendEmail("Subject", "Body", _user.EmailAddress, It.IsAny<string>(),
                    "sender@example.com", "NineStar", true, SecureSocketOptions.Auto, null))
                .Throws(new SmtpCommandException(errorCode, (SmtpStatusCode)status, message));
            var before = DateTime.Now.AddMinutes(10);

            _service.ProcessQueue();

            Assert.Equal(1, item.FailedAttemptCount);
            Assert.Equal(terminal, item.IsProcessed);
            Assert.False(item.SentOn.HasValue);
            Assert.Contains(message, item.Result);
            if (terminal)
                Assert.False(item.ScheduledOn.HasValue);
            else
            {
                Assert.True(item.ScheduledOn.HasValue);
                Assert.InRange(item.ScheduledOn.Value, before, DateTime.Now.AddMinutes(10));
                _service.ProcessQueue();
                VerifySend(Times.Once());
            }
        }

        [Fact]
        public void QueueUsesOneBatchAndPersistsSuccessfulMessagesOnce()
        {
            var first = AddPendingUserEmail(EEmailType.General);
            var second = AddPendingUserEmail(EEmailType.General);
            second.Id = 2;
            var batch = new Mock<IMailerBatch>();
            _batchMailer.Setup(e => e.CreateBatch()).Returns(batch.Object);

            _service.ProcessQueue();

            _batchMailer.Verify(e => e.CreateBatch(), Times.Once);
            batch.Verify(e => e.SendEmail("Subject", "Body", _user.EmailAddress, It.IsAny<string>(),
                "sender@example.com", "NineStar", true), Times.Exactly(2));
            batch.Verify(e => e.Dispose(), Times.Once);
            VerifySend(Times.Never());
            _queue.Verify(e => e.Update(It.IsAny<EmailQueueItem>()), Times.Exactly(2));
            Assert.True(first.IsProcessed && first.SentOn.HasValue);
            Assert.True(second.IsProcessed && second.SentOn.HasValue);
        }

        [Fact]
        public void BatchFailureDefersOnlyFailedMessageAndContinues()
        {
            var first = AddPendingUserEmail(EEmailType.General);
            var second = AddPendingUserEmail(EEmailType.General);
            second.Id = 2;
            var batch = new Mock<IMailerBatch>();
            _batchMailer.Setup(e => e.CreateBatch()).Returns(batch.Object);
            var sends = 0;
            batch.Setup(e => e.SendEmail("Subject", "Body", _user.EmailAddress, It.IsAny<string>(),
                    "sender@example.com", "NineStar", true))
                .Callback(() =>
                {
                    if (++sends == 1)
                        throw new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, (SmtpStatusCode)450, "4.2.0 Temporary failure");
                });

            _service.ProcessQueue();

            Assert.Equal(2, sends);
            Assert.False(first.IsProcessed);
            Assert.False(first.SentOn.HasValue);
            Assert.True(first.ScheduledOn.HasValue);
            Assert.True(second.IsProcessed && second.SentOn.HasValue);
            batch.Verify(e => e.Dispose(), Times.Once);
        }

        [Fact]
        public void FailedAttemptsArePersistedWithIncreasingDelaysAndStopAtFive()
        {
            var item = AddPendingUserEmail(EEmailType.General);
            _mailer.Setup(e => e.SendEmail("Subject", "Body", _user.EmailAddress, It.IsAny<string>(),
                    "sender@example.com", "NineStar", true, SecureSocketOptions.Auto, null))
                .Throws(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, (SmtpStatusCode)550, "5.7.1 Blocked sender"));

            foreach (var delay in new[] { 10, 30, 120, 360 })
            {
                var previousCount = item.FailedAttemptCount;
                var before = DateTime.Now.AddMinutes(delay);
                _service.ProcessQueue();

                Assert.Equal(previousCount + 1, item.FailedAttemptCount);
                Assert.False(item.IsProcessed);
                Assert.False(item.SentOn.HasValue);
                Assert.True(item.ScheduledOn.HasValue);
                Assert.InRange(item.ScheduledOn.Value, before, DateTime.Now.AddMinutes(delay));
                _queue.Verify(e => e.Update(item), Times.Exactly(item.FailedAttemptCount));

                _service.ProcessQueue();
                VerifySend(Times.Exactly(item.FailedAttemptCount));

                // Simulate the next scheduled attempt without waiting.
                item.ScheduledOn = DateTime.Now.AddMinutes(-1);
            }

            _service.ProcessQueue();

            Assert.Equal(5, item.FailedAttemptCount);
            Assert.True(item.IsProcessed);
            Assert.False(item.SentOn.HasValue);
            Assert.False(item.ScheduledOn.HasValue);
            Assert.Contains("Retry limit reached", item.Result);
            Assert.Contains("5.7.1 Blocked sender", item.Result);
            Assert.False(_user.IsUnsubscribed);
            _queue.Verify(e => e.Update(item), Times.Exactly(5));

            _service.ProcessQueue();
            VerifySend(Times.Exactly(5));
        }

        [Fact]
        public void SuccessfulRetryRetainsFailedAttemptHistory()
        {
            var item = AddPendingUserEmail(EEmailType.General);
            item.FailedAttemptCount = 2;

            _service.ProcessQueue();

            Assert.Equal(2, item.FailedAttemptCount);
            Assert.True(item.IsProcessed && item.SentOn.HasValue);
            Assert.Equal("Success", item.Result);
            VerifySend(Times.Once());
        }

        [Fact]
        public void PermanentAddressFailureStopsImmediatelyAfterEarlierRetry()
        {
            var item = AddPendingUserEmail(EEmailType.General);
            item.FailedAttemptCount = 1;
            item.ScheduledOn = DateTime.Now.AddMinutes(-1);
            _mailer.Setup(e => e.SendEmail("Subject", "Body", _user.EmailAddress, It.IsAny<string>(),
                    "sender@example.com", "NineStar", true, SecureSocketOptions.Auto, null))
                .Throws(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, (SmtpStatusCode)550, "5.1.1 User unknown"));

            _service.ProcessQueue();

            Assert.Equal(2, item.FailedAttemptCount);
            Assert.True(item.IsProcessed);
            Assert.False(item.SentOn.HasValue);
            Assert.False(item.ScheduledOn.HasValue);
            Assert.DoesNotContain("Retry limit reached", item.Result);
            _service.ProcessQueue();
            VerifySend(Times.Once());
        }

        [Fact]
        public void DirectSendRecordsSuccessImmediatelyWithoutQueueRetry()
        {
            _queue.Setup(e => e.Create(It.IsAny<EmailQueueItem>()))
                .Callback<EmailQueueItem>(item => _items.Add(item));

            _service.SendEmailImmediatelyForUser(1, _user.Id, "Subject", "Body");
            _service.SendEmailImmediatelyForUser(1, _user.Id, "Subject", "Body");

            Assert.Equal(2, _items.Count);
            Assert.All(_items, item =>
            {
                Assert.Equal(1, item.EmailTemplateId);
                Assert.Equal(_user.Id, item.UserId);
                Assert.True(item.IsProcessed);
                Assert.True(item.SentOn.HasValue);
                Assert.Equal("Success", item.Result);
                Assert.False(item.ScheduledOn.HasValue);
                Assert.Equal(0, item.FailedAttemptCount);
            });
            _service.ProcessQueue();
            VerifySend(Times.Exactly(2));
        }

        [Fact]
        public void DirectSendRecordsFailureAndDoesNotRetry()
        {
            _queue.Setup(e => e.Create(It.IsAny<EmailQueueItem>()))
                .Callback<EmailQueueItem>(i => _items.Add(i));
            _mailer.Setup(e => e.SendEmail("Subject", "Body", _user.EmailAddress, It.IsAny<string>(),
                    "sender@example.com", "NineStar", true, SecureSocketOptions.Auto, null))
                .Throws(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, (SmtpStatusCode)450, "4.2.0 Temporary failure"));

            Assert.Throws<SmtpCommandException>(() =>
                _service.SendEmailImmediatelyForUser(1, _user.Id, "Subject", "Body", EEmailType.MembershipPromotion));

            var item = Assert.Single(_items);
            Assert.Equal(EEmailType.MembershipPromotion, item.Type);
            Assert.True(item.IsProcessed);
            Assert.False(item.SentOn.HasValue);
            Assert.False(item.ScheduledOn.HasValue);
            Assert.Equal(1, item.FailedAttemptCount);
            Assert.Contains("4.2.0 Temporary failure", item.Result);
            _service.ProcessQueue();
            VerifySend(Times.Once());
        }

        [Fact]
        public void DirectSendDoesNotRepeatSmtpWhenHistoryWriteFails()
        {
            _queue.Setup(e => e.Create(It.IsAny<EmailQueueItem>()))
                .Throws(new InvalidOperationException("Database unavailable"));

            _service.SendEmailImmediatelyForUser(1, _user.Id, "Subject", "Body");

            VerifySend(Times.Once());
        }

        [Theory]
        [InlineData(EEmailType.General, 60, -1)]
        [InlineData(EEmailType.General, 8, null)]
        [InlineData(EEmailType.General, 9, -8)]
        [InlineData(EEmailType.MembershipPromotion, 31, -1)]
        [InlineData(EEmailType.MembershipPromotion, 30, -8)]
        public void ExpiredQueuedEmailsAreRecordedWithoutSending(EEmailType type, int ageDays, int? scheduledDays)
        {
            var item = AddPendingUserEmail(type);
            item.CreatedOn = DateTime.Now.AddDays(-ageDays);
            item.ScheduledOn = scheduledDays.HasValue ? DateTime.Now.AddDays(scheduledDays.Value) : (DateTime?)null;
            var scheduledOn = item.ScheduledOn;
            item.FailedAttemptCount = 2;

            _service.ProcessQueue();
            _service.ProcessQueue();

            VerifySend(Times.Never());
            Assert.True(item.IsProcessed);
            Assert.False(item.SentOn.HasValue);
            Assert.StartsWith("Expired:", item.Result);
            Assert.Equal(2, item.FailedAttemptCount);
            Assert.Equal(scheduledOn, item.ScheduledOn);
            _queue.Verify(e => e.Update(item), Times.Once);
        }

        [Fact]
        public void UndatedQueueItemIsNotSent()
        {
            var item = AddPendingUserEmail(EEmailType.General);
            item.CreatedOn = null;

            _service.ProcessQueue();

            VerifySend(Times.Never());
            Assert.True(item.IsProcessed);
            Assert.False(item.SentOn.HasValue);
            Assert.Contains("no creation or scheduled date", item.Result);
        }

        [Fact]
        public void MembershipReminderScheduled22DaysAheadStillSendsWhenDue()
        {
            var item = AddPendingUserEmail(EEmailType.MembershipPromotion);
            item.CreatedOn = DateTime.Now.AddDays(-22);
            item.ScheduledOn = DateTime.Now.AddMinutes(-1);

            _service.ProcessQueue();

            VerifySend(Times.Once());
            Assert.True(item.IsProcessed && item.SentOn.HasValue);
        }

        [Fact]
        public void FutureScheduledEmailAndCompletedHistoryRemainUntouched()
        {
            var future = AddPendingUserEmail(EEmailType.MembershipPromotion);
            future.ScheduledOn = DateTime.Now.AddDays(22);
            var sent = AddPendingUserEmail(EEmailType.General);
            sent.Id = 2;
            sent.CreatedOn = DateTime.Now.AddYears(-1);
            sent.SentOn = sent.CreatedOn;
            var processed = AddPendingUserEmail(EEmailType.General);
            processed.Id = 3;
            processed.CreatedOn = sent.CreatedOn;
            processed.IsProcessed = true;

            _service.ProcessQueue();

            VerifySend(Times.Never());
            _queue.Verify(e => e.Update(It.IsAny<EmailQueueItem>()), Times.Never());
            Assert.False(future.IsProcessed);
        }

        private EmailQueueItem AddPendingUserEmail(EEmailType type)
        {
            var item = new EmailQueueItem { Id = 1, EmailTemplateId = 1, UserId = _user.Id, Type = type, Subject = "Subject", Body = "Body", CreatedOn = DateTime.Now };
            _items.Add(item);
            return item;
        }

        private void VerifySend(Times times)
        {
            _mailer.Verify(e => e.SendEmail("Subject", "Body", _user.EmailAddress, It.IsAny<string>(),
                "sender@example.com", "NineStar", true, SecureSocketOptions.Auto, null), times);
        }
    }
}

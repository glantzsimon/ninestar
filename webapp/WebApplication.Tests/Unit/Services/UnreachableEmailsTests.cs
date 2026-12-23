using K9.Base.DataAccessLayer.Models;
using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Models;
using K9.WebApplication.Packages;
using K9.WebApplication.Services;
using Moq;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Xunit;

namespace K9.WebApplication.Tests.Unit.Services
{
    public class UnreachableEmailsTests
    {
        private readonly Mock<INineStarKiBasePackage> _package = new Mock<INineStarKiBasePackage>();
        private readonly Mock<IRepository<User>> _users = new Mock<IRepository<User>>();
        private readonly Mock<IRepository<Contact>> _contacts = new Mock<IRepository<Contact>>();
        private readonly List<User> _userRecords = new List<User>();
        private readonly List<Contact> _contactRecords = new List<Contact>();
        private readonly ContactService _service;

        public UnreachableEmailsTests()
        {
            _package.SetupGet(e => e.UsersRepository).Returns(_users.Object);
            _package.SetupGet(e => e.ContactsRepository).Returns(_contacts.Object);
            _package.SetupGet(e => e.Logger).Returns(new Mock<ILogger>().Object);
            _users.Setup(e => e.Find(It.IsAny<Expression<Func<User, bool>>>()))
                .Returns((Expression<Func<User, bool>> predicate) => _userRecords.Where(predicate.Compile()).ToList());
            _contacts.Setup(e => e.Find(It.IsAny<Expression<Func<Contact, bool>>>()))
                .Returns((Expression<Func<Contact, bool>> predicate) => _contactRecords.Where(predicate.Compile()).ToList());
            _service = new ContactService(_package.Object);
        }

        [Fact]
        public void AllMatchingUserAndContactRecordsAreUnsubscribedWithoutDeletingThem()
        {
            var user = new User { Id = 1, Username = "member", EmailAddress = "Test@example.com" };
            var contact = new Contact { Id = 2, EmailAddress = "test@example.com" };
            var duplicate = new Contact { Id = 3, EmailAddress = "TEST@example.com" };
            _userRecords.Add(user);
            _contactRecords.AddRange(new[] { contact, duplicate });

            var result = Assert.Single(_service.UnsubscribeUnreachableEmails("test@example.com, TEST@example.com"));

            Assert.Equal(K9.Globalisation.Dictionary.UnreachableEmailsUpdated, result.Result);
            Assert.True(user.IsUnsubscribed && contact.IsUnsubscribed && duplicate.IsUnsubscribed);
            Assert.False(user.IsDeleted || contact.IsDeleted || duplicate.IsDeleted);
            _users.Verify(e => e.Update(user), Times.Once);
            _contacts.Verify(e => e.Update(contact), Times.Once);
            _contacts.Verify(e => e.Update(duplicate), Times.Once);
            _users.Verify(e => e.Delete(It.IsAny<int>()), Times.Never);
            _contacts.Verify(e => e.Delete(It.IsAny<int>()), Times.Never);

            Assert.Equal(K9.Globalisation.Dictionary.UnreachableEmailsAlreadyUnsubscribed,
                Assert.Single(_service.UnsubscribeUnreachableEmails("test@example.com")).Result);
            _users.Verify(e => e.Update(user), Times.Once);
            _contacts.Verify(e => e.Update(contact), Times.Once);
        }

        [Fact]
        public void InvalidMissingProtectedAndContactOnlyAddressesAreHandled()
        {
            var system = new User { Id = 1, Username = "SYSTEM", EmailAddress = "system@example.com" };
            var contact = new Contact { Id = 2, EmailAddress = "contact@example.com" };
            _userRecords.Add(system);
            _contactRecords.Add(contact);

            var results = _service.UnsubscribeUnreachableEmails("bad, missing@example.com\nSYSTEM@example.com contact@example.com");

            Assert.Equal(K9.Globalisation.Dictionary.ActivationRecoveryInvalid, results[0].Result);
            Assert.Equal(K9.Globalisation.Dictionary.UnreachableEmailsNotFound, results[1].Result);
            Assert.Equal(K9.Globalisation.Dictionary.UnreachableEmailsProtected, results[2].Result);
            Assert.Equal(K9.Globalisation.Dictionary.UnreachableEmailsUpdated, results[3].Result);
            Assert.False(system.IsUnsubscribed);
            Assert.True(contact.IsUnsubscribed);
            _users.Verify(e => e.Update(It.IsAny<User>()), Times.Never);
        }

        [Fact]
        public void BatchLimitIsCheckedBeforeAnyUpdates()
        {
            var input = string.Join(" ", Enumerable.Range(1, 101).Select(i => $"user{i}@example.com"));
            Assert.Throws<ArgumentException>(() => _service.UnsubscribeUnreachableEmails(input));
            _users.Verify(e => e.Update(It.IsAny<User>()), Times.Never);
            _contacts.Verify(e => e.Update(It.IsAny<Contact>()), Times.Never);
        }

        [Fact]
        public void AFailedAddressIsReportedAndOtherAddressesStillProcessed()
        {
            var first = new Contact { Id = 1, EmailAddress = "first@example.com" };
            var second = new Contact { Id = 2, EmailAddress = "second@example.com" };
            _contactRecords.AddRange(new[] { first, second });
            _contacts.Setup(e => e.Update(first)).Throws(new InvalidOperationException("Database failure"));

            var results = _service.UnsubscribeUnreachableEmails("first@example.com second@example.com");

            Assert.Equal(K9.Globalisation.Dictionary.UnreachableEmailsUpdateFailed, results[0].Result);
            Assert.Equal(K9.Globalisation.Dictionary.UnreachableEmailsUpdated, results[1].Result);
            _contacts.Verify(e => e.Update(second), Times.Once);
        }
    }
}

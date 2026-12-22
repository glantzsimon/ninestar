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
    public class ActivationRecoveryTests
    {
        private readonly Mock<INineStarKiBasePackage> _package = new Mock<INineStarKiBasePackage>();
        private readonly Mock<IRepository<User>> _users = new Mock<IRepository<User>>();
        private readonly Mock<IRepository<UserInfo>> _infos = new Mock<IRepository<UserInfo>>();
        private readonly Mock<IRepository<UserOTP>> _otps = new Mock<IRepository<UserOTP>>();
        private readonly Mock<IAuthentication> _auth = new Mock<IAuthentication>();
        private readonly Mock<IAccountMailerService> _mailer = new Mock<IAccountMailerService>();
        private readonly List<User> _records = new List<User>();
        private readonly AccountService _service;

        public ActivationRecoveryTests()
        {
            _package.SetupGet(e => e.UsersRepository).Returns(_users.Object);
            _package.SetupGet(e => e.UserInfosRepository).Returns(_infos.Object);
            _package.SetupGet(e => e.Authentication).Returns(_auth.Object);
            _package.SetupGet(e => e.Logger).Returns(new Mock<ILogger>().Object);
            _users.Setup(e => e.Find(It.IsAny<Expression<Func<User, bool>>>()))
                .Returns((Expression<Func<User, bool>> predicate) => _records.Where(predicate.Compile()).ToList());
            _infos.Setup(e => e.Find(It.IsAny<Expression<Func<UserInfo, bool>>>()))
                .Returns(new List<UserInfo>());
            _otps.Setup(e => e.Find(It.IsAny<Expression<Func<UserOTP, bool>>>()))
                .Returns(new List<UserOTP>());
            _service = new AccountService(_package.Object, _users.Object, null, null, _auth.Object,
                null, null, _mailer.Object, _otps.Object, null, null, null);
        }

        [Fact]
        public void MixedSeparatorsInvalidAddressesAndDuplicatesAreHandled()
        {
            var results = _service.RecoverActivations("a@example.com, A@example.com\ninvalid b@example.com\r\nc@example.com");
            Assert.Equal(4, results.Count);
            Assert.Equal(K9.Globalisation.Dictionary.ActivationRecoveryInvalid,
                results.Single(e => e.EmailAddress == "invalid").Result);
            _mailer.Verify(e => e.SendRegistrationRecoveryEmail(It.IsAny<string>()), Times.Exactly(3));
            _mailer.Verify(e => e.SendRegistrationRecoveryEmail("a@example.com"), Times.Once);
            _otps.Verify(e => e.Create(It.IsAny<UserOTP>()), Times.Never);
        }

        [Fact]
        public void ExistingActiveAndIncompleteAccountsAreNotSentRecoveryEmails()
        {
            _records.Add(new User { Id = 1, Username = "active", EmailAddress = "active@example.com" });
            _records.Add(new User { Id = 2, Username = "incomplete", EmailAddress = "incomplete@example.com" });
            _auth.Setup(e => e.IsConfirmed("active")).Returns(true);
            _auth.Setup(e => e.UserExists("incomplete")).Returns(true);

            var results = _service.RecoverActivations("active@example.com incomplete@example.com");

            Assert.Equal(K9.Globalisation.Dictionary.ActivationRecoveryAlreadyActive, results[0].Result);
            Assert.Equal(K9.Globalisation.Dictionary.ActivationRecoveryManualReview, results[1].Result);
            _mailer.Verify(e => e.SendRegistrationRecoveryEmail(It.IsAny<string>()), Times.Never);
            _mailer.Verify(e => e.SendActivationRecoveryEmail(It.IsAny<User>(), It.IsAny<UserOTP>()), Times.Never);
        }

        [Fact]
        public void CompletedUnactivatedRegistrationUsesNewOtp()
        {
            var user = new User { Id = 3, Username = "pending", EmailAddress = "pending@example.com" };
            _records.Add(user);
            _auth.Setup(e => e.UserExists("pending")).Returns(true);
            _infos.Setup(e => e.Find(It.IsAny<Expression<Func<UserInfo, bool>>>()))
                .Returns(new List<UserInfo> { new UserInfo { UserId = 3 } });
            var oldOtp = new UserOTP { UserId = 3 };
            _otps.Setup(e => e.Find(It.IsAny<Expression<Func<UserOTP, bool>>>()))
                .Returns(new List<UserOTP> { oldOtp });

            var result = Assert.Single(_service.RecoverActivations("pending@example.com"));

            Assert.Equal(K9.Globalisation.Dictionary.ActivationRecoveryActivationSent, result.Result);
            Assert.True(oldOtp.IsDeleted);
            _otps.Verify(e => e.Create(It.Is<UserOTP>(o => o.UserId == 3 && o.UniqueIdentifier != Guid.Empty)), Times.Once);
            _mailer.Verify(e => e.SendActivationRecoveryEmail(user, It.Is<UserOTP>(o => o.UserId == 3)), Times.Once);
        }

        [Fact]
        public void LargeBatchesAreRejectedBeforeSending()
        {
            var input = string.Join(" ", Enumerable.Range(1, 101).Select(i => $"user{i}@example.com"));
            Assert.Throws<ArgumentException>(() => _service.RecoverActivations(input));
            _mailer.Verify(e => e.SendRegistrationRecoveryEmail(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public void SendFailureDoesNotStopRemainingAddresses()
        {
            _mailer.Setup(e => e.SendRegistrationRecoveryEmail("first@example.com"))
                .Throws(new InvalidOperationException("SMTP failure"));
            var result = _service.RecoverActivations("first@example.com second@example.com");

            Assert.Equal(K9.Globalisation.Dictionary.ActivationRecoverySendFailed, result[0].Result);
            Assert.Equal(K9.Globalisation.Dictionary.ActivationRecoveryRegistrationSent, result[1].Result);
        }
    }
}

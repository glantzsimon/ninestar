using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Models;
using K9.WebApplication.Services;
using Moq;
using System.Collections.Generic;
using Xunit;

namespace K9.WebApplication.Tests.Unit.Services
{
    public class SystemSettingsServiceTests
    {
        [Fact]
        public void ReadReturnsCurrentPersistedSettingsOnEachCall()
        {
            var first = new SystemSetting { Id = 1, IsEnabledAlchemy = false };
            var updated = new SystemSetting { Id = 1, IsEnabledAlchemy = true };
            var repository = new Mock<IRepository<SystemSetting>>();
            repository.SetupSequence(r => r.List())
                .Returns(new List<SystemSetting> { first })
                .Returns(new List<SystemSetting> { updated });

            Assert.False(SystemSettingsService.Read(repository.Object).IsEnabledAlchemy);
            Assert.True(SystemSettingsService.Read(repository.Object).IsEnabledAlchemy);
        }

        [Fact]
        public void ReadUsesFirstRecordByIdAndDefaultsWhenMissing()
        {
            var repository = new Mock<IRepository<SystemSetting>>();
            repository.SetupSequence(r => r.List())
                .Returns(new List<SystemSetting> { new SystemSetting { Id = 2 }, new SystemSetting { Id = 1, IsEnabledAlchemy = true } })
                .Returns(new List<SystemSetting>());

            Assert.True(SystemSettingsService.Read(repository.Object).IsEnabledAlchemy);
            var defaults = SystemSettingsService.Read(repository.Object);
            Assert.False(defaults.IsEnabledAlchemy);
            Assert.False(defaults.IsSendMembershipUpgradeReminders);
            Assert.False(defaults.IsDisplayDetailedErrorsForSystemAccount);
            repository.Verify(r => r.List(), Times.Exactly(2));
        }
    }
}

using K9.Base.DataAccessLayer.Enums;
using K9.WebApplication.ViewModels.MobileApi;
using K9.SharedLibrary.Helpers;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Xunit;

namespace K9.WebApplication.Tests.Unit.Models
{
    public class MobileCalculationRequestTests
    {
        private static MobilePersonRequest Person() => new MobilePersonRequest
        {
            DateOfBirth = new DateTime(1979, 6, 16), TimeOfBirth = new TimeSpan(7, 0, 0),
            BirthTimeZoneId = "UTC", Gender = EGender.Male
        };

        [Fact]
        public void ProfileInputCombinesBirthTimeButPlannerInputKeepsItSeparate()
        {
            var request = Person();
            var full = request.ToPerson();
            var dateOnly = request.ToPerson(false);
            Assert.Equal(new DateTime(1979, 6, 16, 7, 0, 0), full.DateOfBirth);
            Assert.Equal(new DateTime(1979, 6, 16), dateOnly.DateOfBirth);
            Assert.Equal(request.TimeOfBirth, dateOnly.TimeOfBirth);
            Assert.Equal(DateTimeKind.Unspecified, full.DateOfBirth.Kind);
            Assert.Equal(new DateTime(1979, 6, 16), request.DateOfBirth.Value);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(24)]
        public void BirthTimeCannotSpillIntoAnAdjacentDay(int hour)
        {
            var person = Person();
            person.TimeOfBirth = TimeSpan.FromHours(hour);
            Assert.False(Validator.TryValidateObject(person, new ValidationContext(person), new List<ValidationResult>(), true));
        }

        [Fact]
        public void DateTimeBearingUtcSuffixCannotBeSilentlyReinterpretedAsLocal()
        {
            var request = new MobileCalculationRequest
            {
                Person = Person(), UserTimeZoneId = "UTC",
                SelectedDateTime = new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc)
            };
            Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true));
            request.SelectedDateTime = DateTime.SpecifyKind(request.SelectedDateTime.Value, DateTimeKind.Unspecified);
            Assert.True(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true));
        }

        [Fact]
        public void NestedMissingBirthDetailsAndUnknownZonesAreRejected()
        {
            var request = new MobileCalculationRequest { Person = Person(), UserTimeZoneId = "UTC" };
            request.Person.DateOfBirth = null;
            Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true));
            request.Person.DateOfBirth = new DateTime(1979, 6, 16);
            request.Person.BirthTimeZoneId = "Invalid/Zone";
            Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void MissingBirthTimeDefaultsToMidnight(string value)
        {
            Assert.True(DateTimeHelper.TryParseBirthTime(value, out var time));
            Assert.Equal(TimeSpan.Zero, time);
        }

        [Theory]
        [InlineData("07-30", 7, 30)]
        [InlineData("23:59", 23, 59)]
        public void BirthTimeAcceptsExistingFormats(string value, int hour, int minute)
        {
            Assert.True(DateTimeHelper.TryParseBirthTime(value, out var time));
            Assert.Equal(new TimeSpan(hour, minute, 0), time);
        }

        [Theory]
        [InlineData("invalid")]
        [InlineData("24-00")]
        [InlineData("-01:00")]
        public void InvalidBirthTimeIsRejected(string value)
        {
            Assert.False(DateTimeHelper.TryParseBirthTime(value, out _));
        }

        [Fact]
        public void BirthAndCurrentZonesConvertIndependently()
        {
            var birth = new DateTime(1979, 6, 16, 8, 0, 0, DateTimeKind.Unspecified);
            var tokyo = new DateTime(2026, 5, 15, 0, 30, 0, DateTimeKind.Unspecified);
            Assert.Equal(new DateTime(1979, 6, 16, 7, 0, 0, DateTimeKind.Utc),
                DateTimeHelper.ConvertToUT(birth, "Europe/London"));
            Assert.Equal(new DateTime(2026, 5, 14, 15, 30, 0, DateTimeKind.Utc),
                DateTimeHelper.ConvertToUT(tokyo, "Asia/Tokyo"));
        }

        [Fact]
        public void InvalidZonesDoNotSilentlyBecomeLondon()
        {
            Assert.False(DateTimeHelper.IsValidTimeZone("Invalid/Zone"));
            Assert.ThrowsAny<Exception>(() => DateTimeHelper.ConvertToUT(new DateTime(2026, 1, 1), "Invalid/Zone"));
        }

        [Fact]
        public void RepeatedDaylightSavingHourUsesStandardOffset()
        {
            var local = new DateTime(2026, 10, 25, 1, 30, 0, DateTimeKind.Unspecified);
            Assert.Equal(new DateTime(2026, 10, 25, 1, 30, 0, DateTimeKind.Utc),
                DateTimeHelper.ConvertToUT(local, "Europe/London"));
        }
    }
}

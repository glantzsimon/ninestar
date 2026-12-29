using K9.WebApplication.Models;
using K9.WebApplication.Services;
using System;
using System.Linq;
using Xunit;

namespace K9.WebApplication.Tests.Unit.Services
{
    public class NumerologyServiceTests
    {
        private readonly NumerologyService _service = new NumerologyService();

        [Theory]
        [InlineData(2026, 12, 29)]
        [InlineData(2026, 12, 31)]
        [InlineData(2027, 1, 1)]
        [InlineData(2028, 2, 29)]
        public void EveryBirthCodeHasOneCurrentMonthAndContinuousPlanner(int year, int month, int day)
        {
            var date = new DateTime(year, month, day);
            for (int i = 1; i <= 9; i++)
            {
                var person = new PersonModel { DateOfBirth = new DateTime(1979, 6, i) };
                var rows = _service.CalculateMonthlyPlannerCodes(person, date);
                Assert.Equal(12, rows.Count);
                var active = Assert.Single(rows.Where(e => e.IsCurrentOn(date)));
                Assert.Equal(0, active.Offset);
                for (int j = 1; j < rows.Count; j++)
                {
                    Assert.Equal(rows[j - 1].EndDate, rows[j].StartDate);
                    Assert.Equal(rows[j - 1].Offset + 1, rows[j].Offset);
                }
                foreach (var row in rows)
                {
                    var selected = _service.CalculateCurrentMonth(person, row.Offset, date);
                    Assert.Equal(row.NumerologyCode, selected.NumerologyCode);
                    Assert.Equal(row.StartDate, selected.StartDate);
                    Assert.Equal(row.EndDate, selected.EndDate);
                }
            }
        }

        [Fact]
        public void JanuaryForecastIsConsistentAcrossGregorianNewYear()
        {
            for (int i = 1; i <= 9; i++)
            {
                var person = new PersonModel { DateOfBirth = new DateTime(1979, 6, i) };
                var december = _service.CalculateCurrentMonth(person, 0, new DateTime(2026, 12, 31));
                var january = _service.CalculateCurrentMonth(person, 0, new DateTime(2027, 1, 1));
                Assert.Equal(december.NumerologyCode, january.NumerologyCode);
                Assert.Equal(december.StartDate, january.StartDate);
                Assert.Equal(december.EndDate, january.EndDate);
            }
        }

        [Fact]
        public void SharedTransitionDateBelongsToNextPeriodAndDailyRowsCoverWholeDay()
        {
            var boundary = new DateTime(2026, 12, 29);
            var previous = new NumerologyPlannerModel
            {
                StartDate = boundary.AddMonths(-1), EndDate = boundary
            };
            var next = new NumerologyPlannerModel
            {
                StartDate = boundary, EndDate = boundary.AddMonths(1)
            };
            Assert.True(previous.IsCurrentOn(boundary.AddDays(-1).AddHours(23)));
            Assert.False(previous.IsCurrentOn(boundary));
            Assert.True(next.IsCurrentOn(boundary.AddHours(23)));

            var daily = new NumerologyPlannerModel { StartDate = boundary, EndDate = boundary };
            Assert.True(daily.IsCurrentOn(boundary.AddHours(23)));
            Assert.False(daily.IsCurrentOn(boundary.AddDays(1)));
        }
    }
}

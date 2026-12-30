using System;
using System.Linq;
using TimeZoneConverter;

namespace K9.SharedLibrary.Helpers
{
    public class DateTimeHelper
    {

        public static string ValidateTimeZoneId(string value)
        {
            switch (value)
            {
                case "Africa/Juba":
                    return "E. Africa Standard Time";

                case "America/Dawson":
                case "America/Whitehorse":
                case "Canada/Yukon":
                    return "Pacific Standard Time";

                default:
                    return value;
            }
        }

        public static bool IsValidTimeZone(string timeZoneId)
        {
            if (string.IsNullOrWhiteSpace(timeZoneId)) return false;
            try
            {
                TZConvert.GetTimeZoneInfo(ValidateTimeZoneId(timeZoneId));
                return true;
            }
            catch (TimeZoneNotFoundException) { return false; }
            catch (InvalidTimeZoneException) { return false; }
            catch (ArgumentException) { return false; }
        }

        private static TimeZoneInfo GetTimeZone(string timeZoneId)
        {
            return string.IsNullOrWhiteSpace(timeZoneId)
                ? TimeZoneInfo.Utc
                : TZConvert.GetTimeZoneInfo(ValidateTimeZoneId(timeZoneId));
        }

        public static DateTime ConvertToLocaleDateTime(DateTime rawdateTime, string timeZoneId)
        {
            rawdateTime = DateTime.SpecifyKind(rawdateTime, DateTimeKind.Utc);
            TimeZoneInfo tz = GetTimeZone(timeZoneId);
            return TimeZoneInfo.ConvertTimeFromUtc(rawdateTime, tz);
        }

        public static DateTime ConvertToUT(DateTime rawDateTime, string timeZoneId)
        {
            if (rawDateTime.Kind == DateTimeKind.Utc)
                return rawDateTime;

            if (string.IsNullOrEmpty(timeZoneId))
                return DateTime.SpecifyKind(rawDateTime, DateTimeKind.Utc);

            TimeZoneInfo tz = GetTimeZone(timeZoneId);
            DateTime localTime = DateTime.SpecifyKind(rawDateTime, DateTimeKind.Unspecified);

            // Preserve the existing forward adjustment for a skipped DST hour.
            // Some zones have non-hour transitions, so advance until valid.
            if (tz.IsInvalidTime(localTime)) localTime = localTime.AddHours(1);
            for (int minutes = 0; tz.IsInvalidTime(localTime) && minutes < 1440; minutes++)
                localTime = localTime.AddMinutes(1);
            if (tz.IsInvalidTime(localTime))
                throw new ArgumentException("Invalid local time.", nameof(rawDateTime));

            // An unqualified wall-clock time in the autumn overlap is ambiguous.
            // Use the smaller (standard) offset consistently.
            if (tz.IsAmbiguousTime(localTime))
                return new DateTimeOffset(localTime, tz.GetAmbiguousTimeOffsets(localTime).Min()).UtcDateTime;

            return TimeZoneInfo.ConvertTimeToUtc(localTime, tz);
        }

        public static string ResolveTimeZone(string userInput)
        {
            if (string.IsNullOrWhiteSpace(userInput)) return "";
            string input = userInput.Trim().ToLowerInvariant();
            var allTimezones = TZConvert.KnownIanaTimeZoneNames;

            var exact = allTimezones.FirstOrDefault(tz => tz.Equals(input, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;

            // Try to find exact match by location part
            var match = allTimezones
                .FirstOrDefault(tz => tz.ToLowerInvariant().EndsWith("/" + input) ||
                                      tz.ToLowerInvariant().Contains("/" + input));

            if (match != null)
                return match;

            // If not found, try a softer match (anywhere in string)
            match = allTimezones
                .FirstOrDefault(tz => tz.ToLowerInvariant().Contains(input));

            return match ?? "";
        }

        public static bool TryParseBirthTime(string time, out TimeSpan result)
        {
            result = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(time)) return true;

            return TimeSpan.TryParse(time.Trim().Replace("-", ":"), out result)
                && result >= TimeSpan.Zero && result < TimeSpan.FromDays(1);
        }

        public static TimeSpan ParseTime(string time)
        {
            return string.IsNullOrEmpty(time) ? new TimeSpan() : TimeSpan.Parse(time.Replace("-", ":"));
        }
    }
}

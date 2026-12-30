using System;
using System.Web;

namespace K9.WebApplication.Services
{
    public static class CookieService
    {
        public const string ConsentCookie = "NineStarKi.CookieConsent";
        public const string ConsentVersion = "v1";

        public static bool Allows(int category)
        {
            var value = HttpContext.Current?.Request.Cookies[ConsentCookie]?.Value;
            return HasValidChoice(value) && ((value[3] - '0') & category) == category;
        }

        // The browser reads this preference before loading optional scripts.
        // Never infer consent from the legacy warning-dismissal cookie.
        public static bool HasValidChoice(string value)
        {
            return value != null && value.Length == 4 && value.StartsWith(ConsentVersion + ".", StringComparison.Ordinal)
                && value[3] >= '0' && value[3] <= '7';
        }
    }
}

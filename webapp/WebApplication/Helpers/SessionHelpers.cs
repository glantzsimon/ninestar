using K9.Base.DataAccessLayer.Enums;
using K9.Base.DataAccessLayer.Models;
using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Models;
using K9.WebApplication.Enums;
using K9.WebApplication.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using K9.DataAccessLayer.Enums;

namespace K9.WebApplication.Helpers
{
    public static class SessionHelper
    {
        public static List<UserPreference> UserPreferences
        {
            get
            {
                var session = HttpContext.Current?.Session;
                return session?[Constants.SessionConstants.UserPreferences]
                           as List<UserPreference>
                       ?? new List<UserPreference>();
            }
            set
            {
                var session = HttpContext.Current?.Session;
                if (session != null)
                    session[Constants.SessionConstants.UserPreferences] = value;
            }
        }

        public static object GetValue(string key, HttpContext httpContext = null)
        {
            httpContext = httpContext == null ? HttpContext.Current : httpContext;

            var pref = UserPreferences.FirstOrDefault(e => e.Key == key)?.GetValue();
            return pref ?? httpContext?.Session?[key];
        }

        public static string GetStringValue(string key, HttpContext httpContext = null)
        {
            return GetValue(key, httpContext)?.ToString();
        }

        public static bool GetBoolValue(string key, HttpContext httpContext = null)
        {
            object value = null;
            try
            {
                value = GetValue(key, httpContext);
            }
            catch (Exception e)
            {
            }
            bool.TryParse(value?.ToString() ?? "", out var boolValue);
            return boolValue;
        }

        public static void SetValue(string key, object value, HttpContext httpContext = null)
        {
            httpContext = httpContext == null ? HttpContext.Current : httpContext;
            httpContext.Session[key] = value;
        }

        public static int GetIntValue(string key, int? defaultValue = 0, HttpContext httpContext = null)
        {
            object value = null;
            try
            {
                value = GetValue(key, httpContext);
            }
            catch (Exception e)
            {
            }
            var stringValue = value?.ToString() ?? string.Empty;
            if (string.IsNullOrEmpty(stringValue))
            {
                return defaultValue ?? 0;
            }
            int.TryParse(stringValue, out var intValue);
            return intValue;
        }

        public static DateTime? GetDateTimeValue(string key, HttpContext httpContext = null)
        {
            var value = GetValue(key);
            var stringValue = value?.ToString() ?? string.Empty;
            if (DateTime.TryParse(stringValue, out var dateTimeValue))
            {
                return dateTimeValue;
            }
            return null;
        }

        public static bool GetBooleanValue(string key, HttpContext httpContext = null)
        {
            var value = GetValue(key, httpContext);
            var stringValue = value?.ToString() ?? string.Empty;
            if (bool.TryParse(stringValue, out var boolValue))
            {
                return boolValue;
            }
            return false;
        }

        public static ECalculatorType GetCurrentUserDefaultCalculatorType()
        {
            var intValue = GetIntValue(Constants.SessionConstants.DefaultCalculatorType, (int)ECalculatorType.Advanced);
            return (ECalculatorType)intValue;
        }

        public static bool GetBirthTimeIsKnown()
        {
            return GetBoolValue(Constants.SessionConstants.BirthTimeIsKnown);
        }

        public static EPanelView GetCurrentUserDefaultPanelView()
        {
            var intValue = GetIntValue(Constants.SessionConstants.DefaultPanelView, (int)EPanelView.SummaryView);
            return (EPanelView)intValue;
        }

        public static EPanelCycleView GetCurrentUserDefaultPanelCycleView()
        {
            var intValue = GetIntValue(Constants.SessionConstants.DefaultPanelCycleView, (int)EPanelCycleView.PersonalView);
            return (EPanelCycleView)intValue;
        }

        public static int GetEnergyDefaultDisplay()
        {
            return GetIntValue(Constants.SessionConstants.DefaultEnergyDisplay);
        }

        public static string GetDefaultTheme()
        {
            var theme = GetStringValue(Constants.SessionConstants.DefaultTheme);
            return string.IsNullOrEmpty(theme) ? "dark" : theme;
        }

        public static bool IsDarkTheme()
        {
            return GetDefaultTheme() == "dark";
        }

        public static string GetThemeImageSuffix()
        {
            var theme = GetDefaultTheme();
            return string.IsNullOrEmpty(theme) ? "" : $"-{theme.ToLower()}";
        }

        public static EHousesDisplay GetCurrentUserHousesDisplay()
        {
            return (EHousesDisplay)GetIntValue(Constants.SessionConstants.UserHousesDisplay);
        }

        public static EScopeDisplay GetCurrentUserScopeDisplay()
        {
            return (EScopeDisplay)GetIntValue(Constants.SessionConstants.UserScopeDisplay);
        }

        public static int GetCurrentUserCalculationMethod()
        {
            return GetIntValue(Constants.SessionConstants.UserCalculationMethod);
        }

        public static bool GetCurrentUserUseHolograhpicCycles()
        {
            return GetBoolValue(Constants.SessionConstants.UseHolograhpicCycles);
        }

        public static bool GetInvertDailyAndHourlyKiForSouthernHemisphere()
        {
            return GetBoolValue(Constants.SessionConstants.InvertDailyAndHourlyKiForSouthernHemisphere);
        }

        public static bool GetInvertDailyAndHourlyCycleKiForSouthernHemisphere()
        {
            return GetBoolValue(Constants.SessionConstants.InvertDailyAndHourlyCycleKiForSouthernHemisphere);
        }

        public static bool GetShowDirections()
        {
            return GetBoolValue(Constants.SessionConstants.ShowDirections);
        }

        public static void SetCurrentUserTimeZone(string value)
        {
            SetValue(Constants.SessionConstants.UserTimeZone, value);
        }

        public static string GetCurrentUserTimeZone()
        {
            var value = GetValue(Constants.SessionConstants.UserTimeZone);
            var stringValue = string.IsNullOrWhiteSpace(value?.ToString()) ? "UTC" : value.ToString();
            return stringValue;
        }

        public static int GetCurrentUserId(HttpContext httpContext = null)
        {
            return GetIntValue(Constants.SessionConstants.CurrentUserId, 0, httpContext);
        }

        public static void SetCurrentUserId(int value)
        {
            SetValue(Constants.SessionConstants.CurrentUserId, value);
        }

        public static void CleaCurrentUserId()
        {
            SetValue(Constants.SessionConstants.CurrentUserId, 0);
        }

        public static string GetCurrentUserName()
        {
            return GetStringValue(Constants.SessionConstants.CurrentUserName);
        }

        public static void SetCurrentUserName(string value)
        {
            SetValue(Constants.SessionConstants.CurrentUserName, value);
        }

        public static void ClearCurrentUserName()
        {
            SetValue(Constants.SessionConstants.CurrentUserName, "");
        }

        public static void SetLastProfile(NineStarKiModel model)
        {
            SetValue(Constants.SessionConstants.LastProfileDateOfBirth, model.PersonModel.DateOfBirth.ToString(Constants.FormatConstants.SessionDateTimeFormat));
            SetValue(Constants.SessionConstants.LastProfileGender, model.PersonModel.Gender);
            SetValue(Constants.SessionConstants.LastProfileName, model.PersonModel.Name);
            SetValue(Constants.SessionConstants.IsRetrieveProfile, true);
            SetValue(Constants.SessionConstants.ProfileStoredOn, DateTime.Now);
        }

        public static void ClearLastProfile()
        {
            SetValue(Constants.SessionConstants.IsRetrieveProfile, false);
        }

        public static RetrieveLastModel GetLastProfile(bool todayOnly = false, bool remove = true)
        {
            var storedOn = GetDateTimeValue(Constants.SessionConstants.ProfileStoredOn);

            if (GetBoolValue(Constants.SessionConstants.IsRetrieveProfile) && (!todayOnly || storedOn?.Date == DateTime.Today))
            {
                DateTime.TryParse(GetStringValue(Constants.SessionConstants.LastProfileDateOfBirth), out var dateOfBirth);
                Enum.TryParse<EGender>(GetStringValue(Constants.SessionConstants.LastProfileGender), out var gender);

                if (remove)
                    ClearLastProfile();

                var model = new PersonModel
                {
                    DateOfBirth = dateOfBirth,
                    Gender = gender,
                    Name = GetStringValue(Constants.SessionConstants.LastProfileName)
                };

                return new RetrieveLastModel
                {
                    Section = ESection.Profile,
                    StoredOn = storedOn,
                    PersonModel = model
                };
            }
            return null;
        }

        public static void SetLastPrediction(NineStarKiModel model)
        {
            SetValue(Constants.SessionConstants.LastPredictionDateOfBirth, model.PersonModel.DateOfBirth.ToString(Constants.FormatConstants.SessionDateTimeFormat));
            SetValue(Constants.SessionConstants.LastPredictionGender, model.PersonModel.Gender);
            SetValue(Constants.SessionConstants.LastPredictionName, model.PersonModel.Name);
            SetValue(Constants.SessionConstants.IsRetrievePrediction, true);
            SetValue(Constants.SessionConstants.PredictionStoredOn, DateTime.Now);
        }

        public static void ClearLastPrediction()
        {
            SetValue(Constants.SessionConstants.IsRetrievePrediction, false);
        }

        public static RetrieveLastModel GetLastPrediction(bool todayOnly = false, bool remove = true)
        {
            var storedOn = GetDateTimeValue(Constants.SessionConstants.PredictionStoredOn);

            if (GetBoolValue(Constants.SessionConstants.IsRetrievePrediction) && (!todayOnly || storedOn?.Date == DateTime.Today))
            {
                DateTime.TryParse(GetStringValue(Constants.SessionConstants.LastPredictionDateOfBirth), out var dateOfBirth);
                Enum.TryParse<EGender>(GetStringValue(Constants.SessionConstants.LastPredictionGender), out var gender);

                if (remove)
                    ClearLastPrediction();

                var model = new PersonModel
                {
                    DateOfBirth = dateOfBirth,
                    Gender = gender,
                    Name = GetStringValue(Constants.SessionConstants.LastPredictionName)
                };

                return new RetrieveLastModel
                {
                    Section = ESection.Predictions,
                    StoredOn = storedOn,
                    PersonModel = model
                };
            }
            return null;
        }

        public static void SetLastBiorhythm(NineStarKiModel model)
        {
            SetValue(Constants.SessionConstants.LastBiorhythmDateOfBirth, model.PersonModel.DateOfBirth.ToString(Constants.FormatConstants.SessionDateTimeFormat));
            SetValue(Constants.SessionConstants.LastBiorhythmGender, model.PersonModel.Gender);
            SetValue(Constants.SessionConstants.LastBiorhythmName, model.PersonModel.Name);
            SetValue(Constants.SessionConstants.IsRetrieveBiorhythm, true);
            SetValue(Constants.SessionConstants.BiorhythmStoredOn, DateTime.Now);
        }

        public static void ClearLastBiorhythm()
        {
            SetValue(Constants.SessionConstants.IsRetrieveBiorhythm, false);
        }

        public static RetrieveLastModel GetLastBiorhythm(bool todayOnly = false, bool remove = true)
        {
            var storedOn = GetDateTimeValue(Constants.SessionConstants.BiorhythmStoredOn);

            if (GetBoolValue(Constants.SessionConstants.IsRetrieveBiorhythm) && (!todayOnly || storedOn?.Date == DateTime.Today))
            {
                DateTime.TryParse(GetStringValue(Constants.SessionConstants.LastBiorhythmDateOfBirth), out var dateOfBirth);
                Enum.TryParse<EGender>(GetStringValue(Constants.SessionConstants.LastBiorhythmGender), out var gender);

                if (remove)
                    ClearLastBiorhythm();

                var model = new PersonModel
                {
                    DateOfBirth = dateOfBirth,
                    Gender = gender,
                    Name = GetStringValue(Constants.SessionConstants.LastBiorhythmName)
                };

                return new RetrieveLastModel
                {
                    Section = ESection.Biorhythms,
                    StoredOn = storedOn,
                    PersonModel = model
                };
            }
            return null;
        }

        public static void SetLastKnowledgeBase(string value)
        {
            SetValue(Constants.SessionConstants.LastKnowledgeBase, value);
            SetValue(Constants.SessionConstants.IsRetrieveKnowledgeBase, true);
            SetValue(Constants.SessionConstants.KnowledgeBaseStoredOn, DateTime.Now);
        }

        public static void ClearLastKnowledgeBase()
        {
            SetValue(Constants.SessionConstants.IsRetrieveKnowledgeBase, false);
        }

        public static RetrieveLastModel GetLastKnowledgeBase(bool todayOnly = false, bool remove = true)
        {
            var storedOn = GetDateTimeValue(Constants.SessionConstants.KnowledgeBaseStoredOn);

            if (GetBoolValue(Constants.SessionConstants.IsRetrieveKnowledgeBase) && (!todayOnly || storedOn?.Date == DateTime.Today))
            {
                if (remove)
                    ClearLastKnowledgeBase();

                return new RetrieveLastModel
                {
                    Section = ESection.KnowledgeBase,
                    StoredOn = storedOn,
                    Value = GetStringValue(
                        Constants.SessionConstants.LastKnowledgeBase)
                };
            }
            return null;
        }

        public static void SetLastCompatibility(CompatibilityModel model)
        {
            SetValue(Constants.SessionConstants.LastCompatibilityProfileDateOfBirth1, model.NineStarKiModel1.PersonModel.DateOfBirth.ToString(Constants.FormatConstants.SessionDateTimeFormat));
            SetValue(Constants.SessionConstants.LastCompatibilityProfileDateOfBirth2, model.NineStarKiModel2.PersonModel.DateOfBirth.ToString(Constants.FormatConstants.SessionDateTimeFormat));
            SetValue(Constants.SessionConstants.LastCompatibilityProfileGender1, model.NineStarKiModel1.PersonModel.Gender);
            SetValue(Constants.SessionConstants.LastCompatibilityProfileGender2, model.NineStarKiModel2.PersonModel.Gender);
            SetValue(Constants.SessionConstants.LastCompatibilityProfileName1, model.NineStarKiModel1.PersonModel.Name);
            SetValue(Constants.SessionConstants.LastCompatibilityProfileName2, model.NineStarKiModel2.PersonModel.Name);
            SetValue(Constants.SessionConstants.LastCompatibilityHideSexuality, model.IsHideSexualChemistry);

            SetValue(Constants.SessionConstants.IsRetrieveCompatibility, true);
            SetValue(Constants.SessionConstants.CompatibilityStoredOn, DateTime.Now);
        }

        public static void ClearLastCompatibility()
        {
            SetValue(Constants.SessionConstants.IsRetrieveCompatibility, false);
        }

        public static RetrieveLastModel GetLastCompatibility(bool todayOnly = false, bool remove = true)
        {
            var storedOn = GetDateTimeValue(Constants.SessionConstants.CompatibilityStoredOn);

            if (GetBoolValue(Constants.SessionConstants.IsRetrieveCompatibility) && (!todayOnly || storedOn?.Date == DateTime.Today))
            {
                DateTime.TryParse(GetStringValue(Constants.SessionConstants.LastCompatibilityProfileDateOfBirth1), out var dateOfBirth1);
                DateTime.TryParse(GetStringValue(Constants.SessionConstants.LastCompatibilityProfileDateOfBirth2), out var dateOfBirth2);
                Enum.TryParse<EGender>(GetStringValue(Constants.SessionConstants.LastCompatibilityProfileGender1), out var gender1);
                Enum.TryParse<EGender>(GetStringValue(Constants.SessionConstants.LastCompatibilityProfileGender2), out var gender2);
                var hideSexuality = GetBoolValue(Constants.SessionConstants.LastCompatibilityHideSexuality);

                if (remove)
                    ClearLastCompatibility();

                var model = new CompatibilityModel(
                    new NineStarKiModel(new PersonModel
                    {
                        DateOfBirth = dateOfBirth1,
                        Gender = gender1,
                        Name = GetStringValue(Constants.SessionConstants.LastCompatibilityProfileName1)
                    }),
                    new NineStarKiModel(new PersonModel
                    {
                        DateOfBirth = dateOfBirth2,
                        Gender = gender2,
                        Name = GetStringValue(Constants.SessionConstants.LastCompatibilityProfileName2)
                    }))
                {
                    IsHideSexualChemistry = hideSexuality
                };

                return new RetrieveLastModel
                {
                    Section = ESection.Compatibility,
                    StoredOn = storedOn,
                    CompatibilityModel = model
                };
            }
            return null;
        }

        public static void SetCurrentUserRoles(IRepository<Role> rolesRepository, IRepository<UserRole> userRolesRepository, int userId)
        {
            var adminRole = rolesRepository.Find(e => e.Name == Constants.Constants.Administrator).First();
            var powerUserRole = rolesRepository.Find(e => e.Name == Constants.Constants.ClientUser).FirstOrDefault();
            var clientRole = rolesRepository.Find(e => e.Name == Constants.Constants.ClientUser).FirstOrDefault();

            var isAdmin = userRolesRepository.Exists(e => e.UserId == userId && e.RoleId == adminRole.Id);
            var isPower = powerUserRole != null && userRolesRepository.Exists(e => e.UserId == userId && e.RoleId == powerUserRole.Id);
            var isClient = clientRole != null && userRolesRepository.Exists(e => e.UserId == userId && e.RoleId == clientRole.Id);

            SetValue(Constants.Constants.Administrator, isAdmin);
            SetValue(Constants.Constants.PowerUser, isPower);
            SetValue(Constants.Constants.ClientUser, isClient);
        }

        public static void SetCurrentUserPreferences(IRepository<UserInfo> userInfosRepository, int userId)
        {
            var userInfo = userInfosRepository.Find(e => e.UserId == userId).FirstOrDefault();

            if (userInfo != null)
            {
                SetValue(Constants.SessionConstants.UserCalculationMethod, userInfo.CalculationMethod);
                SetValue(Constants.SessionConstants.DefaultCalculatorType, userInfo.CalculatorType);
                SetValue(Constants.SessionConstants.UserHousesDisplay, userInfo.HousesDisplay);
                SetValue(Constants.SessionConstants.InvertDailyAndHourlyKiForSouthernHemisphere,
                    userInfo.InvertDailyAndHourlyKiForSouthernHemisphere);
                SetValue(Constants.SessionConstants.InvertDailyAndHourlyCycleKiForSouthernHemisphere,
                    userInfo.InvertDailyAndHourlyKiForSouthernHemisphere);
            }
        }

        public static bool CurrentUserIsAdmin() => GetBooleanValue(Constants.Constants.Administrator);
        public static bool CurrentUserIsPowertUser() => GetBooleanValue(Constants.Constants.PowerUser);
        public static bool CurrentUserIsClientUser() => GetBooleanValue(Constants.Constants.ClientUser);
    }
}
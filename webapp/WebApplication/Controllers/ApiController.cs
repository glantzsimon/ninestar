using K9.Base.DataAccessLayer.Enums;
using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Authentication;
using K9.SharedLibrary.Extensions;
using K9.SharedLibrary.Helpers;
using K9.WebApplication.Enums;
using K9.WebApplication.Models;
using K9.WebApplication.Packages;
using K9.WebApplication.Services;
using K9.WebApplication.ViewModels;
using System;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.UI;
using K9.DataAccessLayer.Enums;

namespace K9.WebApplication.Controllers
{
    [RoutePrefix("api")]
    public partial class ApiController : BaseNineStarKiController
    {
        private readonly INineStarKiService _nineStarKiService;
        private readonly IIChingService _iChingService;
        private const string authRequestHeader = "Authorization";

        public ApiController(INineStarKiPackage nineStarKiPackage, INineStarKiService nineStarKiService, IIChingService iChingService)
            : base(nineStarKiPackage)
        {
            _nineStarKiService = nineStarKiService;
            _iChingService = iChingService;
        }

        // The shorter route also accepts requests with no birth time.
        [Route("personal-chart/get/{accountNumber}/{dateOfBirth}/{gender}/{birthLocation}")]
        [Route("personal-chart/get/{accountNumber}/" +
               "{dateOfBirth}/{gender}/{timeOfBirth}/{birthLocation}")]
        public JsonResult GetPersonalChart(string accountNumber, DateTime dateOfBirth, EGender gender, string timeOfBirth = "", string birthLocation = "")
        {
            return Validate(accountNumber, () =>
            {
                if (!DateTimeHelper.TryParseBirthTime(timeOfBirth, out var birthTime))
                    return InvalidBirthTimeResult();

                var birthZone = DateTimeHelper.ResolveTimeZone(birthLocation);
                if (!DateTimeHelper.IsValidTimeZone(birthZone)) return InvalidBirthZoneResult();
                var model = new NineStarKiModel(new PersonModel
                {
                    DateOfBirth = DateTime.SpecifyKind(dateOfBirth.Date.Add(birthTime), DateTimeKind.Unspecified),
                    TimeOfBirth = birthTime,
                    Gender = gender,
                    BirthTimeZoneId = birthZone
                })
                {
                    SelectedDate = DateTime.Today
                };

                var selectedDate = model.SelectedDate;
                model = _nineStarKiService.CalculateNineStarKiProfile(model.PersonModel, false, false, selectedDate,
                    ECalculationMethod.Chinese);
                model.SelectedDate = selectedDate;

                return Json(new
                {
                    success = true,
                    data = new
                    {
                        model.PersonModel,
                        GenerationEnergy = new NineStarKiEnergySummary(model.PersonalChartEnergies.Generation),
                        CoreEnergy = new NineStarKiEnergySummary(model.MainEnergy),
                        CharacterEnergy = new NineStarKiEnergySummary(model.CharacterEnergy),
                        SocialExpressionEnergy = new NineStarKiEnergySummary(model.SurfaceEnergy),
                        DayStarEnergy = new NineStarKiEnergySummary(model.PersonalChartEnergies.Day),

                        model.Summary,
                        model.Overview,
                        IntellectualQualities = model.MainEnergy.IntellectualQualitiesSummary,
                        InterpersonalQualities = model.MainEnergy.InterpersonalQualitiesSummary,
                        EmotionalLandscape = model.MainEnergy.EmotionalLandscapeSummary,
                        Spirituality = model.MainEnergy.SpiritualitySummary,
                        Health = model.MainEnergy.HealthSummary,
                        model.MainEnergy.Illnesses,
                        Career = model.MainEnergy.CareerSummary,
                        Finances = model.MainEnergy.FinancesSummary,
                        model.MainEnergy.Occupations,
                        model.MainEnergyRelationshipsSummary,
                        model.StressResponseDetails,
                        model.StressResponseFromNatalHouseDetails,
                        model.AdultChildRelationsihpDescription,

                    }
                }, JsonRequestBehavior.AllowGet);
            });
        }

        [Route("predictions/get/{accountNumber}/{dateOfBirth}/{gender}/{selectedDate}/{birthLocation}")]
        [Route("predictions/get/{accountNumber}/" +
               "{dateOfBirth}/{gender}/{selectedDate}/{timeOfBirth}/{birthLocation}")]
        public JsonResult GetPredictions(string accountNumber, DateTime dateOfBirth, EGender gender, DateTime selectedDate, string timeOfBirth = "", string birthLocation = "", string userTimeZoneId = "")
        {
            return Validate(accountNumber, membership =>
            {
                if (membership == null)
                {
                    return InvalidAccountNumberResult();
                }

                if (!DateTimeHelper.TryParseBirthTime(timeOfBirth, out var birthTime))
                    return InvalidBirthTimeResult();

                // An explicit current zone takes precedence over the member's saved
                // preference. Legacy callers without either use UTC.
                var predictionZone = string.IsNullOrWhiteSpace(userTimeZoneId)
                    ? My.UserService.GetUserPreference(membership.UserId, Constants.SessionConstants.UserTimeZone, "UTC")
                    : userTimeZoneId;
                if (!DateTimeHelper.IsValidTimeZone(predictionZone))
                    return Json(new { success = false, statusCode = 400, error = "invalid_prediction_timezone" }, JsonRequestBehavior.AllowGet);

                var userInfo = GetUserInfo(membership);

                var birthZone = DateTimeHelper.ResolveTimeZone(birthLocation);
                if (!DateTimeHelper.IsValidTimeZone(birthZone)) return InvalidBirthZoneResult();
                var personModel = new PersonModel
                {
                    DateOfBirth = DateTime.SpecifyKind(dateOfBirth.Date.Add(birthTime), DateTimeKind.Unspecified),
                    TimeOfBirth = birthTime,
                    Gender = gender,
                    BirthTimeZoneId = birthZone
                };
                var model = new NineStarKiModel(personModel)
                {
                    SelectedDate = selectedDate
                };

                selectedDate = DateTime.SpecifyKind(selectedDate, DateTimeKind.Unspecified);
                var localToday = DateTimeHelper.ConvertToLocaleDateTime(DateTime.UtcNow, predictionZone).Date;
                var displayFor = selectedDate.Date == localToday && selectedDate.TimeOfDay == TimeSpan.Zero
                    ? EDisplayDataForPeriod.Now : EDisplayDataForPeriod.SelectedDate;

                model = _nineStarKiService.CalculateNineStarKiProfile(model.PersonModel, false, false, selectedDate,
                    userInfo.CalculationMethod, userInfo.CalculatorType, true, false, predictionZone, EHousesDisplay.SolarHouse, false, false, displayFor);
                return Json(new
                {
                    success = true,
                    data = new
                    {
                        NineYearlyPrediction = new NineStarKiEnergyCycleSummary(model.PersonalHousesOccupiedEnergies.Generation),
                        YearlyPrediction = new NineStarKiEnergyCycleSummary(model.PersonalHousesOccupiedEnergies.Year),
                        MonthlyPrediction = new NineStarKiEnergyCycleSummary(model.PersonalHousesOccupiedEnergies.Month),
                        DailyPrediction = new NineStarKiEnergyCycleSummary(model.PersonalHousesOccupiedEnergies.Day),
                        LunarPercentageOfIllumination = model.MoonPhase.IlluminationDisplay,
                        model.MoonPhase.LunarDayDescription
                    }
                }, JsonRequestBehavior.AllowGet);
            });
        }

        // Query parameters may supply either birth time; omitted times are midnight.
        [Route("compatibility/get/{accountNumber}/{firstPersonName}/{firstPersonDateOfBirth}/{firstPersonGender}/{secondPersonName}/{secondPersonDateOfBirth}/{secondPersonGender}")]
        [Route("compatibility/get/{accountNumber}/" +
               "{firstPersonName}/{firstPersonDateOfBirth}/{firstPersonGender}/" +
               "{secondPersonName}/{secondPersonDateOfBirth}/{secondPersonGender}/" +
               "{displaySexualChemistry}/{firstPersonTimeOfBirth}/{firstPersonBirthLocation}/{secondPersonTimeOfBirth}/{secondPersonBirthLocation}")]
        public JsonResult GetCompatibility(string accountNumber,
            string firstPersonName, DateTime firstPersonDateOfBirth, EGender firstPersonGender,
            string secondPersonName, DateTime secondPersonDateOfBirth, EGender secondPersonGender,
            bool displaySexualChemistry = false, string firstPersonTimeOfBirth = "", string firstPersonBirthLocation = "",
            string secondPersonTimeOfBirth = "", string secondPersonBirthLocation = "")
        {
            return Validate(accountNumber, membership =>
            {
                if (membership == null)
                {
                    return InvalidAccountNumberResult();
                }

                var userInfo = GetUserInfo(membership);

                if (!DateTimeHelper.TryParseBirthTime(firstPersonTimeOfBirth, out var firstBirthTime) ||
                    !DateTimeHelper.TryParseBirthTime(secondPersonTimeOfBirth, out var secondBirthTime))
                    return InvalidBirthTimeResult();

                var firstBirthZone = DateTimeHelper.ResolveTimeZone(firstPersonBirthLocation);
                var secondBirthZone = DateTimeHelper.ResolveTimeZone(secondPersonBirthLocation);
                if (!DateTimeHelper.IsValidTimeZone(firstBirthZone) || !DateTimeHelper.IsValidTimeZone(secondBirthZone))
                    return InvalidBirthZoneResult();

                var personModel1 = new PersonModel
                {
                    Name = firstPersonName,
                    DateOfBirth = DateTime.SpecifyKind(firstPersonDateOfBirth.Date.Add(firstBirthTime), DateTimeKind.Unspecified),
                    TimeOfBirth = firstBirthTime,
                    Gender = firstPersonGender,
                    BirthTimeZoneId = firstBirthZone
                };
                var personModel2 = new PersonModel
                {
                    Name = secondPersonName,
                    DateOfBirth = DateTime.SpecifyKind(secondPersonDateOfBirth.Date.Add(secondBirthTime), DateTimeKind.Unspecified),
                    TimeOfBirth = secondBirthTime,
                    Gender = secondPersonGender,
                    BirthTimeZoneId = secondBirthZone
                };


                var model = _nineStarKiService.CalculateCompatibility(personModel1, personModel2, !displaySexualChemistry, userInfo.CalculationMethod, userInfo.CalculatorType);

                return Json(new
                {
                    success = true,
                    data = new
                    {
                        NineStarKiSummaryModel1 = new NineStarKiSummaryModel(model.NineStarKiModel1),
                        NineStarKiSummaryModel2 = new NineStarKiSummaryModel(model.NineStarKiModel2),
                        model.FundamentalEnergiesCompatibility,
                        SexualChemistryDetails = displaySexualChemistry ? model.SexualChemistryDetails : "",
                        model.CompatibilityDetails
                    }
                }, JsonRequestBehavior.AllowGet);
            });
        }

        [Route("knowledgebase/get/{accountNumber}")]
        [OutputCache(Duration = 0, NoStore = true, Location = OutputCacheLocation.None)]
        public JsonResult GetKnowledgeBase(string accountNumber)
        {
            return Validate(accountNumber, () =>
            {
                var model = new NineStarKiSummaryKbViewModel(_nineStarKiService.GetNineStarKiSummaryViewModel());
                return Json(new { success = true, data = model }, JsonRequestBehavior.AllowGet);
            });
        }

        [Route("iching/get")]
        public JsonResult GetIChing()
        {
            return Validate(null, () =>
            {
                var model = new IChingViewModel(_iChingService.GenerateHexagram());
                return Json(new { success = true, data = model }, JsonRequestBehavior.AllowGet);
            });
        }

        public JsonResult GetCompatibilityTest()
        {
            var personModel1 = new PersonModel
            {
                Name = "Simon Baby Kotik",
                DateOfBirth = new DateTime(1979, 06, 16),
                Gender = EGender.Male
            };
            var personModel2 = new PersonModel
            {
                Name = "Andrei Kotik",
                DateOfBirth = new DateTime(1984, 09, 07),
                Gender = EGender.Male
            };

            var model = _nineStarKiService.CalculateCompatibility(personModel1, personModel2, false);

            foreach (var propertyInfo in model.GetProperties())
            {
                if (propertyInfo.PropertyType == typeof(string) && propertyInfo.CanWrite)
                {
                    try
                    {
                        model.SetProperty(propertyInfo, string.Empty);
                    }
                    catch (Exception e)
                    {
                    }
                }
            }

            return Json(new { success = true, data = model }, JsonRequestBehavior.AllowGet);
        }

        private JsonResult Validate(string accountNumber, Func<JsonResult> method)
        {
            return Validate(accountNumber, membership => method.Invoke());
        }

        private JsonResult Validate(string accountNumber, Func<UserMembership, JsonResult> method)
        {
            if (!IsValidApiKey(Request.Headers[authRequestHeader]))
            {
                return InvalidApiKeyResult();
            }

            UserMembership membership = null;
            if (accountNumber != null)
            {
                membership = GetMembership(accountNumber);
                if (membership == null)
                {
                    return InvalidAccountNumberResult();
                }

                if (!IsValidMembership(membership))
                {
                    return MembershipRequiresUpgradeResult();
                }
            }

            return method.Invoke(membership);
        }

        private JsonResult InvalidBirthZoneResult()
        {
            return Json(new { success = false, statusCode = 400, error = "invalid_birth_location" }, JsonRequestBehavior.AllowGet);
        }

        private JsonResult InvalidBirthTimeResult()
        {
            return Json(new { success = false, statusCode = 400, error = "invalid_birth_time" }, JsonRequestBehavior.AllowGet);
        }

        private JsonResult InvalidApiKeyResult()
        {
            return Json(new
            {
                success = false,
                error = "Invalid ApiKey",
                statusCode = 401
            }, JsonRequestBehavior.AllowGet);
        }

        private JsonResult InvalidAccountNumberResult()
        {
            return Json(new
            {
                success = false,
                error = "Invalid Account Number",
                statusCode = 404
            }, JsonRequestBehavior.AllowGet);
        }

        private JsonResult MembershipRequiresUpgradeResult()
        {
            return Json(new
            {
                success = false,
                error = "Membership Has Insufficient Permissions. Upgrade Required.",
                statusCode = 422
            }, JsonRequestBehavior.AllowGet);
        }

        private bool IsValidApiKey(string authHeader)
        {
            string apiKey = null;
            if (!string.IsNullOrEmpty(authHeader))
            {
                apiKey = authHeader.Substring("ApiKey".Length).Trim();
            }
            return apiKey != null && apiKey == My.ApiConfiguration.ApiKey;
        }

        private bool IsValidMembership(UserMembership membership)
        {
            return (membership.IsActive && membership.MembershipOption != null && membership.MembershipOption.IsUnlimited) ||
                   Roles.UserIsInRoles(membership.User?.Username, RoleNames.Administrators);
        }

        private UserMembership GetMembership(string accountNumber)
        {
            return My.MembershipService.GetActiveUserMembership(accountNumber);
        }

        private UserInfo GetUserInfo(UserMembership membership)
        {
            return My.UserService.GetOrCreateUserInfo(membership.UserId);
        }
    }
}
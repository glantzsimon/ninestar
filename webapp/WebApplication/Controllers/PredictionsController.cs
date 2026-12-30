using K9.WebApplication.Attributes;
using K9.Base.DataAccessLayer.Enums;
using K9.WebApplication.Enums;
using K9.WebApplication.Helpers;
using K9.SharedLibrary.Helpers;
using K9.WebApplication.Models;
using K9.WebApplication.Packages;
using K9.WebApplication.Services;
using K9.WebApplication.ViewModels;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using System.Web.UI;
using K9.DataAccessLayer.Enums;

namespace K9.WebApplication.Controllers
{
    [RoutePrefix("predictions")]
    public partial class PredictionsController : BaseNineStarKiController
    {
        private readonly INineStarKiService _nineStarKiService;
        private readonly IAstronomyService _astronomyService;
        private readonly IAstrologyService _astrologyService;
        private readonly IAIService _aiService;
        private readonly IPdfService _pdfService;
        private readonly IReportsService _reportsService;

        public PredictionsController(INineStarKiPackage nineStarKiPackage, INineStarKiService nineStarKiService, IAstronomyService astronomyService, IAstrologyService astrologyService, IAIService aiService, IPdfService pdfService, IReportsService reportsService)
            : base(nineStarKiPackage)
        {
            _nineStarKiService = nineStarKiService;
            _astronomyService = astronomyService;
            _astrologyService = astrologyService;
            _aiService = aiService;
            _pdfService = pdfService;
            _reportsService = reportsService;
        }

        [Route("calculator")]
        [OutputCache(Duration = 0, NoStore = true, Location = OutputCacheLocation.None)]
        public ActionResult Index()
        {
            var dateOfBirth = new DateTime(DateTime.Now.Year - (27), DateTime.Now.Month, DateTime.Now.Day);
            var personModel = new PersonModel
            {
                DateOfBirth = dateOfBirth,
                Gender = Methods.GetRandomGender()
            };
            var nineStarKiModel = new NineStarKiModel(personModel)
            {
                IsPredictionsScreen = true,
                DisplayDataForPeriod = EDisplayDataForPeriod.Now
            };
            return View(new PredictionsViewModel(nineStarKiModel, _nineStarKiService.GetNineStarKiSummaryViewModel()));
        }

        [Route("calculator/result")]
        [HttpPost]
        [CalculatorTrial]
        public ActionResult IndexPost(NineStarKiModel model)
        {
            if (ModelState.IsValid)
            {
                if (model.PersonModel != null)
                {
                    var localNow = model.GetLocalNow();
                    if (model.DisplayDataForPeriod == EDisplayDataForPeriod.SelectedDate)
                    {
                        if (model.SelectedDate.HasValue)
                        {
                            if (model.SelectedTime.HasValue)
                            {
                                model.SelectedDate = model.SelectedDate.Value.Add(model.SelectedTime.Value);
                            }
                        }
                        else
                        {
                            ModelState.AddModelError(nameof(model.SelectedDate), Base.Globalisation.Dictionary.FieldIsRequired);
                            model.IsPredictionsScreen = true;
                            return View("Index", new PredictionsViewModel(model, _nineStarKiService.GetNineStarKiSummaryViewModel()));
                        }

                    }
                    else
                    {
                        model.SelectedDate = localNow;
                    }

                    var invertYinEnergies = model.CalculationMethod == ECalculationMethod.Chinese;

                    // Keep the current location independent of the birth location.
                    if (!string.IsNullOrWhiteSpace(model.UserTimeZoneId) &&
                        DateTimeHelper.IsValidTimeZone(model.UserTimeZoneId))
                    {
                        SessionHelper.SetCurrentUserTimeZone(model.UserTimeZoneId);
                        if (Current.UserId > 0)
                            My.UserService.UpdateUserPreference(Current.UserId, Constants.SessionConstants.UserTimeZone, model.UserTimeZoneId);
                    }

                    // Set user calculation method preference cookie
                    UpdateUserPreferenceInt(Constants.SessionConstants.UserCalculationMethod,
                        (int)model.CalculationMethod);

                    UpdateUserPreferenceBool(Constants.SessionConstants.BirthTimeIsKnown, model.TimeOfBirthKnown);

                    UpdateUserPreferenceInt(Constants.SessionConstants.UserHousesDisplay,
                        (int)model.HousesDisplay);

                    UpdateUserPreferenceBool(Constants.SessionConstants.InvertDailyAndHourlyCycleKiForSouthernHemisphere,
                        model.InvertDailyAndHourlyCycleKiForSouthernHemisphere);

                    // Add time of birth
                    model.PersonModel.DateOfBirth = model.PersonModel.DateOfBirth.Add(model.PersonModel.TimeOfBirth);

                    var processedModel = _nineStarKiService.CalculateNineStarKiProfile(model.PersonModel, false, false,
                        model.SelectedDate, model.CalculationMethod, model.CalculatorType, true, true, model.UserTimeZoneId, model.HousesDisplay, model.InvertDailyAndHourlyKiForSouthernHemisphere,
                        model.InvertDailyAndHourlyCycleKiForSouthernHemisphere,
                        model.DisplayDataForPeriod);

                    processedModel.DisplayDataForPeriod = model.DisplayDataForPeriod;
                    processedModel.SelectedTime = model.SelectedTime;
                    processedModel.CalculationMethod = model.CalculationMethod;
                    processedModel.UserTimeZoneId = model.UserTimeZoneId;
                    processedModel.SelectedDate = model.SelectedDate;
                    processedModel.SelectedTime = model.SelectedTime;
                    processedModel.HousesDisplay = model.HousesDisplay;
                    processedModel.InvertDailyAndHourlyKiForSouthernHemisphere = model.InvertDailyAndHourlyKiForSouthernHemisphere;
                    processedModel.InvertDailyAndHourlyCycleKiForSouthernHemisphere = model.InvertDailyAndHourlyCycleKiForSouthernHemisphere;

                    var plannerData = _nineStarKiService.GetPlannerData(model.PersonModel.DateOfBirth, model.PersonModel.BirthTimeZoneId, model.PersonModel.TimeOfBirth, model.PersonModel.Gender, model.SelectedDate.Value, model.UserTimeZoneId, model.CalculationMethod, model.CalculatorType, model.DisplayDataForPeriod, model.HousesDisplay, model.InvertDailyAndHourlyKiForSouthernHemisphere, model.InvertDailyAndHourlyCycleKiForSouthernHemisphere,
                        EPlannerView.Year, EScopeDisplay.PersonalKi, EPlannerNavigationDirection.None, processedModel);

                    UpdatePlannerUrls(plannerData);

                    processedModel.PlannerViewModel = plannerData;

                    if (Current.UserId > 0)
                    {
                        var user = My.UserService.Find(Current.UserId);
                        var isMyProfile = user.BirthDate == model.PersonModel.DateOfBirth;

                        if (!isMyProfile)
                        {
                            var myAccount = My.AccountService.GetAccount(Current.UserId);
                            if (myAccount.Membership.MembershipOption.IsFree)
                            {
                                if (myAccount.Membership.ComplementaryPredictionsReadingCount > 0)
                                {
                                    My.MembershipService.UseComplementaryPredictionsReading(Current.UserId);
                                    processedModel.IsComplementary = true;
                                }
                                else
                                {
                                    // Reset session
                                    SessionHelper.SetValue(Constants.SessionConstants.DefaultEnergyDisplay, (int)EEnergyDisplay.Graphical);
                                }
                            }
                        }
                    }

                    processedModel.IsPredictionsScreen = true;

                    return View("Index", new PredictionsViewModel(
                        processedModel,
                        _nineStarKiService.GetNineStarKiSummaryViewModel()));
                }
            }

            model.IsPredictionsScreen = true;
            return View("Index", new PredictionsViewModel(model, _nineStarKiService.GetNineStarKiSummaryViewModel()));
        }

        [Route("calculator/alchemy")]
        public async Task<JsonResult> GetAlchemy(DateTime dateOfBirth, string birthTimeZoneId, TimeSpan timeOfBirth, EGender gender, DateTime selectedDateTime, string userTimeZoneId, ECalculationMethod calculationMethod, ECalculatorType calculatorType = ECalculatorType.Simple, EDisplayDataForPeriod displayDataForPeriod = EDisplayDataForPeriod.Now, EHousesDisplay housesDisplay = EHousesDisplay.SolarHouse, bool invertDailyAndHourlyKiForSouthernHemisphere = false, bool invertDailyAndHourlyCycleKiForSouthernHemisphere = false)
        {
            if (!My.SystemSettings.IsEnabledAlchemy)
            {
                return Json(new
                {
                    AlchemisedSummary = "",
                    AlchemisedDescription = ""
                }, JsonRequestBehavior.AllowGet);
            }

            var userId = Current.GetUserId(System.Web.HttpContext.Current);

            if (ModelState.IsValid)
            {
                var personModel = new PersonModel
                {
                    DateOfBirth = dateOfBirth,
                    BirthTimeZoneId = birthTimeZoneId,
                    TimeOfBirth = timeOfBirth,
                    Gender = gender
                };

                // Add time of birth
                personModel.DateOfBirth = personModel.DateOfBirth.Add(personModel.TimeOfBirth);
                var invertYinEnergies = calculationMethod == ECalculationMethod.Chinese;
                var model = _nineStarKiService.CalculateNineStarKiProfile(personModel, false, false,
                    selectedDateTime, calculationMethod, calculatorType, true, false, userTimeZoneId, housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere,
                    invertDailyAndHourlyCycleKiForSouthernHemisphere, displayDataForPeriod);

                var alchemy = await _nineStarKiService.GetNineStarKiPredictionsAlchemy(model);

                return Json(new
                {
                    alchemy.AlchemisedSummary,
                    alchemy.AlchemisedDescription
                }, JsonRequestBehavior.AllowGet);
            }

            return Json(new { success = false });
        }

        [Route("get-planner")]
        public ActionResult GetPlanner(DateTime dateOfBirth, string birthTimeZoneId, TimeSpan timeOfBirth, EGender gender, DateTime selectedDateTime, string userTimeZoneId, ECalculationMethod calculationMethod, ECalculatorType calculatorType, EDisplayDataForPeriod displayDataForPeriod, EHousesDisplay housesDisplay, bool invertDailyAndHourlyKiForSouthernHemisphere, bool invertDailyAndHourlyCycleKiForSouthernHemisphere, EPlannerView view, EScopeDisplay display, EPlannerNavigationDirection navigationDirection = EPlannerNavigationDirection.None)
        {
            var plannerData = _nineStarKiService.GetPlannerData(dateOfBirth, birthTimeZoneId, timeOfBirth, gender,
                selectedDateTime, userTimeZoneId, calculationMethod, calculatorType, displayDataForPeriod, housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere,
                invertDailyAndHourlyCycleKiForSouthernHemisphere, view, display, navigationDirection);

            CombinedPredictionHelper.PopulatePlanner(plannerData, _astronomyService);
            UpdatePlannerUrls(plannerData);

            return PartialView("Planner/_GlobalPlanner", plannerData);
        }

        [Route("get-hourly-predictions")]
        [OutputCache(Duration = 2592000, VaryByParam = "energy;display", Location = OutputCacheLocation.ServerAndClient)]
        public JsonResult GetHourlyPredictions(ENineStarKiEnergy energy, EScopeDisplay display = EScopeDisplay.PersonalKi)
        {
            var summary = _nineStarKiService.GetNineStarKiSummaryViewModel();
            var cycle = summary.HourlyCycleEnergies.FirstOrDefault(e => e.Energy == energy);

            return PredictionsJsonResult(display, cycle);
        }

        [Route("get-daily-predictions")]
        [OutputCache(Duration = 2592000, VaryByParam = "adultEnergy;energy;display;selectedDate;userTimeZoneId", Location = OutputCacheLocation.ServerAndClient)]
        public JsonResult GetDailyPredictions(ENineStarKiEnergy adultEnergy, ENineStarKiEnergy energy, EScopeDisplay display = EScopeDisplay.PersonalKi, DateTime? selectedDate = null, string userTimeZoneId = "")
        {
            var summary = _nineStarKiService.GetNineStarKiSummaryViewModel();
            var cycle = summary.DailyCycleEnergies.FirstOrDefault(e => e.Energy == energy);
            var moonPhase = selectedDate.HasValue ? _astrologyService.GetMoonPhase(selectedDate.Value, userTimeZoneId, true, new NineStarKiEnergy(adultEnergy, ENineStarKiEnergyType.MainEnergy)) : null;

            var moonPhasePartialString = selectedDate.HasValue ? RenderPartialViewToString("~/Views/Astrology/_MoonPhaseLarge.cshtml", moonPhase) : "";
            var moonPhaseHtml = selectedDate.HasValue ?
                $"{moonPhasePartialString} {moonPhase.LunarDayDescription} {moonPhase.YinYangComfortDescription}" : "";

            return PredictionsJsonResult(display, cycle, moonPhaseHtml);
        }

        [Route("get-monthly-predictions")]
        [OutputCache(Duration = 2592000, VaryByParam = "energy;display", Location = OutputCacheLocation.ServerAndClient)]
        public JsonResult GetMonthlyPredictions(ENineStarKiEnergy energy, EScopeDisplay display = EScopeDisplay.PersonalKi)
        {
            var summary = _nineStarKiService.GetNineStarKiSummaryViewModel();
            var cycle = summary.MonthlyCycleEnergies.FirstOrDefault(e => e.Energy == energy);

            return PredictionsJsonResult(display, cycle);
        }

        [Route("get-yearly-predictions")]
        [OutputCache(Duration = 2592000, VaryByParam = "energy;display", Location = OutputCacheLocation.ServerAndClient)]
        public JsonResult GetYearlyPredictions(ENineStarKiEnergy energy, EScopeDisplay display = EScopeDisplay.PersonalKi)
        {
            var summary = _nineStarKiService.GetNineStarKiSummaryViewModel();
            var cycle = summary.YearlyCycleEnergies.FirstOrDefault(e => e.Energy == energy);

            return PredictionsJsonResult(display, cycle);
        }

        [Route("get-nine-yearly-predictions")]
        [OutputCache(Duration = 2592000, VaryByParam = "energy;display", Location = OutputCacheLocation.ServerAndClient)]
        public JsonResult GetNineYearlyPredictions(ENineStarKiEnergy energy, EScopeDisplay display = EScopeDisplay.PersonalKi)
        {
            var summary = _nineStarKiService.GetNineStarKiSummaryViewModel();
            var cycle = summary.NineYearlyCycleEnergies.FirstOrDefault(e => e.Energy == energy);

            return PredictionsJsonResult(display, cycle);
        }

        [Route("get-eighty-one-yearly-predictions")]
        [OutputCache(Duration = 2592000, VaryByParam = "energy;display", Location = OutputCacheLocation.ServerAndClient)]
        public JsonResult GetEightyOneYearlyPredictions(ENineStarKiEnergy energy, EScopeDisplay display = EScopeDisplay.PersonalKi)
        {
            var summary = _nineStarKiService.GetNineStarKiSummaryViewModel();
            var cycle = summary.EightyOneYearlyCycleEnergies.FirstOrDefault(e => e.Energy == energy);

            return PredictionsJsonResult(display, cycle);
        }

        [Authorize]
        [Route("my-free-predictions")]
        [OutputCache(Duration = 0, NoStore = true, Location = OutputCacheLocation.None)]
        public ActionResult MyCycles()
        {
            var myAccount = My.AccountService.GetAccount(Current.UserId);
            return View(_nineStarKiService.CalculateNineStarKiProfile(new PersonModel
            {
                Name = myAccount.User.FullName,
                DateOfBirth = myAccount.User.BirthDate,
                Gender = myAccount.User.Gender,
                TimeOfBirth = myAccount.UserInfo.TimeOfBirth,
                BirthTimeZoneId = myAccount.UserInfo.BirthTimeZoneId
            }, false, true));
        }

        [Route("retrieve-last")]
        [Authorize]
        [OutputCache(Duration = 0, NoStore = true, Location = OutputCacheLocation.None)]
        public ActionResult RetrieveLastPredictions(bool todayOnly = false)
        {
            var lastPredictions = SessionHelper.GetLastCompatibility(todayOnly)?.PersonModel;
            if (lastPredictions == null)
            {
                return RedirectToAction("Index");
            }
            var model = _nineStarKiService.CalculateNineStarKiProfile(lastPredictions.DateOfBirth, lastPredictions.Gender);
            return View("Index", model);
        }

        [Route("get-combined-monthly-predictions")]
        public ActionResult GetCombinedMonthlyPredictions(int year, int month, EScopeDisplay display = EScopeDisplay.PersonalKi)
        {
            if (year < 1 || year > 9 || month < 1 || month > 9)
                return new HttpStatusCodeResult(400);
            return Json(new
            {
                CycleDescriptiveName = K9.Globalisation.Dictionary.MonthlyPrediction,
                CycleDescription = CombinedPredictionHelper.GetHtml(year, month, isGlobal: display == EScopeDisplay.GlobalKi),
                MoonPhase = ""
            }, JsonRequestBehavior.AllowGet);
        }

        [Route("get-combined-daily-predictions")]
        public ActionResult GetCombinedDailyPredictions(int year, int month, int day,
            ENineStarKiEnergy adultEnergy, int? afternoonDay = null,
            DateTime? selectedDate = null, string userTimeZoneId = "", EScopeDisplay display = EScopeDisplay.PersonalKi)
        {
            if (year < 1 || year > 9 || month < 1 || month > 9 || day < 1 || day > 9 ||
                (afternoonDay.HasValue && (afternoonDay < 1 || afternoonDay > 9)))
                return new HttpStatusCodeResult(400);
            var moonPhase = selectedDate.HasValue
                ? _astrologyService.GetMoonPhase(selectedDate.Value, userTimeZoneId, true,
                    new NineStarKiEnergy(adultEnergy, ENineStarKiEnergyType.MainEnergy)) : null;
            var moonHtml = moonPhase == null ? "" :
                $"{RenderPartialViewToString("~/Views/Astrology/_MoonPhaseLarge.cshtml", moonPhase)} {moonPhase.LunarDayDescription} {moonPhase.YinYangComfortDescription}";
            return Json(new
            {
                CycleDescriptiveName = K9.Globalisation.Dictionary.DailyPrediction,
                CycleDescription = CombinedPredictionHelper.GetHtml(year, month, day, afternoonDay, display == EScopeDisplay.GlobalKi),
                MoonPhase = moonHtml
            }, JsonRequestBehavior.AllowGet);
        }

        private JsonResult PredictionsJsonResult(EScopeDisplay display, NineStarKiEnergy cycle, string moonPhaseHtml = "")
        {
            return Json(new
            {
                cycle.CycleDescriptiveName,
                CycleDescription = display == EScopeDisplay.PersonalKi ? cycle.CycleDescription : cycle.GlobalCycleDescription,
                MoonPhase = moonPhaseHtml
            }, JsonRequestBehavior.AllowGet);
        }

        private void UpdatePlannerUrls(PlannerViewModel plannerData)
        {
            switch (plannerData.View)
            {
                case EPlannerView.EightyOneYear:
                    plannerData.UpdateParentUrl = Url.Action("GetEightyOneYearlyPredictions");
                    plannerData.UpdateChildUrl = Url.Action("GetNineYearlyPredictions");
                    break;

                case EPlannerView.NineYear:
                    plannerData.UpdateParentUrl = Url.Action("GetNineYearlyPredictions");
                    plannerData.UpdateChildUrl = Url.Action("GetYearlyPredictions");
                    break;

                case EPlannerView.Month:
                    plannerData.UpdateParentUrl = Url.Action("GetCombinedMonthlyPredictions");
                    plannerData.UpdateChildUrl = Url.Action("GetCombinedDailyPredictions");
                    break;

                case EPlannerView.Day:
                    plannerData.UpdateParentUrl = Url.Action("GetCombinedDailyPredictions");
                    plannerData.UpdateChildUrl = Url.Action("GetHourlyPredictions");
                    break;

                default:
                    plannerData.UpdateParentUrl = Url.Action("GetYearlyPredictions");
                    plannerData.UpdateChildUrl = Url.Action("GetCombinedMonthlyPredictions");
                    break;
            }
        }

        public override string GetObjectName()
        {
            return string.Empty;
        }
    }
}


using K9.WebApplication.Helpers;
using K9.Base.DataAccessLayer.Enums;
using K9.DataAccessLayer.Enums;
using K9.Globalisation;
using K9.SharedLibrary.Extensions;
using K9.SharedLibrary.Helpers;
using K9.WebApplication.Enums;
using K9.WebApplication.Extensions;
using K9.WebApplication.Models;
using K9.WebApplication.Packages;
using K9.WebApplication.ViewModels;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace K9.WebApplication.Services
{
    public class NineStarKiService : BaseService, INineStarKiService
    {
        private readonly IAstronomyService _astronomyService;
        private readonly IAIService AIService;
        private readonly IAstrologyService _astrologyService;

        public NineStarKiService(INineStarKiBasePackage my, IAstronomyService astronomyService, IAIService aiService, IAstrologyService astrologyService) : base(my)
        {
            _astronomyService = astronomyService;
            AIService = aiService;
            _astrologyService = astrologyService;
        }

        public NineStarKiModel CalculateNineStarKiProfile(DateTime dateOfBirth, EGender gender = EGender.Male)
        {
            var cacheKey = $"CalculateNineStarKiProfile_{dateOfBirth.ToString()}_{gender}";
            var result = GetOrAddToCache(cacheKey, () =>
            {
                return CalculateNineStarKiProfile(new PersonModel
                {
                    DateOfBirth = dateOfBirth,
                    Gender = gender
                });

            }, TimeSpan.FromDays(30));
            return CreateProfileResult(result);
        }

        public async Task<NineStarKiModel> GetNineStarKiPersonalChartAlchemy(NineStarKiModel model)
        {
            var textToMerge = new (string theme, string[] texts)[]
            {
                ($"{model.PersonalChartEnergies.Generation.EnergyNameNumberAndElement} {Dictionary.Generation}", new []
                {
                    model.PersonalChartEnergies.Generation.GenerationDescription,
                }),
                (Dictionary.Personality, new[]
                {
                    model.PersonalChartEnergies.Year.MainEnergySummary,
                    model.PersonalChartEnergies.Month.CharacterEnergySummary,
                    model.PersonalChartEnergies.Surface.SurfaceEnergySummary,
                    model.PersonalChartEnergies.Day.DayStarDescription,
                }),
                (Dictionary.IntellectualQualities, new[]
                {
                    model.PersonalChartEnergies.Year.IntellectualQualitiesSummary,
                }),
                (Dictionary.InterpersonalQualities, new[]
                {
                    model.PersonalChartEnergies.Year.InterpersonalQualitiesSummary,
                }),
                (Dictionary.EmotionalLandscape, new[]
                {
                    model.PersonalChartEnergies.Year.EmotionalLandscapeSummary,
                    model.StressResponseDetails,
                    model.CharacterEnergy.ChildStressDescription,
                }),
                (Dictionary.Relationships, new[]
                {
                    model.PersonalChartEnergies.Year.MainEnergySummary,
                    model.PersonalChartEnergies.Month.CharacterEnergySummary,
                    model.MainEnergyRelationshipsSummary
                }),
                (Dictionary.Health, new []
                {
                    model.Health
                })
            };

            model.AlchemisedSummary = await AIService.MergeTextsIntoSummaryAsync(textToMerge);
            model.AlchemisedDescription = await AIService.MergeTextsAsync(textToMerge);
            model.AIMergedProfileTextIsSet = true;

            return model;
        }

        public async Task<NineStarKiModel> GetNineStarKiPredictionsAlchemy(NineStarKiModel model)
        {
            var textToMerge = new (string theme, string[] texts)[]
            {
                (Dictionary.NineYearlyPrediction, new[]
                {
                    model.PersonalHousesOccupiedEnergies.Generation.CycleDescription
                }),
                (Dictionary.YearlyPrediction, new[]
                {
                    model.PersonalHousesOccupiedEnergies.Year.CycleDescription,
                }),
                (Dictionary.MonthlyPrediction, new[]
                {
                    model.PersonalHousesOccupiedEnergies.Month.CycleDescription
                }),
                (Dictionary.DailyPrediction, new[]
                {
                    model.PersonalHousesOccupiedEnergies.Day.CycleDescription
                })
            };

            model.AlchemisedSummary = await AIService.MergeTextsIntoSummaryAsync(textToMerge);
            model.AlchemisedDescription = await AIService.MergeTextsAsync(textToMerge);
            model.AIMergedProfileTextIsSet = true;

            return model;
        }

        public NineStarKiModel CalculateNineStarKiProfile(PersonModel personModel, DateTime today)
        {
            return CalculateNineStarKiProfile(personModel, false, false, today);
        }

        public NineStarKiModel CalculateNineStarKiProfile(PersonModel personModel, bool isCompatibility = false,
            bool isMyProfile = false, DateTime? today = null, ECalculationMethod calculationMethod = ECalculationMethod.Chinese, ECalculatorType calculatorType = ECalculatorType.Simple, bool includeCycles = false, bool includePlannerData = false, string userTimeZoneId = "", EHousesDisplay housesDisplay = EHousesDisplay.SolarHouse, bool invertDailyAndHourlyKiForSouthernHemisphere = false, bool invertDailyAndHourlyCycleKiForSouthernHemisphere = false, EDisplayDataForPeriod displayDataForPeriod = EDisplayDataForPeriod.SelectedDate, bool includeMoonPhases = true)
        {
            // A prediction date is a wall-clock value in the current location.
            // Legacy callers without a current zone use UTC, never the birth zone.
            userTimeZoneId = string.IsNullOrWhiteSpace(userTimeZoneId) ? "UTC" : userTimeZoneId;
            if (!DateTimeHelper.IsValidTimeZone(userTimeZoneId))
                throw new ArgumentException("Invalid prediction timezone.", nameof(userTimeZoneId));

            DateTime instant = DateTime.UtcNow;
            bool useNow = displayDataForPeriod == EDisplayDataForPeriod.Now || !today.HasValue;
            bool hasInstant = useNow || today.Value.Kind == DateTimeKind.Utc;
            DateTime cycleInstantUtc = useNow ? instant : hasInstant ? today.Value : DateTime.MinValue;
            DateTime selectedDateTime = useNow
                ? DateTimeHelper.ConvertToLocaleDateTime(instant, userTimeZoneId)
                : today.Value.Kind == DateTimeKind.Utc
                    ? DateTimeHelper.ConvertToLocaleDateTime(today.Value, userTimeZoneId)
                    : DateTime.SpecifyKind(today.Value, DateTimeKind.Unspecified);
            selectedDateTime = DateTime.SpecifyKind(selectedDateTime, DateTimeKind.Unspecified);
            var cacheKey = $"CalculateNineStarKiProfileFromModel_{personModel.DateOfBirth:yyyyMMddHHmm}_{personModel.TimeOfBirth.ToString()}_{personModel.BirthTimeZoneId}_{personModel.Name}_{personModel.Gender}_{isCompatibility}_{isMyProfile}_{calculationMethod}_{calculatorType}_{includeCycles}_{housesDisplay}_{selectedDateTime:yyyyMMddHHmmss}_{(hasInstant ? cycleInstantUtc.ToString(useNow ? "yyyyMMddHHmm" : "yyyyMMddHHmmss") : "")}_{invertDailyAndHourlyKiForSouthernHemisphere}_{invertDailyAndHourlyCycleKiForSouthernHemisphere}_{displayDataForPeriod}_{userTimeZoneId}_{includeMoonPhases}";
            var result = GetOrAddToCache(cacheKey, () =>
            {
                personModel = personModel.CreateRequestCopy(new CalculationCopyContext());

                NineStarKiModel model = null;

                var preciseEpochEnergy = _astronomyService.GetNineStarKiEightyOneYearKi(personModel.DateOfBirth, personModel.BirthTimeZoneId);
                var preciseGenerationalEnergy = _astronomyService.GetNineStarKiNineYearKi(personModel.DateOfBirth, personModel.BirthTimeZoneId);
                var preciseMainEnergy = _astronomyService.GetNineStarKiYearlyKi(personModel.DateOfBirth, personModel.BirthTimeZoneId);
                var preciseEmotionalEnergy = _astronomyService.GetNineStarKiMonthlyKi(personModel.DateOfBirth, personModel.BirthTimeZoneId);
                var preciseEmotionalEnergyForInvertedYear = _astronomyService.GetNineStarKiMonthlyKi(personModel.DateOfBirth, personModel.BirthTimeZoneId, true);
                var preciseDayStarEnergy = _astronomyService.GetNineStarKiDailyKi(personModel.DateOfBirth, personModel.BirthTimeZoneId);
                var preciseHourlyEnergy = _astronomyService.GetNineStarKiHourlyKi(personModel.DateOfBirth, personModel.BirthTimeZoneId);

                if (includeCycles)
                {
                    // Preserve the actual instant for "now", including a repeated DST hour.
                    var cycleInstant = hasInstant ? cycleInstantUtc : selectedDateTime;
                    var cycleZone = hasInstant ? "UTC" : userTimeZoneId;
                    var preciseEightyOneYearCycleEnergy =
                        _astronomyService.GetNineStarKiEightyOneYearKi(cycleInstant, cycleZone);
                    var preciseNineYearCycleEnergy =
                        _astronomyService.GetNineStarKiNineYearKi(cycleInstant, cycleZone);
                    var preciseYearCycleEnergy =
                        _astronomyService.GetNineStarKiYearlyKi(cycleInstant, cycleZone);
                    var preciseMonthCycleEnergy =
                        _astronomyService.GetNineStarKiMonthlyKi(cycleInstant, cycleZone);
                    var preciseMonthCycleEnergyForInvertedYear =
                        _astronomyService.GetNineStarKiMonthlyKi(cycleInstant, cycleZone, true);
                    var preciseDailyCycleEnergies =
                        _astronomyService.GetNineStarKiDailyKis(selectedDateTime, userTimeZoneId);
                    var preciseHourlyCycleEnergy =
                        _astronomyService.GetNineStarKiHourlyKi(cycleInstant, cycleZone);

                    model = new NineStarKiModel(personModel, preciseEpochEnergy, preciseGenerationalEnergy,
                        preciseMainEnergy, preciseEmotionalEnergy, preciseEmotionalEnergyForInvertedYear,
                        preciseDayStarEnergy.DailyKi, preciseHourlyEnergy,
                        preciseEightyOneYearCycleEnergy, preciseNineYearCycleEnergy, preciseYearCycleEnergy, preciseMonthCycleEnergy, preciseMonthCycleEnergyForInvertedYear,
                        preciseDailyCycleEnergies, preciseHourlyCycleEnergy, selectedDateTime, calculationMethod, housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere, invertDailyAndHourlyCycleKiForSouthernHemisphere, userTimeZoneId, displayDataForPeriod, null, isCompatibility, calculatorType);
                }
                else
                {
                    model = new NineStarKiModel(personModel, preciseEpochEnergy, preciseGenerationalEnergy,
                        preciseMainEnergy, preciseEmotionalEnergy, preciseEmotionalEnergyForInvertedYear,
                        preciseDayStarEnergy.DailyKi, preciseHourlyEnergy,
                        5, 5, 5, 5, 5, new (int DailyKi, int? InvertedDailyKi)[] { (5, 5), (5, 5) }, 5, selectedDateTime, calculationMethod, housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere, invertDailyAndHourlyCycleKiForSouthernHemisphere, userTimeZoneId, displayDataForPeriod, null, isCompatibility, calculatorType);
                }

                if (includeMoonPhases)
                {
                    model.MoonPhase = _astrologyService.GetMoonPhase(hasInstant ? cycleInstantUtc : selectedDateTime, hasInstant ? "UTC" : userTimeZoneId, true, model.MainEnergy);
                }

                model.Lichun = _astronomyService.GetLichun(hasInstant ? cycleInstantUtc : selectedDateTime,
                    hasInstant ? "UTC" : userTimeZoneId);

                model.YearlyDirections = GetYearlyDirections(model);
                model.MonthlyDirections = GetMonthlyDirections(model);

                if (isCompatibility)
                {
                    model.IsShowSummary = false;
                }

                model.IsMyProfile = isMyProfile;
                model.IsProcessed = true;
                model.IsCompatibility = isCompatibility;

                return model;

            }, useNow ? TimeSpan.FromMinutes(1) : TimeSpan.FromDays(30));
            return CreateProfileResult(result);
        }

        public CompatibilityModel CalculateCompatibility(DateTime dateOfBirth1, EGender gender1, DateTime dateOfBirth2,
            EGender gender2)
        {
            return CalculateCompatibility(
                new PersonModel
                {
                    DateOfBirth = dateOfBirth1,
                    Gender = gender1
                }, new PersonModel
                {
                    DateOfBirth = dateOfBirth2,
                    Gender = gender2
                }, false);

        }

        public CompatibilityModel CalculateCompatibility(PersonModel personModel1, PersonModel personModel2,
            bool isHideSexuality, ECalculationMethod calculationMethod = ECalculationMethod.Chinese, ECalculatorType calculatorType = ECalculatorType.Advanced)
        {
            var nineStarKiModel1 = CalculateNineStarKiProfile(personModel1, true, false, null, calculationMethod, calculatorType);
            var nineStarKiModel2 = CalculateNineStarKiProfile(personModel2, true, false, null, calculationMethod, calculatorType);

            var model = new CompatibilityModel(nineStarKiModel1, nineStarKiModel2)
            {
                IsProcessed = true,
                IsHideSexualChemistry = isHideSexuality
            };

            if (string.IsNullOrEmpty(nineStarKiModel1.PersonModel.Name))
            {
                nineStarKiModel1.PersonModel.Name = Dictionary.FirstPerson;
            }

            if (string.IsNullOrEmpty(nineStarKiModel2.PersonModel.Name))
            {
                nineStarKiModel2.PersonModel.Name = Dictionary.SecondPerson;
            }

            return model;
        }

        public NineStarKiSummaryViewModel GetNineStarKiSummaryViewModel()
        {
            return GetOrAddToCache("GetNineStarKiSummaryViewModel", () =>
            {
                var eightyOneYearEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Water, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Soil, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Thunder, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Wind, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.CoreEarth, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Heaven, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Lake, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Mountain, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Fire, ENineStarKiEnergyType.EpochEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.EpochEnergy}
                };

                var nineYearEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Water, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Soil, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Thunder, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Wind, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.CoreEarth, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Heaven, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Lake, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Mountain, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Fire, ENineStarKiEnergyType.GenerationalEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.GenerationalEnergy}
                };

                var yearEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Water, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Soil, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Thunder, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Wind, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.CoreEarth, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Heaven, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Lake, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Mountain, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Fire, ENineStarKiEnergyType.MainEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.YearlyCycleEnergy}
                };

                var monthEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Water, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Soil, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Thunder, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Wind, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.CoreEarth, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Heaven, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Lake, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Mountain, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Fire, ENineStarKiEnergyType.CharacterEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.MonthlyCycleEnergy}
                };

                var dailyEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Water, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Soil, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Thunder, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Wind, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.CoreEarth, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Heaven, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Lake, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Mountain, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Fire, ENineStarKiEnergyType.DailyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.DailyEnergy}
                };

                var hourlyEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Water, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Soil, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Thunder, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Wind, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.CoreEarth, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Heaven, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Lake, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Mountain, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy},
                    new NineStarKiEnergy(ENineStarKiEnergy.Fire, ENineStarKiEnergyType.HourlyEnergy){EnergyCycleType = ENineStarKiEnergyCycleType.HourlyEnergy}
                };

                var dynamicEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Thunder, ENineStarKiEnergyType.MainEnergy),
                    new NineStarKiEnergy(ENineStarKiEnergy.Heaven, ENineStarKiEnergyType.MainEnergy),
                    new NineStarKiEnergy(ENineStarKiEnergy.Fire, ENineStarKiEnergyType.MainEnergy)
                };
                var staticEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Soil, ENineStarKiEnergyType.MainEnergy),
                    new NineStarKiEnergy(ENineStarKiEnergy.CoreEarth, ENineStarKiEnergyType.MainEnergy),
                    new NineStarKiEnergy(ENineStarKiEnergy.Mountain, ENineStarKiEnergyType.MainEnergy)
                };
                var reflectiveEnergies = new List<NineStarKiEnergy>
                {
                    new NineStarKiEnergy(ENineStarKiEnergy.Water, ENineStarKiEnergyType.MainEnergy),
                    new NineStarKiEnergy(ENineStarKiEnergy.Wind, ENineStarKiEnergyType.MainEnergy),
                    new NineStarKiEnergy(ENineStarKiEnergy.Lake, ENineStarKiEnergyType.MainEnergy)
                };

                return new NineStarKiSummaryViewModel(eightyOneYearEnergies, nineYearEnergies, yearEnergies,
                    monthEnergies, dailyEnergies, hourlyEnergies, dynamicEnergies, staticEnergies,
                    reflectiveEnergies);
            }, TimeSpan.FromDays(30));
        }

        public PlannerViewModel
            GetPlannerData(
                DateTime dateOfBirth,
                string birthTimeZoneId,
                TimeSpan timeOfBirth,
                EGender gender,
                DateTime selectedDateTime,
                string userTimeZoneId,
                ECalculationMethod calculationMethod,
                ECalculatorType calculatorType,
                EDisplayDataForPeriod displayDataForPeriod,
                EHousesDisplay housesDisplay,
                bool invertDailyAndHourlyKiForSouthernHemisphere,
                bool invertDailyAndHourlyCycleKiForSouthernHemisphere,
                EPlannerView view = EPlannerView.Year,
                EScopeDisplay display = EScopeDisplay.PersonalKi,
                EPlannerNavigationDirection navigationDirection = EPlannerNavigationDirection.None,
                NineStarKiModel nineStarKiModel = null, bool includeMoonPhases = true)
        {
#if DEBUG
            var plannerTimer = Stopwatch.StartNew();
            var stageTimer = Stopwatch.StartNew();
            var traceId = Guid.NewGuid().ToString("N").Substring(0, 8);
            var traceContext = $"GetPlannerData [{traceId}] {view} {selectedDateTime:yyyy-MM-dd}";
            var cacheMiss = false;
            Action<string> tracePlanner = stage =>
            {
                Debug.WriteLine($"{traceContext}: {stage}; stage {stageTimer.ElapsedMilliseconds} ms, total {plannerTimer.ElapsedMilliseconds} ms.");
                stageTimer.Restart();
            };
            tracePlanner("starting");
#endif
            var requestedProfile = nineStarKiModel;
            var result = GetOrAddToCache($"GetPlannerData_{view.ToString()}_{dateOfBirth:yyyyMMddHHmm}_{birthTimeZoneId}_{timeOfBirth.ToString()}_" +
                                   $"{gender}_{selectedDateTime:yyyyMMddHHmm}_{userTimeZoneId}_{calculationMethod}_{calculatorType}_{displayDataForPeriod}" +
                                   $"{userTimeZoneId}_{housesDisplay}_" +
                                   $"{invertDailyAndHourlyKiForSouthernHemisphere}_" +
                                   $"{invertDailyAndHourlyCycleKiForSouthernHemisphere}_" +
                                   $"{display}_{navigationDirection}_{nineStarKiModel?.SelectedDate:yyyyMMddHHmm}_{includeMoonPhases}", () =>
            {
#if DEBUG
                cacheMiss = true;
                tracePlanner("cache miss; GetLichun starting");
#endif
                nineStarKiModel = nineStarKiModel?.CreateRequestCopy(new CalculationCopyContext());
                var energies = new List<PlannerViewModelItem>();
                var lichun = _astronomyService.GetLichun(selectedDateTime, userTimeZoneId);
#if DEBUG
                tracePlanner("GetLichun completed; profile resolution starting");
                var reusedProfile = nineStarKiModel != null;
#endif
                // Add time of birth
                dateOfBirth = DateTime.SpecifyKind(dateOfBirth.Date.Add(timeOfBirth), DateTimeKind.Unspecified);
                nineStarKiModel = nineStarKiModel ?? CalculateNineStarKiProfile(new PersonModel
                {
                    DateOfBirth = dateOfBirth,
                    BirthTimeZoneId = birthTimeZoneId,
                    TimeOfBirth = timeOfBirth,
                    Gender = gender
                }, false, false, selectedDateTime, calculationMethod, calculatorType, true, false, userTimeZoneId,
                    housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere, invertDailyAndHourlyCycleKiForSouthernHemisphere,
                    includeMoonPhases: includeMoonPhases);
#if DEBUG
                tracePlanner(reusedProfile ? "supplied profile reused" : "CalculateNineStarKiProfile completed");
#endif

                var plannerModel = new PlannerViewModel
                {
                    View = view,
                    Display = display,
                    HousesDisplay = housesDisplay,
                    NineStarKiModel = nineStarKiModel,
                    Lichun = lichun,
                    SelectedDateTime = selectedDateTime
                };

                if (includeMoonPhases && (view == EPlannerView.Month || view == EPlannerView.Day))
                {
                    plannerModel.MoonPhase = _astrologyService.GetMoonPhase(selectedDateTime, userTimeZoneId, true,
                        nineStarKiModel.MainEnergy);
                }

                var localNow = nineStarKiModel.SelectedDate.Value;
#if DEBUG
                tracePlanner("model setup and optional parent moon phase completed; period lookup starting");
#endif

                switch (view)
                {
                    case EPlannerView.EightyOneYear:
                        var eightyOneYearPeriod = _astronomyService.GetNineStarKiEightyOneYearPeriod(selectedDateTime, userTimeZoneId);

                        if (navigationDirection == EPlannerNavigationDirection.Forward)
                        {
                            eightyOneYearPeriod =
                                _astronomyService.GetNineStarKiEightyOneYearPeriod(
                                    eightyOneYearPeriod.PeriodEndsOn.AddDays(3), userTimeZoneId);
                            selectedDateTime = selectedDateTime.AddYears(81);
                        }
                        else if (navigationDirection == EPlannerNavigationDirection.Back)
                        {
                            eightyOneYearPeriod =
                                _astronomyService.GetNineStarKiEightyOneYearPeriod(
                                    eightyOneYearPeriod.PeriodStartsOn.AddDays(-3), userTimeZoneId);
                            selectedDateTime = selectedDateTime.AddYears(-81);
                        }

                        if (!selectedDateTime.IsBetween(eightyOneYearPeriod.PeriodStartsOn,
                            eightyOneYearPeriod.PeriodEndsOn))
                        {
                            selectedDateTime = eightyOneYearPeriod.PeriodStartsOn;
                        }

                        var nineYearPeriodsForPeriod =
                            _astronomyService.GetNineStarKiNineYearPeriodsWithinEightyOneYearPeriod(eightyOneYearPeriod.PeriodStartsOn.AddDays(3), userTimeZoneId);

                        foreach (var nineYearPeriodSlot in nineYearPeriodsForPeriod)
                        {
                            var globalEnergy = nineStarKiModel.GetGlobalCycleEnergy(nineYearPeriodSlot.NineYearKi, ENineStarKiEnergyCycleType.GenerationalEnergy);
                            var energy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.GetPersonalCycleEnergy(nineYearPeriodSlot.NineYearKi,
                                        ENineStarKiEnergyCycleType.GenerationalEnergy)

                                : globalEnergy;

                            var isActive =
                                localNow.Date.IsBetween(nineYearPeriodSlot.PeriodStartsOn, nineYearPeriodSlot.PeriodEndsOn);

                            energies.Add(new PlannerViewModelItem(energy, energy, nineYearPeriodSlot.PeriodStartsOn, nineYearPeriodSlot.PeriodEndsOn, isActive, EPlannerView.NineYear, null, new MagicSquareViewModel
                            {
                                PersonalHouseOccupied = energy,
                                PersonalChartEnergy = nineStarKiModel.PersonalChartEnergies.Generation,
                                GlobalKi = globalEnergy
                            }));
                        }

                        if (navigationDirection != EPlannerNavigationDirection.None)
                        {
                            nineStarKiModel = CalculateNineStarKiProfile(new PersonModel
                            {
                                DateOfBirth = dateOfBirth,
                                BirthTimeZoneId = birthTimeZoneId,
                                TimeOfBirth = timeOfBirth,
                                Gender = gender
                            }, false, false, eightyOneYearPeriod.PeriodStartsOn.AddDays(3), calculationMethod, calculatorType, true, false, userTimeZoneId,
                                                  housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere, invertDailyAndHourlyCycleKiForSouthernHemisphere, EDisplayDataForPeriod.SelectedDate, includeMoonPhases: includeMoonPhases);
                        }

                        plannerModel.Energy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.PersonalHousesOccupiedEnergies.Epoch : nineStarKiModel.GlobalCycleEnergies.Epoch;
                        plannerModel.PeriodStartsOn = eightyOneYearPeriod.PeriodStartsOn;
                        plannerModel.PeriodEndsOn = eightyOneYearPeriod.PeriodEndsOn;
                        plannerModel.Energies = energies;

                        break;

                    case EPlannerView.NineYear:
                        var nineYearPeriod = _astronomyService.GetNineStarKiNineYearPeriod(selectedDateTime, userTimeZoneId);

                        if (navigationDirection == EPlannerNavigationDirection.Forward)
                        {
                            nineYearPeriod = _astronomyService.GetNineStarKiNineYearPeriod(nineYearPeriod.PeriodEndsOn.AddDays(3), userTimeZoneId);
                            selectedDateTime = selectedDateTime.AddYears(9);
                        }
                        else if (navigationDirection == EPlannerNavigationDirection.Back)
                        {
                            nineYearPeriod = _astronomyService.GetNineStarKiNineYearPeriod(nineYearPeriod.PeriodStartsOn.AddDays(-3), userTimeZoneId);
                            selectedDateTime = selectedDateTime.AddYears(-9);
                        }

                        if (!selectedDateTime.IsBetween(nineYearPeriod.PeriodStartsOn,
                            nineYearPeriod.PeriodEndsOn))
                        {
                            selectedDateTime = nineYearPeriod.PeriodStartsOn;
                        }

                        var yearsForNineYearPeriod =
                            _astronomyService.GetNineStarKiYearlyPeriodsForNineYearPeriod(nineYearPeriod.PeriodStartsOn.AddDays(3), userTimeZoneId);

                        foreach (var year in yearsForNineYearPeriod)
                        {
                            var globalEnergy = nineStarKiModel.GetGlobalCycleEnergy(year.YearlyKi, ENineStarKiEnergyCycleType.YearlyCycleEnergy);
                            var energy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.GetPersonalCycleEnergy(year.YearlyKi, ENineStarKiEnergyCycleType.YearlyCycleEnergy) : globalEnergy;

                            var isActive =
                                localNow.Date.IsBetween(year.PeriodStartsOn, year.PeriodEndsOn);

                            energies.Add(new PlannerViewModelItem(energy, energy, year.PeriodStartsOn, year.PeriodEndsOn, isActive, EPlannerView.Year, null, new MagicSquareViewModel
                            {
                                PersonalHouseOccupied = energy,
                                PersonalChartEnergy = nineStarKiModel.PersonalChartEnergies.Generation,
                                GlobalKi = globalEnergy
                            }));
                        }

                        if (navigationDirection != EPlannerNavigationDirection.None)
                        {
                            nineStarKiModel = CalculateNineStarKiProfile(new PersonModel
                            {
                                DateOfBirth = dateOfBirth,
                                BirthTimeZoneId = birthTimeZoneId,
                                TimeOfBirth = timeOfBirth,
                                Gender = gender
                            }, false, false, nineYearPeriod.PeriodStartsOn.AddDays(3), calculationMethod, calculatorType, true, false, userTimeZoneId,
                                housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere, invertDailyAndHourlyCycleKiForSouthernHemisphere, EDisplayDataForPeriod.SelectedDate, includeMoonPhases: includeMoonPhases);
                        }

                        plannerModel.Energy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.PersonalHousesOccupiedEnergies.Generation : nineStarKiModel.GlobalCycleEnergies.Generation;
                        plannerModel.PeriodStartsOn = nineYearPeriod.PeriodStartsOn;
                        plannerModel.PeriodEndsOn = nineYearPeriod.PeriodEndsOn;
                        plannerModel.Energies = energies;

                        break;

                    case EPlannerView.Month:
                        var selectedMonthPeriod = _astronomyService.GetNineStarKiMonthlyPeriodBoundaries(selectedDateTime, userTimeZoneId);

                        if (navigationDirection == EPlannerNavigationDirection.Forward)
                        {
                            selectedMonthPeriod = _astronomyService.GetNineStarKiMonthlyPeriodBoundaries(selectedMonthPeriod.PeriodEndsOn.AddDays(3), userTimeZoneId);

                            selectedDateTime = selectedDateTime.AddMonths(1);
                        }
                        else if (navigationDirection == EPlannerNavigationDirection.Back)
                        {
                            selectedMonthPeriod = _astronomyService.GetNineStarKiMonthlyPeriodBoundaries(selectedMonthPeriod.PeriodStartsOn.AddDays(-3), userTimeZoneId);

                            selectedDateTime = selectedDateTime.AddMonths(-1);
                        }

                        if (!selectedDateTime.IsBetween(selectedMonthPeriod.PeriodStartsOn,
                            selectedMonthPeriod.PeriodEndsOn))
                        {
                            selectedDateTime = selectedMonthPeriod.PeriodStartsOn;
                        }

#if DEBUG
                        tracePlanner("Month boundaries and navigation completed; daily astronomy batch starting");
#endif

                        var dailyPeriods =
                            _astronomyService.GetNineStarKiDailyEnergiesForMonth(selectedMonthPeriod.PeriodStartsOn.AddDays(3), userTimeZoneId);

#if DEBUG
                        tracePlanner("GetNineStarKiDailyEnergiesForMonth completed; daily row construction starting");
#endif

                        foreach (var dailyEnergy in dailyPeriods)
                        {
                            var preciseDailyCycleMorningEnergy = invertDailyAndHourlyCycleKiForSouthernHemisphere
                                ? NineStarKiModel.GetOppositeEnergyInMagicSquare(dailyEnergy.MorningKi)
                                : dailyEnergy.MorningKi;

                            var preciseInvertedDailyCycleMorningEnergy = dailyEnergy.InvertedMorningKi.HasValue && invertDailyAndHourlyCycleKiForSouthernHemisphere
                                ? NineStarKiModel.GetOppositeEnergyInMagicSquare(dailyEnergy.InvertedMorningKi.Value)
                                : dailyEnergy.InvertedMorningKi;

                            var preciseDailyCycleAfternoonEnergy = dailyEnergy.AfternoonKi.HasValue && invertDailyAndHourlyCycleKiForSouthernHemisphere
                                ? NineStarKiModel.GetOppositeEnergyInMagicSquare(dailyEnergy.AfternoonKi.Value)
                                : dailyEnergy.AfternoonKi;

                            var preciseInvertedDailyCycleAfternoonEnergy = dailyEnergy.InvertedAfternoonKi.HasValue && invertDailyAndHourlyCycleKiForSouthernHemisphere
                                ? NineStarKiModel.GetOppositeEnergyInMagicSquare(dailyEnergy.InvertedAfternoonKi.Value)
                                : dailyEnergy.InvertedAfternoonKi;

                            var globalEnergy = nineStarKiModel.GetGlobalCycleEnergy(preciseDailyCycleMorningEnergy, ENineStarKiEnergyCycleType.DailyEnergy);
                            var morningEnergy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.GetPersonalCycleEnergy(preciseDailyCycleMorningEnergy, ENineStarKiEnergyCycleType.DailyEnergy) : globalEnergy;

                            var afternoonEnergy = display == EScopeDisplay.PersonalKi ? preciseDailyCycleAfternoonEnergy.HasValue ? nineStarKiModel.GetPersonalCycleEnergy(preciseDailyCycleAfternoonEnergy.Value, ENineStarKiEnergyCycleType.DailyEnergy) : morningEnergy : nineStarKiModel.GetGlobalCycleEnergy(preciseDailyCycleAfternoonEnergy.Value, ENineStarKiEnergyCycleType.DailyEnergy);

                            var isActive = dailyEnergy.Day.Date == localNow.Date;

                            var moonPhase = includeMoonPhases
                                ? _astrologyService.GetMoonPhase(dailyEnergy.Day.Date, userTimeZoneId, false, nineStarKiModel.MainEnergy)
                                : null;

                            energies.Add(new PlannerViewModelItem(morningEnergy, afternoonEnergy, dailyEnergy.Day, dailyEnergy.Day, isActive, EPlannerView.Day, moonPhase, new MagicSquareViewModel
                            {
                                PersonalHouseOccupied = morningEnergy,
                                PersonalChartEnergy = nineStarKiModel.PersonalChartEnergies.Day,
                                GlobalKi = globalEnergy
                            }));
                        }

#if DEBUG
                        tracePlanner("daily rows completed (includes optional row moon phases); navigation profile starting");
#endif

                        if (navigationDirection != EPlannerNavigationDirection.None)
                        {
                            nineStarKiModel = CalculateNineStarKiProfile(new PersonModel
                            {
                                DateOfBirth = dateOfBirth,
                                BirthTimeZoneId = birthTimeZoneId,
                                TimeOfBirth = timeOfBirth,
                                Gender = gender
                            }, false, false, selectedDateTime, calculationMethod, calculatorType, true, false, userTimeZoneId,
                                housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere, invertDailyAndHourlyCycleKiForSouthernHemisphere,
                                EDisplayDataForPeriod.SelectedDate, includeMoonPhases: includeMoonPhases);
                        }

                        plannerModel.Energy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.PersonalHousesOccupiedEnergies.Month : nineStarKiModel.GlobalCycleEnergies.Month;
                        plannerModel.PeriodStartsOn = selectedMonthPeriod.PeriodStartsOn;
                        plannerModel.PeriodEndsOn = selectedMonthPeriod.PeriodEndsOn;
                        plannerModel.Energies = energies;

                        break;

                    case EPlannerView.Day:

                        if (navigationDirection == EPlannerNavigationDirection.Forward)
                        {
                            selectedDateTime = selectedDateTime.AddDays(1);
                        }
                        else if (navigationDirection == EPlannerNavigationDirection.Back)
                        {
                            selectedDateTime = selectedDateTime.AddDays(-1);
                        }

                        var hourlyPeriods =
                            _astronomyService.GetNineStarKiHourlyPeriodsForDay(selectedDateTime, userTimeZoneId);

                        foreach (var hourlyPeriod in hourlyPeriods)
                        {
                            var preciseHourlyCycleEnergy = invertDailyAndHourlyCycleKiForSouthernHemisphere
                                ? NineStarKiModel.GetOppositeEnergyInMagicSquare(hourlyPeriod.HourlyKi)
                                : hourlyPeriod.HourlyKi;

                            var globalEnergy = nineStarKiModel.GetGlobalCycleEnergy(preciseHourlyCycleEnergy, ENineStarKiEnergyCycleType.HourlyEnergy);
                            var personalHourlyEnergy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.GetPersonalCycleEnergy(preciseHourlyCycleEnergy, ENineStarKiEnergyCycleType.HourlyEnergy) : globalEnergy;

                            // For hourly view, always use local Now
                            localNow = DateTimeHelper.ConvertToLocaleDateTime(DateTime.UtcNow, userTimeZoneId);
                            var isActive = localNow.IsBetween(hourlyPeriod.SegmentStartsOn, hourlyPeriod.SegmentEndsOn);

                            energies.Add(new PlannerViewModelItem(personalHourlyEnergy, personalHourlyEnergy, hourlyPeriod.SegmentStartsOn, hourlyPeriod.SegmentEndsOn, isActive, EPlannerView.Day, null, new MagicSquareViewModel
                            {
                                PersonalHouseOccupied = personalHourlyEnergy,
                                PersonalChartEnergy = nineStarKiModel.PersonalChartEnergies.Hour,
                                GlobalKi = globalEnergy
                            }));
                        }

                        if (navigationDirection != EPlannerNavigationDirection.None)
                        {
                            nineStarKiModel = CalculateNineStarKiProfile(new PersonModel
                            {
                                DateOfBirth = dateOfBirth,
                                BirthTimeZoneId = birthTimeZoneId,
                                TimeOfBirth = timeOfBirth,
                                Gender = gender
                            }, false, false, selectedDateTime, calculationMethod, calculatorType, true, false, userTimeZoneId,
                                housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere, invertDailyAndHourlyCycleKiForSouthernHemisphere,
                                EDisplayDataForPeriod.SelectedDate, includeMoonPhases: includeMoonPhases);
                        }

                        plannerModel.Energy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.PersonalHousesOccupiedEnergies.Day : nineStarKiModel.GlobalCycleEnergies.Day;
                        plannerModel.PeriodStartsOn = selectedDateTime.Date;
                        plannerModel.PeriodEndsOn = selectedDateTime.Date.AddHours(23).AddMinutes(59).AddSeconds(59);
                        plannerModel.Energies = energies;

                        break;

                    // Year
                    default:
                        var yearlyPeriod = _astronomyService.GetNineStarKiYearlyPeriod(selectedDateTime, userTimeZoneId);

                        if (navigationDirection == EPlannerNavigationDirection.Forward)
                        {
                            yearlyPeriod = _astronomyService.GetNineStarKiYearlyPeriod(yearlyPeriod.PeriodEndsOn.AddDays(3), userTimeZoneId);

                            selectedDateTime = selectedDateTime.AddYears(1);
                        }
                        else if (navigationDirection == EPlannerNavigationDirection.Back)
                        {
                            yearlyPeriod = _astronomyService.GetNineStarKiYearlyPeriod(yearlyPeriod.PeriodStartsOn.AddDays(-3), userTimeZoneId);

                            selectedDateTime = selectedDateTime.AddYears(-1);
                        }

                        if (!selectedDateTime.IsBetween(yearlyPeriod.PeriodStartsOn,
                            yearlyPeriod.PeriodEndsOn))
                        {
                            selectedDateTime = yearlyPeriod.PeriodStartsOn;
                        }

#if DEBUG
                        tracePlanner("Year boundaries and navigation completed; monthly astronomy batch starting");
#endif

                        var periodsStart = yearlyPeriod.PeriodStartsOn.AddDays(3);

                        var needsInvertedMonthlyPeriods =
                            display == EScopeDisplay.PersonalKi &&
                            nineStarKiModel.CalculationMethod == ECalculationMethod.Chinese &&
                            nineStarKiModel.PersonModel.Gender.IsYin();

                        var monthlyPeriodsForYear = _astronomyService.GetNineStarKiMonthlyPeriods(
                            periodsStart,
                            userTimeZoneId,
                            invert: needsInvertedMonthlyPeriods
                        );

#if DEBUG
                        tracePlanner("GetNineStarKiMonthlyPeriods completed; monthly row construction starting");
#endif

                        foreach (var monthlyPeriod in monthlyPeriodsForYear)
                        {
                            var globalEnergy = nineStarKiModel.GetGlobalCycleEnergy(
                                monthlyPeriod.MonthlyKi,
                                ENineStarKiEnergyCycleType.MonthlyCycleEnergy
                            );
                            var energy = display == EScopeDisplay.PersonalKi
                                ? nineStarKiModel.GetPersonalCycleEnergy(
                                    monthlyPeriod.MonthlyKi,
                                    ENineStarKiEnergyCycleType.MonthlyCycleEnergy
                                )
                                : globalEnergy;

                            var isActive = localNow.Date.IsBetween(monthlyPeriod.PeriodStartsOn, monthlyPeriod.PeriodEndsOn);

                            energies.Add(new PlannerViewModelItem(
                                energy,
                                energy,
                                monthlyPeriod.PeriodStartsOn,
                                monthlyPeriod.PeriodEndsOn,
                                isActive,
                                EPlannerView.Month,
                                null,
                                new MagicSquareViewModel
                                {
                                    PersonalHouseOccupied = energy,
                                    PersonalChartEnergy = nineStarKiModel.PersonalChartEnergies.Year,
                                    GlobalKi = globalEnergy
                                }
                            ));
                        }

#if DEBUG
                        tracePlanner("monthly rows completed; navigation profile starting");
#endif

                        if (navigationDirection != EPlannerNavigationDirection.None)
                        {
                            nineStarKiModel = CalculateNineStarKiProfile(new PersonModel
                            {
                                DateOfBirth = dateOfBirth,
                                BirthTimeZoneId = birthTimeZoneId,
                                TimeOfBirth = timeOfBirth,
                                Gender = gender
                            }, false, false, selectedDateTime, calculationMethod, calculatorType, true, false, userTimeZoneId,
                                housesDisplay, invertDailyAndHourlyKiForSouthernHemisphere, invertDailyAndHourlyCycleKiForSouthernHemisphere,
                                EDisplayDataForPeriod.SelectedDate, includeMoonPhases: includeMoonPhases);
                        }

                        plannerModel.Energy = display == EScopeDisplay.PersonalKi ? nineStarKiModel.PersonalHousesOccupiedEnergies.Year : nineStarKiModel.GlobalCycleEnergies.Year;
                        plannerModel.PeriodStartsOn = yearlyPeriod.PeriodStartsOn;
                        plannerModel.PeriodEndsOn = yearlyPeriod.PeriodEndsOn;
                        plannerModel.Energies = energies;

                        break;
                }

                // Update selected time (in case of navigation)
                plannerModel.SelectedDateTime = selectedDateTime;

#if DEBUG
                tracePlanner("planner assembly completed");
#endif

                return plannerModel;

            }, TimeSpan.FromDays(30));
#if DEBUG
            tracePlanner(cacheMiss ? "cache miss completed" : "cache hit completed");
#endif
            var context = new CalculationCopyContext();
            if (requestedProfile != null)
            {
                // Request-specific names/flags/attached presentation never come from a cached caller.
                context.UseCopy(result.NineStarKiModel, requestedProfile.CreateRequestCopy(context));
            }
            var copy = result.CreateRequestCopy(context);
            if (requestedProfile == null)
                ApplyRequestPresentation(copy.NineStarKiModel);
            return copy;
        }

        private static NineStarKiModel CreateProfileResult(NineStarKiModel model)
        {
            var copy = model.CreateRequestCopy();
            ApplyRequestPresentation(copy);
            return copy;
        }

        private static void ApplyRequestPresentation(NineStarKiModel model)
        {
            model.ScopeDisplay = K9.WebApplication.Helpers.SessionHelper.GetCurrentUserScopeDisplay();
            model.EnergyDisplay = (EEnergyDisplay)K9.WebApplication.Helpers.SessionHelper.GetEnergyDefaultDisplay();
            model.ShowDirections = K9.WebApplication.Helpers.SessionHelper.GetShowDirections();
            model.TimeOfBirthKnown = K9.WebApplication.Helpers.SessionHelper.GetBirthTimeIsKnown();
        }

        private NineStarKiEnergy GetInvertedEnergy(NineStarKiEnergy energy)
        {
            return new NineStarKiEnergy((ENineStarKiEnergy)NineStarKiModel.GetOppositeEnergyInMagicSquare(energy.EnergyNumber));
        }

        private NineStarKiDirections GetYearlyDirections(NineStarKiModel model)
        {
            var houseOfFive = model.GlobalCycleEnergies.Year.GetHouseOfFive();

            return new NineStarKiDirections(houseOfFive,
                GetInvertedEnergy(houseOfFive),
                model.PersonalHousesOccupiedEnergies.Year,
                GetInvertedEnergy(model.PersonalHousesOccupiedEnergies.Year),
                model.PersonalChartEnergies.Year);
        }

        private NineStarKiDirections GetMonthlyDirections(NineStarKiModel model)
        {
            var houseOfFive = model.GlobalCycleEnergies.Month.GetHouseOfFive();

            return new NineStarKiDirections(houseOfFive,
                GetInvertedEnergy(houseOfFive),
                model.PersonalHousesOccupiedEnergies.Month,
                GetInvertedEnergy(model.PersonalHousesOccupiedEnergies.Month),
                model.PersonalChartEnergies.Month);
        }
    }
}
# Application service and controller reuse

Scope: the current `webapp/WebApplication/Services` implementations/interfaces and `Controllers` sources, with the supporting packages, cache/model and session/membership contracts. The unencrypted sources were reviewed to map responsibilities and reuse points. `AstronomyService.cs` and `IAstronomyService.cs` are git-crypt protected; astronomy method names below are verified from their existing callers. A later owner-supplied plaintext copy was inspected to identify repeated solstice/solar-term work, and the owner applied the supplied caching revision through their local git-crypt checkout. The numerical solver bodies were preserved; the encrypted repository cannot be used here to verify their plaintext contents. The owner confirms the existing astronomy batch functions are tested and efficient. This map is not a runtime benchmark or a guarantee that every surrounding workflow is optimal.

## Shared infrastructure

`Services/BaseService.cs` inherits `Models/CachableBase.cs`, exposing the logger, repositories, authentication, configuration and mailer through `INineStarKiBasePackage`. Package declarations live under `ControllerPackages/` in namespace `K9.WebApplication.Packages`. `INineStarKiPackage` adds account, user, membership, contact and media-management services. Preserve constructor injection and the existing registrations.

`BaseNineStarKiController` sets roles/preferences, beta state and device information in `OnActionExecuting`. It provides preference actions, shared upload/image controls and `RenderPartialViewToString`. Its generic counterpart extends K9's `BaseController<T>` and converts curly markup to/from HTML through CRUD events. Existing admin CRUD controllers already use these hooks. Do not recreate generic CRUD or markup conversion.

`Current.UserId`/`GetUserId` preserve session impersonation before falling back to WebSecurity. `Helpers/SessionHelpers.cs` holds the application's `SessionHelper`; several controllers also alias K9's base helper. Inspect which helper is actually referenced. The user-preference collection getter tolerates absent session, but setters such as `SetValue` require it.

## Calculations and batching

| Existing entry point | Result and reuse |
| --- | --- |
| `NineStarKiService.CalculateNineStarKiProfile` | Full natal profile, optional cycles and moon phase/directions. Use for a snapshot; do not repeat per date when a planner batch fits. Pass all calculation options explicitly for non-session callers. |
| `NineStarKiService.CalculateCompatibility` | Shared compatibility calculation; used by Compatibility and API controllers. |
| `GetNineStarKiSummaryViewModel` | Cached energy/description collections used by the knowledge base and prediction endpoints. |
| `GetPlannerData`, EightyOneYear | Nine-year rows from `GetNineStarKiNineYearPeriodsWithinEightyOneYearPeriod`. |
| `GetPlannerData`, NineYear | Year rows from `GetNineStarKiYearlyPeriodsForNineYearPeriod`. |
| `GetPlannerData`, Year | Month rows from `GetNineStarKiMonthlyPeriods`; parent `Energy` is the year house. |
| `GetPlannerData`, Month | Daily/afternoon rows from `GetNineStarKiDailyEnergiesForMonth`; parent `Energy` is the month house when using its own selected-date profile. |
| `GetPlannerData`, Day | Hourly rows from `GetNineStarKiHourlyPeriodsForDay`. |
| `NineStarKiModel.GetPersonalCycleEnergy`/`GetGlobalCycleEnergy` | Existing personal/global mapping, house display and inversion logic; do not reimplement arithmetic in a controller/export. |
| `AstrologyService.GetMoonPhase` | Astronomy moon phase enriched with existing resource-backed lunar and yin/yang descriptions. |
| `NumerologyService.CalculateDailyPlannerCodes`, `CalculateMonthlyPlannerCodes`, `CalculateYearlyPlannerCodes`, `CalculateDharmaCodes` | Existing numerology batches. Use these rather than loops of individual forecast/profile calls. `GetDailyForecast`, `GetMonthlyForecast`, `GetYearlyForecast` supply detail. |
| `BiorhythmsService.Calculate` | Accepts an existing NineStarKiModel and produces results/summary with monthly astronomy boundaries. |
| `ReportsService.GetYearlyReport` | Account/report assembly and Year planner. Already demonstrates passing the calculated profile into `GetPlannerData`. |
| `GoogleCalendarService.GetCalendarEntries` | Year planner once per covered solar year, overlapping Month batches with the same profile, no lunar work when disabled, range trimming, houses and combined descriptions. ICS formatting/token handling stay in this service. |

The planner hierarchy does not return every lower level automatically: Year rows are months, not days. Expand the required child periods with the parent's `nineStarKiModel` to avoid repeating full profiles. Read year/month houses from their respective parent energies, rather than the reused profile's fixed snapshot. Obtain boundaries from the existing astronomy-backed periods; do not assume Gregorian months or hardcode February.

`GetPlannerData` takes a date-only birth date and separate time of birth and combines them itself. Pair local selected dates with user timezone and birth details with birth timezone. Preserve calculation method, calculator, house display, scope and both hemisphere options. `NineStarKiModel.IsCycleSwitchActive` depends on its selected date and existing `CYCLE_SWITCH_DATE`; refresh a reused profile across that state change without mutating cached objects.

## Combined descriptions

See [combined-predictions.md](combined-predictions.md). `CombinedPredictionHelper` owns shared personal/global resource lookup and legacy UI planner context, using existing astronomy batches and model mapping. `CombinedPrediction` is immutable. New combined month/day endpoints are separate from the unchanged generic actions; the planner and main month/day pills opt in, while knowledge-base and Additional Cycles stay generic. GlobalPredictions resources remain distinct from personal-house predictions. The private ICS service reuses the personal lookup without extra calculation.

## AJAX calculation contracts

`Views/Predictions/_CyclesJs.cshtml` sends the model's `CalculatorType` to `Predictions.GetPlanner` (required parameter) and `Predictions.GetAlchemy` (optional Simple default). Both URLs explicitly name Predictions because My Personal Chart also includes this partial. `Views/PersonalChart/_ProfileJs.cshtml` sends the same option explicitly to `PersonalChart.GetAlchemy`. Planner item detail requests must send `adultEnergy` (the model's main energy) to `GetDailyPredictions`; `solarEnergy` is not that action's parameter name and leaves its required enum unbound. Keep profile and predictions alchemy initializers distinct and restrict their selectors to their respective existing panel wrappers; both scripts and panels are present on My Personal Chart.

The 43 standalone JavaScript files in the web/mobile projects were reviewed after the owner committed their plaintext versions. Their AJAX calls cover preference updates, payment orchestration, locale and personal calendar operations, plus generic transport wrappers. None adds another direct planner/alchemy call requiring `calculatorType`. Preference updates intentionally send the selected mode as `value` with the existing preference `key`; personal calendar requests resolve saved calculator preferences on the server.

Validation for this correction uses JavaScript syntax and mocked request/panel checks for both calculator modes and both scripts on one page. It does not execute Razor routing or the IIS/.NET Framework application; verify planner navigation and profile/predictions alchemy locally after rebuilding.

## Email queue and transport safeguards

The marketing email checkbox uses the shared `Dictionary.AllowMarketingEmails` wording on registration and account settings. The wording refresh preserves existing stored preferences and checkbox behaviour. Registration currently preselects the checkbox; changing initial consent defaults requires a separate review and is not part of the wording refresh.

Email confirmation screens reuse `Dictionary.CheckJunkFolder` for a short junk/spam-folder reminder (initial and resent activation OTP, password reset, promo code, membership and donation payments, support acknowledgement, consultation booking/scheduling, and individual template send confirmation). Do not show the reminder on the already-activated account branch or on screens without an expected email. Keep the copy resource-backed and do not treat it as a guarantee of delivery.

General template sends reuse `EmailTemplateService.ParseForUser` with the loaded template and canonical Account unsubscribe endpoint. Admin template tests send immediately through the shared Mailer to the `SYSTEM` user's email address, including ordinary templates. Direct template sends (tests and immediate promotions) use `IEmailQueueService.SendEmailImmediatelyForUser` to create an already-processed history row after the SMTP attempt. Success sets `SentOn` and `Result = Success`; failure records the error and one failed attempt without `SentOn`, then propagates the SMTP exception. Neither is scheduled for Hangfire, and direct sends retain their existing repeat-send behaviour. History-write failures are logged separately and do not repeat SMTP; an accepted email may therefore lack a history row if persistence fails. These records use existing queue deduplication semantics for subsequent queued sends. Transactional/account emails without an EmailTemplateId are not added to this template queue. Normal template and bulk campaign scheduling is unchanged. Queue deduplication matches the requested user or contact independently; the address overload forwards its scheduled delay. Membership promotions treat an empty active-membership set as free and still skip active paid members. Hangfire's interface-level `DisableConcurrentExecution` guard reduces overlapping queue executions; it does not make SMTP delivery exactly-once if process/database failure occurs after SMTP acceptance.

Explicit permanent recipient-address failures (enhanced SMTP 5.1.1, 5.1.3 or 5.1.6, or the existing terminal mailbox error) stop immediately. The `EmailQueueRetryAttempts` EF6 migration adds `EmailQueueItem.FailedAttemptCount` (non-null int, existing rows start at zero). Each failed processing/send attempt increments it and persists the last failure and queue state in one update. After the first four recoverable failures, ScheduledOn moves to the next eligible attempt after 10, 30, 120 and 360 minutes respectively; the ten-minute Hangfire polling interval can add further delay. The fifth failure marks the row processed, leaves SentOn null, clears ScheduledOn and records a `Retry limit reached` result including the last error. A successful retry preserves the failure count for diagnosis. Skipped unsubscribed/missing/ineligible recipients do not count as attempted sends.

A retry-exhausted row is retained for operator review, not a hard bounce or unsubscribe. In particular, sender/reputation failures may become deliverable after an SMTP provider change. To requeue a reviewed unsent exhausted row, pause the queue first and reset only that row's FailedAttemptCount to 0, IsProcessed to false and ScheduledOn to the desired time (leave SentOn null); resume the queue after the provider problem is resolved. Do not requeue permanent recipient failures, sent rows or skipped recipients en masse. No SES bounce/complaint notification integration is present yet.

The shared Mailer honours isHtml, sends HTML with a plain-text alternative preserving absolute web/mail links, and uses native async calls and configured sender defaults. The queue obtains one lazy sequential batch session, reusing its authenticated SMTP connection; a failed send closes the session, and the next message connects anew without re-sending the failed item in the transport. Direct sends remain independent. Disconnect/dispose failures are logged without converting SMTP acceptance into failure; the queue writes IsProcessed, Result and SentOn together after acceptance (a database failure can still yield ambiguous delivery).

Optional fields in the existing encrypted SmtpConfiguration section are `SmtpRequireTls` (boolean, default false for legacy provider compatibility) and `SmtpMaxMessagesPerSecond` (integer, default 0 = disabled). ConfigHelper retains initialized defaults for absent properties explicitly marked DefaultValue; other settings retain existing binding behaviour. For SES use port 587 and require TLS; choose the rate below the account's quota and account for all senders/processes. The shared synchronous/asynchronous rate gate spaces attempts and serializes sends only when enabled; it is process-local, not a distributed or daily-quota limit. Do not store credentials in documentation or create alternate configuration files. Validate on Integration before enabling TLS/rate limits or changing provider.

### SES rollout

Use the standard IAM-created SMTP credentials for Europe (Ireland), server `email-smtp.eu-west-1.amazonaws.com`, port 587, and `SmtpRequireTls: true`. Keep credentials in the existing git-crypt-protected `SmtpConfiguration`; no new configuration files. Start with `SmtpMaxMessagesPerSecond: 5` conservatively beneath the account limit, accounting for the combined rates of all running environments/processes. The sender remains the existing NineStar support address; inbound mail stays on the existing hosting provider. The verified domain and individually verified sending address both use `bounce.9starkiastrology.com` as custom MAIL FROM, with default fallback; retain the existing root mail records. DMARC uses strict DKIM and relaxed SPF alignment (`adkim=s; aspf=r`), retaining the quarantine policy and reporting settings. Keep SES feedback forwarding and account-level suppression for hard bounces and complaints enabled, and review feedback before further sends; SMTP acceptance does not prove delivery.

The owner verified local SMTP delivery to Gmail and Hotmail, with Gmail reporting SPF, both DKIM signatures, and DMARC passing. SES production access is granted in Ireland. Integration subsequently delivered a promotional template test to Yahoo (SPF, both DKIM signatures and DMARC passed; custom MAIL FROM and SES Ireland confirmed), a registration OTP to Microsoft Live (in junk; account activation succeeded), and an ordinary queued template to the controlled test account. Password reset, queue persisted outcome/retry checks and the newly added direct ordinary-template test and junk-folder reminder still require verification. Before releasing to production, verify Integration startup/migration, account registration/OTP, password reset, direct and queued delivery to controlled recipients, public email links/images, and queue retry/processed states. Use the existing Integration database backup for rollback if startup migration fails; do not replay customer mail or run mass requeues as part of validation. Keep Production untouched until separately approved. Registration recovery and automated SES feedback processing are future work.

## Other service owners

| Existing owner | Reuse and cost/side effects |
| --- | --- |
| `AccountService`/`AccountMailerService` | Registration/login, external-auth completion, activation/OTP, password reset, account assembly and account emails. `GetAccount` assembles related data; use a simple UserService lookup when only a user is needed. |
| `GoogleService.Authenticate` | Validates Google ID-token audience and returns ServiceResult for existing account flow. This is Google sign-in, separate from the calendar feed. |
| `UserService` | User lookup/admin checks, birth UserInfo, saved preferences, pending consultations, deletion and marketing preferences. Read preferences once per operation; each generic getter queries the repository. Updates also refresh session preferences. `GetOrCreateUserInfo` can create data. |
| `MembershipService` | Active membership selection, purchase/switch/assignment, free membership, complementary reading consumption, consultations and reminder scheduling. `GetActiveUserMembership` may create a missing free membership. Keep existing `UserMembership.IsAuthorisedToViewPaidContent`/`IsUnlimited` and accounting semantics. |
| `ContactService` | Match/create/update contacts by Stripe customer/email and synchronise marketing preferences with user records. `GetOrCreateContact` can update existing records. |
| `ConsultationService` | Available slots, weekly slots/bookings, slot lookup/selection, consultation creation and notifications. Reuse timezone and availability rules; weekly assembly batches consultation records for selected slots and loads the selected booking/user once. |
| `Stripe/StripeService` | Checkout sessions, customers and payment intents; used by payment flow. `Stripe/Charge.cs` is a data object, not another orchestration service. |
| `DonationService` | Donation creation, notification and funds total. |
| `PromotionService` | Promotion eligibility/consumption, registration/membership offers and scheduled reminders, integrated with existing queue/templates. |
| `EmailTemplateService` | Template lookup and Parse/ParseForUser/ParseForContact, unsubscribe URLs, base email wrapper and inline image expansion. Prefer overloads accepting an already-loaded template for bulk work. |
| `MailerService` | Single/test/bulk template orchestration; bulk path loads template/promotion once and records recipient results. |
| `EmailQueueService` | Queue insertion, duplicate-send window, delayed scheduling, configured batch size/pause, unsubscribe/upgrade checks and processed/sent outcomes. Keep these rules in the queue. Account/support workflows also use direct mail intentionally. |
| `MailingListService` | Saved and automatic lists and recipient selection. `Find`/`List` expose `includeUsers`; system `Find` builds only its target list and retains user hydration. Selector items use metadata only. `ListAll` still expands users and automatic membership lists. Inspect cost before using list helpers repeatedly. |
| `MailChimpService` | Existing external audience sync via AddContact/AddAllContacts. |
| `ArticlesService` | Article/tag hydration, comments/moderation, likes, views and dashboard. Preserve ownership/approval checks; detailed article loading expands related data. |
| `AIService` | Async report and text merge operations and report prompt construction. These make external requests; do not put them in calendar/date loops or create a second AI client workflow. |
| `PdfService` | HtmlToPdf/UrlToPdf using the configured wkhtmltopdf process and temporary-file cleanup. Reuse it instead of another process wrapper; it is not a cheap per-row formatting helper. |
| `MediaService`/`MediaManagementService` | Shared image/video base URLs selected by build environment, optional hosted-media health/fallback and Storj upload process. See `media-paths.md`. Use the shared paths; do not probe media availability per displayed image. Base-controller local upload and Storj upload are separate existing paths. |
| `RecaptchaService` | Existing contact/registration captcha validation. |
| `IChingService` | Hexagram generation for the I Ching page/API. |
| `LogService`/`CookieService` | Existing log retrieval and static cookie-warning preference helpers. |

## Controller navigation map

| Controllers/files | Existing responsibility |
| --- | --- |
| `PersonalChart`, `Compatibility`, `Predictions` | Profile/compatibility calculation, saved/retrieved readings, complementary access and prediction detail/planner routes. Predictions.GetPlanner renders `Planner/_GlobalPlanner` and sets parent/child URLs. |
| `Biorhythms`, `Numerology`, `IChing`, `KnowledgeBase` | Their service-backed calculators, forecasts, saved-state or summary views. |
| `Reports` | Report, prompt and PDF endpoints using Reports/AI/PDF services. |
| `PersonalCalendar` | Direct MVC Controller with explicit access/culture handling, lightweight month data, selected-day lunar readings, protected subscription/revoke POSTs and private anonymous feed. Read-only month/lunar session is selected in Global.asax before acquiring session; preserve this special case. |
| `Account`/`AccountControllerAjax.cs` | Account/login/registration/activation/reset/external-auth/preferences and unsubscribe workflows. Both files are one partial controller. |
| `Api`/`ApiPureAlchemyController.cs` | Shared API-key and account/membership validation envelope and calculator endpoints; the latter file is part of ApiController. Reuse its validation/results instead of an independent account lookup per API step. |
| `Membership`, `PaymentController.cs`, `Consultation`, `Support` | Purchases/switching, Stripe intent-to-PurchaseModel conversion, booking and contact/donation flows. PaymentController.cs declares PaymentsController. Preserve specific access and POST/anti-forgery checks. |
| `Articles`, `Blog` | Admin editing/publishing and public reading/comments/likes/moderation, using ArticlesService and shared markup hooks. |
| `EmailTemplates`, `MailingLists`, `MailingListUsers`, `MailingListContacts`, `EmailQueue`, `Contacts` | Template/bulk/test sends, list membership/editing, queue CRUD and newsletter/MailChimp flows. |
| `Users`, `UserMemberships`, `UserConsultations`, `UserPromotions`, `UserRoles`, `MembershipOptions`, `Consultations`, `Promotions` | Generic administration with assignment and promotion/consultation custom actions. |
| `Roles`, `Permissions`, `RolePermissions`, `Countries`, `Donations`, `Messages`, `SystemSettings` | Existing generic CRUD controllers. Inspect each actual authorisation attribute rather than assuming identical permissions. |
| `BaseNineStarKi`, `Admin`, `Log`, `Home`, `Error`, `Iboga`, `Test` | Shared infrastructure, admin maintenance/resource exports, log display, static/error pages and utility/test pages. Iboga/Log/Test use K9 BaseController directly. |

## Cache and performance contracts

`CachableBase.GetOrAddToCache` uses process-wide `MemoryCache.Default`, defaults to 30 minutes, and returns the stored reference. NineStarKi profile/planner/summary calls explicitly use 30 days. The helper returns shared references and coalesces concurrent misses for each key using a process-wide in-flight collection. Completed and failed computations are removed from that collection; failures may be retried. Different keys remain independent. Keep nested cache dependencies acyclic, and do not use the same key for different result types. Removing a cache entry does not cancel a computation already in progress. Do not infer request isolation from service instances or mutate cached profiles for new dates.

See [performance-review.md](performance-review.md) for the broader static audit, query-count reductions and remaining risks. Compatibility now builds a request-owned presentation composite from cached profile copies; the display flag is applied to each result. Profile/planner service returns are isolated by typed graph copies; generic CachableBase still returns shared references. See [cache-safety.md](cache-safety.md).

Cache keys must reflect every input that changes the result. Planner keys include birth timezone and supplied-profile selected date, so inherited-profile month data does not collide with standalone month calculation. Inspect culture, selected-vs-now behaviour, calculation/calculator/house/hemisphere flags, person data, scope and navigation when changing cached paths. Controller OutputCache keys/custom variation are a separate layer; existing Global.asax `User` variation resolves Current.UserName. Preserve NoStore/private-member handling where used.

Reuse is the first step, not proof of constant cost. Inspect implementation and callers for repository queries, side effects, related-object hydration and external work. Prefer batch methods/options and load invariant preferences/templates/configuration outside loops. Extend the owning service if no appropriate batch exists, rather than duplicating its business rules in a controller or a new parallel service.

Source review did not execute the Windows/.NET Framework application, encrypted astronomy algorithms, external APIs, email delivery, payments or wkhtmltopdf. Validate changes with the existing relevant tests and local runtime; do not describe unexecuted checks as passing.

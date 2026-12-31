# NineStar project conventions

Preserve existing structure, naming, formatting, services, repository patterns and dependency injection. Keep changes focused; do not refactor unrelated code. Use C# 7.3 and .NET Framework 4.7.2-compatible code.

Prefer a targeted patch to working code. Preserve its structure, formatting and dormant functionality; do not compress code, remove unused features or introduce broader refactoring without discussing that scope with the owner first. A passing replacement test suite does not establish full behavioural parity with an existing working script.

## UI authoring

For standalone form screens, use the existing shared form layout and set `ViewBag.SubTitle` to the strongly typed Dictionary entry for the visible page heading; `ViewBag.Title` alone does not render the form heading. Follow comparable views for title alignment.

Check with the owner before adding unrequested user-facing explanatory or promotional copy. Calculator forms must remain visually flush at the top; place any approved trial/sign-in notice below the Calculate/Generate controls, never above the inputs.

The owner requires UI controls to use existing K9 HTML helpers, rather than hand-written control markup or client-generated control HTML. Inspect comparable views and actual helper signatures before implementing UI.

- Use `Html.BootstrapEditorFor` for editable model properties and `Html.BootstrapDisplayFor` for display properties, with existing editor/display templates and `EditorOptions`.
- Use `Html.BeginBootstrapForm`, `Html.BootstrapButton` and `Html.BootstrapActionLinkButton` with the existing helpers. `BootstrapButton` uses `K9.Base.WebApplication.Enums.EButtonType` for button behaviour such as Submit or Button. Pass `EButtonClass` for styling, following existing calls such as `Html.BootstrapButton(label, EButtonType.Button, null, EButtonClass.Primary)`. Use `BootstrapActionLinkButton` for MVC navigation and `EButtonClass` for its styling. The `K9.SharedLibrary.Models.EButtonType` used by table button models is a different enum. Preserve JavaScript selectors on the actual controls or explicitly target the controls inside their wrappers.
- Use the existing `ToHtmlTable()` helper and `_LayoutFormWide.cshtml` for read-only administration results tables, following `EmailTemplates/SendEmailTemplateResults.cshtml`. Pass Dictionary-backed column labels and HTML-encode untrusted cell text before passing it to the helper, which renders cell HTML verbatim.
- Model field labels through existing resource-backed metadata or `EditorOptions`; avoid separately hand-writing labels and inputs.
- For dynamic UI, clone helper-rendered controls instead of creating raw button/input HTML in JavaScript.
- Follow calculator, account and personal-cycle views for spacing, styling and help-icon patterns. Structural layout containers should match existing views.
- Expanded inline help uses the existing `.well` container for rounded corners, even padding and the theme border (white in dark mode). Place it inside the collapse wrapper so the collapsed state and height animation remain correct; reuse shared styles rather than duplicating them.

## Performance diagnosis

Read [docs/cache-safety.md](docs/cache-safety.md) for calculation ownership and access-cache safeguards. Profile/planner service results are request-owned copies; do not assume generic cache/repository results are isolated. Cache calculated data beneath identity/access checks rather than caching responses that bypass them.

Read [docs/performance-review.md](docs/performance-review.md) for the service/controller audit, applied query reductions and prioritised follow-ups. Selector metadata must not expand recipients. Batch distinct related IDs within one operation; keep eligibility/authorisation checks fresh and do not parallelise repositories sharing an EF context.

Browser Waiting for server timing measures time before the response, including possible server queuing; it does not identify a particular slow method. Measure controller access checks, preference loading, planner batches and description mapping separately before attributing a delay to astronomy, session locks or caching. DEBUG builds emit correlated `GetPlannerData` stage timings (cache, profile, boundaries, astronomy batches and row construction) and `Personal calendar Month` overall timing through `Debug.WriteLine` to Visual Studio's Debug Output. Keep diagnostic timers and traces inside `#if DEBUG`; avoid duplicate outer-service traces and private inputs. Do not present an unmeasured optimisation as a confirmed root-cause fix.

## Panel loading

Use the existing `$.fn.displaySpinner($container)` and `$.fn.hideSpinner($container)` helpers in `Views/Shared/Scripts/Default.cshtml`, as demonstrated in `Views/Predictions/_CyclesJs.cshtml`. They render the existing `partialSpinner` / optional `partialOverlay` styled by `Content/less/controls/pageSpinner.less`. Do not substitute a plain Loading label or introduce a separate spinner design. Keep the container height stable while loading, stop a pending spinner fade before restarting it, and clear loading on success, failure, timeout and rendering exceptions. Panel requests should own their loading/error handlers without triggering unrelated global AJAX handlers.

## Combined predictions

Read [docs/combined-predictions.md](docs/combined-predictions.md) before changing prediction descriptions. Personal `Predictions/Combined` and collective `GlobalPredictions/Combined` are separate interpretation families: never alias global readings to personal-house text. Preserve generic resources/endpoints and knowledge-base/Additional Cycles consumers; opt the main month/day pills and legacy planner into new combined endpoints and rendering only. Reuse `CombinedPredictionHelper` for lookup and period context. Two-number `_Y_M` keys belong to numerology; combined monthly keys require their own prefix. Decorate request-owned UI planner copies, keep context immutable and resolve HTML at display time; never cache culture-specific combined text inside the numerical planner. Enclosing year/month must come from the selected astronomy periods, not a reused profile snapshot. Keep morning/afternoon distinctions and lunar phases separate. Combined monthly readings should retain the richness of the original source descriptions in two substantial paragraphs. Personal daily/calendar readings must lead with the day's energy and practical guidance, weaving in shorter yearly/monthly context without long standalone background summaries. Retain the combination-specific interactions and repeated/triple-energy nuances; do not simply list generic meanings. Keep useful emotional, relational and practical detail; use the matching personal/global source family. ICS subscriptions have separate personal CalendarCombinedPrediction_Y_M_D resources alongside the website readings as Y-M-D-calendar.txt. They contain IDEAL FOR and BE MINDFUL OF lists (three hyphen bullets each) followed by one concise blended paragraph. No blank line follows a heading; one blank line separates the lists and paragraph. Headings are shared Globalisation resources inserted through template placeholders. Only GenerateCalendar selects this format; GetCalendarEntries and website views retain the full descriptions. Preserve distinct afternoon readings and existing event IDs.

## AJAX calculation calls

Forward the rendered model's `CalculatorType` explicitly in planner and alchemy AJAX payloads; an optional server default can silently change Advanced results to Simple. Shared partials must specify the owning controller in `Url.Action` rather than depend on the page's current controller. Profile and predictions scripts coexist on My Personal Chart: keep their initializer names distinct and scope alchemy panel selectors to `#personal-profile` and `.cycles-tabs-container` respectively.

## Date-range calculations

For calendars, exports and other multi-date features, reuse `NineStarKiService.GetPlannerData` and its existing period-energy batches. Do not loop over dates calling `CalculateNineStarKiProfile`: a complete profile per day is expensive and duplicates planner calculation logic. Choose the largest appropriate `EPlannerView`: EightyOneYear returns nine-year rows, NineYear returns year rows, Year returns month rows, Month returns daily/afternoon rows, and Day returns hourly rows. For daily exports, fetch Year once per covered solar year, use its year energy and month rows, and expand only overlapping months through Month view with the existing `nineStarKiModel` argument. This avoids recalculating the profile per month as well as per day. Calendar/export callers that do not use lunar presentation should pass `includeMoonPhases: false`; the planner forwards this to profile creation as well as parent/daily moon phases. The default preserves existing profile/planner UI, and both cache keys include the option. Include this option in the planner cache key so lightweight and full results stay distinct. Use the parent row's energy for its period; a reused profile's selected-date year/month snapshot is not the child period's house. Trim results to the requested Gregorian range. Preserve saved calculator/house/hemisphere preferences, check cancellation between batches and rows, and refresh the profile when its date-dependent cycle-switch state changes.

Pass local selected dates as `DateTimeKind.Unspecified` together with the saved user timezone. Supply the date-only birth date, birth timezone and birth time separately: `GetPlannerData` adds the birth time itself, so pre-combining it would apply it twice. Keep period boundaries in the existing planner/astronomy code rather than introducing another calculation path. Exact-instant solar-year selection at midnight on a transition date can return a year whose all-day rows have already ended. If the returned Year period ends before the calendar cursor, select safely inside the following period using its returned end plus three days (the planner's forward-navigation convention); retain the original cursor and contiguous-coverage checks. Never hardcode Lichun's date or skip an uncovered day.

## Helpers and services

Place static utility and presentation helpers in `webapp/WebApplication/Helpers` with the `K9.WebApplication.Helpers` namespace, following existing helper naming conventions (for example, `CombinedPredictionHelper`). Static classes without an injected service lifecycle should not be placed in `Services` merely because controllers or services call them. Keep injected application services and their interfaces in `Services`. Register moved/new files in the project and update namespaces, callers and documentation together.

## File organisation

Keep Nine Star Ki domain models in `Models/NineStarKi`, retaining the existing `K9.WebApplication.Models` namespace used by that folder. Copying infrastructure such as `CalculationCopyContext` belongs in Helpers. Application-specific JavaScript belongs in `Scripts/k9`, using existing camelCase filenames. The main `~/Scripts/js` bundle already includes `Scripts/k9/*.js`; remove standalone script tags when moving a script into that wildcard to prevent duplicate initialisation. Keep controller tests in `Unit/Controllers` and service tests in `Unit/Services`; test support helpers remain separate.

## Service and controller reuse

For the mobile JSON API, read [docs/mobile-api.md](docs/mobile-api.md). For cross-chat mobile/backend continuity, also read the current handover in [docs/mobile-app-handover.md](docs/mobile-app-handover.md). The website and mobile API are parallel transports over shared services; do not reroute existing pages through the API. See [docs/mobile-api-validation.md](docs/mobile-api-validation.md) for the build/runtime handoff and explicit scope boundaries. Keep mobile controllers under `/api/mobile/v1` separate from the plugin `ApiController`; both reuse existing services. Use explicit transport models, enforce identity and membership before projecting paid data, and never serialize an EF entity or the complete calculated view model. The mobile API uses the existing Forms Authentication session/cookies; native clients must retain cookies, obtain `/api/mobile/v1/account/csrf`, and send `X-CSRF-Token` on POST requests. It does not introduce a second token store. Private mobile checkout state is stored only under internal `MobileCheckout:` preference keys and is never returned by general preference endpoints. Native OAuth/PKCE must integrate with the OAuth owner on master rather than rebuilding authentication.

Read [docs/services-and-controllers.md](docs/services-and-controllers.md) before implementing service/controller work. It maps the existing application services, controller families and tested astronomy batch call sites. Inspect the relevant interface, implementation and current callers before adding a method; extend the existing owner of the behaviour instead of creating parallel business logic.

- Inject existing service interfaces through the established packages/constructor pattern. `BaseService` exposes `INineStarKiBasePackage` and inherits `CachableBase`. Controllers use `INineStarKiPackage` or `IControllerPackage<T>`; generic `BaseNineStarKiController<T>` already supplies the CRUD event/markup pattern.
- Reuse `NineStarKiService` for profiles, compatibility, summary energies and planner data; `NumerologyService.Calculate*PlannerCodes` for numerology batches; `BiorhythmsService.Calculate` for biorhythms; `ReportsService.GetYearlyReport` for report assembly; and `AstrologyService.GetMoonPhase` for resource-backed lunar descriptions. Keep calendar/ICS concerns in `GoogleCalendarService`.
- Resolve identity with the existing `Current` helpers, preserving impersonation. Read explicit-member/background/feed preferences via `IUserService.GetUserPreference<T>`; it queries the database, so resolve values once outside date/item loops. `UpdateUserPreference` also writes session state and reloads preferences. Do not call it from read-only calendar GETs. Session-safe preference getters do not make every `SessionHelper` method safe without HTTP context.
- Reuse membership access predicates and existing controller checks. `GetActiveUserMembership` can create a free membership; `GetOrCreateUserInfo` and `ContactService.GetOrCreateContact` can write records. Do not treat them as pure/cacheable lookups. Use existing controller-specific authorisation, anti-forgery, API-key/account validation and complementary-reading accounting.
- Use `EmailTemplateService` for templates and unsubscribe links, `MailerService.SendEmailTemplateToUsers` for bulk sends, `EmailQueueService` for queue rules, and `PromotionService` for promotions/reminders. Reuse consultation booking, contact matching, Stripe, PDF and media services rather than rebuilding their workflows.
- Inspect the actual cost of a reused method. Avoid database queries, full profiles, AI/HTTP calls or process launches inside per-row loops where a batch exists. `MailingListService.ListAll` expands users/system lists; `GetAllSlotsAndBookings` loads a weekly collection and hydrates bookings. Use lighter existing methods/options when their semantics fit, and do not label all existing code inherently efficient.
- `CachableBase` uses process-wide `MemoryCache.Default` and returns shared object references. Keep all result-changing inputs in keys, including dates, timezones, calculation/calculator/house/hemisphere choices and supplied-profile state. It coalesces concurrent misses per key across service instances, removes completed/failed in-flight work, and does not clone models. Keep nested cache dependencies acyclic. Do not mutate a shared profile to change its selected date; preserve culture/user-dependent output-cache variation and avoid caching anonymous private-feed results by URL/token.

The public mobile artwork catalogue is the one identity-free cacheable exception: `GET /api/mobile/v1/metadata/artwork` uses a separate controller and does not relax private API `no-store`. Its exact GET path is excluded from the global BeginRequest cache default because ASP.NET cacheability cannot be relaxed after a restrictive policy is set. Test real `HttpCachePolicy.GetCacheability()` as well as controller calls; the compatibility `HttpResponse.CacheControl` getter is not proof of emitted headers. Artwork tests can run without website startup; IIS startup still executes migrations and requires separate authorisation under a no-schema-execution instruction. Read the artwork section in `docs/mobile-api.md` and `docs/mobile-artwork-validation.md`. Keep its explicit public allowlist and generated metadata in sync using `tools/update-mobile-artwork.py`; never scan media directories or probe each asset during requests. User/article media stays on its owning endpoint. Preserve existing website views/helpers and legacy image fields.

## Shared website and mobile subscriptions

One existing NineStar account serves website and app. Eligible website membership grants mobile access; server-verified Apple subscriptions must grant corresponding website/API benefits. Keep provider records separate and preserve independent website purchases. Read the proposed shared contract in `docs/mobile-api.md` before billing work; it is a draft for agreement, not implemented Apple support. Apple verification must bind signed provider evidence to the actual authenticated account, reject impersonation and duplicate cross-account claims, and handle renewals, expiry, refunds/revocation and restore idempotently. Do not route Apple fulfilment through legacy membership creation that terminates other memberships. DataAccess remains the sole schema owner; no schema execution or deployment is authorised by contract documentation. Keep app implementation notes in the separate `ninestar-mobile/docs/` repository.

## Globalisation

Use Proper Case (capitalise every word, including The, Is, On, And and Of) for helper headings. Keep all heading text Dictionary-backed. Use Title Case for English panel headings, matching existing headings such as `Houses You Currently Occupy` and `Your Personal Calendar`.

All user-visible labels, help, tooltips and messages belong in Globalisation. This applies to Razor helper arguments, chart/tooltips, JavaScript-generated UI and API display labels. Reuse strongly typed Dictionary resources; do not add literal display text or assemble English labels from API keys. Check changed views/scripts for hardcoded text before completing UI work. This includes exported calendar display names, event-title formats and list headings. Developer-only diagnostics and protocol identifiers are not display resources. Check existing resource keys and text first; reuse entries without duplicates.

Use strongly typed `Dictionary.ResourceName` properties for fixed UI text, including weekday headings. Keep generated accessors in sync. Do not use string-key helpers or `ResourceManager.GetString("FixedLabel", ...)` for fixed text. Calculated resource keys, such as combined year/month/day predictions, may use dynamic lookups.

## Database architecture and EF6 Code First migrations

**Single source of truth:** All database entities, EF6 model changes, Code First migrations, migration metadata and schema management for the existing SQL Server database belong in `webapp/DataAccess`. This is an established owner requirement, not an optional preference. Before adding any table, column, index, relationship, OAuth storage or new persistence feature, inspect the existing DataAccess project and migration history first.

- The authoritative EF6 context is `webapp/DataAccess/Database/Db.cs` (`LocalDb`); the existing migration configuration is `DatabaseInitialiserLocal` in `webapp/DataAccess/Database/DatabaseInitialiser.cs`. Keep all migrations under `webapp/DataAccess/Migrations/` and include the generated migration, designer and `.resx` snapshot in `DataAccessLayer.csproj` following the existing explicit Compile/EmbeddedResource conventions.
- **Never create a separate EF6 DbContext, migration configuration, migration history, or persistence project for tables belonging to this database.** In particular do not resurrect `integrations/NineStarKi.OAuth.Persistence` or create an OAuth-specific migration stream. Integration/connector projects may call the website API but must not own its SQL schema.
- Generate new migrations using the existing DataAccess Code First migrator (EF6 `Add-Migration` against `LocalDb`), so the migration's Target snapshot incorporates the *entire existing site model* as well as new tables. Do not copy an `Up/Down` class or designer/`.resx` snapshot generated against a different DbContext; simply relocating those files corrupts migration continuity.
- Check existing EF and NuGet versions across the website, DataAccess and shared projects *before* introducing dependencies. Any required patch/version upgrades must be compatible with the legacy .NET Framework 4.7.2 / MVC 5 solution and validated in integration; do not upgrade just one linked library in isolation.
- `webapp/WebApplication/App_Start/DataConfig.cs` invokes `DbMigrator(new DatabaseInitialiserLocal()).Update()` when the site starts. This means a committed DataAccess migration can **run automatically at deployment**. Do not commit unfinished migrations, deploy them, run `Update-Database`, or make production schema changes without explicit user approval and an integration test/backup/rollback plan.
- Preserve existing MVC Membership/WebSecurity users, password tables, authentication cookies and website login flows. OAuth/ChatGPT authorisation is an additive feature integrated with those accounts, not a replacement identity database.
- Keep source and generated code committed to the working feature branch in GitHub. Do not ask the owner to download CI artifacts, manually extract or relocate generated files, or run scaffold commands when the repository tools can commit the results. Use the owner's normal `git pull` workflow.

For the ChatGPT MCP/OAuth work, also read `integrations/NineStarKi.Mcp/OAUTH-ROLLOUT.md` before implementing or deploying database changes.

## Branch and deployment workflow

The owner is the sole developer and prefers focused routine changes to remain on the current branch, currently `master`. Do not create a new branch without first checking with the owner. Follow the owner's explicitly selected branch; if it is unclear, ask before editing. The owner's Git Bash `loadbranch` function automatically prepends `feature/` to its argument when a feature branch is requested. Use `loadmaster` to return to master. Verify the selected branch with `git branch --show-current`.

The owner deploys to Integration first. Do not deploy or merge without the user's instruction. Normal commits must not contain `#teamcity`; that marker deliberately triggers Integration deployment and should only be added when deployment is requested.

Before running an older feature branch against the usual DEV database, compare its EF context/model, migration history and package references with current master. The database does not switch with Git branches. If DEV has already applied a newer master migration, bring the compatible model and migration/dependencies into the feature branch before testing; do not enable automatic migrations, generate a reverse/corrective migration from the older model, or alter __MigrationHistory to hide the mismatch. Keep OpenIddict mappings in LocalDb in every configuration, including when OAuth is disabled, exactly as the committed snapshot requires.

For the quick deployment workflow, read `docs/quick-deployment.md`. Keep one uploader at `deploy/quick-deploy.py`. If git-crypt prevents inspection/editing, explain which file is needed and ask the owner for a plaintext upload; edit that supplied file and return a replacement for their local git-crypt commit. Never add wrappers or duplicate implementations to work around encryption. Production and Integration have separate staging/checkpoints, and the uploader requires protocol/environment preflight plus successful upload/maintenance JSON. Installing the root-vault PowerShell script and bootstrapping the backend through normal deployment are separate owner actions. Do not run deployment tooling or restart sites merely to test it.

## git-crypt

The owner uses git-crypt locally: protected files are stored encrypted in Git and decrypted in the local working project. Before editing any file, check the applicable .gitattributes rules (or `git check-attr filter diff -- <path>`) for git-crypt protection. Leave protected files and their encryption attributes untouched. Do not replace ciphertext with plaintext, bypass the filters, or change keys. If a requested change needs a protected file, explain the need to the owner before proceeding. Work on ordinary, unprotected files normally.

Do not assume an unexpected modified-file status is caused by git-crypt. Inspect the diff and applicable attributes before recommending that local changes be discarded.

## LESS and CSS

Treat `webapp/WebApplication/Content/less/` as the styling source. Preserve the existing organisation: `sections/` for page/feature sections (such as predictions and navbar), `controls/` for reusable controls (such as panels and the personal calendar), `main/` for general and responsive styles, and `config/` for shared colours and paths. Edit the relevant existing LESS file rather than adding unrelated overrides.

Dark-theme standard borders use the shared `@dark-border-color` (#b8b8b8) through the border custom properties in `config/colours.less`; see `docs/website-theme.md`. Preserve light defaults, widths and blue focus/selection accents. Use the existing theme border tokens rather than hardcoded white outlines.

Keep the corresponding CSS under `Content/` in sync. Check `webapp/WebApplication/compilerconfig.json` for the LESS-to-CSS mapping; register new stylesheets there and in the project as required. Compile with the project's tooling when available. If compilation is unavailable, update both files consistently and clearly state the verification limit.

Reuse existing theme variables instead of hardcoded colours. Panel backgrounds use `background: var(--well-color)` (a gradient in light mode and teal in dark mode). Calendar full-screen mode uses that same variable; embedded mode is transparent. Use the existing energy artwork under `ninestar/energies/` through `MediaService.BaseImagesPath`, matching the cycle views.

For hover and selected states, inspect comparable existing controls before styling. The predictions calendar in `Content/less/sections/predictions.less` provides the calendar visual hierarchy: 2px hover lift and shadow, blue selected background and stronger shadow. Preserve theme colours and account for the general important button shadow in `main/elements.less` when adapting these effects.

Inspect actual stacking contexts and existing z-index values before adding overlays. The calendar is moved to the document body while expanded and restored on close; its z-index must cover the floating navbar/account header. Preserve keyboard focus and Escape handling.

## Maintaining project continuity

As work proceeds, update this file for verified, lasting project conventions and owner preferences. Update relevant `docs/` files for feature behaviour, calculation contracts, decisions and validation limits. Keep entries concise and current; replace superseded guidance rather than accumulating contradictions. Do not record secrets, private subscription links, encryption keys or transient build status.

At the start of a new thread, fetch the current branch and read `AGENTS.md` and the relevant feature documentation before editing. Repository files are the authoritative technical record; project memory is supplementary. Do not rely on old chat summaries or scratch copies when current repository contents are available. For calendar work, read `docs/personal-calendar.md`; its calculation reuses the existing planner batches, preserving local calendar date, birth time and their respective timezones.

## Visual Studio 2017 editor compatibility

The owner confirmed editor hard errors in the original inferred NLog Autofac registration, the certificate thumbprint LINQ expression, and `DataAccess/Helpers/Methods.cs`'s `ToSixDigitCode` LINQ expression. The captured event shows Roslyn 2.10 throwing `NullReferenceException` in `CSharpSemanticModel.AddReducedAndFilteredMethodGroupSymbol` during semantic classification. Controlled MCP-branch tests isolated the editor crash to the OpenIddict.Abstractions 7.7.2 reference, even with OAuth source and the new Autofac integration references disabled. The owner confirmed editor stability, restored-source build, passing website tests and local startup with OpenIddict 6.4.0. Keep the OpenIddict packages aligned at 6.4.0 for this VS2017 toolchain; preserve the existing 150-character OpenIddict token Type mapping so the downgrade matches the committed migration. Use explicit `Register<ILogger>(...)` for the NLog workaround and ordinary character loops for confirmed string-filtering triggers; do not rewrite unrelated LINQ speculatively. Preserve `ToSixDigitCode`'s existing nine-digit output, Unicode `char.IsDigit` behaviour and invalid-input exceptions despite its legacy method name. The character-loop change requires local build/editor verification.

## Website calculator entry and input memory

Read `docs/website-calculators.md` for the single anonymous result per website calculator section and browser input memory with shared last-submitted birth details plus page-specific options. Keep public pages/knowledge-base access and signed-in memberships unchanged. Guard website calculator submissions server-side; do not turn the browser trial marker into API authorisation or grant membership. Preserve entered details through sign-in, keep result pages separate from stored inputs, and do not persist tokens/entitlements or fire preference writes when restoring form controls.

## Image transparency

Preserve the alpha transparency of owner-supplied artwork when resizing or exporting icons and logos. Never add a background colour or flatten transparency unless the owner explicitly requests it.


## Artwork direction

Read `docs/visual-design.md` before changing artwork. The owner prefers beautiful, ancient, mystical astrological imagery with warm gold grounds, restrained symbolic detail and a coherent handcrafted feel. Keep icons legible at their real display size. Preserve dimensions, actual image format, filenames and alpha transparency unless an explicit exception is approved. Gold inside an emblem is welcome; the surrounding canvas must remain transparent so it works across themes. Do not apply the artwork refresh to unrelated folders or site layout without authorisation.


For Nine Star Ki artwork, preserve energy numerals, organ silhouettes and yin/yang polarity. Render exact trigram bars and relationship arrows with `tools/render-ninestar-diagrams.py` over the gold artwork; do not rely on generated marks for precise diagrams. See `docs/ninestar-artwork-report.md`. The neutral centre has no assigned trigram.

## Encrypted files

If an encrypted file blocks requested work, stop and ask the owner how to proceed. Never create alternate configuration files, duplicate settings, or bypasses to work around encryption. The owner can provide a relevant plaintext excerpt or apply precise edits locally. This applies to encrypted configuration classes as well as settings files.

## Media paths

Read `docs/media-paths.md`. Use existing DefaultValuesConfiguration and ConfigHelper for media settings; UseHostedMedia is disabled explicitly in the existing appsettings.json. Integration build symbols take precedence over DEBUG for media selection. Do not infer deployment environment with Request.IsLocal. Keep static, configuration and email media paths consistent. The mobile artwork catalogue remains request-origin based.

## Mobile UI labels

Public UI text is explicitly registered in Helpers/MobileUiLabels.cs and documented in docs/mobile-ui-labels.md. Add new interface labels/messages there using strongly typed Dictionary resources; never export the whole resource manager, which also holds paid content. Keep shared calculator fields, screen navigation, About help and personalised reading headings distinct. Preserve website casing and protocol/display separation. Offline native bootstrap wording must come from the same approved Dictionary values.

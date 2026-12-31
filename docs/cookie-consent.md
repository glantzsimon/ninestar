# Website cookie consent

## Behaviour

The footer's Cookie Preferences button opens the same controls as the initial banner. Visitors can accept all optional purposes, reject all, or choose individually. No choice means no optional processing. The previous warning-dismissal cookie is not treated as consent.

The first-party `NineStarKi.CookieConsent` cookie records the consent version and selected purposes for up to 180 days. The value is `v1.N`, where N is a bitmask: 1 for Google Analytics and 2 for calculator memory. Older v1 cookies may also contain bit 4, which is ignored. Zero means all optional purposes were declined. The cookie is scoped to the application path and uses SameSite=Lax and Secure on HTTPS. Change the version when purposes materially change and request a fresh choice.

Analytics is loaded only after opt-in, with advertising signals disabled. Calculator memory includes birth details and is only read or written with permission. Withdrawing permission clears the associated accessible first-party storage. reCAPTCHA loads on protected forms in production for abuse prevention regardless of optional cookie choices. Server-side CAPTCHA validation remains in place. Review Google's actual storage and processing purposes before relying on the strictly necessary exception; any additional non-essential use requires its own assessment and consent where applicable.

## Advertising

The previous unconditional AdSense script has been removed. Do not restore it until a Google-certified consent management platform has been integrated for applicable regions and tested with the site's advertising configuration. Review Google publisher requirements before enabling ads.

## Before release

- Test first visit, reject, individual choices, accept, withdrawal and reload over HTTPS in a real browser. Inspect network requests and storage, including on registration and support forms.
- Review all third-party resources, including externally hosted fonts, libraries and Google sign-in, and self-host or gate them where appropriate. The banner does not prevent requests for those resources.
- Review the privacy notice, retention, processors, international transfers and translations for the actual deployment. The new Dictionary strings have English fallback values until translated.
- The preference cookie is a browser-side record, not a central audit trail. Assess and implement evidence of consent and withdrawal appropriate to the site's obligations.
- Build and test the web application on its supported .NET Framework toolchain. Confirm the deployed configuration and production behaviour before treating this as a compliance assessment.

References: [ICO guidance on storage and access technologies](https://ico.org.uk/for-organisations/direct-marketing-and-privacy-and-electronic-communications/guidance-on-the-use-of-storage-and-access-technologies/) and [Google publisher consent management requirements](https://support.google.com/adsense/answer/13554116).

## Button helpers

Cookie preference and timezone prompt controls use the website `BootstrapButton` helper with `EButtonType.Button` and `EButtonClass` styling. Their JavaScript handlers use the surrounding selector hooks. These controls open or update local UI without navigating to an MVC action.

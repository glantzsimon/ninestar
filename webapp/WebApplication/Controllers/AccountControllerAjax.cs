using System.Web.Mvc;
using K9.WebApplication.Constants;
using K9.WebApplication.Helpers;
using DateTimeHelper = K9.SharedLibrary.Helpers.DateTimeHelper;

namespace K9.WebApplication.Controllers
{
    public partial class AccountController
    {
        [Route("account/is-username-available")]
        public JsonResult IsUserNameAvailable(string username)
        {
            return Json(!My.UsersRepository.Exists(u => u.Username == username), JsonRequestBehavior.AllowGet);
        }

        [Route("account/is-email-available")]
        public JsonResult IsEmailAddressAvailable(string emailAddress)
        {
            return Json(My.UsersRepository.Exists(u => u.EmailAddress == emailAddress), JsonRequestBehavior.AllowGet);
        }

        [Route("account/set-user-timezone")]
        public JsonResult SetCurrentUserTimeZone(string value)
        {
            if (!DateTimeHelper.IsValidTimeZone(value))
                return Json(new { success = false }, JsonRequestBehavior.AllowGet);

            if (Current.UserId > 0)
            {
                // Browser detection must not overwrite an explicitly saved location.
                var existing = My.UserService.GetUserPreference(Current.UserId, Constants.SessionConstants.UserTimeZone, "");
                if (!string.IsNullOrWhiteSpace(existing))
                    value = existing;
                else
                    My.UserService.UpdateUserPreference(Current.UserId, Constants.SessionConstants.UserTimeZone, value);
            }
            SessionHelper.SetCurrentUserTimeZone(value);
            return Json(new { success = true }, JsonRequestBehavior.AllowGet);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("account/update-user-timezone")]
        public JsonResult UpdateCurrentUserTimeZone(string value)
        {
            if (!DateTimeHelper.IsValidTimeZone(value))
                return Json(new { success = false });

            if (Current.UserId > 0)
                My.UserService.UpdateUserPreference(Current.UserId, SessionConstants.UserTimeZone, value);

            SessionHelper.SetCurrentUserTimeZone(value);
            return Json(new { success = true });
        }

        [Route("account/resend-activation-code")]
        [HttpPost]
        public JsonResult ResendActivationCode(int userId)
        {
            var user = My.UserService.Find(userId);
            if (user == null)
            {
                return Json(new { success = false, error = "User not found" }, JsonRequestBehavior.AllowGet);
            }

            if (user.Id != Current.UserId)
            {
                return Json(new { success = false, error = "Invalid UserId" }, JsonRequestBehavior.AllowGet);
            }

            var otp = My.AccountService.CreateAccountActivationOTP(userId, true);
            return Json(new
            {
                success = true
            }, JsonRequestBehavior.AllowGet);
        }
    }
}
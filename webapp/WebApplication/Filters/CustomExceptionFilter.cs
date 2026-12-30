using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Extensions;
using K9.SharedLibrary.Models;
using NLog;
using System;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace K9.WebApplication.Services
{
    public class CustomExceptionFilter : FilterAttribute, IExceptionFilter
    {
        private readonly Func<bool> _isDetailedErrorEnabled;

        public CustomExceptionFilter() : this(IsDetailedErrorEnabled)
        {
        }

        public CustomExceptionFilter(Func<bool> isDetailedErrorEnabled)
        {
            _isDetailedErrorEnabled = isDetailedErrorEnabled;
        }

        public void OnException(ExceptionContext filterContext)
        {
            if (filterContext.ExceptionHandled)
                return;

            // Mobile controllers and Application_Error own the JSON error envelope.
            if (K9.WebApplication.Helpers.MobileApiErrorHelper.IsMobilePath(
                filterContext.HttpContext.Request.AppRelativeCurrentExecutionFilePath))
                return;

            var exception = filterContext.Exception;
            var controllerName = filterContext.RouteData.Values["controller"]?.ToString() ?? "Unknown";
            var actionName = filterContext.RouteData.Values["action"]?.ToString() ?? "Unknown";
            var message = exception.Message;
            var stackTrace = exception.StackTrace;
            
            LogManager.GetCurrentClassLogger().Log(LogLevel.Error, 
                $"Unhandled Error: Controller: {controllerName} => Action: {actionName} => Error: {exception.GetFullErrorMessage()} => StackTrace: {stackTrace}");

            filterContext.ExceptionHandled = true;

            if (TryCreateDetailedResult(filterContext, controllerName, actionName))
                return;

            filterContext.Result = new ViewResult
            {
                ViewName = "FriendlyError"
            };
        }

        private static bool IsDetailedErrorEnabled()
        {
            // Read the persisted setting afresh, so disabling it takes effect across worker processes.
            var repository = DependencyResolver.Current.GetService<IRepository<SystemSetting>>();
            return repository != null && SystemSettingsService.Read(repository).IsDisplayDetailedErrorsForSystemAccount;
        }

        private bool TryCreateDetailedResult(ExceptionContext filterContext, string controllerName, string actionName)
        {
            try
            {
                var identity = filterContext.HttpContext.User?.Identity;
                // Never use the session's effective (possibly impersonated) username for this check.
                if (identity == null || !identity.IsAuthenticated ||
                    !string.Equals(identity.Name, "SYSTEM", StringComparison.OrdinalIgnoreCase) ||
                    !_isDetailedErrorEnabled())
                    return false;

                var response = filterContext.HttpContext.Response;
                response.Cache.SetCacheability(HttpCacheability.NoCache);
                response.Cache.SetNoStore();
                response.Cache.SetExpires(DateTime.UtcNow.AddDays(-1));
                response.AppendHeader("X-Content-Type-Options", "nosniff");
                response.StatusCode = 500;
                response.TrySkipIisCustomErrors = true;
                response.SuppressFormsAuthenticationRedirect = true;

                // Plain text avoids a second Razor/layout failure and treats exception text as data.
                filterContext.Result = new ContentResult
                {
                    ContentType = "text/plain",
                    ContentEncoding = System.Text.Encoding.UTF8,
                    Content = $"{controllerName}.{actionName}{Environment.NewLine}{Environment.NewLine}{filterContext.Exception}"
                };
                return true;
            }
            catch (Exception ex)
            {
                // If authorisation, settings or response preparation fails, never expose details.
                LogManager.GetCurrentClassLogger().Warn(ex, "Could not prepare SYSTEM-only error diagnostics.");
                return false;
            }
        }
    }
}
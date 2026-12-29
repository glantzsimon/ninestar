using K9.WebApplication.Services;
using Moq;
using System;
using System.Security.Principal;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using Xunit;

namespace K9.WebApplication.Tests.Unit.Controllers
{
    public class WebsiteErrorTests
    {
        [Theory]
        [InlineData("SYSTEM", true, true, true)]
        [InlineData("system", true, true, true)]
        [InlineData("SYSTEM", true, false, false)]
        [InlineData("SYSTEM", false, true, false)]
        [InlineData("another-admin", true, true, false)]
        [InlineData("", false, true, false)]
        public void DetailsRequireActualAuthenticatedSystemIdentityAndEnabledSetting(
            string username, bool authenticated, bool enabled, bool expected)
        {
            Mock<HttpResponseBase> response;
            Mock<HttpCachePolicyBase> cache;
            var context = CreateContext(username, authenticated, out response, out cache);
            var reads = 0;

            new CustomExceptionFilter(() =>
            {
                reads++;
                return enabled;
            }).OnException(context);

            Assert.True(context.ExceptionHandled);
            Assert.Equal(authenticated && string.Equals(username, "SYSTEM", StringComparison.OrdinalIgnoreCase) ? 1 : 0, reads);

            if (expected)
            {
                var result = Assert.IsType<ContentResult>(context.Result);
                Assert.Equal("text/plain", result.ContentType);
                Assert.Contains("private diagnostic content", result.Content);
                cache.Verify(e => e.SetNoStore(), Times.Once());
                cache.Verify(e => e.SetCacheability(HttpCacheability.NoCache), Times.Once());
                response.VerifySet(e => e.StatusCode = 500);
                response.VerifySet(e => e.TrySkipIisCustomErrors = true);
            }
            else
            {
                Assert.Equal("FriendlyError", Assert.IsType<ViewResult>(context.Result).ViewName);
                cache.Verify(e => e.SetNoStore(), Times.Never());
            }
        }

        [Fact]
        public void SettingsFailureFallsBackToFriendlyError()
        {
            Mock<HttpResponseBase> response;
            Mock<HttpCachePolicyBase> cache;
            var context = CreateContext("SYSTEM", true, out response, out cache);

            new CustomExceptionFilter(() => throw new InvalidOperationException("Database unavailable"))
                .OnException(context);

            Assert.Equal("FriendlyError", Assert.IsType<ViewResult>(context.Result).ViewName);
        }

        private static ExceptionContext CreateContext(string username, bool authenticated,
            out Mock<HttpResponseBase> response, out Mock<HttpCachePolicyBase> cache)
        {
            var identity = new Mock<IIdentity>();
            identity.SetupGet(e => e.Name).Returns(username);
            identity.SetupGet(e => e.IsAuthenticated).Returns(authenticated);
            var principal = new Mock<IPrincipal>();
            principal.SetupGet(e => e.Identity).Returns(identity.Object);
            var request = new Mock<HttpRequestBase>();
            request.SetupGet(e => e.AppRelativeCurrentExecutionFilePath).Returns("~/my-free-chart");
            cache = new Mock<HttpCachePolicyBase>();
            response = new Mock<HttpResponseBase>();
            response.SetupGet(e => e.Cache).Returns(cache.Object);
            var http = new Mock<HttpContextBase>();
            http.SetupGet(e => e.User).Returns(principal.Object);
            http.SetupGet(e => e.Request).Returns(request.Object);
            http.SetupGet(e => e.Response).Returns(response.Object);
            var route = new RouteData();
            route.Values["controller"] = "PersonalChart";
            route.Values["action"] = "MyProfile";

            return new ExceptionContext
            {
                HttpContext = http.Object,
                RouteData = route,
                Exception = new InvalidOperationException("private diagnostic content")
            };
        }
    }
}

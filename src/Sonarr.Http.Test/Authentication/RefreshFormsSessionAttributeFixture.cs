using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Authentication;
using NzbDrone.Test.Common;
using Sonarr.Http.Authentication;
using IAspNetAuthenticationService = Microsoft.AspNetCore.Authentication.IAuthenticationService;

namespace Sonarr.Http.Test.Authentication
{
    [TestFixture]
    public class RefreshFormsSessionAttributeFixture : TestBase<RefreshFormsSessionAttribute>
    {
        private const string Forms = nameof(AuthenticationType.Forms);

        private User _user;
        private Mock<IAspNetAuthenticationService> _authenticationService;
        private DefaultHttpContext _httpContext;

        [SetUp]
        public void Setup()
        {
            _user = new User { Identifier = Guid.NewGuid(), Username = "sonarr" };
            _authenticationService = new Mock<IAspNetAuthenticationService>();

            Mocker.GetMock<IUserService>()
                .Setup(c => c.FindUser())
                .Returns(() => _user);

            Mocker.GetMock<ISecurityStampService>()
                .Setup(c => c.GetSecurityStamp(It.IsAny<User>()))
                .Returns("new");

            var services = new ServiceCollection();
            services.AddSingleton(_authenticationService.Object);
            services.AddSingleton(Mocker.Resolve<IUserService>());
            services.AddSingleton(Mocker.Resolve<ISecurityStampService>());

            _httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        }

        private void GivenSession(string securityStamp, bool isPersistent)
        {
            var ticket = new AuthenticationTicket(
                FormsPrincipal.Create(_user, securityStamp),
                new AuthenticationProperties { IsPersistent = isPersistent },
                Forms);

            _authenticationService
                .Setup(c => c.AuthenticateAsync(_httpContext, Forms))
                .ReturnsAsync(AuthenticateResult.Success(ticket));
        }

        private void GivenNoSession()
        {
            _authenticationService
                .Setup(c => c.AuthenticateAsync(_httpContext, Forms))
                .ReturnsAsync(AuthenticateResult.NoResult());
        }

        private Task Execute()
        {
            var actionContext = new ActionContext(_httpContext, new RouteData(), new ActionDescriptor());
            var executingContext = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), new Dictionary<string, object>(), null);

            return Subject.OnActionExecutionAsync(executingContext, () => Task.FromResult(new ActionExecutedContext(actionContext, new List<IFilterMetadata>(), null)));
        }

        [Test]
        public async Task should_reissue_cookie_when_security_stamp_changed()
        {
            GivenSession("old", true);

            await Execute();

            _authenticationService.Verify(c => c.SignInAsync(
                _httpContext,
                Forms,
                It.Is<ClaimsPrincipal>(p => p.FindFirst(FormsPrincipal.SecurityStampClaim).Value == "new"),
                It.Is<AuthenticationProperties>(p => p.IsPersistent)),
                Times.Once());
        }

        [Test]
        public async Task should_not_reissue_cookie_when_security_stamp_unchanged()
        {
            GivenSession("new", false);

            await Execute();

            _authenticationService.Verify(c => c.SignInAsync(It.IsAny<HttpContext>(), It.IsAny<string>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<AuthenticationProperties>()), Times.Never());
        }

        [Test]
        public async Task should_not_issue_cookie_without_forms_session()
        {
            GivenNoSession();

            await Execute();

            _authenticationService.Verify(c => c.SignInAsync(It.IsAny<HttpContext>(), It.IsAny<string>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<AuthenticationProperties>()), Times.Never());
        }
    }
}
